using System.Text;
using LowAgeAI;

namespace LowAgeRunner;

/// <summary>
/// Statistical signals over many bot games (thread-safe, so games can run in parallel): which abilities the bots never
/// got accepted, the refusal reasons that dominate, which entities were never built or never in play, win rates per faction, how
/// long games are, and how often an actor that must attack attacked or had its action skipped. They point at content the bots can't reach (or that can't be used at all) and at imbalances; they
/// are reported, not checked. See docs/claude/testing.md, bot games.
/// </summary>
public sealed class BotStatistics
{
    private readonly object _lock = new();
    private readonly Dictionary<string, int> _acceptedAbilities = [];
    private readonly Dictionary<string, Dictionary<string, int>> _refusedAbilities = [];
    private readonly Dictionary<string, int> _refusals = [];
    private readonly Dictionary<string, int> _built = [];
    private readonly Dictionary<string, (int Games, int Wins, int Losses)> _factions = [];
    private int _games;
    private int _ended;
    private long _turns;
    private long _endedTurns;
    private long _events;
    private int _forcedAttacks;
    private int _skippedActions;

    /// <summary>What one game's bots did, counted while it is played (then added with <see cref="Add"/>).</summary>
    public sealed class GameCounts
    {
        internal Dictionary<string, int> AcceptedAbilities { get; } = [];
        internal Dictionary<string, Dictionary<string, int>> RefusedAbilities { get; } = [];
        internal Dictionary<string, int> Refusals { get; } = [];
        internal Dictionary<string, int> Built { get; } = [];
        internal int ForcedAttacks { get; set; }
        internal int SkippedActions { get; set; }
    }

    /// <summary>Starts counting what the game's bots do.</summary>
    public static GameCounts Follow(BotGame game)
    {
        var counts = new GameCounts();
        foreach (var controller in game.Controllers)
        {
            controller.Bot.Issued += (command, result) => Count(counts, command, result);
            var own = controller.Game;
            own.Turns.AfterInitiativeActionStarted += actor =>
            {
                if (own.LocalPlayer is { } local && local.Owns(actor) && LocalPlayer.MustAttack(actor)
                    && own.Turns.IsEndRequested)
                    counts.SkippedActions++;
            };
        }

        return counts;
    }

    /// <summary>Adds a played game: what its bots did, whether it ended, who won and how long it took.</summary>
    public void Add(GameCounts counts, Game game, bool ended, int turns, int events)
    {
        lock (_lock)
        {
            Merge(_acceptedAbilities, counts.AcceptedAbilities);
            Merge(_refusals, counts.Refusals);
            Merge(_built, counts.Built);
            _forcedAttacks += counts.ForcedAttacks;
            _skippedActions += counts.SkippedActions;
            foreach (var (ability, reasons) in counts.RefusedAbilities)
                Merge(_refusedAbilities.TryGetValue(ability, out var existing)
                    ? existing
                    : _refusedAbilities[ability] = [], reasons);

            _games++;
            _turns += turns;
            _events += events;
            if (ended)
            {
                _ended++;
                _endedTurns += turns;
            }

            foreach (var player in game.Players)
            {
                var faction = player.Faction.ToString();
                var (games, wins, losses) = _factions.GetValueOrDefault(faction);
                var lost = game.Defeat.IsDefeated(player);
                _factions[faction] = (games + 1, wins + (ended && lost is false ? 1 : 0), losses + (lost ? 1 : 0));
            }
        }
    }

    /// <summary>The signals, for the factions that played, against what their content offers.</summary>
    /// <param name="setup">The starting setup played: what it has was in play without being built.</param>
    public string ToMarkdown(Data.Blueprint content, IEnumerable<Data.FactionId> factions,
        Data.StartingSetupId? setup = null)
    {
        lock (_lock)
        {
            var played = factions.Select(faction => faction.ToString()).ToHashSet();
            var actors = content.Entities.Units.Cast<Data.Actor>().Concat(content.Entities.Structures)
                .Where(actor => played.Contains(actor.OriginalFaction.ToString()))
                .ToList();
            var abilityIds = actors.SelectMany(actor => actor.Abilities).Select(id => id.ToString()).ToHashSet();
            // The bot uses these kinds (passives aren't used)
            var usable = content.Abilities
                .Where(ability => abilityIds.Contains(ability.Id.ToString())
                                  && ability is Data.Build or Data.Research or Data.Target or Data.Instant
                                      or Data.Toggle)
                .Select(ability => ability.Id.ToString())
                .Order()
                .ToList();
            var buildable = content.Abilities.OfType<Data.Build>()
                .Where(build => abilityIds.Contains(build.Id.ToString()))
                .SelectMany(build => build.Selection.Select(item => item.Name.ToString()))
                .Distinct()
                .Order()
                .ToList();

            var text = new StringBuilder();
            text.AppendLine("## Signals");
            text.AppendLine();
            text.AppendLine("Reported, not checked: content the bots never reach, what stops them, and balance.");
            text.AppendLine();

            text.AppendLine($"**Game length:** {_games} games, {_ended} ended " +
                            $"({Percent(_ended, _games)}), {Average(_turns, _games)} turns on average " +
                            $"({Average(_endedTurns, _ended)} for the games that ended), " +
                            $"{Average(_events, _games)} events on average.");
            text.AppendLine();

            text.AppendLine("**Win rates per faction** (a game that didn't end counts as neither):");
            text.AppendLine();
            text.AppendLine("| Faction | Games | Wins | Losses | Win rate of ended games |");
            text.AppendLine("|---|---|---|---|---|");
            foreach (var (faction, (games, wins, losses)) in _factions.OrderBy(pair => pair.Key))
                text.AppendLine($"| {faction} | {games} | {wins} | {losses} | {Percent(wins, wins + losses)} |");
            text.AppendLine();

            var neverAccepted = usable.Where(id => _acceptedAbilities.ContainsKey(id) is false).ToList();
            text.AppendLine($"**Abilities never accepted** ({neverAccepted.Count} of the {usable.Count} the bots " +
                            "use; with how often they were refused and why):");
            text.AppendLine();
            foreach (var id in neverAccepted)
            {
                var reasons = _refusedAbilities.GetValueOrDefault(id) ?? [];
                text.AppendLine($"- {id}: " + (reasons.Count == 0
                    ? "never tried"
                    : $"refused {reasons.Values.Sum()} times, mostly " + string.Join("; ", reasons
                        .OrderByDescending(pair => pair.Value).Take(2).Select(pair => $"{pair.Key} ({pair.Value})"))));
            }

            if (neverAccepted.Count == 0)
                text.AppendLine("- none");
            text.AppendLine();

            text.AppendLine($"**Forced attacks:** {_forcedAttacks} made by actors that must attack, " +
                            $"{_skippedActions} of their actions skipped (nothing to attack, nowhere to move).");
            text.AppendLine();

            var neverBuilt = buildable.Where(id => _built.ContainsKey(id) is false).ToList();
            text.AppendLine($"**Entities never built** ({neverBuilt.Count} of the {buildable.Count} their builders " +
                            $"offer): {(neverBuilt.Count == 0 ? "none" : string.Join(", ", neverBuilt))}.");
            text.AppendLine();

            var started = content.Factions.Where(faction => played.Contains(faction.Id.ToString()))
                .SelectMany(faction => faction.GetStartingSetup(setup).Entities).Select(id => id.ToString()).ToHashSet();
            var neverInPlay = neverBuilt.Where(id => started.Contains(id) is false).ToList();
            text.AppendLine("**Entities never in play** (never built, and nobody starts with them): " +
                            $"{(neverInPlay.Count == 0 ? "none" : string.Join(", ", neverInPlay))}.");
            text.AppendLine();

            var refusals = _refusals.Values.Sum();
            text.AppendLine($"**Refusal reasons that dominate** (of {refusals} refused commands):");
            text.AppendLine();
            text.AppendLine("| Command: reason | Refused | Share |");
            text.AppendLine("|---|---|---|");
            foreach (var (reason, count) in _refusals.OrderByDescending(pair => pair.Value).Take(10))
                text.AppendLine($"| {reason} | {count} | {Percent(count, refusals)} |");
            text.AppendLine();
            return text.ToString();
        }
    }

    private static void Count(GameCounts counts, AiCommand command, ValidationResult result)
    {
        var ability = (command.Ability ?? OverrideUsed(command))?.Blueprint.Id.ToString();
        if (result.IsValid)
        {
            if (command.Kind == "forced attack")
                counts.ForcedAttacks++;
            if (ability is not null)
                counts.AcceptedAbilities[ability] = counts.AcceptedAbilities.GetValueOrDefault(ability) + 1;
            if (command.Kind is "build" or "build retried" && command.Target is { } built)
                counts.Built[built.Blueprint.Id.ToString()] =
                    counts.Built.GetValueOrDefault(built.Blueprint.Id.ToString()) + 1;
            return;
        }

        var reason = $"{command.Kind}: {result.Message}";
        counts.Refusals[reason] = counts.Refusals.GetValueOrDefault(reason) + 1;
        if (ability is null)
            return;

        var reasons = counts.RefusedAbilities.TryGetValue(ability, out var existing)
            ? existing
            : counts.RefusedAbilities[ability] = [];
        reasons[result.Message] = reasons.GetValueOrDefault(result.Message) + 1;
    }

    /// <summary>The ability an attack command used in the attack's stead, if any.</summary>
    private static Ability? OverrideUsed(AiCommand command)
        => command.AttackType is { } attackType && command.Actor?.OverrideOf(attackType) is { IsActivated: true } used
            ? used
            : null;

    private static void Merge(Dictionary<string, int> into, Dictionary<string, int> from)
    {
        foreach (var (key, count) in from)
            into[key] = into.GetValueOrDefault(key) + count;
    }

    private static string Percent(long part, long whole) => whole == 0 ? "—" : $"{100.0 * part / whole:0}%";

    private static string Average(long sum, long count) => count == 0 ? "—" : $"{(double)sum / count:0.0}";
}
