using LowAgeCommon;

namespace LowAgeCore;

/// <summary>
/// Pushes the units it targets, and the entities standing for a unit (<see cref="Entity.AimedAt"/>, e.g. a cargo
/// standing for its hauler), away from where it comes from (<see cref="Data.Force.From"/>): on each axis by the sign of
/// the gap between them (0 where they overlap, so straight from a side and diagonally from a corner; nothing when they
/// overlap), <see cref="Data.Force.Amount"/> steps, as a move spending nothing (see <see cref="Movement.Push"/>). An
/// entity something stopped (anything it couldn't stand on, its follower or its leash) gets the collision effects
/// once, after the steps it took, each damage effect hurting each actor once within the search that runs this effect.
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

    public override bool Execute()
    {
        if (IsValidated is false)
            return false;

        foreach (var entity in FoundTargets.OfType<Entity>().ToList())
        {
            if (CanBePushed(entity) is false || DirectionOf(entity) is not { } direction)
                continue;

            if (Context.Host.Push(entity, direction, Blueprint.Amount) && entity.Lifecycle.IsBeingDestroyed is false)
                RunCollisionEffects(entity);
        }

        return true;
    }

    /// <summary>Units are pushed, and what stands for a unit; nothing being destroyed.</summary>
    public static bool CanBePushed(Entity entity) => entity is not Structure && entity.AimedAt is Unit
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

    /// <summary>The footprint the force comes from, by its location in the chain.</summary>
    private (Vector2Int Position, Vector2Int Size)? FromFootprint()
    {
        var from = Blueprint.From;
        if (from.Equals(Location.Point))
            return InitialTarget.OfType<Tile>().FirstOrDefault() is { } tile ? (tile.Position, Vector2Int.One) : null;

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
        var damagedByEffect = History.DamagedByEffect ?? new Dictionary<EffectId, HashSet<Actor>>();
        foreach (var effectId in Blueprint.OnCollisionEffects)
        {
            var chain = new EffectChain(History, effectId, [entity], InitiatorPlayer, InitiatorEntity);
            if (chain.ValidateLast().IsValid is false)
                continue;

            if (chain.Last is Damage damage)
            {
                damagedByEffect.TryAdd(effectId, []);
                damage.Execute(damagedByEffect[effectId]);
            }
            else
                chain.ExecuteLast();
        }
    }

    protected override IList<IFilterItem> GetFilters() => [];
}
