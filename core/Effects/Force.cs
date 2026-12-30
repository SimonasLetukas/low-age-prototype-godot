using LowAgeCommon;

namespace LowAgeCore;

/// <summary>
/// Pushes the units it targets, and the entities standing for a unit (<see cref="Entity.AimedAt"/>, e.g. a cargo
/// standing for its hauler), away from where it comes from (<see cref="Data.Force.From"/>): on each axis by the sign of
/// the gap between them (0 where they overlap, so straight from a side and diagonally from a corner; nothing when they
/// overlap), <see cref="Data.Force.Amount"/> steps, as a move spending nothing (see <see cref="Movement.Push"/>). An
/// entity something stopped (anything it couldn't stand on, its follower or its leash) gets the collision effects
/// once, after the steps it took, each damage effect hurting each actor once within the search that runs this effect.
/// In a dry run (<see cref="EffectChain.DryRun"/>) it plans the push instead and records where it would end.
/// Decided: a pushed unit takes only steps it could take and stand at the end of (units of any team, structures,
/// terrain, the map's edge, reservations, a ledge it can't climb down and its leash stop it: no falling), without a
/// passage, dragging what is tethered and entering doodads like a move; its blocker gets nothing; damage comes first,
/// and a unit it destroys isn't pushed.
/// </summary>
public class Force : Effect, IClassFromBlueprint<Data.Force>
{
    public new Data.Force Blueprint { get; }

    public Force(Data.Force blueprint, EffectChain history, IList<ITarget> initialTargets,
        Player initiatorPlayer, Entity? initiatorEntity)
        : base(blueprint, history, initialTargets, initiatorPlayer, initiatorEntity)
    {
        Blueprint = blueprint;
    }

    /// <summary>In a dry run, it plans the push and records where it would end.</summary>
    public override bool ActsInDryRun => true;

    public override bool Execute()
    {
        if (IsValidated is false)
            return false;

        var dryRun = History.DryRun;
        foreach (var entity in FoundTargets.OfType<Entity>().ToList())
        {
            if (CanBePushed(entity) is false || dryRun?.IsDestroyed(entity.TakesDamageAs) is true
                || DirectionOf(entity) is not { } direction)
                continue;

            var stopped = dryRun is null
                ? Context.Host.Push(entity, direction, Blueprint.Amount) && entity.Lifecycle.IsBeingDestroyed is false
                : PushInDryRun(entity, direction, dryRun);
            if (stopped)
                RunCollisionEffects(entity);
        }

        return true;
    }

    /// <summary>
    /// The push as it would go (<see cref="IEffectHost.PlanPush"/>), with what the dry run moved so far: the entity and
    /// what it drags are recorded where they would end, and the doodads they would enter run on them; whether something
    /// would stop it (not when the dry run destroyed it on its way).
    /// </summary>
    private bool PushInDryRun(Entity entity, Vector2Int direction, DryRun dryRun)
    {
        if (Context.Host.PlanPush(entity, direction, Blueprint.Amount, dryRun.Moved) is not { } plan)
            return false;

        var path = plan.Path;
        var damagedByDoodad = new Dictionary<Guid, Dictionary<EffectId, HashSet<Entity>>>();
        if (path.Moved)
        {
            var tiles = path.Points.Select(Context.Tiles.GetTile).OfType<Tile>().ToList();
            dryRun.Move(entity, tiles[^1]);
            Enter(entity, tiles.Skip(1), dryRun, damagedByDoodad);
            foreach (var (carried, carriedTiles) in plan.Carried)
            {
                if (carriedTiles.Count < 2 || carriedTiles[^1].Equals(carriedTiles[0]))
                    continue;

                dryRun.Move(carried, carriedTiles[^1]);
                Enter(carried, carriedTiles.Skip(1), dryRun, damagedByDoodad);
            }
        }

        return path.Stopped && dryRun.IsDestroyed(entity.TakesDamageAs) is false;
    }

    /// <summary>
    /// The doodads acting on the entity entering the tiles (by its footprint) run on it in the dry run, each of their
    /// damage effects hurting each actor once over the push (as in a move, see <see cref="Collisions"/>).
    /// </summary>
    private void Enter(Entity entity, IEnumerable<Tile> steps, DryRun dryRun,
        Dictionary<Guid, Dictionary<EffectId, HashSet<Entity>>> damagedByDoodad)
    {
        var footprints = steps.SelectMany(tile => Context.Tiles.GetFootprint(tile, entity.Size)).Distinct().ToList();
        foreach (var search in Context.Host.CollisionsOnEntering(entity, footprints))
        {
            search.Chain.DryRun = dryRun;
            if (search.Validate().IsValid is false || search.InitiatorEntity is not { } doodad)
                continue;

            if (damagedByDoodad.TryGetValue(doodad.InstanceId, out var damaged) is false)
                damagedByDoodad[doodad.InstanceId] = damaged = new Dictionary<EffectId, HashSet<Entity>>();
            search.ExecuteOn([entity], damaged);
        }
    }

    /// <summary>Units are pushed, and what stands for a unit; nothing being destroyed.</summary>
    public static bool CanBePushed(Entity entity) => entity.CountsAsStructure is false && entity.AimedAt.CountsAsUnit
                                                     && entity.Lifecycle.IsBeingDestroyed is false;

    /// <summary>Where the entity is pushed: away from where the force comes from; none when they overlap.</summary>
    public Vector2Int? DirectionOf(Entity entity)
    {
        if (FromFootprint() is not var (position, size))
            return null;

        var direction = new Vector2Int(
            Away(entity.PrimaryPosition.X, entity.Size.X, position.X, size.X),
            Away(entity.PrimaryPosition.Y, entity.Size.Y, position.Y, size.Y));
        return direction.Equals(Vector2Int.Zero) ? null : direction;

        static int Away(int start, int length, int fromStart, int fromLength) => start > fromStart + fromLength - 1
            ? 1
            : start + length - 1 < fromStart ? -1 : 0;
    }

    /// <summary>
    /// The footprint the force comes from, by its location in the chain: a point is its own tile, otherwise the tile
    /// the chain was aimed at (<see cref="EffectChain.AimedTile"/>, e.g. away from where a search was aimed).
    /// </summary>
    private (Vector2Int Position, Vector2Int Size)? FromFootprint()
    {
        var from = Blueprint.From;
        if (from.Equals(Location.Point))
            return (InitialTarget.OfType<Tile>().FirstOrDefault() ?? History.AimedTile) is { } tile
                ? (tile.Position, Vector2Int.One)
                : null;

        var entity = from switch
        {
            _ when from.Equals(Location.Self) => InitiatorEntity,
            _ when from.Equals(Location.Entity) => InitialTarget.OfType<Entity>().FirstOrDefault(),
            _ when from.Equals(Location.Origin) => History.OriginEntityOrNull ?? InitiatorEntity,
            _ => History.SourceEntityOrNull ?? InitiatorEntity
        };
        return entity is null ? null : (entity.PrimaryPosition, entity.Size);
    }

    private void RunCollisionEffects(Entity entity)
    {
        var damagedByEffect = History.DamagedByEffect ?? new Dictionary<EffectId, HashSet<Entity>>();
        foreach (var effectId in Blueprint.OnCollisionEffects)
        {
            var chain = new EffectChain(History, effectId, [entity], InitiatorPlayer, InitiatorEntity);
            if (chain.ValidateLast().IsValid is false)
                continue;

            damagedByEffect.TryAdd(effectId, []);
            chain.ExecuteLast(damagedByEffect[effectId]);
        }
    }

    protected override IList<IFilterItem> GetFilters() => [];
}
