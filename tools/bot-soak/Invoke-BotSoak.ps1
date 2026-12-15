<#
.SYNOPSIS
    Bot soak: plays many bot games with seeds and bot weights drawn at random for this run (never the same games
    twice), with every check of the bot games, and writes the report with its statistical signals.

.DESCRIPTION
    Runs the bot games test (tests/core-tests, BotGames) in soak mode: Groups groups of GamesPerGroup games, each game
    with a random seed and each group with randomly varied bot weights (the first group plays the default weights),
    half of the games with shuffled delivery, all in parallel. Every game is checked like in the regular bot games
    (rule invariants, command contracts, liveness, determinism, save replay); the report lists the problems (known
    issues apart), the signals (abilities never accepted, refusal reasons that dominate, entities never built, win
    rates per faction, game length) and, per problem, the line that plays that game again with its save written next
    to the report. With -Minutes, games not started by then are skipped. The repository has no CI: run it on demand,
    e.g. after a content change or overnight. Exit code 1 if the soak found new problems. See
    docs/claude/bot-verification-plan.md and docs/claude/testing.md.

.EXAMPLE
    ./tools/bot-soak/Invoke-BotSoak.ps1
    ./tools/bot-soak/Invoke-BotSoak.ps1 -Groups 20 -GamesPerGroup 100 -Minutes 60
#>
param(
    [int]$Groups = 10,
    [int]$GamesPerGroup = 50,
    # 0: no time budget (every game is played)
    [int]$Minutes = 0
)

$ErrorActionPreference = "Stop"
$projectPath = (Resolve-Path (Join-Path $PSScriptRoot "..\..")).Path
$testProject = Join-Path $projectPath "tests\core-tests\LowAgeCoreTests.csproj"

$settings = @{
    LOWAGE_BOT_SOAK = "1"
    LOWAGE_BOT_GROUPS = "$Groups"
    LOWAGE_BOT_GAMES_PER_GROUP = "$GamesPerGroup"
    LOWAGE_BOT_MINUTES = "$Minutes"
    LOWAGE_BOT_SEEDS = ""
}
$previous = @{}
foreach ($name in $settings.Keys) {
    $previous[$name] = [Environment]::GetEnvironmentVariable($name)
    [Environment]::SetEnvironmentVariable($name, $settings[$name])
}

$budget = if ($Minutes -gt 0) { "within $Minutes minutes" } else { "without a time budget" }
Write-Host "Bot soak: $Groups groups x $GamesPerGroup games with random seeds, $budget"
try {
    $output = & dotnet test $testProject --filter "FullyQualifiedName~BotGames" `
        --logger "console;verbosity=detailed" 2>&1
    $exitCode = $LASTEXITCODE
}
finally {
    foreach ($name in $settings.Keys) {
        [Environment]::SetEnvironmentVariable($name, $previous[$name])
    }
}

$reportLine = $output | Select-String -Pattern "Bot games report: (.+report\.md)" | Select-Object -First 1
if ($null -eq $reportLine) {
    $output | Select-Object -Last 30 | ForEach-Object { Write-Host $_ }
    Write-Host "Bot soak: the test didn't write a report (see the output above)."
    exit 1
}

$report = $reportLine.Matches[0].Groups[1].Value.Trim()
$lines = Get-Content $report
$summaryStart = [Array]::IndexOf($lines, "## Summary")
$summaryEnd = [Array]::IndexOf($lines, "## Groups")
if ($summaryStart -ge 0 -and $summaryEnd -gt $summaryStart) {
    $lines[$summaryStart..($summaryEnd - 1)] | ForEach-Object { Write-Host $_ }
}

Write-Host "Report: $report"
if ($exitCode -ne 0) {
    Write-Host "Bot soak: new problems found (or the test failed), see the report."
    exit 1
}
Write-Host "Bot soak: no new problems."
exit 0
