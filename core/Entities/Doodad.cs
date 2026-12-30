using LowAgeCommon;

namespace LowAgeCore;

/// <summary>
/// Scenery an effect created on the map (e.g. a puddle), on the level of the tile it was created on (low or high
/// ground). Usually it covers that level's tiles without occupying them (<see cref="Tile.GetDoodads"/>), so it blocks no
/// moving, standing, placing or targeting; one whose blueprint occupies space stands on its tiles like a unit: an
/// occupant there, which allies pass through and nobody stops on. It moves only when a tether drags it. No actor: it
/// doesn't act, and has only the stats it copied from who created it, if its blueprint says so. It can be targeted and
/// hurt only as the actor a tether of its extends selection to (<see cref="Entity.AimedAt"/>) or shares damage with
/// (<see cref="Entity.TakesDamageAs"/>), unless it stands in as a unit or structure itself (<see cref="StandsIn"/>).
/// What it does to the entities on it, see <see cref="Collisions"/>, and to those in the area of its periodic search,
/// see <see cref="LastingAreas"/>.
/// </summary>
public class Doodad : Entity, IClassFromBlueprint<Data.Doodad>
{
    /// <summary>It covers another area than the given one it covered before.</summary>
    public event Action<Doodad, Area> Resized = delegate { };

    public new Data.Doodad Blueprint { get; }

    private Vector2Int _centre;
    private Vector2Int _mapSize;
    private Vector2Int _baseSize;
    private readonly List<SizeModification> _sizeModifications = [];

    public Doodad(Data.Doodad blueprint, Player player, Guid instanceId) : base(blueprint, player, instanceId)
    {
        Blueprint = blueprint;
        _baseSize = SizeOf(blueprint, null);
    }

    /// <summary>
    /// The stats its creator had when it was created (<see cref="Data.Doodad.StatsCopiedFromSource"/>): what it deals with
    /// its source's attack is dealt with them, whatever became of the source's own. None otherwise.
    /// </summary>
    public override ActorStats? Stats => _stats;

    private ActorStats? _stats;

    /// <summary>
    /// Whether it stands in as what its creator is, a unit or a structure (decided): one that can be attacked with the
    /// stats it copied from it (<see cref="Data.Doodad.CanBeAttacked"/>). Then it is attacked, hurt, found, pushed and
    /// in the way as one, with its creator's attributes and faction, and its player sees with it; but it isn't that
    /// unit (its blueprint is its own), nor an actor: it has no action, abilities or place in the initiative order.
    /// </summary>
    public bool StandsIn => _vitals is not null;

    /// <summary>It stands in as its creator from now on (as it is created).</summary>
    public event Action<Doodad> StoodIn = delegate { };

    /// <inheritdoc/>
    public override Vitals? Vitals => _vitals;

    private Vitals? _vitals;

    /// <inheritdoc/>
    public override bool CountsAsUnit => _countsAsUnit;

    private bool _countsAsUnit;

    /// <inheritdoc/>
    public override bool CountsAsStructure => _countsAsStructure;

    private bool _countsAsStructure;

    /// <inheritdoc/>
    public override FactionId? OriginalFaction => _originalFaction;

    private FactionId? _originalFaction;

    private void StandInAs(Entity creator, Vitals ofCreator)
    {
        _vitals = new Vitals(this, ofCreator.Attributes);
        _originalFaction = creator.OriginalFaction;
        _countsAsUnit = creator.CountsAsUnit;
        _countsAsStructure = creator.CountsAsStructure;
        StoodIn(this);
    }

    /// <inheritdoc/>
    /// <remarks>Its own player too when it stands in as a unit or structure, which it would see with.</remarks>
    public override bool GivesVisionTo(Player player)
        => (StandsIn && Player.Equals(player)) || base.GivesVisionTo(player);

    /// <summary>
    /// The middle of the footprint of the entity it was created on, in tiles from its own first one: between tiles where
    /// that entity's size is even and its own odd, or the other way round. None for one created on a tile, or once it
    /// moved. Only for showing it there: the tiles it covers are whole.
    /// </summary>
    public (float X, float Y)? OffsetToMiddleOfCreatedOn { get; private set; }

    /// <summary>Puts a new doodad around the position, on the level given, as created by the effect chain.</summary>
    public void CreateAround(Vector2Int centre, bool isOnHighGround, Vector2Int mapSize, EffectChain? createdBy)
    {
        _centre = centre;
        _mapSize = mapSize;
        IsPointOnHighGround = isOnHighGround;
        CreatedBy = createdBy;
        var creator = createdBy?.Last.InitiatorEntity;
        _baseSize = SizeOf(Blueprint, creator);
        if (Blueprint.StatsCopiedFromSource)
            _stats = creator?.Stats?.Copy();
        if (Blueprint.CanBeAttacked && _stats is not null && creator?.Vitals is { } vitals)
            StandInAs(creator, vitals);
        UpdateArea();
        if (createdBy?.Last.FoundTargets is { } targets && targets.OfType<Tile>().Any() is false
                                                        && targets.OfType<Entity>().FirstOrDefault() is { } on)
            OffsetToMiddleOfCreatedOn = (on.PrimaryPosition.X + (on.Size.X - 1) / 2f - PrimaryPosition.X,
                on.PrimaryPosition.Y + (on.Size.Y - 1) / 2f - PrimaryPosition.Y);
    }

    /// <inheritdoc/>
    public override bool OccupiesSpace => Blueprint.OccupiesSpace;

    /// <summary>
    /// A doodad doesn't act: durations counted in actions on it count those of the closest actor in the chain that
    /// created it, from its creator backwards (e.g. a flame its cargo created: the cargo's Pyre).
    /// </summary>
    public override Entity ActionsCountedFor => (Entity?)ActorBehind ?? this;

    /// <inheritdoc/>
    public override Actor? ActorBehind => CreatedBy?.ClosestActorOrNull;

    /// <summary>Only allies pass through a doodad that occupies space; any other one blocks nobody.</summary>
    public override bool CanBeMovedThroughAt(MultipurposePathfinding.Point point, MultipurposePathfinding.Team forTeam)
        => OccupiesSpace is false || Player.Team.IsAllyTo(forTeam);

    /// <summary>
    /// A unit passing units passes a doodad that occupies space like a unit, whatever its team, unless the doodad acts
    /// as a structure (it stands for one, <see cref="Entity.AimedAt"/>).
    /// </summary>
    public override bool CanBeMovedThroughAt(MultipurposePathfinding.Point point, MultipurposePathfinding.Team forTeam,
        MultipurposePathfinding.Passage passage)
        => (passage.ThroughUnits && AimedAt.CountsAsStructure is false) || CanBeMovedThroughAt(point, forTeam);

    /// <inheritdoc/>
    /// <remarks>Its area moves with it, around its centre.</remarks>
    public override void MoveAlong(IReadOnlyList<Tile> tiles)
    {
        if (tiles.Count == 0)
            return;

        var last = tiles[^1];
        _centre = last.Position + (_centre - PrimaryPosition);
        IsPointOnHighGround = last.IsHighGroundTile;
        OffsetToMiddleOfCreatedOn = null;
        UpdateArea(isMoving: true);
    }

    /// <summary>
    /// How large a doodad is as its creator creates it: as its blueprint says, or as large as the creator
    /// (<see cref="Data.Doodad.SizeCopiedFromSource"/>).
    /// </summary>
    public static Vector2Int SizeOf(Data.Doodad blueprint, Entity? creator)
        => blueprint.SizeCopiedFromSource && creator is not null ? creator.Size : Vector2Int.One * blueprint.Size;

    /// <summary>The positions on the map a square doodad of the size covers, with the given one in its centre.</summary>
    public static Area AreaAround(Vector2Int centre, int size, Vector2Int mapSize)
        => AreaAround(centre, Vector2Int.One * size, mapSize);

    /// <summary>The positions on the map a doodad of the size covers, with the given one in its centre.</summary>
    public static Area AreaAround(Vector2Int centre, Vector2Int size, Vector2Int mapSize)
    {
        var startX = Math.Max(centre.X - size.X / 2, 0);
        var startY = Math.Max(centre.Y - size.Y / 2, 0);
        var endX = Math.Min(centre.X - size.X / 2 + size.X, mapSize.X);
        var endY = Math.Min(centre.Y - size.Y / 2 + size.Y, mapSize.Y);
        return new Area(startX, startY, endX - startX, endY - startY);
    }

    /// <summary>
    /// Changes its size around its centre (never below 1), as far as the map goes: for good, or until
    /// <see cref="Restore"/>.
    /// </summary>
    public void Apply(SizeModification modification, bool applyToBaseValue)
    {
        if (applyToBaseValue)
            _baseSize = Modified([modification]);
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
        var area = AreaAround(_centre, Modified(_sizeModifications), _mapSize);
        PrimaryPosition = area.Start;
        Size = area.Size;

        if (isMoving is false && Lifecycle.IsCompleted && area.Equals(previous) is false)
            Resized(this, previous);
    }

    /// <summary>Its base size with the changes applied to both its sides, never below 1.</summary>
    private Vector2Int Modified(IList<SizeModification> modifications) => new(
        Math.Max(Stat.ModifiedMax(_baseSize.X, modifications), 1), Math.Max(Stat.ModifiedMax(_baseSize.Y, modifications), 1));

    /// <summary>
    /// Whether two doodads can be created on one tile (decided). Of different types: always. Of the same type: never when
    /// only one of it can exist there (<see cref="Data.Doodad.OnlyOneCanExist"/>); otherwise two teams' always, and two of
    /// one team when it stacks (<see cref="Data.Doodad.AlliesCanStack"/>).
    /// </summary>
    /// <param name="areAllied">Whether they are of the same team.</param>
    public static bool CanShareTile(Data.Doodad one, Data.Doodad other, bool areAllied)
        => one.Id.Equals(other.Id) is false
           || (one.OnlyOneCanExist is false && (areAllied is false || one.AlliesCanStack));

    /// <summary>
    /// As the actor it stands for when aimed at, judged as that actor, or as itself when it stands in as a unit or
    /// structure; otherwise not at all.
    /// </summary>
    public override ValidationResult CanBeTargetedBy(Entity source, bool allowSameTeamCombat)
        => AimedAt is Actor actor
            ? actor.CanBeTargetedBy(source, allowSameTeamCombat)
            : StandsIn
                ? base.CanBeTargetedBy(source, allowSameTeamCombat)
                : CannotBeTargeted;

    public static ValidationResult CannotBeTargeted => ValidationResult.Invalid("This cannot be targeted.");
}
