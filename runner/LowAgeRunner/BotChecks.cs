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
/// <para>
/// Rule invariants checked on a peer's game after every event it applies (the game should never be in such a state).
/// The state alone (<see cref="Check"/>): resources, vitals, action economy (ammunition within 0 and its maximum, no
/// attack action of its types without enough), occupation and position (followers within their leash), references to
/// entities that are gone, abilities and behaviours, the high ground's bonus on exactly the units on it, the
/// masks where their providers give them, no behaviour kept that a trigger looking at the game once an event is over
/// would remove, defeat. With what the peer saw before and the event it just applied (<see cref="After"/>, one instance
/// per peer's game): turns and phases only move forward, the actor whose action starts can act (one fully disabled when
/// the phase started never does), no orders are taken once a player ended their turn or a
/// phase or action ended, players see their own entities at sync points, and nothing changes once the game is over.
/// </para>
/// <para>
/// Not checked on purpose: a behaviour applied by an entity that is gone (its effect chain's origin) can outlive it
/// (e.g. damage over time), so behaviour origins are no reference that must stay in the game; nor is an executed
/// target's focus, which stays queued until its phase's clean-up
/// (<see cref="ActiveAbility{TRequest,TFocus}.HasExecuted"/>) even when its own effects destroyed its target.
/// </para>
/// See docs/claude/testing.md, bot games.
/// </summary>
public sealed class BotChecks(Game game)
{
    /// <summary>The turn and phase seen last (they only move forward).</summary>
    private (int Turn, int Phase)? _lastTurn;

    /// <summary>The shared state when the game was first seen over (nothing changes after that).</summary>
    private string? _overSnapshot;

    /// <summary>The entities in the game after the event before.</summary>
    private HashSet<Guid> _inGameBefore = [];

    /// <summary>The actors fully disabled when the action phase going on started (none in a planning phase).</summary>
    private HashSet<Guid> _fullyDisabledAtPhaseStart = [];

    public static IEnumerable<BotFinding> Check(Game game) => Resources(game)
        .Concat(Vitals(game))
        .Concat(ActionEconomy(game))
        .Concat(Occupation(game))
        .Concat(Reservations(game))
        .Concat(References(game))
        .Concat(AbilitiesAndBehaviours(game))
        .Concat(ResearchAtOnePlace(game))
        .Concat(HighGroundBonus(game))
        .Concat(Masks(game))
        .Concat(GameEventTriggersFired(game))
        .Concat(DefeatedPlayers(game));

    /// <summary>
    /// Every check after the peer applied the event: the state's (<see cref="Check"/>) and those that depend on what
    /// came before or on the event.
    /// </summary>
    public IEnumerable<BotFinding> After(IGameEvent applied)
    {
        var found = Check(game)
            .Concat(TurnFlow(applied))
            .Concat(Vision(applied))
            .Concat(GameOver(applied))
            .ToList();
        _inGameBefore = game.Entities.All.Select(entity => entity.InstanceId).ToHashSet();
        return found;
    }

    /// <summary>
    /// A behaviour removed by a trigger looking at the game once an event is over
    /// (<see cref="Data.Event.GameEventApplied"/>) is never kept while that trigger would fire (its validators pass, e.g.
    /// its search no longer finds whoever applied it).
    /// </summary>
    private static IEnumerable<BotFinding> GameEventTriggersFired(Game game)
    {
        foreach (var owner in game.Entities.All.Where(entity => entity.Lifecycle.State is EntityLifecycleState.Placed
                                                                    or EntityLifecycleState.Completed
                                                                && entity.Lifecycle.IsBeingDestroyed is false))
        foreach (var behaviour in owner.Behaviours.Where(behaviour => behaviour.Blueprint.RemoveOnConditionsMet
                                                                      && behaviour.WouldTriggerOnGameEventApplied)
                     .ToList())
            yield return new BotFinding("Triggers: a behaviour kept that a game event's trigger removes",
                Describe(owner), $"{owner.InstanceId}/kept/{behaviour.Blueprint.Id}",
                $"it has {behaviour.Blueprint.Id}, whose trigger on a game event being over would remove it now");
    }

    /// <summary>
    /// A resource without a bank that says what a negative amount does (e.g. population: more units than supported
    /// population, so they take double damage) is a balance of its incomes, which can be in deficit.
    /// </summary>
    private static bool CanBeInDeficit(Game game, Data.ResourceId resourceId)
        => game.Content.Resources.FirstOrDefault(resource => resource.Id.Equals(resourceId)) is
            { HasBank: false, NegativeIncomeEffects.Count: > 0 };

    /// <summary>
    /// What a high ground's collision searches apply (their behaviours) is on exactly the units they find: each found unit
    /// has them, and a unit with one a high ground's search applied is found by a high ground with that search.
    /// </summary>
    private static IEnumerable<BotFinding> HighGroundBonus(Game game)
    {
        var searchesFinding = new Dictionary<Entity, HashSet<Data.EffectId>>();
        var applies = new Dictionary<Data.EffectId, IList<Data.BehaviourId>>();
        foreach (var highGround in game.Entities.All
                     .Where(entity => entity.Lifecycle.State is EntityLifecycleState.Placed
                                          or EntityLifecycleState.Completed
                                      && entity.Lifecycle.IsBeingDestroyed is false)
                     .SelectMany(entity => entity.Behaviours.OfType<HighGround>()))
        foreach (var effectId in highGround.Blueprint.OnCollisionSearchEffects)
        {
            if (new EffectChain(game.Effects, effectId, [highGround.Owner], highGround.Owner.Player, highGround.Owner)
                    .Last is not Search search)
                continue;

            applies[search.Id] = search.Blueprint.Effects
                .Select(id => game.Content.Effects.FirstOrDefault(effect => effect.Id.Equals(id)))
                .OfType<Data.ApplyBehaviour>().SelectMany(apply => apply.BehavioursToApply).ToList();
            foreach (var unit in search.FoundTargets.OfType<Entity>().Where(found => found.CountsAsUnit))
            {
                if (searchesFinding.TryGetValue(unit, out var searches) is false)
                    searchesFinding[unit] = searches = [];
                searches.Add(search.Id);
            }
        }

        foreach (var (unit, searches) in searchesFinding.Where(pair => pair.Key.Lifecycle.IsBeingDestroyed is false))
        foreach (var missing in searches.SelectMany(search => applies[search])
                     .Where(behaviour => unit.Behaviours.Any(each => each.Blueprint.Id.Equals(behaviour)) is false))
            yield return new BotFinding("High ground: a unit on it without its bonus", Describe(unit),
                $"{unit.InstanceId}/high ground/{missing}", $"its high ground's search finds it, but it lacks {missing}");

        foreach (var unit in game.Entities.All.Where(unit => unit is { CountsAsUnit: true, Lifecycle.IsBeingDestroyed: false }))
        foreach (var behaviour in unit.Behaviours.Where(behaviour => behaviour.History is { } history
                                                                     && applies.ContainsKey(history.First.Id)
                                                                     && history.OriginEntityOrNull?.Behaviours
                                                                         .OfType<HighGround>().Any() is true))
        {
            if (searchesFinding.GetValueOrDefault(unit)?.Contains(behaviour.History!.First.Id) is true)
                continue;

            yield return new BotFinding("High ground: a unit off it with its bonus", Describe(unit),
                $"{unit.InstanceId}/off high ground/{behaviour.Blueprint.Id}",
                $"it has {behaviour.Blueprint.Id} from a high ground whose search doesn't find it");
        }
    }

    /// <summary>
    /// Each side has a mask exactly where its providers that provide it give it: one creating it always provides, one
    /// passing it on only while a chain of others brings it from one creating it.
    /// </summary>
    private static IEnumerable<BotFinding> Masks(Game game)
    {
        if (game.Map is not { } map)
            yield break;

        var networks = game.Entities.All
            .Where(entity => entity.Lifecycle.State is EntityLifecycleState.Placed or EntityLifecycleState.Completed
                             && entity.Lifecycle.IsBeingDestroyed is false)
            .SelectMany(entity => entity.Behaviours.OfType<MaskProvider>())
            .Select(provider => (Provider: provider, Positions: provider.Blueprint.MaskShape
                .ToPositions(provider.Owner, map.Size).ToHashSet()))
            .GroupBy(each => (each.Provider.Blueprint.MaskCreated, each.Provider.Owner.Player.Team));
        var expected = new Dictionary<(Data.MaskId, MultipurposePathfinding.Team), HashSet<Vector2Int>>();
        foreach (var network in networks)
        {
            var reached = network.Where(each => each.Provider.Blueprint.Relays is false).ToList();
            for (var i = 0; i < reached.Count; i++)
                reached.AddRange(network.Except(reached)
                    .Where(each => each.Provider.Owner.OccupyingPositions.Any(reached[i].Positions.Contains)).ToList());

            foreach (var (provider, _) in network.Where(each => each.Provider.Provides != reached.Contains(each)))
                yield return new BotFinding("Masks: a provider unlike its network", Describe(provider.Owner),
                    $"{provider.Owner.InstanceId}/provides/{provider.Blueprint.Id}",
                    $"its {provider.Blueprint.Id} {(provider.Provides ? "provides" : "doesn't provide")}, but " +
                    $"{network.Key.MaskCreated} {(provider.Provides ? "doesn't come" : "comes")} to it");
            expected[network.Key] = reached.SelectMany(each => each.Positions).ToHashSet();
        }

        foreach (var mask in game.Content.Masks)
        foreach (var team in game.Players.Select(player => player.Team).Distinct())
        {
            var covered = map.Grid.MaskedPositions(mask.Id, team);
            if (covered.SetEquals(expected.GetValueOrDefault((mask.Id, team)) ?? []) is false)
                yield return new BotFinding("Masks: a side's mask unlike its providers", $"team {team}",
                    $"{team}/{mask.Id}",
                    $"team {team} has {mask.Id} on {covered.Count} tiles, not where its providers give it");
        }
    }

    private static IEnumerable<BotFinding> Resources(Game game)
    {
        // A defeated player's stockpile stays as it was while their storage is gone with their entities: not checked
        foreach (var player in game.Players.Where(player => game.Defeat.IsDefeated(player) is false))
        {
            var stockpile = game.Resources.GetCurrentPlayerStockpile(player);
            foreach (var payment in stockpile.Where(payment => payment.Amount < 0
                                                               && CanBeInDeficit(game, payment.Resource) is false))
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

            if (actor.Stats.Health is { CurrentAmount: <= 0 } health)
                yield return new BotFinding("Vitals: an entity without health", Describe(actor),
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

            foreach (var counter in actor.Behaviours.OfType<Counter>())
            {
                if (counter.Amount < 0 || counter.Amount > counter.Blueprint.MaxAmount)
                    yield return new BotFinding("Counter: count outside 0..maximum", Describe(actor),
                        $"{actor.InstanceId}/{counter.Blueprint.Id}/count",
                        $"{counter.Blueprint.Id} counted {counter.Amount} of {counter.Blueprint.MaxAmount}");
            }

            foreach (var ammunition in actor.Behaviours.OfType<Ammunition>())
            {
                if (ammunition.Amount < 0 || ammunition.Amount > ammunition.Blueprint.MaxAmmunitionAmount)
                    yield return new BotFinding("Ammunition: amount outside 0..maximum", Describe(actor),
                        $"{actor.InstanceId}/{ammunition.Blueprint.Id}/amount",
                        $"{ammunition.Blueprint.Id} holds {ammunition.Amount} of {ammunition.Blueprint.MaxAmmunitionAmount}");

                if (ammunition.IsBeingDestroyed is false && ammunition.IsShort
                    && ammunition.Blueprint.AmmunitionAttackTypes.Any(actor.CanAttack))
                    yield return new BotFinding("Ammunition: an attack action without enough ammunition",
                        Describe(actor), $"{actor.InstanceId}/{ammunition.Blueprint.Id}/short",
                        $"{ammunition.Blueprint.Id} holds {ammunition.Amount}, less than the " +
                        $"{ammunition.Blueprint.AmmunitionAmountLostOnHit} an attack uses, but an attack of its types is " +
                        "available");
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

            // A doodad spread around a high-ground tile may start where there is none
            var highGroundAt = entity is Doodad ? entity.OccupyingPositions : [entity.PrimaryPosition];
            if (entity.IsPointOnHighGround
                && highGroundAt.Any(at => map.Grid.GetTile(at, true) is { Point.IsHighGround: true }) is false)
                yield return new BotFinding("Position: on high ground where there is none", Describe(entity),
                    entity.InstanceId.ToString(),
                    $"it is marked as on high ground at {entity.PrimaryPosition}, which has none");

            if (entity.IsOnHighGround != map.Grid.GetOccupiedTiles(entity).Any(tile => tile.IsHighGroundTile))
                yield return new BotFinding("Position: on high ground unlike its tiles", Describe(entity),
                    entity.InstanceId.ToString(),
                    $"it is {(entity.IsOnHighGround ? "" : "not ")}taken as on high ground, unlike its tiles");

            if (entity is Doodad { OccupiesSpace: false } doodad)
            {
                foreach (var tile in map.Grid.GetOccupiedTiles(doodad)
                             .Where(tile => tile.Doodads.Contains(doodad) is false))
                    yield return new BotFinding("Occupation: a tile doesn't list its doodad", Describe(doodad),
                        $"{doodad.InstanceId}/{tile.Position}", $"tile {tile.Position} doesn't list it as a doodad");
                continue;
            }

            foreach (var tile in map.Grid.GetOccupiedTiles(entity).Where(tile => tile.Occupants.Contains(entity) is false))
                yield return new BotFinding("Occupation: a tile doesn't list its occupant", Describe(entity),
                    $"{entity.InstanceId}/{tile.Position}", $"tile {tile.Position} doesn't list it as an occupant");

            foreach (var tether in entity.Behaviours.OfType<Tether>().Where(tether => tether is
                         { Source: not null, Blueprint.CalculatedForSourcePathfinding: true, IsBeingDestroyed: false }
                         && InGame(game, tether.Source)))
            {
                var distance = FootprintDistance(entity, tether.Source!);
                if (distance > tether.Blueprint.MaximumLeashRange)
                    yield return new BotFinding("Occupation: a follower out of its leash", Describe(entity),
                        $"{entity.InstanceId}/{tether.Source!.InstanceId}/leash",
                        $"it is {distance} from {Describe(tether.Source!)}, its leash is " +
                        $"{tether.Blueprint.MaximumLeashRange}");
            }

            if (entity is Doodad occupying)
            {
                // Created on its source's tile, a tethered doodad shares it, with its source's body, until they move off
                var tetheredTo = occupying.Behaviours.OfType<Tether>().Select(tether => tether.Source).OfType<Entity>()
                    .SelectMany(source => EntityBody.Of(source, game.Entities.All).Members).ToHashSet();
                foreach (var tile in map.Grid.GetOccupiedTiles(occupying))
                {
                    foreach (var other in tile.GetOccupants().Where(other => other.CountsAsUnit
                                 && other.Equals(occupying) is false && tetheredTo.Contains(other) is false))
                        yield return new BotFinding("Occupation: a unit on an occupying doodad", Describe(occupying),
                            $"{occupying.InstanceId}/{other.InstanceId}",
                            $"it shares {tile.Position} with {Describe(other)}, which it isn't tethered to (nor its body)");
                }

                continue;
            }

            if (entity is not Unit unit)
                continue;

            foreach (var tile in map.Grid.GetOccupiedTiles(unit))
            {
                var key = (tile.Position, tile.IsHighGroundTile);
                var height = tile.IsHighGroundTile ? " (high ground)" : "";
                if (unitsByTile.TryGetValue(key, out var other))
                {
                    // The members of one body stand on the same tiles (see EntityBody)
                    if (EntityBody.Of(unit, game.Entities.All).Members.Contains(other))
                        continue;

                    yield return new BotFinding("Occupation: two units on one tile", Describe(unit),
                        $"{unit.InstanceId}/{other.InstanceId}", $"it shares {tile.Position}{height} with {Describe(other)}");
                }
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

        // Every occupant a tile lists occupies it, every doodad covers it (one that occupies space occupies it)
        foreach (var tile in AllTiles(map))
        {
            foreach (var doodad in tile.Occupants.OfType<Doodad>().Where(doodad => doodad.OccupiesSpace is false))
                yield return new BotFinding("Occupation: a doodad occupies a tile", Describe(doodad),
                    $"{doodad.InstanceId}/{tile.Position}", $"tile {tile.Position} lists it as an occupant");

            foreach (var doodad in tile.Doodads.Where(doodad => doodad.OccupiesSpace))
                yield return new BotFinding("Occupation: an occupying doodad covers a tile", Describe(doodad),
                    $"{doodad.InstanceId}/{tile.Position}", $"tile {tile.Position} lists it as a doodad");

            foreach (var doodad in tile.Doodads.Where(doodad => game.Entities.GetById(doodad.InstanceId) is null
                         || map.Grid.GetOccupiedTiles(doodad).Contains(tile) is false))
                yield return new BotFinding("Occupation: a tile lists a doodad that isn't on it", Describe(doodad),
                    $"{doodad.InstanceId}/{tile.Position}",
                    $"tile {tile.Position} lists it, but it is gone or covers " +
                    $"{string.Join(", ", doodad.OccupyingPositions)}");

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

    /// <summary>How far apart two entities' footprints are, a diagonal step counting as one (0: they overlap).</summary>
    private static int FootprintDistance(Entity entity, Entity other)
    {
        return Math.Max(Gap(entity.PrimaryPosition.X, entity.Size.X, other.PrimaryPosition.X, other.Size.X),
            Gap(entity.PrimaryPosition.Y, entity.Size.Y, other.PrimaryPosition.Y, other.Size.Y));

        static int Gap(int start, int length, int otherStart, int otherLength)
            => Math.Max(0, Math.Max(start - (otherStart + otherLength - 1), otherStart - (start + length - 1)));
    }

    private static IEnumerable<BotFinding> References(Game game)
    {
        // The actor in action stays at the queue's front until its owner ends its action (also once it is destroyed,
        // which ends it), so only the actors after it are checked
        foreach (var actor in game.Turns.CurrentInitiativeQueue.Skip(1).Where(actor => InGame(game, actor) is false))
            yield return new BotFinding("References: the initiative queue holds an entity that is gone",
                Describe(actor), $"{actor.InstanceId}/initiative", "it is queued to act, but it isn't in the game");

        foreach (var entity in game.Entities.All.Where(entity => InGame(game, entity)))
        {
            foreach (var ability in entity.TargetedBy)
            {
                if (InGame(game, ability.Owner) is false)
                    yield return new BotFinding("References: a targeted-by mark of an ability that is gone",
                        Describe(entity), $"{entity.InstanceId}/{ability.Owner.InstanceId}/{ability.Blueprint.Id}",
                        $"it is marked as targeted by {ability.Blueprint.Id} of {Describe(ability.Owner)}, " +
                        "which isn't in the game");
                else if (Foci(ability).OfType<TargetFocus>().Any(focus => focus.TargetEntity == entity.InstanceId)
                         is false)
                    yield return new BotFinding("References: a targeted-by mark without a queued focus",
                        Describe(entity), $"{entity.InstanceId}/{ability.Owner.InstanceId}/{ability.Blueprint.Id}",
                        $"it is marked as targeted by {ability.Blueprint.Id} of {Describe(ability.Owner)}, which " +
                        "has no queued focus on it");
            }

            if (entity.CreationProgress is { } progress)
            {
                foreach (var helper in progress.Helpers.Keys.Where(helper => InGame(game, helper.Owner) is false))
                    yield return new BotFinding("References: a build helper that is gone", Describe(entity),
                        $"{entity.InstanceId}/{helper.Owner.InstanceId}/helper",
                        $"{Describe(helper.Owner)} helps building it, but isn't in the game");
            }

            if (entity is not Actor actor)
                continue;

            foreach (var ability in actor.Abilities)
            {
                foreach (var focus in Foci(ability))
                {
                    var target = focus switch
                    {
                        BuildFocus build => build.EntityToBuildId,
                        TargetFocus targetFocus when ability is Target targetAbility
                                                     && targetAbility.HasExecuted(targetFocus) => (Guid?)null,
                        TargetFocus { TargetEntity: { } targetEntity } => targetEntity,
                        _ => (Guid?)null
                    };
                    if (target is { } id && game.Entities.GetById(id) is not { Lifecycle.IsBeingDestroyed: false })
                        yield return new BotFinding("References: a queued focus on an entity that is gone",
                            Describe(actor), $"{actor.InstanceId}/{ability.Blueprint.Id}/{id}",
                            $"{ability.Blueprint.Id} is queued on {id.ToString()[..8]}, which isn't in the game");
                }
            }

            foreach (var workingOn in actor.WorkingOn)
            {
                if (workingOn.Ability.Owner.Equals(actor) is false)
                    yield return new BotFinding("Abilities: working on another actor's ability", Describe(actor),
                        $"{actor.InstanceId}/{workingOn.Ability.Blueprint.Id}/owner",
                        $"it works on {workingOn.Ability.Blueprint.Id} of {Describe(workingOn.Ability.Owner)}");
                else if (Foci(workingOn.Ability).Any() is false)
                    yield return new BotFinding("Abilities: working on an ability without a queued focus",
                        Describe(actor), $"{actor.InstanceId}/{workingOn.Ability.Blueprint.Id}/working",
                        $"it works on {workingOn.Ability.Blueprint.Id} ({workingOn.Timing}), which has no queued focus");
            }
        }

        if (game.Map is not { IsInitialized: true } map)
            yield break;

        foreach (var tile in AllTiles(map))
        {
            foreach (var ability in tile.TargetedBy)
            {
                if (InGame(game, ability.Owner) is false)
                    yield return new BotFinding("References: a targeted-by mark of an ability that is gone",
                        $"tile {tile.Position}", $"{tile.Position}/{ability.Owner.InstanceId}/{ability.Blueprint.Id}",
                        $"tile {tile.Position} is marked as targeted by {ability.Blueprint.Id} of " +
                        $"{Describe(ability.Owner)}, which isn't in the game");
                else if (Foci(ability).OfType<TargetFocus>().Any(focus => Equals(focus.TargetTile, tile.Point))
                         is false)
                    yield return new BotFinding("References: a targeted-by mark without a queued focus",
                        $"tile {tile.Position}", $"{tile.Position}/{ability.Owner.InstanceId}/{ability.Blueprint.Id}",
                        $"tile {tile.Position} is marked as targeted by {ability.Blueprint.Id} of " +
                        $"{Describe(ability.Owner)}, which has no queued focus on it");
            }
        }
    }

    /// <summary>A player's research is worked on by one of their abilities at a time.</summary>
    private static IEnumerable<BotFinding> ResearchAtOnePlace(Game game) => game.Entities.All.OfType<Actor>()
        .Where(actor => InGame(game, actor))
        .SelectMany(actor => actor.Abilities.OfType<Research>())
        .SelectMany(ability => ability.FocusQueue.Select(focus => (Ability: ability, focus.ResearchId)))
        .GroupBy(work => (work.Ability.Owner.Player, work.ResearchId))
        .Where(works => works.Count() > 1)
        .Select(works => new BotFinding("Research: worked on at several places at once", works.Key.ResearchId.ToString(),
            $"{works.Key.Player.StableId}/{works.Key.ResearchId}/places",
            $"player {works.Key.Player.StableId} works on it at " +
            string.Join(" and ", works.Select(work => Describe(work.Ability.Owner)))));

    private static IEnumerable<BotFinding> AbilitiesAndBehaviours(Game game)
    {
        foreach (var entity in game.Entities.All.Where(entity => InGame(game, entity)))
        {
            foreach (var ability in (entity as Actor)?.Abilities.Where(ability => ability.Cooldown.Counter < 0) ?? [])
                yield return new BotFinding("Abilities: cooldown below 0", Describe(entity),
                    $"{entity.InstanceId}/{ability.Blueprint.Id}/cooldown",
                    $"{ability.Blueprint.Id} has a cooldown of {ability.Cooldown.Counter} (must be ≥ 0)");

            var behaviours = entity.Behaviours.ToList();
            foreach (var behaviour in behaviours)
            {
                if (behaviour.Owner is null || behaviour.Owner.Equals(entity) is false || behaviour.IsBeingDestroyed)
                    yield return new BotFinding("Behaviours: a behaviour that isn't its entity's", Describe(entity),
                        $"{entity.InstanceId}/{behaviour.Blueprint.Id}/owner",
                        $"{behaviour.Blueprint.Id} is listed on it, but " + (behaviour.IsBeingDestroyed
                            ? "it is being destroyed"
                            : $"its owner is {(behaviour.Owner is null ? "nobody" : Describe(behaviour.Owner))}"));

                if (behaviour.Duration.Counter < 0)
                    yield return new BotFinding("Behaviours: duration below 0", Describe(entity),
                        $"{entity.InstanceId}/{behaviour.Blueprint.Id}/duration",
                        $"{behaviour.Blueprint.Id} has a duration of {behaviour.Duration.Counter} (must be ≥ 0)");
            }

            foreach (var sameKind in behaviours.Where(behaviour => behaviour.IsBeingDestroyed is false)
                         .GroupBy(behaviour => (behaviour.Blueprint.Id,
                             Whose: behaviour.Blueprint.HasSameInstanceForAllOwners ? null : behaviour.BelongsTo)))
            {
                var instances = sameKind.ToHashSet();
                if (sameKind.First().Blueprint.CanStack is false)
                {
                    if (instances.Count > 1)
                        yield return new BotFinding("Behaviours: a behaviour that doesn't stack is there twice",
                            Describe(entity), $"{entity.InstanceId}/{sameKind.Key.Id}/stack",
                            $"{sameKind.Key.Id} is on it {instances.Count} times (of one owner), but doesn't stack");
                    continue;
                }

                foreach (var behaviour in instances.Where(behaviour => behaviour.Stack.ToHashSet()
                             .SetEquals(instances) is false))
                    yield return new BotFinding("Behaviours: a stack that doesn't match its instances",
                        Describe(entity), $"{entity.InstanceId}/{sameKind.Key.Id}/stack",
                        $"{sameKind.Key.Id} is on it {instances.Count} times, but one of them counts a stack of " +
                        $"{behaviour.Stack.Count} ({behaviour.Stack.Count(instances.Contains)} of them on it)");
            }
        }
    }

    private static IEnumerable<BotFinding> DefeatedPlayers(Game game)
    {
        foreach (var player in game.Players.Where(game.Defeat.IsDefeated))
        {
            foreach (var entity in game.Entities.All.Where(entity => entity.Player.Equals(player)
                                                                     && InGame(game, entity)))
                yield return new BotFinding("Defeat: a defeated player's entity is still in the game",
                    Describe(entity), $"{entity.InstanceId}/defeated",
                    $"player {player.StableId} lost, but it is still in the game");
        }
    }

    private IEnumerable<BotFinding> TurnFlow(IGameEvent applied)
    {
        var turns = game.Turns;
        var now = (turns.CurrentTurn, turns.CurrentPhase.Equals(Data.TurnPhase.Planning) ? 0 : 1);
        if (_lastTurn is { } last && now.CompareTo(last) < 0)
            yield return new BotFinding("Turn flow: the turn went back", "the turn flow", "turn",
                $"turn {now.Item1} ({PhaseName(now.Item2)} phase) came after turn {last.Turn} " +
                $"({PhaseName(last.Phase)} phase), after {applied.GetType().Name}");
        _lastTurn = now;

        if (applied is ActionPhaseStartedEvent)
            _fullyDisabledAtPhaseStart = game.Entities.All.OfType<Actor>().Where(actor => actor.FullyDisabled)
                .Select(actor => actor.InstanceId).ToHashSet();

        // The player ended it, or it ended here and the next one hasn't started: an order would be this peer's only
        if ((turns.IsEndRequested
             || applied is PlanningPhaseEndedResponseEvent or PlannedActionsEndedEvent or ActionEndedRequestEvent)
            && game.Defeat.IsGameOver is false && game.LoadingSavedGame is false && game.LocalPlayer is { } player)
        {
            foreach (var own in PlacedActors(game).Where(own => player.CanActWith(own).IsValid
                                                                || player.IsTurnOf(own).IsValid
                                                                || own.Abilities.Any(player.CanUse)))
                yield return new BotFinding("Turn flow: orders taken after the phase or action was ended", Describe(own),
                    $"{own.InstanceId}/late orders",
                    $"its player can still give it orders after {applied.GetType().Name}");
        }

        // An action starts right after these events, unless the game is over
        if (applied is not (ActionPhaseStartedEvent or ActionEndedResponseEvent) || game.Defeat.IsGameOver
                                                                                  || turns.ActorInAction is not { } actor)
            yield break;

        // The start of its action can kill it (e.g. a debuff's damage): its action ends right away then
        if (InGame(game, actor) is false && _inGameBefore.Contains(actor.InstanceId))
            yield break;

        if (InGame(game, actor) is false || actor.Lifecycle.IsCompleted is false
                                         || actor.Stats.Health is { CurrentAmount: <= 0 })
            yield return new BotFinding("Turn flow: the actor whose action starts can't act", Describe(actor),
                $"{actor.InstanceId}/action", "its action starts, but it " + (InGame(game, actor) is false
                    ? "isn't in the game"
                    : actor.Lifecycle.IsCompleted is false ? "isn't complete" : "has no health"));
        else if (_fullyDisabledAtPhaseStart.Contains(actor.InstanceId))
            yield return new BotFinding("Turn flow: a fully disabled actor got an action", Describe(actor),
                $"{actor.InstanceId}/fully disabled", "it was fully disabled when the action phase started, so it sits " +
                                                      "it out, but its action started");
        else if (game.LocalPlayer is { } local && local.Owns(actor) && game.LoadingSavedGame is false
                 && local.HasNothingToDo(actor) && turns.IsEndRequested is false)
            yield return new BotFinding("Turn flow: an action with nothing to do wasn't ended", Describe(actor),
                $"{actor.InstanceId}/not skipped",
                "it may do nothing (its action can hold nothing, or it must attack and has neither a legal attack nor a " +
                "move), but " +
                "its player's peer didn't end its action");
        else if (actor.ActionEconomy.NumberOfPossibleActions == 0 && actor.ActionHoldsNothing is false)
            yield return new BotFinding("Turn flow: the actor whose action starts has no actions", Describe(actor),
                $"{actor.InstanceId}/no actions",
                "its action starts, but it can't move, attack or use an ability action" +
                (actor.WorkingOn.Count > 0
                    ? $" (it works on {string.Join(", ", actor.WorkingOn.Select(w => w.Ability.Blueprint.Id))})"
                    : ""));
    }

    /// <summary>
    /// At sync points (vision is updated when an action phase starts and after each action), every tile a player's
    /// actor with vision stands on is visible to the player.
    /// </summary>
    private IEnumerable<BotFinding> Vision(IGameEvent applied)
    {
        if (applied is not (ActionPhaseStartedEvent or ActionEndedResponseEvent)
            || game.Map is not { IsInitialized: true } map)
            yield break;

        foreach (var actor in PlacedActors(game).Where(actor => actor.Lifecycle.IsCompleted && actor.Stats.HasVision
                                                                && game.Defeat.IsDefeated(actor.Player) is false))
        {
            var unseen = map.Grid.GetOccupiedTiles(actor).Where(tile => tile.IsVisibleTo(actor.Player) is false)
                .ToList();
            if (unseen.Count > 0)
                yield return new BotFinding("Vision: a player doesn't see where their own entity stands",
                    Describe(actor), $"{actor.InstanceId}/vision",
                    $"player {actor.Player.StableId} doesn't see {string.Join(", ", unseen.Select(t => t.Position))}");
        }
    }

    /// <summary>Once the game is over, its shared state stays as it was.</summary>
    private IEnumerable<BotFinding> GameOver(IGameEvent applied)
    {
        if (game.Defeat.IsGameOver is false)
            yield break;

        var snapshot = GameSnapshot.Capture(game, sharedOnly: true);
        if (_overSnapshot is null || _overSnapshot == snapshot)
        {
            _overSnapshot = snapshot;
            yield break;
        }

        var before = _overSnapshot.Split('\n');
        var after = snapshot.Split('\n');
        var line = Enumerable.Range(0, Math.Max(before.Length, after.Length))
            .First(i => i >= before.Length || i >= after.Length || before[i] != after[i]);
        _overSnapshot = snapshot;
        yield return new BotFinding("Game over: the game changed after it ended", "the game",
            $"over/{applied.GetType().Name}",
            $"{applied.GetType().Name} changed `{before.ElementAtOrDefault(line)?.Trim() ?? "(nothing)"}` to " +
            $"`{after.ElementAtOrDefault(line)?.Trim() ?? "(nothing)"}` (snapshot line {line + 1})");
    }

    /// <summary>The ability's queued foci (none for abilities without a queue, like passives).</summary>
    public static IEnumerable<IActiveAbilityFocus> Foci(Ability ability) => ability switch
    {
        Build build => build.FocusQueue,
        Research research => research.FocusQueue,
        Target target => target.FocusQueue,
        Instant instant => instant.FocusQueue,
        Toggle toggle => toggle.FocusQueue,
        _ => []
    };

    /// <summary>
    /// Reserved tiles (a teleport's target while its unit waits): each reservation holds its tile for a unit still in
    /// the game and waiting, the tiles and the map agree on it, and no unit stands on a reserved tile.
    /// </summary>
    private static IEnumerable<BotFinding> Reservations(Game game)
    {
        if (game.Map is not { IsInitialized: true } map)
            yield break;

        foreach (var reservation in map.Reservations)
        {
            var subject = $"reservation of {reservation.Tile.Position} for {Describe(reservation.For)}";
            var key = $"{reservation.For.InstanceId}/{reservation.Tile.Position}";
            if (InGame(game, reservation.For) is false)
                yield return new BotFinding("Reservations: held for an entity that is gone", subject, key,
                    "the entity it is held for left the game, but the tile is still held");
            else if (reservation.For.Behaviours.OfType<Wait>().Any() is false)
                yield return new BotFinding("Reservations: held for an entity that doesn't wait", subject, key,
                    "the entity it is held for has no wait (the tile is held only until its wait ends)");

            var tile = map.Grid.GetTile(reservation.Tile.Position, reservation.Tile.IsHighGroundTile);
            if (tile is not null && ReferenceEquals(tile.Reservation, reservation) is false)
                yield return new BotFinding("Reservations: a reserved tile doesn't know it", subject, key,
                    $"tile {tile.Position} doesn't point to its reservation");
            if (tile?.GetOccupants().FirstOrDefault(occupant => occupant.CountsAsUnit) is { } standing)
                yield return new BotFinding("Reservations: a unit stands on a reserved tile", subject, key,
                    $"{Describe(standing)} stands on it");
        }

        foreach (var tile in AllTiles(map).Where(tile => tile.Reservation is { } reservation
                                                         && map.Reservations.Contains(reservation) is false))
            yield return new BotFinding("Reservations: a tile held by a released reservation", $"tile {tile.Position}",
                $"{tile.Position}/{tile.IsHighGroundTile}", "the tile still points to a reservation the map released");
    }

    /// <summary>The entity is in the game and not on its way out.</summary>
    private static bool InGame(Game game, Entity entity) => entity.Lifecycle.IsBeingDestroyed is false
                                                            && game.Entities.GetById(entity.InstanceId) is not null;

    private static string PhaseName(int phase) => phase == 0 ? "planning" : "action";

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
           $"{entity.PrimaryPosition}{(entity is Unit { IsPointOnHighGround: true } ? " high" : "")}, " +
           $"{entity.Lifecycle.State.ToString().ToLowerInvariant()})";
}
