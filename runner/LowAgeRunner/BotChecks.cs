using LowAgeCommon;

namespace LowAgeRunner;

/// <summary>
/// A rule invariant the bot found broken in one peer's game: what is wrong (a sentence with the values found and
/// expected) and what it is about.
/// </summary>
/// <param name="Kind">The check, e.g. "Action economy: actions below 0" (problems of a kind are grouped).</param>
/// <param name="Subject">What it is about: an entity (blueprint, owner, id, position) or a player's resource.</param>
/// <param name="Subject Id">Identifies the subject (a repeated problem on the same subject is counted, not listed).
/// </param>
public sealed record BotFinding(string Kind, string Subject, string SubjectId, string Detail);

/// <summary>
/// Rule invariants checked on a peer's game after every event it applies (the game should never be in such a state):
/// resources, vitals, action economy, occupation and position. See docs/claude/bot-verification-plan.md.
/// </summary>
public static class BotChecks
{
    public static IEnumerable<BotFinding> Check(Game game) => Resources(game)
        .Concat(Vitals(game))
        .Concat(ActionEconomy(game))
        .Concat(Occupation(game));

    private static IEnumerable<BotFinding> Resources(Game game)
    {
        // A defeated player's stockpile stays as it was while their storage is gone with their entities: not checked
        foreach (var player in game.Players.Where(player => game.Defeat.IsDefeated(player) is false))
        {
            var stockpile = game.Resources.GetCurrentPlayerStockpile(player);
            foreach (var payment in stockpile.Where(payment => payment.Amount < 0))
                yield return new BotFinding("Resources: stockpile below 0", $"player {player.StableId}",
                    $"{player.StableId}/{payment.Resource}",
                    $"player {player.StableId} has {payment.Amount} {payment.Resource} (must be ≥ 0)");

            foreach (var limited in game.Content.Resources.Where(resource => resource.HasLimit
                                                                             && resource.StoredAs.Equals(resource.Id) is false)
                         .Select(resource => resource.StoredAs).Distinct())
            {
                var capacity = stockpile.Where(payment => payment.Resource.Equals(limited)).Sum(payment => payment.Amount);
                var stored = game.Resources.GetResourcesStoredAs(limited, stockpile)
                    .Where(payment => payment.Resource.Equals(limited) is false)
                    .Sum(payment => payment.Amount);
                if (stored > capacity)
                    yield return new BotFinding("Resources: more stored than the storage holds",
                        $"player {player.StableId}", $"{player.StableId}/{limited}",
                        $"player {player.StableId} stores {stored} as {limited}, which holds {capacity}");
            }
        }
    }

    private static IEnumerable<BotFinding> Vitals(Game game)
    {
        foreach (var actor in PlacedActors(game))
        {
            foreach (var (name, stat) in new[] { ("health", actor.Stats.Health), ("shields", actor.Stats.Shields) })
            {
                if (stat is null)
                    continue;
                if (stat.CurrentAmount < 0 || stat.CurrentAmount > stat.MaxAmount)
                    yield return new BotFinding($"Vitals: {name} outside 0..maximum", Describe(actor),
                        actor.InstanceId.ToString(),
                        $"{name} {stat.CurrentAmount} of {stat.MaxAmount} (must be between 0 and {stat.MaxAmount})");
            }

            if (actor.Lifecycle.IsCompleted && actor.Stats.Health is { CurrentAmount: <= 0 } health)
                yield return new BotFinding("Vitals: a complete entity without health", Describe(actor),
                    actor.InstanceId.ToString(),
                    $"health {health.CurrentAmount} but it is still in the game (it should have been destroyed)");
        }
    }

    private static IEnumerable<BotFinding> ActionEconomy(Game game)
    {
        foreach (var actor in PlacedActors(game))
        {
            var economy = actor.ActionEconomy;
            foreach (var (name, count) in new[]
                     {
                         ("melee attack actions", economy.MeleeAttackActions),
                         ("ranged attack actions", economy.RangedAttackActions),
                         ("ability actions", economy.AbilityActions)
                     })
            {
                if (count < 0)
                    yield return new BotFinding("Action economy: actions below 0", Describe(actor),
                        $"{actor.InstanceId}/{name}", $"{name} {count} (must be ≥ 0)");
            }
        }
    }

    private static IEnumerable<BotFinding> Occupation(Game game)
    {
        if (game.Map is not { IsInitialized: true } map)
            yield break;

        var placed = game.Entities.All
            .Where(entity => entity.Lifecycle.State is EntityLifecycleState.Placed or EntityLifecycleState.Completed
                             && entity.Lifecycle.IsBeingDestroyed is false)
            .ToList();
        var unitsByTile = new Dictionary<(Vector2Int Position, bool High), Unit>();

        foreach (var entity in placed)
        {
            var outside = entity.OccupyingPositions.Where(position => position.X < 0 || position.Y < 0
                || position.X >= map.Size.X || position.Y >= map.Size.Y).ToList();
            if (outside.Count > 0)
            {
                yield return new BotFinding("Position: outside the map", Describe(entity), entity.InstanceId.ToString(),
                    $"it covers {string.Join(", ", outside)}, outside the {map.Size} map");
                continue;
            }

            foreach (var tile in map.Grid.GetOccupiedTiles(entity).Where(tile => tile.Occupants.Contains(entity) is false))
                yield return new BotFinding("Occupation: a tile doesn't list its occupant", Describe(entity),
                    $"{entity.InstanceId}/{tile.Position}", $"tile {tile.Position} doesn't list it as an occupant");

            if (entity is not Unit unit)
                continue;

            if (unit.IsOnHighGround && map.Grid.GetTile(unit.PrimaryPosition, true) is not { Point.IsHighGround: true })
                yield return new BotFinding("Position: on high ground where there is none", Describe(unit),
                    unit.InstanceId.ToString(), $"it is marked as on high ground at {unit.PrimaryPosition}, which has none");

            foreach (var position in unit.OccupyingPositions)
            {
                var key = (position, unit.IsOnHighGround);
                if (unitsByTile.TryGetValue(key, out var other))
                    yield return new BotFinding("Occupation: two units on one tile", Describe(unit),
                        $"{unit.InstanceId}/{other.InstanceId}",
                        $"it shares {position}{(unit.IsOnHighGround ? " (high ground)" : "")} with {Describe(other)}");
                else
                    unitsByTile[key] = unit;
            }

            foreach (var tile in map.Grid.GetOccupiedTiles(unit).Where(tile => tile.Point is not null))
            {
                foreach (var structure in tile.GetOccupants().OfType<Structure>()
                             .Where(structure => structure.CanBeMovedOnAt(tile.Point!, unit.Player.Team) is false))
                    yield return new BotFinding("Occupation: a unit inside a structure", Describe(unit),
                        $"{unit.InstanceId}/{structure.InstanceId}",
                        $"it stands on {tile.Position}, which {Describe(structure)} doesn't let it stand on");
            }
        }

        // Every occupant a tile lists occupies it
        foreach (var tile in AllTiles(map))
        {
            foreach (var occupant in tile.GetOccupants().Where(occupant => occupant.Lifecycle.IsBeingDestroyed is false))
            {
                if (game.Entities.GetById(occupant.InstanceId) is null)
                    yield return new BotFinding("Occupation: a tile lists an entity that is gone", Describe(occupant),
                        $"{occupant.InstanceId}/{tile.Position}",
                        $"tile {tile.Position} lists it, but it isn't in the game anymore");
                else if (map.Grid.GetOccupiedTiles(occupant).Contains(tile) is false
                         && occupant.Lifecycle.IsCandidate is false)
                    yield return new BotFinding("Occupation: a tile lists an entity that isn't on it",
                        Describe(occupant), $"{occupant.InstanceId}/{tile.Position}",
                        $"tile {tile.Position} lists it, but it covers {string.Join(", ", occupant.OccupyingPositions)}");
            }
        }
    }

    private static IEnumerable<Tile> AllTiles(GameMap map)
    {
        for (var x = 0; x < map.Size.X; x++)
        for (var y = 0; y < map.Size.Y; y++)
        {
            if (map.Grid.GetTile(new Vector2Int(x, y), false) is { } low)
                yield return low;
            if (map.Grid.GetTile(new Vector2Int(x, y), true) is { Point.IsHighGround: true } high)
                yield return high;
        }
    }

    private static IEnumerable<Actor> PlacedActors(Game game) => game.Entities.All.OfType<Actor>()
        .Where(actor => actor.Lifecycle.State is EntityLifecycleState.Placed or EntityLifecycleState.Completed
                        && actor.Lifecycle.IsBeingDestroyed is false);

    /// <summary>An entity in words: its blueprint, owner, short id, position and state.</summary>
    public static string Describe(Entity entity)
        => $"{entity.Blueprint.Id} (player {entity.Player.StableId}, {entity.InstanceId.ToString()[..8]}, at " +
           $"{entity.PrimaryPosition}{(entity is Unit { IsOnHighGround: true } ? " high" : "")}, " +
           $"{entity.Lifecycle.State.ToString().ToLowerInvariant()})";
}
