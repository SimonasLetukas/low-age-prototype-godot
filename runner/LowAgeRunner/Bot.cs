using System.Reflection;
using LowAgeCommon;

namespace LowAgeRunner;

/// <summary>
/// How likely the bot is to make each decision (each a probability between 0 and 1, never 0 or 1). A choice among
/// several options is a chain of probabilities: the first option's, then the next one's if the first wasn't taken.
/// </summary>
public sealed record BotWeights
{
    // Planning phase
    /// <summary>An own actor (complete or not) is used in the planning phase at all.</summary>
    public double UseActor { get; init; } = 0.6;
    /// <summary>After using an ability, the actor tries another one (up to <see cref="MaximumAbilities"/>).</summary>
    public double AnotherAbility { get; init; } = 0.35;
    /// <summary>A candidate the player placed this planning phase is cancelled again.</summary>
    public double CancelOwnProgress { get; init; } = 0.05;

    // Building
    /// <summary>A builder helps building something of the player's (instead of placing something new).</summary>
    public double Help { get; init; } = 0.25;
    /// <summary>A builder helps building something nobody builds anymore (checked first).</summary>
    public double HelpWithoutHelpers { get; init; } = 0.6;
    /// <summary>A builder working on something stops (cancels its build).</summary>
    public double StopBuilding { get; init; } = 0.05;
    /// <summary>A placement is confirmed once a valid tile is found.</summary>
    public double ConfirmPlacement { get; init; } = 0.9;
    /// <summary>The preview is rotated before confirming.</summary>
    public double Rotate { get; init; } = 0.4;
    /// <summary>After a failed placement, another tile (and rotation) is tried instead of cancelling it.</summary>
    public double RetryPlacement { get; init; } = 0.4;

    // Targeting
    /// <summary>A targeted ability targets a random tile instead of a seen entity.</summary>
    public double TargetTile { get; init; } = 0.25;

    // Action phase
    /// <summary>The actor attacks a valid target when it has one (each attack it could make).</summary>
    public double Attack { get; init; } = 0.75;
    /// <summary>The actor tries to attack an entity of its own team (usually refused).</summary>
    public double AttackAlly { get; init; } = 0.02;
    /// <summary>The actor uses an action ability before moving (otherwise maybe after).</summary>
    public double AbilityBeforeMove { get; init; } = 0.25;
    /// <summary>The actor uses an action ability after moving.</summary>
    public double AbilityAfterMove { get; init; } = 0.35;
    /// <summary>A unit moves at all.</summary>
    public double Move { get; init; } = 0.85;
    /// <summary>A moving unit heads as close as it can to the nearest seen enemy (or where the enemy started).</summary>
    public double MoveToward { get; init; } = 0.6;
    /// <summary>Otherwise, it moves to a random tile next to a seen enemy (if it can reach one).</summary>
    public double MoveNextTo { get; init; } = 0.4;
    // Otherwise it moves to a random reachable tile.

    /// <summary>Abilities an actor tries in one go at most.</summary>
    public int MaximumAbilities { get; init; } = 3;

    public static BotWeights Default { get; } = new();

    /// <summary>
    /// These weights, each varied at random: its odds (p / (1 − p)) multiplied by a factor between 1/spread and spread,
    /// so a probability never reaches 0 or 1.
    /// </summary>
    public BotWeights Vary(Random random, double spread = 3)
    {
        var varied = this with { };
        foreach (var property in Probabilities)
        {
            var p = (double)property.GetValue(this)!;
            var factor = Math.Exp((random.NextDouble() * 2 - 1) * Math.Log(spread));
            var odds = p / (1 - p) * factor;
            property.SetValue(varied, odds / (1 + odds));
        }

        return varied;
    }

    public override string ToString() => string.Join(", ", Probabilities
        .Select(property => $"{property.Name} {(double)property.GetValue(this)!:0.###}"));

    private static IEnumerable<PropertyInfo> Probabilities => typeof(BotWeights)
        .GetProperties(BindingFlags.Public | BindingFlags.Instance)
        .Where(property => property.PropertyType == typeof(double));
}

/// <summary>
/// Plays one peer's player at random, through the peer's <see cref="LocalPlayer"/> only: commands a human could issue
/// (their own entities, what they see, their turn). Refused commands are fine (a human tries things too); what it
/// looks for is exceptions and peers drifting apart. Its random choices are the player's input, not game rules; how
/// likely each choice is comes from its <see cref="BotWeights"/>.
/// </summary>
public sealed class Bot(Session session, Peer peer, Random random, BotWeights? weights = null)
{
    private LocalPlayer Player => peer.LocalPlayer;
    private Game Game => peer.Game;

    public BotWeights Weights { get; } = weights ?? BotWeights.Default;

    /// <summary>Commands the bot issued that the game accepted, by kind.</summary>
    public Dictionary<string, int> Accepted { get; } = [];

    /// <summary>Commands the game refused, by kind and message (to see what the bot runs into).</summary>
    public Dictionary<string, Dictionary<string, int>> Refused { get; } = [];

    /// <summary>
    /// The planning phase: some of the player's actors (complete or not) use one or more planning abilities (build,
    /// research, target, instant), help building, stop building or are cancelled; then the player ends the phase.
    /// </summary>
    public void PlanPlanningPhase()
    {
        foreach (var actor in OwnActors().Where(_ => Chance(Weights.UseActor)))
        {
            if (actor.Lifecycle.IsCompleted is false)
            {
                UseAbilities(actor); // usually refused: it isn't complete
                continue;
            }

            foreach (var build in actor.Abilities.OfType<Build>().Where(build => build.FocusQueue.Any()))
            {
                if (Chance(Weights.StopBuilding))
                {
                    Count(Player.CancelActivations(build), "stop building");
                    session.Run();
                }
            }

            UseAbilities(actor);
        }

        // Only a candidate (placed this planning phase) can be cancelled by its player: a placed entity being built has
        // no such command
        foreach (var candidate in OwnActors().Where(actor => actor.Lifecycle.IsCandidate))
        {
            if (Chance(Weights.CancelOwnProgress) is false)
                continue;

            Player.CancelCandidate(candidate);
            Count(ValidationResult.Valid, "cancel own");
            session.Run();
        }

        Player.EndTurn();
    }

    /// <summary>
    /// The player's actor in action: maybe attacks, maybe uses an action ability, maybe moves (toward an enemy, next to
    /// one, anywhere or not at all), maybe attacks or uses an ability again, then ends its action.
    /// </summary>
    public void Act(Actor actor)
    {
        AttackWhatItCan(actor);
        if (Chance(Weights.AbilityBeforeMove))
            UseAbilities(actor);

        if (actor is Unit unit && unit.ActionEconomy.CanMove && Chance(Weights.Move))
        {
            Move(unit);
            AttackWhatItCan(actor);
        }

        if (Exists(actor) && Chance(Weights.AbilityAfterMove))
            UseAbilities(actor);

        Player.EndTurn();
    }

    private void Move(Unit unit)
    {
        var targets = Game.Movement.GetMoveTargets(unit)
            .Where(point => point.Position.Equals(unit.PrimaryPosition) is false)
            .ToList();
        if (targets.Count == 0)
            return;

        var nearest = NearestEnemy(unit);
        var nextToEnemy = nearest is null
            ? []
            : targets.Where(point => nearest.OccupyingPositions.Any(position => IsNextTo(point.Position, position)))
                .ToList();
        MultipurposePathfinding.Point target;
        if (Chance(Weights.MoveToward))
        {
            var goal = nearest?.PrimaryPosition ?? EnemyStart();
            target = targets.MinBy(point => Distance(point.Position, goal))!;
        }
        else if (nextToEnemy.Count > 0 && Chance(Weights.MoveNextTo))
            target = Pick(nextToEnemy);
        else
            target = Pick(targets);

        Count(Player.RequestMove(unit, target), "move");
        session.Run();
    }

    private void AttackWhatItCan(Actor actor)
    {
        for (var attack = 0; attack < 3 && Exists(actor); attack++)
        {
            if (Chance(Weights.AttackAlly))
            {
                var allies = Game.Entities.All.Where(entity => entity.Equals(actor) is false && Player.Owns(entity)
                                                               && entity.Lifecycle.IsCandidate is false).ToList();
                if (allies.Count > 0)
                {
                    Count(Player.RequestAttack(actor, Pick(allies), Pick([Data.AttackType.Melee,
                        Data.AttackType.Ranged])), "attack ally");
                    session.Run();
                }
            }

            var options = Enemies()
                .SelectMany(enemy => new[] { Data.AttackType.Melee, Data.AttackType.Ranged }
                    .Select(type => (Enemy: enemy, Type: type)))
                .Where(option => Player.ValidateAttack(actor, option.Enemy, option.Type).IsValid)
                .ToList();
            if (options.Count == 0 || Chance(Weights.Attack) is false)
                return;

            var (enemy, type) = Pick(options);
            Count(Player.RequestAttack(actor, enemy, type), "attack");
            session.Run();
        }
    }

    /// <summary>Tries one ability of the actor, then maybe more (some don't take an action).</summary>
    private void UseAbilities(Actor actor)
    {
        for (var used = 0; used < Weights.MaximumAbilities && Exists(actor); used++)
        {
            if (used > 0 && Chance(Weights.AnotherAbility) is false)
                return;

            var abilities = actor.Abilities.Where(ability => ability.Disabled is false && Player.CanUse(ability))
                .ToList();
            if (abilities.Count == 0)
                return;

            Use(Pick(abilities));
            session.Run();
        }
    }

    private void Use(Ability ability)
    {
        switch (ability)
        {
            case Build build:
                UseBuild(build);
                break;
            case Research research:
                var researchable = research.Selection.Where(item => research.IsSelectable(item.Name)).ToList();
                if (researchable.Count > 0)
                    Count(Player.Research(research, Pick(researchable).Name), "research");
                break;
            case Target target:
                UseTarget(target);
                break;
            case Instant instant:
                Count(Player.UseInstant(instant), "instant");
                break;
            // Passives aren't used; toggles aren't implemented by the core yet (their rules throw)
        }
    }

    private void UseTarget(Target target)
    {
        for (var attempt = 0; attempt < 5; attempt++)
        {
            ValidationResult result;
            if (Chance(Weights.TargetTile))
            {
                var map = Game.Map!;
                var tile = map.Grid.GetTile(new Vector2Int(random.Next(map.Size.X), random.Next(map.Size.Y)), false);
                if (tile is null)
                    continue;
                result = Player.UseTarget(target, tile, null);
                Count(result, "target tile");
            }
            else
            {
                var candidates = Game.Entities.All.Where(entity => Player.Sees(entity)
                                                                    && entity.Lifecycle.IsCandidate is false)
                    .ToList();
                if (candidates.Count == 0)
                    continue;
                result = Player.UseTarget(target, null, Pick(candidates));
                Count(result, "target");
            }

            if (result.IsValid)
                return;
        }
    }

    private void UseBuild(Build build)
    {
        var beingBuilt = Game.Entities.All
            .Where(entity => Player.Owns(entity) && entity.Lifecycle.State is EntityLifecycleState.Placed
                             && build.Selection.Any(item => item.Name.Equals(entity.Blueprint.Id)))
            .ToList();
        var abandoned = beingBuilt.Where(entity => entity.CreationProgress is { Helpers.Count: 0 }).ToList();
        if (abandoned.Count > 0 && Chance(Weights.HelpWithoutHelpers))
        {
            Count(Player.HelpBuild(build, Pick(abandoned)), "help abandoned");
            return;
        }

        if (beingBuilt.Count > 0 && Chance(Weights.Help))
        {
            Count(Player.HelpBuild(build, Pick(beingBuilt)), "help");
            return;
        }

        var selectable = build.Selection.Where(item => build.IsSelectable(item.Name)).ToList();
        if (selectable.Count == 0)
            return;

        var preview = Player.BeginPlacement(build, Pick(selectable).Name);
        for (var attempt = 0; attempt < 4; attempt++)
        {
            if (attempt > 0 && Chance(Weights.RetryPlacement) is false)
                break;

            if (Chance(Weights.Rotate))
                preview.Rotate();
            var tiles = preview.PlacementArea.OrderBy(_ => random.Next()).Take(15).ToList();
            if (tiles.Any(tile => preview.MoveTo(tile.Position)) is false || Chance(Weights.ConfirmPlacement) is false)
                continue;

            var result = Player.ConfirmPlacement(preview);
            Count(result, attempt == 0 ? "build" : "build retried");
            if (result.IsValid)
                return;
        }

        if (preview.Entity.Lifecycle.State is EntityLifecycleState.InPlacement)
            Player.CancelPlacement(preview);
    }

    /// <summary>The player's actors, complete or not (candidates and entities being built too).</summary>
    private IEnumerable<Actor> OwnActors() => Game.Entities.All.OfType<Actor>()
        .Where(actor => Player.Owns(actor) && actor.Lifecycle.State is not EntityLifecycleState.InPlacement
                                           && actor.Lifecycle.IsBeingDestroyed is false)
        .ToList();

    private IList<Entity> Enemies() => Game.Entities.All
        .Where(entity => Player.Owns(entity) is false && Player.Sees(entity)
                         && entity.Lifecycle.IsCandidate is false && entity.Lifecycle.IsBeingDestroyed is false)
        .ToList();

    private Entity? NearestEnemy(Unit unit) => Enemies().MinBy(enemy => Distance(enemy.PrimaryPosition,
        unit.PrimaryPosition));

    private bool Exists(Actor actor) => actor.Lifecycle.IsBeingDestroyed is false
                                        && Game.Entities.GetById(actor.InstanceId) is not null;

    /// <summary>Where the enemy started, as far as a player can tell: the mirror of the player's own start area.</summary>
    private Vector2Int EnemyStart()
    {
        var map = Game.Map!;
        if (map.StartingAreas.TryGetValue(peer.Player.StableId, out var own) is false)
            return new Vector2Int(map.Size.X / 2, map.Size.Y / 2);

        var centre = own.Start + new Vector2Int(own.Size.X / 2, own.Size.Y / 2);
        return new Vector2Int(map.Size.X - 1 - centre.X, map.Size.Y - 1 - centre.Y);
    }

    private static bool IsNextTo(Vector2Int a, Vector2Int b)
        => a.Equals(b) is false && Math.Abs(a.X - b.X) <= 1 && Math.Abs(a.Y - b.Y) <= 1;

    private static float Distance(Vector2Int a, Vector2Int b)
        => MathF.Sqrt(MathF.Pow(a.X - b.X, 2) + MathF.Pow(a.Y - b.Y, 2));

    private bool Chance(double probability) => random.NextDouble() < probability;

    private T Pick<T>(IList<T> items) => items[random.Next(items.Count)];

    private void Count(ValidationResult result, string kind)
    {
        if (result.IsValid)
        {
            Accepted[kind] = Accepted.GetValueOrDefault(kind) + 1;
            return;
        }

        var messages = Refused.TryGetValue(kind, out var existing) ? existing : Refused[kind] = [];
        messages[result.Message] = messages.GetValueOrDefault(result.Message) + 1;
    }
}

/// <summary>A game played by bots, one per peer, until it is over or a number of turns was played.</summary>
public sealed class BotGame
{
    public Session Session { get; }
    public IReadOnlyList<Bot> Bots { get; }
    public int Seed { get; }

    public BotGame(Session session, int seed, BotWeights? weights = null)
    {
        Session = session;
        Seed = seed;
        Bots = session.Peers.Select(peer => new Bot(session, peer, new Random(seed * 31 + peer.Player.StableId),
                weights))
            .ToList();
    }

    /// <summary>
    /// Plays until the game is over or <paramref name="maximumTurns"/> turns were played; it stops right when an
    /// action phase starts (a sync point), so its peers can be compared with a replay of its save.
    /// </summary>
    /// <returns>The last turn played.</returns>
    public int Play(int maximumTurns)
    {
        var game = Session.Peers[0].Game;
        for (var steps = 0; steps < maximumTurns * 200; steps++)
        {
            if (game.Defeat.IsGameOver)
                return game.Turns.CurrentTurn;

            if (game.Turns.CurrentPhase.Equals(Data.TurnPhase.Planning))
            {
                foreach (var (peer, bot) in Session.Peers.Zip(Bots))
                    if (peer.Game.Defeat.IsGameOver is false)
                        bot.PlanPlanningPhase();
                Session.Run();
                if (game.Turns.CurrentTurn >= maximumTurns)
                    return game.Turns.CurrentTurn;
                continue;
            }

            if (game.Turns.ActorInAction is not { } actor)
            {
                Session.Run();
                continue;
            }

            var owner = Session.Peers.Select((peer, index) => (peer, index))
                .First(pair => pair.peer.Player.Equals(actor.Player));
            var ownActor = owner.peer.Game.Entities.GetById(actor.InstanceId) as Actor;
            if (ownActor is null)
                owner.peer.LocalPlayer.EndTurn();
            else
                Bots[owner.index].Act(ownActor);
            Session.Run();
        }

        throw new InvalidOperationException("The bot game made no progress.");
    }

    /// <summary>
    /// Plays like <see cref="Play"/> while checking the rule invariants (<see cref="BotChecks"/>) on every peer after
    /// every event it applies, and then the game as a whole (progress, combat, its save replaying to the same state).
    /// Problems are logged into the report and the game goes on; an exception thrown by the game ends it.
    /// </summary>
    /// <param name="content">The content the game is played with (to replay its save).</param>
    /// <returns>Whether the game ended (a player lost).</returns>
    public bool PlayAndCheck(int maximumTurns, Data.Blueprint content, BotReport report, string group,
        string delivery, string weightsLabel)
    {
        var started = DateTime.UtcNow;
        string Where(Peer peer, string afterEvent) => $"turn {peer.Game.Turns.CurrentTurn} " +
            $"({peer.Game.Turns.CurrentPhase.ToString().Replace("TurnPhase.", "").ToLowerInvariant()} phase), " +
            $"on player {peer.Player.StableId}'s game, {afterEvent}";

        foreach (var peer in Session.Peers)
            peer.EventApplied += (applying, gameEvent, count) =>
            {
                foreach (var finding in BotChecks.Check(applying.Game))
                    report.Add(Seed, finding.Kind, finding.Subject, finding.SubjectId, finding.Detail,
                        Where(applying, $"after event {count} ({gameEvent.GetType().Name})"));
            };

        Session.OnDivergence = divergence =>
        {
            var (first, other) = divergence.FirstDifference;
            report.Add(Seed, "Peers diverged", "the players' games", "divergence",
                $"{divergence.First} has `{first}`, {divergence.Other} has `{other}` (the first differing line of " +
                "their shared snapshots; later divergences of this game are counted)",
                Where(divergence.First, $"at the sync point {divergence.SyncPoint.GetType().Name}"));
        };

        var turn = 0;
        try
        {
            turn = Play(maximumTurns);
        }
        catch (Exception exception)
        {
            var peer = Session.Peers[0];
            var frames = (exception.StackTrace ?? "").Split('\n')
                .Where(line => line.Contains("LowAge"))
                .Take(5)
                .Select(line => line.Trim());
            report.Add(Seed, $"Exception: {exception.GetType().Name}", "the game", "exception",
                $"{exception.Message} (the game stopped here) — {string.Join(" < ", frames)}",
                Where(peer, $"after event {peer.AppliedCount}"));
            turn = peer.Game.Turns.CurrentTurn;
        }

        var first = Session.Peers[0];
        var ended = first.Game.Defeat.IsGameOver;
        if (Session.Log.OfType<EntityAttackedEvent>().Any() is false)
            report.Add(Seed, "Game: no combat", "the game", "combat", $"nobody attacked in {turn} turns",
                Where(first, "at the end"));

        try
        {
            var save = Save.FromJson(Save.Of(first.Game, SaveReplay.Serializer.Serialize, "", DateTimeOffset.UnixEpoch)
                .ToJson());
            var expected = GameSnapshot.Capture(first.Game, sharedOnly: true);
            foreach (var player in first.Game.Players)
            {
                var replayed = GameSnapshot.Capture(SaveReplay.Replay(content, save, player.StableId), sharedOnly: true);
                if (replayed == expected)
                    continue;

                var expectedLines = expected.Split('\n');
                var replayedLines = replayed.Split('\n');
                var line = Enumerable.Range(0, Math.Min(expectedLines.Length, replayedLines.Length))
                    .FirstOrDefault(i => expectedLines[i] != replayedLines[i]);
                report.Add(Seed, "Save replay differs", $"the save replayed as player {player.StableId}",
                    $"replay/{player.StableId}",
                    $"the live game has `{expectedLines.ElementAtOrDefault(line)?.Trim()}`, the replay " +
                    $"`{replayedLines.ElementAtOrDefault(line)?.Trim()}` (snapshot line {line + 1})",
                    Where(first, "at the end"));
            }
        }
        catch (Exception exception)
        {
            report.Add(Seed, $"Save replay failed: {exception.GetType().Name}", "the game's save", "replay",
                exception.Message, Where(first, "at the end"));
        }

        var defeated = first.Game.Players.Where(player => first.Game.Defeat.IsDefeated(player))
            .Select(player => $"player {player.StableId} ({player.Faction}) lost").ToList();
        report.AddGame(new BotReport.GameRow(Seed, group, delivery, weightsLabel, turn, ended,
            ended ? string.Join(", ", defeated) : "turn limit", DateTime.UtcNow - started,
            string.Join("; ", Bots.Select((bot, index) => $"player {index}: " + string.Join(", ",
                bot.Accepted.OrderBy(pair => pair.Key).Select(pair => $"{pair.Key} {pair.Value}"))))));
        return ended;
    }
}
