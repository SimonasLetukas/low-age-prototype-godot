<#
.SYNOPSIS
    Verifies a change in one command: builds once, runs the test stages (in parallel where they share no output) and
    prints a short summary.

.DESCRIPTION
    Stages, after building LowAge.csproj and both test projects once (the first four run at the same time, the
    dotnet tests at a lower priority, so the smoke test's Godot processes, mostly one thread each, are not slowed down):
      core      pure .NET tests without the bot games (tests/core-tests, runner scenarios included)
      engine    engine-layer tests (tests/LowAgeTests.csproj, without MyTest)
      godot     the engine-layer tests inside Godot (-Godot)
      smoke     the Godot smoke test, tools/save-replay/Invoke-SaveReplay.ps1 (-Smoke)
      bots      the bot games (skipped with -Fast), on their own once the others are done: they play as many games as
                they can within their time on every processor
    The full logs go to a folder under %TEMP%\lowage-verify (printed at the end). The summary shows each stage's counts
    and time, the failing tests with the first line of their message, the bot games' report path and summary, and
    each smoke replay that isn't clean. Exit code 1 if anything failed. See docs/claude/testing.md.

.EXAMPLE
    ./tools/verify/Invoke-Verify.ps1                 # build, core, engine, bot games
    ./tools/verify/Invoke-Verify.ps1 -All            # everything: also the Godot-hosted tests and the smoke test
    ./tools/verify/Invoke-Verify.ps1 -Fast           # no bot games, while iterating
    ./tools/verify/Invoke-Verify.ps1 -Data -Smoke    # after changing data/: regenerate data.json and visual.json first
    ./tools/verify/Invoke-Verify.ps1 -BotSeeds "123:456"   # only those bot games (a report's reproduction line)
#>
param(
    # No bot games.
    [switch]$Fast,
    # The engine-layer tests inside Godot too.
    [switch]$Godot,
    # The Godot smoke test too.
    [switch]$Smoke,
    # Everything: -Godot and -Smoke, with the bot games.
    [switch]$All,
    # Regenerate data/data.json and data/visual.json first and show their diff stat.
    [switch]$Data,
    # The bot games' time in minutes (LOWAGE_BOT_MINUTES; 0: every game). None: the test's default.
    [double]$BotMinutes = -1,
    # Only these bot games (LOWAGE_BOT_SEEDS), e.g. "123:456,789:12".
    [string]$BotSeeds = "",
    [string]$GodotPath = $(if ($IsMacOS) { "$HOME/Applications/Godot_mono.app/Contents/MacOS/Godot" }
        else { "C:\Program Files\Godot_v4.5.1 Mono\Godot_v4.5.1-stable_mono_win64_console.exe" })
)

$ErrorActionPreference = "Stop"
if ($All) { $Godot = $true; $Smoke = $true; $Fast = $false }

$repo = (Resolve-Path (Join-Path $PSScriptRoot "../..")).Path
$logDir = Join-Path (Join-Path ([IO.Path]::GetTempPath()) "lowage-verify") (Get-Date -Format "yyyyMMdd-HHmmss")
New-Item -ItemType Directory -Force -Path $logDir | Out-Null
# The engine test project builds outside the repository (its OutputPath, tests/LowAgeTests.csproj).
$engineTests = [IO.Path]::GetFullPath((Join-Path $repo "../.mono/xUnitTests/bin/Debug/LowAgeTests.dll"))
$powershell = (Get-Process -Id $PID).Path
$runStarted = [DateTime]::UtcNow
$results = New-Object System.Collections.Generic.List[object]

function Format-Seconds([double]$Seconds) { "{0:0}s" -f $Seconds }

function Add-Result($Name, $Ok, $Seconds, $Passed = "", $Failed = "", $Skipped = "", $Details = @()) {
    $results.Add([pscustomobject]@{ Name = $Name; Ok = $Ok; Seconds = $Seconds; Passed = $Passed; Failed = $Failed
        Skipped = $Skipped; Details = @($Details | Where-Object { $_ }) })
    $state = if ($Ok) { "ok" } else { "FAILED" }
    Write-Host ("  {0,-7} {1,-6} {2}" -f $Name, $state, (Format-Seconds $Seconds))
}

# Runs a command in the foreground, its output into a log; returns its exit code.
function Invoke-Logged([string]$Name, [string]$File, [string[]]$Arguments) {
    $log = Join-Path $logDir "$Name.log"
    $process = Start-Process -FilePath $File -ArgumentList $Arguments -WorkingDirectory $repo -NoNewWindow -PassThru `
        -RedirectStandardOutput $log -RedirectStandardError (Join-Path $logDir "$Name.err.log")
    $null = $process.Handle # keeps the exit code readable once the process has exited
    $process.WaitForExit()
    $process.ExitCode
}

# Starts a stage in the background, its output into a log. A stage started at a lower priority passes it on to the
# processes it starts (on Windows, a process started by a below-normal one is below normal too).
function Start-Stage([string]$Name, [string]$File, [string[]]$Arguments, [scriptblock]$Read, [switch]$Low) {
    $lower = $Low -and -not ($IsMacOS -or $IsLinux)
    $self = Get-Process -Id $PID
    if ($lower) { $self.PriorityClass = "BelowNormal" }
    try {
        $process = Start-Process -FilePath $File -ArgumentList $Arguments -WorkingDirectory $repo -NoNewWindow -PassThru `
            -RedirectStandardOutput (Join-Path $logDir "$Name.log") `
            -RedirectStandardError (Join-Path $logDir "$Name.err.log")
    }
    finally { if ($lower) { $self.PriorityClass = "Normal" } }
    $null = $process.Handle
    [pscustomobject]@{ Name = $Name; Process = $process; Read = $Read; Started = [DateTime]::Now }
}

function Complete-Stage($Stage) {
    $seconds = ($Stage.Process.ExitTime - $Stage.Started).TotalSeconds
    & $Stage.Read $Stage $seconds
}

# Waits for the stages, reading each one's results as it ends.
function Wait-Stages($Stages) {
    $pending = New-Object System.Collections.Generic.List[object]
    foreach ($stage in $Stages) { $pending.Add($stage) }
    while ($pending.Count -gt 0) {
        foreach ($stage in @($pending | Where-Object { $_.Process.HasExited })) {
            Complete-Stage $stage
            $pending.Remove($stage) | Out-Null
        }
        if ($pending.Count -gt 0) { Start-Sleep -Milliseconds 500 }
    }
}

function Test-Arguments([string]$Name, [string]$Project, [string]$Filter) {
    @("test", "`"$Project`"", "--no-build", "--nologo", "--filter", "`"$Filter`"",
        "--logger", "`"trx;LogFileName=$Name.trx`"", "--results-directory", "`"$logDir`"")
}

# Reads a dotnet test stage's results (its .trx file).
$readTrx = {
    param($Stage, $Seconds)
    $trxPath = Join-Path $logDir "$($Stage.Name).trx"
    if (-not (Test-Path $trxPath)) {
        Add-Result $Stage.Name $false $Seconds -Details @("no results (exit code $($Stage.Process.ExitCode)), see " +
            (Join-Path $logDir "$($Stage.Name).log"))
        return
    }
    [xml]$trx = Get-Content -Path $trxPath -Raw -Encoding UTF8
    $tests = @($trx.TestRun.Results.UnitTestResult)
    $failed = @($tests | Where-Object { $_.outcome -eq "Failed" })
    $details = @($failed | ForEach-Object {
        $message = "$($_.Output.ErrorInfo.Message)".Trim() -split "`r?`n" | Select-Object -First 1
        "$($_.testName): $message"
    })
    $Stage | Add-Member -NotePropertyName Tests -NotePropertyValue $tests
    $ok = $failed.Count -eq 0 -and $Stage.Process.ExitCode -eq 0
    if ($failed.Count -eq 0 -and -not $ok) { $details += "exit code $($Stage.Process.ExitCode), see $($Stage.Name).log" }
    Add-Result $Stage.Name $ok $Seconds `
        @($tests | Where-Object { $_.outcome -eq "Passed" }).Count $failed.Count `
        @($tests | Where-Object { $_.outcome -eq "NotExecuted" }).Count $details
}

# The bot games: their results, then their report's path and summary.
$readBots = {
    param($Stage, $Seconds)
    & $readTrx $Stage $Seconds
    $result = $results[$results.Count - 1]
    $out = ($Stage.Tests | ForEach-Object { "$($_.Output.StdOut)" }) -join "`n"
    if ($out -match "Bot games report: (.+report\.md)") {
        $report = $Matches[1].Trim()
        $lines = Get-Content -Path $report -Encoding UTF8
        $summaryAt = [Array]::IndexOf($lines, "## Summary")
        $summary = @($lines | Select-Object -Skip ($summaryAt + 1) |
            ForEach-Object -Begin { $stop = $false } -Process {
                if ($_.StartsWith("## ")) { $stop = $true }
                if (-not $stop -and $_.Trim()) { $_ } })
        $played = @($lines | Select-Object -First 3 | Select-Object -Last 1) +
            @($lines | Where-Object { $_.StartsWith("Within the time:") })
        $result.Details = @("report: $report") + $played + $summary + @($result.Details)
    }
    else { $result.Details += "no report path in the test output, see bots.log" }
}

$readGodot = {
    param($Stage, $Seconds)
    $log = Join-Path $logDir "$($Stage.Name).log"
    $out = @(Get-Content -Path $log -Encoding UTF8 -ErrorAction SilentlyContinue)
    $line = $out | Where-Object { $_ -match "GODOT TEST RESULT: passed (\d+), failed (\d+), skipped (\d+)" } |
        Select-Object -Last 1
    $details = @()
    for ($i = 0; $i -lt $out.Count; $i++) {
        if ($out[$i].StartsWith("[FAIL] ")) {
            $message = if ($i + 1 -lt $out.Count) { $out[$i + 1].Trim() } else { "" }
            $details += "$($out[$i].Substring(7)): $message"
        }
    }
    if ($line -and $line -match "passed (\d+), failed (\d+), skipped (\d+)") {
        Add-Result $Stage.Name ($Matches[2] -eq "0" -and $Stage.Process.ExitCode -eq 0) $Seconds `
            $Matches[1] $Matches[2] $Matches[3] $details
    }
    else { Add-Result $Stage.Name $false $Seconds -Details (@("no result line (crashed?), see $log") + $details) }
}

$readSmoke = {
    param($Stage, $Seconds)
    $summaryPath = Join-Path $logDir "smoke\summary.json"
    if (-not (Test-Path $summaryPath)) {
        Add-Result $Stage.Name $false $Seconds -Details @("no summary.json, see " + (Join-Path $logDir "smoke.log"))
        return
    }
    $json = Get-Content -Path $summaryPath -Raw -Encoding UTF8 | ConvertFrom-Json
    $replays = @($json | ForEach-Object { $_ }) # Windows PowerShell passes a JSON array on as one object
    $bad = @($replays | Where-Object { $_.Class -ne "clean" })
    $details = @($bad | ForEach-Object {
        "$($_.Class) $($_.Save) ($($_.Mode): $($_.Status))" +
            $(if ($_.Problems) { ": " + @($_.Problems)[0] } else { "" }) })
    if ($bad.Count -gt 0) { $details += "logs: " + (Join-Path $logDir "smoke") }
    Add-Result $Stage.Name ($bad.Count -eq 0 -and $Stage.Process.ExitCode -eq 0) $Seconds `
        ($replays.Count - $bad.Count) $bad.Count "" $details
}

Write-Host "Verifying $repo"
Push-Location $repo
try {
    if ($Data) {
        $started = [DateTime]::UtcNow
        $exit = Invoke-Logged "data" "dotnet" @("run", "--project", "data/generator/LowAgeDataGenerator.csproj")
        $ErrorActionPreference = "Continue" # git warns on stderr about the generator's line endings
        $stat = @(& git diff --stat -- data/data.json data/visual.json 2>$null)
        $ErrorActionPreference = "Stop"
        $details = if ($stat.Count -gt 0) { $stat } else { @("data.json and visual.json unchanged") }
        Add-Result "data" ($exit -eq 0) ([DateTime]::UtcNow - $started).TotalSeconds -Details $details
    }

    if (-not ($results | Where-Object { -not $_.Ok })) {
        $started = [DateTime]::UtcNow
        $buildErrors = @()
        foreach ($project in @("LowAge.csproj", "tests/core-tests/LowAgeCoreTests.csproj", "tests/LowAgeTests.csproj")) {
            $name = "build-" + [IO.Path]::GetFileNameWithoutExtension($project)
            $exit = Invoke-Logged $name "dotnet" @("build", $project, "-nologo", "-v", "q", "-clp:NoSummary")
            if ($exit -ne 0) {
                $buildErrors += @(Get-Content -Path (Join-Path $logDir "$name.log") -Encoding UTF8 |
                    Where-Object { $_ -match ": error " } | ForEach-Object { $_.Trim() } | Select-Object -Unique)
                if ($buildErrors.Count -eq 0) { $buildErrors += "$project failed, see $name.log" }
                break
            }
        }
        Add-Result "build" ($buildErrors.Count -eq 0) ([DateTime]::UtcNow - $started).TotalSeconds `
            -Details ($buildErrors | Select-Object -First 20)
    }

    if (-not ($results | Where-Object { -not $_.Ok })) {
        $stages = @(
            (Start-Stage "core" "dotnet" (Test-Arguments "core" "tests/core-tests/LowAgeCoreTests.csproj" `
                "FullyQualifiedName!~BotGames") $readTrx -Low),
            (Start-Stage "engine" "dotnet" (Test-Arguments "engine" "tests/LowAgeTests.csproj" `
                "FullyQualifiedName!~MyTest") $readTrx -Low))
        if ($Godot) {
            $stages += Start-Stage "godot" $GodotPath @("--headless", "--path", "`"$repo`"",
                "res://RiderTestRunner/NetCoreRunner.tscn", "--", "`"$engineTests`"") $readGodot
        }
        if ($Smoke) {
            $stages += Start-Stage "smoke" $powershell @("-NoProfile", "-ExecutionPolicy", "Bypass", "-File",
                "`"$(Join-Path $repo 'tools/save-replay/Invoke-SaveReplay.ps1')`"", "-OutDir",
                "`"$(Join-Path $logDir 'smoke')`"") $readSmoke
        }
        Wait-Stages $stages

        if (-not $Fast) {
            $saved = @{ Minutes = $env:LOWAGE_BOT_MINUTES; Seeds = $env:LOWAGE_BOT_SEEDS }
            if ($BotMinutes -ge 0) { $env:LOWAGE_BOT_MINUTES = $BotMinutes.ToString([Globalization.CultureInfo]::InvariantCulture) }
            if ($BotSeeds) { $env:LOWAGE_BOT_SEEDS = $BotSeeds }
            try {
                $bots = Start-Stage "bots" "dotnet" (Test-Arguments "bots" "tests/core-tests/LowAgeCoreTests.csproj" `
                    "FullyQualifiedName~BotGames") $readBots
            }
            finally { $env:LOWAGE_BOT_MINUTES = $saved.Minutes; $env:LOWAGE_BOT_SEEDS = $saved.Seeds }
            Wait-Stages @($bots)
        }
    }
}
finally { Pop-Location }

Write-Host ""
Write-Host ("{0,-8} {1,-7} {2,7} {3,7} {4,8} {5,7}" -f "Stage", "Result", "Passed", "Failed", "Skipped", "Time")
foreach ($result in $results) {
    $state = if ($result.Ok) { "ok" } else { "FAILED" }
    Write-Host ("{0,-8} {1,-7} {2,7} {3,7} {4,8} {5,7}" -f $result.Name, $state, $result.Passed, $result.Failed,
        $result.Skipped, (Format-Seconds $result.Seconds))
}
foreach ($result in $results | Where-Object { $_.Details.Count -gt 0 }) {
    Write-Host ""
    Write-Host "$($result.Name):"
    foreach ($detail in $result.Details) { Write-Host "  $detail" }
}

$failedStages = @($results | Where-Object { -not $_.Ok })
Write-Host ""
Write-Host ("{0} in {1}. Logs: {2}" -f $(if ($failedStages.Count -eq 0) { "All passed" }
    else { "FAILED: " + (($failedStages | ForEach-Object { $_.Name }) -join ", ") }),
    (Format-Seconds ([DateTime]::UtcNow - $runStarted).TotalSeconds), $logDir)
if ($failedStages.Count -gt 0) { exit 1 }
