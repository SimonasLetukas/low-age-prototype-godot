<#
.SYNOPSIS
    Replays saved games headlessly (one Godot process per save) and classifies each one as clean, degraded or broken.

.DESCRIPTION
    clean    - replay finished, no errors or exceptions, no events that failed to apply.
    degraded - replay finished, but errors/exceptions were logged or events could not be applied
               (usually the save was created with older rules/content).
    broken   - replay did not finish: setup failed, timed out, crashed, or the save file is empty/invalid.
    Build the game first (dotnet build LowAge.csproj). See docs/claude/testing.md.

.EXAMPLE
    ./tools/save-replay/Invoke-SaveReplay.ps1
    ./tools/save-replay/Invoke-SaveReplay.ps1 -Filter "camou*.save" -TimeoutSeconds 300
#>
param(
    # Curated verification set (copies kept apart from the folder the game auto-saves into).
    [string]$SavesPath = (Join-Path $env:APPDATA "Godot\app_userdata\LowAge\saves\saves-for-verification"),
    [string]$Filter = "*.save",
    [string]$OutDir = (Join-Path $env:TEMP "lowage-save-replay"),
    [string]$Godot = "C:\Program Files\Godot_v4.5.1 Mono\Godot_v4.5.1-stable_mono_win64_console.exe",
    [int]$TimeoutSeconds = 180,
    [int]$Player = -1
)

$ErrorActionPreference = "Stop"
$projectPath = (Resolve-Path (Join-Path $PSScriptRoot "..\..")).Path
$resultPrefix = "SAVE REPLAY RESULT: "
# Engine messages that are not caused by the replay (shader warnings at startup, leak reports at exit).
$noise = @(
    "custom_samplers", "leaked at exit", "were leaked", "BUG: Unreferenced static string", "Pages in use exist",
    "ObjectDB instances leaked", "resources still in use", "C# backtrace \(most recent call first\)",
    "^\s+at: ", "^\s+at \S", "^\s+--- End of", "^\s+\[\d+\] ", "^\s*$"
)
$applyFailures = "Could not apply "

New-Item -ItemType Directory -Force -Path $OutDir | Out-Null
$saves = Get-ChildItem -Path $SavesPath -Filter $Filter -File | Sort-Object LastWriteTime
# Guard: replays must never modify the saves folder (fingerprint of every file's name, size and write time).
function Get-FolderFingerprint {
    Get-ChildItem -Path $SavesPath -File | Sort-Object Name |
        ForEach-Object { "{0}|{1}|{2}" -f $_.Name, $_.Length, $_.LastWriteTimeUtc.Ticks }
}
$fingerprintBefore = Get-FolderFingerprint
$results = @()

foreach ($save in $saves) {
    $name = $save.BaseName
    $stdout = Join-Path $OutDir "$name.out.log"
    $stderr = Join-Path $OutDir "$name.err.log"
    $result = [ordered]@{
        Save = $save.Name; Modified = $save.LastWriteTime.ToString("yyyy-MM-dd"); Class = ""; Status = "";
        Events = $null; Seconds = $null; SaveVersion = $null; SaveDataHash = $null; Problems = @()
    }

    if ($save.Length -eq 0) {
        $result.Class = "broken"; $result.Status = "empty-file"
        $results += [pscustomobject]$result
        Write-Host ("{0,-8} {1}" -f $result.Class, $save.Name)
        continue
    }

    $userArgs = @("--save", "`"$($save.FullName)`"", "--timeout", "$TimeoutSeconds")
    if ($Player -ge 0) { $userArgs += @("--player", "$Player") }
    $arguments = @("--headless", "--path", "`"$projectPath`"", "res://tools/save-replay/SaveReplayRunner.tscn", "--") + $userArgs

    $process = Start-Process -FilePath $Godot -ArgumentList $arguments -NoNewWindow -PassThru `
        -RedirectStandardOutput $stdout -RedirectStandardError $stderr
    if (-not $process.WaitForExit(($TimeoutSeconds + 60) * 1000)) {
        Stop-Process -Id $process.Id -Force -ErrorAction SilentlyContinue
        $result.Status = "process-hung"
    }

    $out = Get-Content -Path $stdout -Encoding UTF8 -ErrorAction SilentlyContinue
    $err = Get-Content -Path $stderr -Encoding UTF8 -ErrorAction SilentlyContinue

    $resultLine = $out | Where-Object { $_.StartsWith($resultPrefix) } | Select-Object -Last 1
    if ($resultLine) {
        $replay = $resultLine.Substring($resultPrefix.Length) | ConvertFrom-Json
        $result.Status = $replay.Status
        $result.Events = $replay.Events
        $result.Seconds = $replay.Seconds
        $result.SaveVersion = if ($replay.GameVersion) { $replay.GameVersion } else { "unknown" }
        $result.SaveDataHash = if ($replay.DataHash) { $replay.DataHash } else { "unknown" }
    }
    elseif (-not $result.Status) {
        $result.Status = "no-result (crashed?)"
    }

    $errors = $err | Where-Object {
        $line = $_
        -not ($noise | Where-Object { $line -match $_ })
    }
    $problems = @($errors) + @($out | Where-Object { $_ -match $applyFailures })
    # Strip the per-line "P<player>.<timestamp>." log prefix so identical messages group together.
    $result.Problems = $problems |
        ForEach-Object { ($_ -replace "^P\w+\.\d{4}-\d\d-\d\dT[\d:]+\.", "").Trim() } |
        ForEach-Object { if ($_.Length -gt 220) { $_.Substring(0, 220) + "..." } else { $_ } } |
        Group-Object | Sort-Object Count -Descending |
        ForEach-Object { "{0}x {1}" -f $_.Count, $_.Name }

    if ($result.Status -ne "finished") { $result.Class = "broken" }
    elseif ($result.Problems.Count -gt 0) { $result.Class = "degraded" }
    else { $result.Class = "clean" }

    $results += [pscustomobject]$result
    Write-Host ("{0,-8} {1} ({2}, {3} events, {4}s, saved with {5})" -f $result.Class, $save.Name, $result.Status,
        $result.Events, $result.Seconds, $result.SaveVersion)
}

$changes = Compare-Object -ReferenceObject @($fingerprintBefore) -DifferenceObject @(Get-FolderFingerprint)
if ($changes) {
    Write-Error ("The saves folder was modified during the replay run - this is a bug in the replay tooling:`n" +
        ($changes | ForEach-Object { "{0} {1}" -f $_.SideIndicator, $_.InputObject } | Out-String))
}

$summaryPath = Join-Path $OutDir "summary.json"
$results | ConvertTo-Json -Depth 4 | Set-Content -Path $summaryPath -Encoding UTF8

Write-Host ""
$results | Group-Object Class | ForEach-Object { Write-Host ("{0}: {1}" -f $_.Name, $_.Count) }
Write-Host "Logs and summary: $OutDir"
