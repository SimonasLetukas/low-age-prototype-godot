<#
.SYNOPSIS
    Godot smoke test: replays saved games headlessly inside the game (one Godot process per replay, several at a time)
    and checks that they finish cleanly.

.DESCRIPTION
    The only check that runs the Godot side end to end: the game host and map view, ClientGame's event dispatch and
    its per-frame event pipeline. Game rules are checked by the pure .NET tests (runner scenarios and bot games); this
    only answers "does the game still load and play these saves without errors?". Each save is replayed twice: through
    the normal save-loading path, and through the live receive path (as if its events arrived over the network, in
    random batches per frame).
    Classification of each replay:
      clean    - replay finished, no errors or exceptions, no events that failed to apply.
      degraded - replay finished, but errors/exceptions were logged or events could not be applied.
      broken   - replay did not finish: setup failed, timed out, crashed, or the save file is empty/invalid.
    Each replay has its own user data folder (user://, under -OutDir): replays running at the same time don't share the
    game's config file, and none of them reads or writes the player's own config, logs or saves.
    Build the game first (dotnet build LowAge.csproj). See docs/claude/testing.md. Exit code 1 if any replay isn't
    clean.

.EXAMPLE
    ./tools/save-replay/Invoke-SaveReplay.ps1
    ./tools/save-replay/Invoke-SaveReplay.ps1 -SavesPath <dir> -Filter "camou*.save" -NoLiveDelivery
    ./tools/save-replay/Invoke-SaveReplay.ps1 -Parallel 1
#>
param(
    # Smoke test saves, committed (never the game's own saves folder).
    [string]$SavesPath = (Join-Path $PSScriptRoot "..\..\tests\save-replay\saves"),
    [string]$Filter = "*.save",
    [string]$OutDir = (Join-Path ([IO.Path]::GetTempPath()) "lowage-save-replay"),
    [string]$Godot = $(if ($IsMacOS) { "$HOME/Applications/Godot_mono.app/Contents/MacOS/Godot" }
        else { "C:\Program Files\Godot_v4.5.1 Mono\Godot_v4.5.1-stable_mono_win64_console.exe" }),
    # The replay's own timeout, in frame time (heavy frames count less than they take).
    [int]$TimeoutSeconds = 180,
    # Wall-clock time after which a replay's process is stopped (process-hung).
    [int]$HangSeconds = 600,
    [switch]$NoLiveDelivery,
    # Replays run at the same time (one Godot process each), the longest saves first.
    [int]$Parallel = [Math]::Max(1, [Environment]::ProcessorCount / 2)
)

$ErrorActionPreference = "Stop"
$projectPath = (Resolve-Path (Join-Path $PSScriptRoot "..\..")).Path
$resultPrefix = "SAVE REPLAY RESULT: "
# Engine messages that are not caused by the replay (shader warnings at startup, leak reports at exit, stack frames).
$noise = @(
    "custom_samplers", "leaked at exit", "were leaked", "BUG: Unreferenced static string", "Pages in use exist",
    "ObjectDB instances leaked", "resources still in use", "C# backtrace \(most recent call first\)",
    "^\s+at: ", "^\s+at \S", "^\s+--- End of", "^\s+\[\d+\] ", "^\s*$"
)
$applyFailures = "Could not apply "

New-Item -ItemType Directory -Force -Path $OutDir | Out-Null
$userDataRoot = Join-Path $OutDir "user"
if (Test-Path $userDataRoot) { Remove-Item -Recurse -Force -Path $userDataRoot }

# Guard: replays must never modify the saves folder (fingerprint of every file's name, size and write time).
function Get-FolderFingerprint {
    Get-ChildItem -Path $SavesPath -File | Sort-Object Name |
        ForEach-Object { "{0}|{1}|{2}" -f $_.Name, $_.Length, $_.LastWriteTimeUtc.Ticks }
}

# Where Godot finds user://: through APPDATA on Windows, HOME elsewhere.
$userDataVariable = if ($IsMacOS -or $IsLinux) { "HOME" } else { "APPDATA" }

# Starts one replay in its own Godot process, with its own engine log and its own user data folder.
function Start-Replay([System.IO.FileInfo]$Save, [string]$Tag, [string]$LiveDelivery = $null) {
    $stdout = Join-Path $OutDir "$($Save.BaseName).$Tag.out.log"
    $stderr = Join-Path $OutDir "$($Save.BaseName).$Tag.err.log"
    $engineLog = Join-Path $OutDir "$($Save.BaseName).$Tag.godot.log"

    $userArgs = @("--save", "`"$($Save.FullName)`"", "--timeout", "$TimeoutSeconds")
    if ($LiveDelivery) { $userArgs += @("--live-delivery", $LiveDelivery) }
    $arguments = @("--headless", "--path", "`"$projectPath`"", "--log-file", "`"$engineLog`"",
        "res://tools/save-replay/SaveReplayRunner.tscn", "--") + $userArgs

    $userData = Join-Path $userDataRoot "$($Save.BaseName).$Tag"
    New-Item -ItemType Directory -Force -Path $userData | Out-Null
    $before = [Environment]::GetEnvironmentVariable($userDataVariable)
    [Environment]::SetEnvironmentVariable($userDataVariable, $userData)
    try {
        $process = Start-Process -FilePath $Godot -ArgumentList $arguments -NoNewWindow -PassThru `
            -RedirectStandardOutput $stdout -RedirectStandardError $stderr
    }
    finally { [Environment]::SetEnvironmentVariable($userDataVariable, $before) }
    [pscustomobject]@{ Save = $Save; Mode = $Tag; Process = $process; Stdout = $stdout; Stderr = $stderr
        Started = [DateTime]::UtcNow }
}

# Reads a finished (or hung) replay's output; returns its class, status and problems.
function Complete-Replay($Started, [string]$Status = $null) {
    $out = Get-Content -Path $Started.Stdout -Encoding UTF8 -ErrorAction SilentlyContinue
    $err = Get-Content -Path $Started.Stderr -Encoding UTF8 -ErrorAction SilentlyContinue

    $replay = $null
    $resultLine = $out | Where-Object { $_.StartsWith($resultPrefix) } | Select-Object -Last 1
    if ($resultLine) {
        $replay = $resultLine.Substring($resultPrefix.Length) | ConvertFrom-Json
        $Status = $replay.Status
    }
    elseif (-not $Status) { $Status = "no-result (crashed?)" }

    $problems = @($err | Where-Object { $line = $_; -not ($noise | Where-Object { $line -match $_ }) }) +
        @($out | Where-Object { $_ -match $applyFailures })
    # Strip the per-line "P<player>.<timestamp>." log prefix so identical messages group together.
    $problems = @($problems |
        ForEach-Object { ($_ -replace "^P\w+\.\d{4}-\d\d-\d\dT[\d:]+\.", "").Trim() } |
        ForEach-Object { if ($_.Length -gt 220) { $_.Substring(0, 220) + "..." } else { $_ } } |
        Group-Object | Sort-Object Count -Descending |
        ForEach-Object { "{0}x {1}" -f $_.Count, $_.Name })

    $class = if ($Status -ne "finished") { "broken" } elseif ($problems.Count -gt 0) { "degraded" } else { "clean" }
    [pscustomobject]@{ Class = $class; Status = $Status; Replay = $replay; Problems = $problems
        WallSeconds = [Math]::Round(([DateTime]::UtcNow - $Started.Started).TotalSeconds, 1) }
}

function Write-Replay([string]$SaveName, [string]$Mode, $Run) {
    Write-Host ("{0,-8} {1} ({2}: {3}, {4} events, {5}s)" -f $Run.Class, $SaveName, $Mode, $Run.Status,
        $Run.Replay.Events, $Run.WallSeconds)
    foreach ($problem in ($Run.Problems | Select-Object -First 3)) { Write-Host "         $problem" }
}

# The longest saves first, so the last replays to start are short ones.
$saves = Get-ChildItem -Path $SavesPath -Filter $Filter -File | Sort-Object Length -Descending
$fingerprintBefore = Get-FolderFingerprint
$results = @()

$queue = New-Object System.Collections.Generic.Queue[object]
foreach ($save in $saves) {
    if ($save.Length -eq 0) {
        $run = [pscustomobject]@{ Class = "broken"; Status = "empty-file"; Replay = $null; Problems = @(); WallSeconds = 0 }
        $results += [pscustomobject]@{ Save = $save.Name; Mode = "load"; Class = $run.Class; Status = $run.Status
            Events = $null; Seconds = 0; Problems = $run.Problems }
        Write-Replay -SaveName $save.Name -Mode "load" -Run $run
        continue
    }
    $queue.Enqueue([pscustomobject]@{ Save = $save; Mode = "load"; LiveDelivery = $null })
    if (-not $NoLiveDelivery) { $queue.Enqueue([pscustomobject]@{ Save = $save; Mode = "live"; LiveDelivery = "random:1" }) }
}

$running = @()
while ($queue.Count -gt 0 -or $running.Count -gt 0) {
    while ($queue.Count -gt 0 -and $running.Count -lt $Parallel) {
        $next = $queue.Dequeue()
        $running += Start-Replay -Save $next.Save -Tag $next.Mode -LiveDelivery $next.LiveDelivery
    }

    Start-Sleep -Milliseconds 250
    $stillRunning = @()
    foreach ($started in $running) {
        $status = $null
        if (-not $started.Process.HasExited) {
            if (([DateTime]::UtcNow - $started.Started).TotalSeconds -lt $HangSeconds) {
                $stillRunning += $started
                continue
            }
            if ($IsMacOS) { Stop-Process -Id $started.Process.Id -Force -ErrorAction SilentlyContinue }
            else {
                # The console executable runs the game as a child process: stop both
                Start-Process -FilePath "taskkill.exe" -ArgumentList "/PID", $started.Process.Id, "/T", "/F" `
                    -WindowStyle Hidden -Wait
            }
            $started.Process.WaitForExit(10000) | Out-Null
            $status = "process-hung"
        }

        $run = Complete-Replay -Started $started -Status $status
        $results += [pscustomobject]@{
            Save = $started.Save.Name; Mode = $started.Mode; Class = $run.Class; Status = $run.Status
            Events = $run.Replay.Events; Seconds = $run.WallSeconds; Problems = $run.Problems
        }
        Write-Replay -SaveName $started.Save.Name -Mode $started.Mode -Run $run
    }
    $running = $stillRunning
}

$changes = Compare-Object -ReferenceObject @($fingerprintBefore) -DifferenceObject @(Get-FolderFingerprint)
if ($changes) {
    Write-Error ("The saves folder was modified during the replay run - this is a bug in the replay tooling:`n" +
        ($changes | ForEach-Object { "{0} {1}" -f $_.SideIndicator, $_.InputObject } | Out-String))
}

$results | ConvertTo-Json -Depth 4 | Set-Content -Path (Join-Path $OutDir "summary.json") -Encoding UTF8

Write-Host ""
$results | Group-Object Class | ForEach-Object { Write-Host ("{0}: {1}" -f $_.Name, $_.Count) }
$failed = @($results | Where-Object { $_.Class -ne "clean" })
Write-Host ("{0} of {1} replays failed. Logs: {2}" -f $failed.Count, $results.Count, $OutDir)
if ($failed.Count -gt 0) { exit 1 }
