using LowAgeCommon;

namespace LowAgeCore;

/// <summary>
/// Scenery an effect created on the map (e.g. a puddle), on the level of the tile it was created on (low or high
/// ground). Usually it covers that level's tiles without occupying them (<see cref="Tile.GetDoodads"/>), so it blocks no
/// moving, standing, placing or targeting; one whose blueprint occupies space stands on its tile like a 1×1 unit: an
/// occupant there, which allies pass through and nobody stops on. It moves only when a tether drags it. No actor: it
/// has no stats and doesn't act; it can be targeted only as the actor a tether of its extends selection to
/// (<see cref="Entity.AimedAt"/>), and takes damage only as the actor it shares damage with
/// (<see cref="Entity.TakesDamageAs"/>). What it does to the entities on it, see <see cref="Collisions"/>.
/// </summary>
public class Doodad : Entity, IClassFromBlueprint<Data.Doodad>
{
    /// <summary>It covers another area than the given one it covered before.</summary>
    public event Action<Doodad, Area> Resized = delegate { };

    /// <summary>
    /// It moved (dragged along), occupying or covering its new tiles: the tiles it stood on, from where it was to where
    /// it is, one for each of its steps.
    /// </summary>
    public event Action<Doodad, IReadOnlyList<Tile>> Moved = delegate { };

    public new Data.Doodad Blueprint { get; }

    /// <summary>The effect chain that created it; its own effects continue it.</summary>
    public EffectChain? CreatedBy { get; private set; }

    private Vector2Int _centre;
    private Vector2Int _mapSize;
    private int _baseSize;
    private readonly List<SizeModification> _sizeModifications = [];

    public Doodad(Data.Doodad blueprint, Player player, Guid instanceId) : base(blueprint, player, instanceId)
    {
        Blueprint = blueprint;
        _baseSize = blueprint.Size;
    }

    /// <summary>Puts a new doodad around the position, on the level given, as created by the effect chain.</summary>
    public void CreateAround(Vector2Int centre, bool isOnHighGround, Vector2Int mapSize, EffectChain? createdBy)
    {
        _centre = centre;
        _mapSize = mapSize;
        IsOnHighGround = isOnHighGround;
        CreatedBy = createdBy;
        UpdateArea();
    }

    /// <inheritdoc/>
    public override bool OccupiesSpace => Blueprint.OccupiesSpace;

    /// <summary>
    /// A doodad doesn't act: durations counted in actions on it count those of the closest actor in the chain that
    /// created it, from its creator backwards (e.g. a flame its cargo created: the cargo's Pyre).
    /// </summary>
    public override Entity ActionsCountedFor => (Entity?)CreatedBy?.ClosestActorOrNull ?? this;

    /// <summary>Only allies pass through a doodad that occupies space; any other one blocks nobody.</summary>
    public override bool CanBeMovedThroughAt(MultipurposePathfinding.Point point, MultipurposePathfinding.Team forTeam)
        => OccupiesSpace is false || Player.Team.IsAllyTo(forTeam);

    /// <summary>
    /// The doodad moves along the tiles (one for each step, the first where it stands) to the last one: the corner of
    /// its area there, on that tile's level. The caller takes it off its tiles before, puts it on them after and then
    /// reports the move (<see cref="CompleteMove"/>).
    /// </summary>
    public void MoveAlong(IReadOnlyList<Tile> tiles)
    {
        if (tiles.Count == 0)
            return;

        var last = tiles[^1];
        _centre = last.Position + (_centre - PrimaryPosition);
        IsOnHighGround = last.IsHighGroundTile;
        UpdateArea(isMoving: true);
    }

    internal void CompleteMove(IReadOnlyList<Tile> tiles) => Moved(this, tiles);

    /// <summary>The high ground below the doodad is gone: it is on the low ground.</summary>
    public void DropToLowGround() => IsOnHighGround = false;

    /// <summary>The positions on the map a doodad of the size covers, with the given one in its centre.</summary>
    public static Area AreaAround(Vector2Int centre, int size, Vector2Int mapSize)
    {
        var startX = Math.Max(centre.X - size / 2, 0);
        var startY = Math.Max(centre.Y - size / 2, 0);
        var endX = Math.Min(centre.X - size / 2 + size, mapSize.X);
        var endY = Math.Min(centre.Y - size / 2 + size, mapSize.Y);
        return new Area(startX, startY, endX - startX, endY - startY);
    }

    /// <summary>
    /// Changes its size around its centre (never below 1), as far as the map goes: for good, or until
    /// <see cref="Restore"/>.
    /// </summary>
    public void Apply(SizeModification modification, bool applyToBaseValue)
    {
        if (applyToBaseValue)
            _baseSize = Stat.ModifiedMax(_baseSize, [modification]);
        else
            _sizeModifications.Add(modification);

        UpdateArea();
    }

    public void Restore(SizeModification modification)
    {
        _sizeModifications.Remove(modification);
        UpdateArea();
    }

    /// <param name="isMoving">The doodad moves (no resizing to report: the caller moves it off and onto its tiles).
    /// </param>
    private void UpdateArea(bool isMoving = false)
    {
        if (Lifecycle.IsBeingDestroyed)
            return;

        var previous = new Area(PrimaryPosition, Size);
        var area = AreaAround(_centre, Math.Max(Stat.ModifiedMax(_baseSize, _sizeModifications), 1), _mapSize);
        PrimaryPosition = area.Start;
        Size = area.Size;

        if (isMoving is false && Lifecycle.IsCompleted && area.Equals(previous) is false)
            Resized(this, previous);
    }

    /// <summary>
    /// Whether doodads of two players can be created on one tile: not when either must be the only one there, and those
    /// of allies (or one player) only when both allow it.
    /// </summary>
    public static bool CanShareTile(Data.Doodad one, Data.Doodad other, bool areAllied)
        => one.OnlyOneCanExist is false && other.OnlyOneCanExist is false
                                        && (areAllied is false || (one.AlliesCanStack && other.AlliesCanStack));

    /// <summary>Only as the actor it stands for when aimed at, judged as that actor.</summary>
    public override ValidationResult CanBeTargetedBy(Entity source, bool allowSameTeamCombat) 
        => AimedAt is Actor actor ? actor.CanBeTargetedBy(source, allowSameTeamCombat) : CannotBeTargeted;

    public static ValidationResult CannotBeTargeted => ValidationResult.Invalid("This cannot be targeted.");
}
