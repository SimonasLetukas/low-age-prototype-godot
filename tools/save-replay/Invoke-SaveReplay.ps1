<#
.SYNOPSIS
    Godot smoke test: replays saved games headlessly inside the game (one Godot process per replay) and checks that
    they finish cleanly.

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
    Build the game first (dotnet build LowAge.csproj). See docs/claude/testing.md. Exit code 1 if any replay isn't
    clean.

.EXAMPLE
    ./tools/save-replay/Invoke-SaveReplay.ps1
    ./tools/save-replay/Invoke-SaveReplay.ps1 -SavesPath <dir> -Filter "camou*.save" -NoLiveDelivery
#>
param(
    # Smoke test saves, committed (never the game's own saves folder).
    [string]$SavesPath = (Join-Path $PSScriptRoot "..\..\tests\save-replay\saves"),
    [string]$Filter = "*.save",
    [string]$OutDir = (Join-Path ([IO.Path]::GetTempPath()) "lowage-save-replay"),
    [string]$Godot = $(if ($IsMacOS) { "$HOME/Applications/Godot_mono.app/Contents/MacOS/Godot" }
        else { "C:\Program Files\Godot_v4.5.1 Mono\Godot_v4.5.1-stable_mono_win64_console.exe" }),
    [int]$TimeoutSeconds = 180,
    [switch]$NoLiveDelivery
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

# Guard: replays must never modify the saves folder (fingerprint of every file's name, size and write time).
function Get-FolderFingerprint {
    Get-ChildItem -Path $SavesPath -File | Sort-Object Name |
        ForEach-Object { "{0}|{1}|{2}" -f $_.Name, $_.Length, $_.LastWriteTimeUtc.Ticks }
}

# Runs one replay in its own Godot process; returns its class, status and problems.
function Invoke-Replay([System.IO.FileInfo]$Save, [string]$Tag, [string]$LiveDelivery = $null) {
    $stdout = Join-Path $OutDir "$($Save.BaseName).$Tag.out.log"
    $stderr = Join-Path $OutDir "$($Save.BaseName).$Tag.err.log"

    $userArgs = @("--save", "`"$($Save.FullName)`"", "--timeout", "$TimeoutSeconds")
    if ($LiveDelivery) { $userArgs += @("--live-delivery", $LiveDelivery) }
    $arguments = @("--headless", "--path", "`"$projectPath`"", "res://tools/save-replay/SaveReplayRunner.tscn", "--") + $userArgs

    $status = $null
    $process = Start-Process -FilePath $Godot -ArgumentList $arguments -NoNewWindow -PassThru `
        -RedirectStandardOutput $stdout -RedirectStandardError $stderr
    if (-not $process.WaitForExit(($TimeoutSeconds + 60) * 1000)) {
        Stop-Process -Id $process.Id -Force -ErrorAction SilentlyContinue
        $status = "process-hung"
    }

    $out = Get-Content -Path $stdout -Encoding UTF8 -ErrorAction SilentlyContinue
    $err = Get-Content -Path $stderr -Encoding UTF8 -ErrorAction SilentlyContinue

    $replay = $null
    $resultLine = $out | Where-Object { $_.StartsWith($resultPrefix) } | Select-Object -Last 1
    if ($resultLine) {
        $replay = $resultLine.Substring($resultPrefix.Length) | ConvertFrom-Json
        $status = $replay.Status
    }
    elseif (-not $status) { $status = "no-result (crashed?)" }

    $problems = @($err | Where-Object { $line = $_; -not ($noise | Where-Object { $line -match $_ }) }) +
        @($out | Where-Object { $_ -match $applyFailures })
    # Strip the per-line "P<player>.<timestamp>." log prefix so identical messages group together.
    $problems = @($problems |
        ForEach-Object { ($_ -replace "^P\w+\.\d{4}-\d\d-\d\dT[\d:]+\.", "").Trim() } |
        ForEach-Object { if ($_.Length -gt 220) { $_.Substring(0, 220) + "..." } else { $_ } } |
        Group-Object | Sort-Object Count -Descending |
        ForEach-Object { "{0}x {1}" -f $_.Count, $_.Name })

    $class = if ($status -ne "finished") { "broken" } elseif ($problems.Count -gt 0) { "degraded" } else { "clean" }
    [pscustomobject]@{ Class = $class; Status = $status; Replay = $replay; Problems = $problems }
}

$saves = Get-ChildItem -Path $SavesPath -Filter $Filter -File | Sort-Object Name
$fingerprintBefore = Get-FolderFingerprint
$results = @()

foreach ($save in $saves) {
    $runs = @()
    if ($save.Length -eq 0) {
        $runs += [pscustomobject]@{ Mode = "load"
            Run = [pscustomobject]@{ Class = "broken"; Status = "empty-file"; Replay = $null; Problems = @() } }
    }
    else {
        $runs += [pscustomobject]@{ Mode = "load"; Run = (Invoke-Replay -Save $save -Tag "load") }
        if (-not $NoLiveDelivery) {
            $runs += [pscustomobject]@{ Mode = "live"; Run = (Invoke-Replay -Save $save -Tag "live" -LiveDelivery "random:1") }
        }
    }

    foreach ($entry in $runs) {
        $run = $entry.Run
        $results += [pscustomobject]@{
            Save = $save.Name; Mode = $entry.Mode; Class = $run.Class; Status = $run.Status
            Events = $run.Replay.Events; Seconds = $run.Replay.Seconds; Problems = $run.Problems
        }
        Write-Host ("{0,-8} {1} ({2}: {3}, {4} events, {5}s)" -f $run.Class, $save.Name, $entry.Mode, $run.Status,
            $run.Replay.Events, $run.Replay.Seconds)
        foreach ($problem in ($run.Problems | Select-Object -First 3)) { Write-Host "         $problem" }
    }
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
