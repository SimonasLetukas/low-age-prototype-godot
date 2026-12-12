<#
.SYNOPSIS
    Replays saved games headlessly (one Godot process per replay), classifies them and verifies their end state against
    baselines.

.DESCRIPTION
    Classification of each replay:
      clean    - replay finished, no errors or exceptions, no events that failed to apply.
      degraded - replay finished, but errors/exceptions were logged or events could not be applied
                 (usually the save was created with older rules/content).
      broken   - replay did not finish: setup failed, timed out, crashed, or the save file is empty/invalid.
    Snapshot checks (end-of-replay core GameSnapshot JSON):
      Baseline     - compared with <BaselineDir>/<save name>.json (-UpdateBaselines writes them instead).
      Determinism  - with -CheckDeterminism the save is replayed twice and both snapshots must be identical.
      Perspectives - with -AllPerspectives the save is replayed as every player; their shared snapshots (without
                     planning-phase intent known only to its owner) must be identical. Differences mean rules
                     depend on the local player and would desync multiplayer games.
      LiveDelivery - with -CheckLiveDelivery the events are fed through the live receive path (as if received over
                     the network) one per frame, all at once and in random batches; shared end states must be
                     identical, otherwise the outcome depends on network timing (desync risk).
    Build the game first (dotnet build LowAge.csproj). See docs/claude/testing.md. Exit code 1 if anything failed.

.EXAMPLE
    ./tools/save-replay/Invoke-SaveReplay.ps1                               # verify against baselines
    ./tools/save-replay/Invoke-SaveReplay.ps1 -CheckDeterminism -AllPerspectives -CheckLiveDelivery
    ./tools/save-replay/Invoke-SaveReplay.ps1 -UpdateBaselines              # after an intended behaviour change
    ./tools/save-replay/Invoke-SaveReplay.ps1 -SavesPath <dir> -Filter "camou*.save" -NoSnapshots
#>
param(
    # Curated verification set: recorded games committed next to their baselines (never the game's own saves folder).
    [string]$SavesPath = (Join-Path $PSScriptRoot "..\..\tests\save-replay\saves"),
    [string]$Filter = "*.save",
    [string]$BaselineDir = (Join-Path $PSScriptRoot "..\..\tests\save-replay\baselines"),
    [string]$OutDir = (Join-Path $env:TEMP "lowage-save-replay"),
    [string]$Godot = "C:\Program Files\Godot_v4.5.1 Mono\Godot_v4.5.1-stable_mono_win64_console.exe",
    [int]$TimeoutSeconds = 180,
    [switch]$UpdateBaselines,
    [switch]$CheckDeterminism,
    [switch]$AllPerspectives,
    [switch]$CheckLiveDelivery,
    [switch]$NoSnapshots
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
if (-not $NoSnapshots) { New-Item -ItemType Directory -Force -Path $BaselineDir | Out-Null }
$BaselineDir = (Resolve-Path $BaselineDir -ErrorAction SilentlyContinue).Path

# Guard: replays must never modify the saves folder (fingerprint of every file's name, size and write time).
function Get-FolderFingerprint {
    Get-ChildItem -Path $SavesPath -File | Sort-Object Name |
        ForEach-Object { "{0}|{1}|{2}" -f $_.Name, $_.Length, $_.LastWriteTimeUtc.Ticks }
}

# Runs one replay in its own Godot process; returns status, problems and (optionally) the snapshot path.
function Invoke-Replay([System.IO.FileInfo]$Save, [int]$Player, [string]$Tag, [string]$LiveDelivery = $null) {
    $stdout = Join-Path $OutDir "$($Save.BaseName).$Tag.out.log"
    $stderr = Join-Path $OutDir "$($Save.BaseName).$Tag.err.log"
    $snapshot = if ($NoSnapshots) { $null } else { Join-Path $OutDir "$($Save.BaseName).$Tag.json" }
    $sharedSnapshot = if ($NoSnapshots) { $null } else { Join-Path $OutDir "$($Save.BaseName).$Tag.shared.json" }
    foreach ($file in @($snapshot, $sharedSnapshot)) { if ($file -and (Test-Path $file)) { Remove-Item $file } }

    $userArgs = @("--save", "`"$($Save.FullName)`"", "--timeout", "$TimeoutSeconds")
    if ($Player -ge 0) { $userArgs += @("--player", "$Player") }
    if ($LiveDelivery) { $userArgs += @("--live-delivery", $LiveDelivery) }
    if ($snapshot) { $userArgs += @("--snapshot", "`"$snapshot`"", "--shared-snapshot", "`"$sharedSnapshot`"") }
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
    if ($replay -and $replay.SnapshotError) { $problems += "Snapshot failed: $($replay.SnapshotError)" }
    # Strip the per-line "P<player>.<timestamp>." log prefix so identical messages group together.
    $problems = @($problems |
        ForEach-Object { ($_ -replace "^P\w+\.\d{4}-\d\d-\d\dT[\d:]+\.", "").Trim() } |
        ForEach-Object { if ($_.Length -gt 220) { $_.Substring(0, 220) + "..." } else { $_ } } |
        Group-Object | Sort-Object Count -Descending |
        ForEach-Object { "{0}x {1}" -f $_.Count, $_.Name })

    [pscustomobject]@{
        Status = $status
        Replay = $replay
        Problems = $problems
        Snapshot = if ($snapshot -and (Test-Path $snapshot)) { $snapshot } else { $null }
        SharedSnapshot = if ($sharedSnapshot -and (Test-Path $sharedSnapshot)) { $sharedSnapshot } else { $null }
    }
}

# Compares two snapshot files; returns $null when identical, otherwise a short description of the first differences.
function Compare-Snapshot([string]$Expected, [string]$Actual, [string]$DiffName) {
    # Line endings and BOMs are not state; ignore them.
    $a = (Get-Content -Path $Expected -Raw -Encoding UTF8).Replace("`r`n", "`n").TrimStart([char]0xFEFF)
    $b = (Get-Content -Path $Actual -Raw -Encoding UTF8).Replace("`r`n", "`n").TrimStart([char]0xFEFF)
    if ($a -ceq $b) { return $null }

    $diffPath = Join-Path $OutDir "$DiffName.diff"
    & git -c core.autocrlf=false -c core.safecrlf=false diff --no-index --no-color --ignore-cr-at-eol --unified=3 `
        -- $Expected $Actual | Set-Content -Path $diffPath -Encoding UTF8
    $changed = @(Get-Content $diffPath | Where-Object { $_ -match "^[+-]\s" }).Count
    return "$changed changed lines, see $diffPath"
}

$saves = Get-ChildItem -Path $SavesPath -Filter $Filter -File | Sort-Object Name
$fingerprintBefore = Get-FolderFingerprint
$results = @()

foreach ($save in $saves) {
    $result = [ordered]@{
        Save = $save.Name; Class = ""; Status = ""; Events = $null; Seconds = $null; SaveVersion = $null;
        Baseline = "-"; Determinism = "-"; Perspectives = "-"; LiveDelivery = "-"; Problems = @()
    }

    if ($save.Length -eq 0) {
        $result.Class = "broken"; $result.Status = "empty-file"
        $results += [pscustomobject]$result
        Write-Host ("{0,-8} {1}" -f $result.Class, $save.Name)
        continue
    }

    $main = Invoke-Replay -Save $save -Player -1 -Tag "main"
    $result.Status = $main.Status
    $result.Problems = $main.Problems
    if ($main.Replay) {
        $result.Events = $main.Replay.Events
        $result.Seconds = $main.Replay.Seconds
        $result.SaveVersion = if ($main.Replay.GameVersion) { $main.Replay.GameVersion } else { "unknown" }
    }

    if ($main.Status -ne "finished") { $result.Class = "broken" }
    elseif ($result.Problems.Count -gt 0) { $result.Class = "degraded" }
    else { $result.Class = "clean" }

    if ($main.Snapshot) {
        $baseline = Join-Path $BaselineDir "$($save.BaseName).json"
        if ($UpdateBaselines) {
            Copy-Item -Path $main.Snapshot -Destination $baseline -Force
            $result.Baseline = "updated"
        }
        elseif (Test-Path $baseline) {
            $diff = Compare-Snapshot $baseline $main.Snapshot "$($save.BaseName).baseline"
            $result.Baseline = if ($diff) { "DIFFERS ($diff)" } else { "match" }
        }
        else { $result.Baseline = "none" }

        if ($CheckDeterminism) {
            $again = Invoke-Replay -Save $save -Player -1 -Tag "again"
            $diff = if ($again.Snapshot) { Compare-Snapshot $main.Snapshot $again.Snapshot "$($save.BaseName).determinism" }
                    else { "second replay produced no snapshot ($($again.Status))" }
            $result.Determinism = if ($diff) { "DIFFERS ($diff)" } else { "same" }
        }

        if ($AllPerspectives) {
            $players = @((Get-Content -Path $save.FullName -Raw -Encoding UTF8 | ConvertFrom-Json).Players.PSObject.Properties.Name |
                ForEach-Object { [int]$_ } | Sort-Object)
            $differences = @()
            foreach ($player in ($players | Select-Object -Skip 1)) {
                $other = Invoke-Replay -Save $save -Player $player -Tag "p$player"
                # Shared snapshots: planning-phase intent known only to its owner is excluded (see the core GameSnapshot).
                $diff = if ($other.SharedSnapshot) {
                            Compare-Snapshot $main.SharedSnapshot $other.SharedSnapshot "$($save.BaseName).p$player" }
                        else { "no snapshot ($($other.Status))" }
                if ($diff) { $differences += "player $player`: $diff" }
            }
            $result.Perspectives = if ($differences.Count -gt 0) { "DIFFERS (" + ($differences -join "; ") + ")" }
                                   else { "same ($($players.Count) players)" }
        }

        if ($CheckLiveDelivery) {
            # Feed the events through the live receive path in different per-frame batch sizes; the shared end state
            # must not depend on how events arrive (otherwise multiplayer clients could desync).
            $deliveries = @()
            foreach ($mode in @("one", "all", "random:1", "random:2")) {
                $live = Invoke-Replay -Save $save -Player -1 -Tag ("live-" + $mode.Replace(":", "")) -LiveDelivery $mode
                $deliveries += [pscustomobject]@{ Mode = $mode; Run = $live }
            }
            $reference = $deliveries[0]
            $differences = @()
            foreach ($delivery in ($deliveries | Select-Object -Skip 1)) {
                $diff = if (-not $reference.Run.SharedSnapshot) { "reference run failed ($($reference.Run.Status))" }
                        elseif (-not $delivery.Run.SharedSnapshot) { "no snapshot ($($delivery.Run.Status))" }
                        else { Compare-Snapshot $reference.Run.SharedSnapshot $delivery.Run.SharedSnapshot `
                                   "$($save.BaseName).live-$($delivery.Mode.Replace(':', ''))" }
                if ($diff) { $differences += "$($delivery.Mode) vs one: $diff" }
            }
            $liveProblems = @($deliveries | ForEach-Object { $_.Run.Problems } | Where-Object { $_ })
            if ($liveProblems.Count -gt 0) { $differences += "problems logged: $($liveProblems[0])" }
            $result.LiveDelivery = if ($differences.Count -gt 0) { "DIFFERS (" + ($differences -join "; ") + ")" }
                                   else { "same (one/all/random)" }
        }
    }

    $results += [pscustomobject]$result
    Write-Host ("{0,-8} {1} ({2}, {3} events, {4}s, saved with {5}) baseline: {6}; determinism: {7}; perspectives: {8}; live delivery: {9}" -f `
        $result.Class, $save.Name, $result.Status, $result.Events, $result.Seconds, $result.SaveVersion,
        $result.Baseline, $result.Determinism, $result.Perspectives, $result.LiveDelivery)
}

$changes = Compare-Object -ReferenceObject @($fingerprintBefore) -DifferenceObject @(Get-FolderFingerprint)
if ($changes) {
    Write-Error ("The saves folder was modified during the replay run - this is a bug in the replay tooling:`n" +
        ($changes | ForEach-Object { "{0} {1}" -f $_.SideIndicator, $_.InputObject } | Out-String))
}

$results | ConvertTo-Json -Depth 4 | Set-Content -Path (Join-Path $OutDir "summary.json") -Encoding UTF8

Write-Host ""
$results | Group-Object Class | ForEach-Object { Write-Host ("{0}: {1}" -f $_.Name, $_.Count) }
$failed = @($results | Where-Object {
    $_.Class -ne "clean" -or "$($_.Baseline)$($_.Determinism)$($_.Perspectives)$($_.LiveDelivery)" -match "DIFFERS"
})
Write-Host ("{0} of {1} saves failed verification. Logs, snapshots and diffs: {2}" -f $failed.Count, $results.Count, $OutDir)
if ($failed.Count -gt 0) { exit 1 }
