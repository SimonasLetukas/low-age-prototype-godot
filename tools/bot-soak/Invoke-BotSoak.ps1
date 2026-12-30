<#
.SYNOPSIS
    Bot soak: a longer run of the bot games (seeds and bot weights drawn at random for this run, never the same games
    twice), with every check of the bot games, and writes the report with its statistical signals. Optionally shrinks
    the problems found to the fewest commands that still show them.

.DESCRIPTION
    Runs the bot games test (tests/core-tests, BotGames), which by default plays random games for about 3 minutes,
    with every game of its list: Groups groups of GamesPerGroup games, each game with a random seed and each group
    with randomly varied bot weights (the first group plays the default weights), half of the games with shuffled
    delivery, all in parallel. Every game is checked like in the regular bot games
    (rule invariants, command contracts, liveness, determinism, save replay); the report lists the problems (known
    issues apart), the signals (abilities never accepted, refusal reasons that dominate, entities never built, win
    rates per faction, game length) and, per problem, the line that plays that game again with its save written next
    to the report. With -Minutes, games that would not end within that time are skipped (0, the default: every game is
    played).

    -Seeds plays just those games instead (seed:weightsSeed, comma separated, from a report's reproduction line).

    -Turns sets each game's turn limit (30 by default). The games play the content without research needs, as if every
    player had all research, so the bots also reach what research gates; -Research plays research as the content has
    it instead. They start with everything a faction has; -Setup starts them with another starting setup, by its id.

    -Shrink (off by default: each shrink replays its game hundreds of times, minutes per problem) shrinks the problems
    found afterwards: the new ones, or with -Seeds every problem of those games (known issues too), one game per kind
    of problem and what it points to; -ShrinkKind keeps only kinds containing it. Each result (the fewest commands
    that still show the problem, and that game's save) is written next to the report.

    While it runs it shows its progress (building, games played, shrinking). The repository has no CI: run it on
    demand, e.g. after a content change or overnight. Exit code 1 if new problems were found. See
    docs/claude/testing.md, bot games.

.EXAMPLE
    ./tools/bot-soak/Invoke-BotSoak.ps1
    ./tools/bot-soak/Invoke-BotSoak.ps1 -Groups 20 -GamesPerGroup 100 -Minutes 60 -Shrink
    ./tools/bot-soak/Invoke-BotSoak.ps1 -Seeds "68:0" -Shrink -ShrinkKind "Occupation"
    ./tools/bot-soak/Invoke-BotSoak.ps1 -Turns 60 -Research
    powershell -File tools\bot-soak\Invoke-BotSoak.ps1 -Groups 2 -GamesPerGroup 10   (from cmd)
#>
param(
    [int]$Groups = 10,
    [int]$GamesPerGroup = 50,
    # 0: no time budget (every game is played)
    [int]$Minutes = 0,
    # Only these games (seed:weightsSeed, comma separated) instead of random ones
    [string]$Seeds = "",
    # Each game's turn limit
    [int]$Turns = 30,
    # Research played as the content has it (by default the content without research needs)
    [switch]$Research,
    # The starting setup by its id, e.g. starting-setup-standard (none: everything a faction has)
    [string]$Setup = "",
    [switch]$Shrink,
    [string]$ShrinkKind = ""
)

$ErrorActionPreference = "Stop"
$projectPath = (Resolve-Path (Join-Path $PSScriptRoot "..\..")).Path
$testProject = Join-Path $projectPath "tests\core-tests\LowAgeCoreTests.csproj"
$work = Join-Path ([IO.Path]::GetTempPath()) "lowage-bot-soak-$PID"
New-Item -ItemType Directory -Force $work | Out-Null
$progressFile = Join-Path $work "progress.txt"
$outputFile = Join-Path $work "test-output.txt"
$errorFile = Join-Path $work "test-errors.txt"

$settings = @{
    LOWAGE_BOT_GROUPS = "$Groups"
    LOWAGE_BOT_GAMES_PER_GROUP = "$GamesPerGroup"
    LOWAGE_BOT_MINUTES = "$Minutes"
    LOWAGE_BOT_SEEDS = $Seeds
    LOWAGE_BOT_TURNS = "$Turns"
    LOWAGE_BOT_RESEARCH = $(if ($Research) { "1" } else { "" })
    LOWAGE_BOT_SETUP = $Setup
    LOWAGE_BOT_SHRINK = $(if ($Shrink) { "1" } else { "" })
    LOWAGE_BOT_SHRINK_KIND = $ShrinkKind
    LOWAGE_BOT_PROGRESS = $progressFile
}
$previous = @{}
foreach ($name in $settings.Keys) {
    $previous[$name] = [Environment]::GetEnvironmentVariable($name)
    [Environment]::SetEnvironmentVariable($name, $settings[$name])
}

$what = if ($Seeds) { "the games $Seeds" } else { "$Groups groups x $GamesPerGroup games with random seeds" }
$budget = if ($Minutes -gt 0) { ", within $Minutes minutes" } else { "" }
$shrinking = if ($Shrink) { ", then shrinking the problems found" } else { "" }
$researchText = if ($Research) { "research played" } else { "without research needs" }
Write-Host "Bot soak: $what, $Turns turns at most, $researchText$budget$shrinking"
$started = Get-Date

try {
    $process = Start-Process -FilePath "dotnet" -NoNewWindow -PassThru `
        -ArgumentList @("test", "`"$testProject`"", "--filter", "FullyQualifiedName~BotGames",
            "--logger", "`"console;verbosity=detailed`"") `
        -RedirectStandardOutput $outputFile -RedirectStandardError $errorFile
    $null = $process.Handle # keeps the exit code readable once it exits

    # Progress: what the test writes to the progress file, shown as a progress bar and as a line whenever it changes
    # (at most every 10 seconds, so a console without progress bars, e.g. cmd's log, still sees it move)
    $lastLine = ""
    $lastShown = [DateTime]::MinValue
    $status = "building and starting"
    while ($process.HasExited -eq $false) {
        Start-Sleep -Seconds 2
        $elapsed = (Get-Date) - $started
        if (Test-Path $progressFile) {
            # Opened sharing writes, so the test can always write it; a line without its end is still being written:
            # keep the last one
            try {
                $stream = [IO.FileStream]::new($progressFile, [IO.FileMode]::Open, [IO.FileAccess]::Read,
                    [IO.FileShare]::ReadWrite -bor [IO.FileShare]::Delete)
                $reader = [IO.StreamReader]::new($stream)
                $read = $reader.ReadToEnd()
                $reader.Dispose()
                if ($read.EndsWith("`n")) { $status = $read.Trim() }
            }
            catch { }
        }

        $percent = -1
        if ($status -match "^playing: (\d+) of (\d+) games") {
            $percent = [int](100 * [int]$Matches[1] / [Math]::Max(1, [int]$Matches[2]))
        }
        $time = "{0:mm\:ss}" -f $elapsed
        Write-Progress -Activity "Bot soak ($time)" -Status $status -PercentComplete $percent
        if ($status -ne $lastLine -and ((Get-Date) - $lastShown).TotalSeconds -ge 10) {
            Write-Host "[$time] $status"
            $lastLine = $status
            $lastShown = Get-Date
        }
    }
    $process.WaitForExit()
    $exitCode = $process.ExitCode
    Write-Progress -Activity "Bot soak" -Completed
}
finally {
    foreach ($name in $settings.Keys) {
        [Environment]::SetEnvironmentVariable($name, $previous[$name])
    }
}

$output = Get-Content $outputFile
$reportLine = $output | Select-String -Pattern "Bot games report: (.+report\.md)" | Select-Object -First 1
if ($null -eq $reportLine) {
    # The test failed before writing its report: show why (its error message), and where its whole output is
    $errorStart = [Array]::IndexOf(@($output | ForEach-Object { $_.Trim() }), "Error Message:")
    if ($errorStart -ge 0) {
        $output[$errorStart..([Math]::Min($errorStart + 4, $output.Count - 1))] | ForEach-Object { Write-Host $_ }
    }
    else {
        $output | Select-Object -Last 30 | ForEach-Object { Write-Host $_ }
        Get-Content $errorFile | Select-Object -Last 10 | ForEach-Object { Write-Host $_ }
    }
    Write-Host "Bot soak: the test failed without writing a report (its whole output: $outputFile)."
    exit 1
}

$report = $reportLine.Matches[0].Groups[1].Value.Trim()
$lines = Get-Content $report
$summaryStart = [Array]::IndexOf($lines, "## Summary")
$summaryEnd = [Array]::IndexOf($lines, "## Groups")
if ($summaryStart -ge 0 -and $summaryEnd -gt $summaryStart) {
    $lines[0..($summaryEnd - 1)] | Where-Object { $_ -match "^Shrunk|^Shrinking|^A soak|^The time" } |
        ForEach-Object { Write-Host $_ }
    $lines[$summaryStart..($summaryEnd - 1)] | ForEach-Object { Write-Host $_ }
}

Remove-Item -Recurse -Force $work -ErrorAction SilentlyContinue
Write-Host ("Report: $report (in {0:hh\:mm\:ss})" -f ((Get-Date) - $started))
if ($exitCode -ne 0) {
    Write-Host "Bot soak: new problems found (or the test failed), see the report."
    exit 1
}
Write-Host "Bot soak: no new problems."
exit 0
