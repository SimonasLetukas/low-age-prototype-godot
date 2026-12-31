using System.Collections.Generic;
using System.Linq;
using LowAgeCommon;
using LowAgeCommon.Extensions;

namespace LowAgeCore;

/// <summary>
/// Finds the entities in a shape around its location (or on the whole map) at the configured height and runs its
/// effects on each of them, continuing the chain. Also used by result validators and passive abilities. An entity not
/// placed yet is never found: only its player's peer has it (<see cref="EntityLifecycle.IsOnEveryPeer"/>), so what a
/// search does to it would part the peers.
/// </summary>
public class Search : Effect, IClassFromBlueprint<Data.Search>
{
    public new Data.Search Blueprint { get; }
    public IShape Shape => Blueprint.Shape;
    public IList<SearchTriggerFlag> TriggerFlags => Blueprint.TriggerFlags;
    public bool UsedForValidator => Blueprint.UsedForValidator;

    /// <summary>The tiles it looked on for its targets; null when it looked at the whole map.</summary>
    private HashSet<Tile>? _searchedTiles = [];

    public Search(Data.Search blueprint, EffectChain history, IList<ITarget> initialTargets,
        Player initiatorPlayer, Entity? initiatorEntity)
        : base(blueprint, history, initialTargets, initiatorPlayer, initiatorEntity)
    {
        Blueprint = blueprint;
    }

    /// <summary>In a dry run, it runs its effects as it would (they decide what they do in one).</summary>
    public override bool ActsInDryRun => true;

    public override bool Execute() => ExecuteOn(FoundTargets);

    /// <summary>
    /// Runs its effects on some of the targets it found; each of its damage and heal effects acts on an actor once,
    /// also when it found the actor and a doodad standing for it, and so do the damage effects its effects run (a
    /// push's collision effects, see <see cref="EffectChain.DamagedByEffect"/>).
    /// </summary>
    /// <param name="damagedByEffect">The actors each of its effects damaged already (e.g. earlier on the same move, see
    /// <see cref="Collisions"/>), which it adds to; none by default.</param>
    public bool ExecuteOn(IEnumerable<ITarget> targets, IDictionary<EffectId, HashSet<Entity>>? damagedByEffect = null)
    {
        if (IsValidated is false)
            return false;

        damagedByEffect ??= new Dictionary<EffectId, HashSet<Entity>>();
        foreach (var effectId in Blueprint.Effects)
            damagedByEffect.TryAdd(effectId, []);
        foreach (var target in targets)
        {
            foreach (var effectId in Blueprint.Effects)
            {
                var chain = new EffectChain(History, effectId, [target], InitiatorPlayer, InitiatorEntity);
                if (chain.ValidateLast().IsValid is false)
                    continue;

                chain.DamagedByEffect = damagedByEffect;
                try
                {
                    chain.ExecuteLast(damagedByEffect[effectId]);
                }
                finally
                {
                    chain.DamagedByEffect = null;
                }
            }
        }

        return true;
    }

    /// <summary>
    /// The tiles it looks on around a centre of the size (none for a search of the whole map) and the entities its
    /// filters accept there, as if it searched from there, turned as an actor with the rotation there would turn it.
    /// </summary>
    public (IReadOnlyCollection<Tile> Tiles, IList<Entity> Found) LookAround(Vector2Int centre, Vector2Int size,
        IsometricRotation rotation = IsometricRotation.BottomRight)
    {
        var targets = LineFromInitiator(centre) is { } line
            ? GetTargetsAt(line)
            : GetTargetsAround(centre, size, rotation);
        return (_searchedTiles ?? [], Filter(targets).OfType<Entity>().ToList());
    }

    /// <summary>
    /// Whether it would have found the entity standing on any of the tiles: they are among the tiles it looked on
    /// (none when it took its targets from another effect) and its filters accept the entity.
    /// </summary>
    public bool WouldFind(Entity entity, IEnumerable<Tile> tiles)
        => (_searchedTiles is null || tiles.Any(_searchedTiles.Contains)) && Filter([entity]).Count > 0;

    protected override IList<IFilterItem> GetFilters() => Blueprint.Filters;

    protected override IEnumerable<ITarget> GetInheritedTargets(IList<ITarget> initialTargets, Entity? initiator)
    {
        if (Blueprint.Shape is Data.Map && initialTargets.IsEmpty())
        {
            _searchedTiles = null;
            return Context.Entities.All.Where(entity => entity.Lifecycle.IsOnEveryPeer).ToList();
        }

        return initialTargets.Where(t => t is Entity);
    }

    protected override IList<ITarget> GetSelfTargets(Entity initiator) => GetTargetsAround(initiator).ToList();

    protected override IList<ITarget> GetEntityTargets(Entity initialTarget) => GetTargetsAround(initialTarget).ToList();

    /// <summary>
    /// Around the tile; a line is laid from the initiator towards the tile (see
    /// <see cref="ShapeExtensions.ToPositionsTowards"/>), so it runs along the initiator's side facing it.
    /// </summary>
    protected override IList<ITarget> GetPointTargets(Tile initialTarget)
        => (LineFromInitiator(initialTarget.Position) is { } line
            ? GetTargetsAt(line)
            : GetTargetsAround(initialTarget.Position, Vector2Int.One, IsometricRotation.BottomRight)).ToList();

    /// <summary>
    /// Whether it is laid from its initiator towards where it is aimed: a line searched at a tile (see
    /// <see cref="ShapeExtensions.ToPositionsTowards"/>), so where it looks depends on where its initiator stands.
    /// </summary>
    public bool IsLaidFromInitiator => Blueprint.Shape is Line && Blueprint.Target.Equals(Location.Point)
                                                              && InitiatorEntity is not null;

    /// <summary>The positions of its line laid from its initiator towards the point; none when it isn't laid so.</summary>
    private List<Vector2Int>? LineFromInitiator(Vector2Int point)
        => IsLaidFromInitiator && Blueprint.Shape is Line line
            ? line.ToPositionsTowards(InitiatorEntity!.PrimaryPosition, InitiatorEntity.Size, point, Context.MapSize)
                .ToList()
            : null;

    protected override IList<ITarget> GetSourceTargets(Entity sourceEntity) => GetTargetsAround(sourceEntity).ToList();

    protected override IList<ITarget> GetOriginTargets(Entity originEntity) => GetTargetsAround(originEntity).ToList();

    private IEnumerable<ITarget> GetTargetsAround(Entity entity) => GetTargetsAround(
        entity.PrimaryPosition,
        entity.Size,
        entity is Actor actor ? actor.Rotation : IsometricRotation.BottomRight);

    private IEnumerable<ITarget> GetTargetsAround(Vector2Int centerPoint, Vector2Int pointSize,
        IsometricRotation pointRotation)
    {
        if (Blueprint.Shape is Data.Map)
        {
            _searchedTiles = null;
            return Context.Entities.All.Where(entity => entity.Lifecycle.IsOnEveryPeer).ToList();
        }

        return GetTargetsAt(Blueprint.Shape
            .ToPositions(centerPoint, Context.MapSize, pointSize, pointRotation)
            .ToList());
    }

    private IEnumerable<ITarget> GetTargetsAt(List<Vector2Int> positions)
    {
        var tiles = Context.Tiles;
        var foundTiles = Blueprint.Height switch
        {
            _ when Blueprint.Height.Equals(SearchHeight.All) => [
                .. tiles.GetTiles(positions, true),
                .. tiles.GetTiles(positions, false)
            ],
            _ when Blueprint.Height.Equals(SearchHeight.OnlyLowGround) => tiles.GetTiles(positions, false),
            _ when Blueprint.Height.Equals(SearchHeight.OnlyHighGround) => tiles.GetTiles(positions, true),
            _ when Blueprint.Height.Equals(SearchHeight.HighestPossible) => tiles.GetHighestTiles(positions),
            _ => []
        };

        _searchedTiles = foundTiles.WhereNotNull().ToHashSet();
        var targetEntities = new HashSet<Entity>();
        foreach (var tile in _searchedTiles)
        {
            foreach (var occupant in tile.GetOccupants())
            {
                targetEntities.Add(occupant);
            }

            foreach (var doodad in tile.GetDoodads())
            {
                targetEntities.Add(doodad);
            }
        }

        targetEntities.RemoveWhere(entity => entity.Lifecycle.IsOnEveryPeer is false);
        return targetEntities;
    }
}
