using LowAgeCommon;

namespace LowAgeCore;

/// <summary>
/// Scenery an effect created on the map (e.g. a puddle). It covers low ground tiles without occupying them
/// (<see cref="Tile.GetDoodads"/>), so it blocks no moving, standing, placing or targeting. No actor: it has no stats,
/// doesn't act and can't be targeted by attacks or abilities. What it does to the entities on it, see
/// <see cref="Collisions"/>.
/// </summary>
public class Doodad : Entity, IClassFromBlueprint<Data.Doodad>
{
    /// <summary>It covers another area than the given one it covered before.</summary>
    public event Action<Doodad, Area> Resized = delegate { };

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

    /// <summary>Puts a new doodad around the position, as created by the effect chain.</summary>
    public void CreateAround(Vector2Int centre, Vector2Int mapSize, EffectChain? createdBy)
    {
        _centre = centre;
        _mapSize = mapSize;
        CreatedBy = createdBy;
        UpdateArea();
    }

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

    /// <summary>
    /// The area it will cover once what it waits for happens (the size changes of the buff a <see cref="Wait"/> on it
    /// applies next); none when it stays as it is.
    /// </summary>
    public Area? GetUpcomingArea(Data.Blueprint content)
    {
        var changes = Behaviours.OfType<Wait>()
            .Select(wait => content.Behaviours.FirstOrDefault(next => next.Id.Equals(wait.Blueprint.NextBehaviour)))
            .OfType<Data.Buff>()
            .SelectMany(next => next.InitialModifications)
            .OfType<SizeModification>()
            .ToList();
        var area = AreaOf(Stat.ModifiedMax(CurrentSize, changes));
        return area.Equals(new Area(PrimaryPosition, Size)) ? null : area;
    }

    private int CurrentSize => Stat.ModifiedMax(_baseSize, _sizeModifications);

    private Area AreaOf(int size) => AreaAround(_centre, Math.Max(size, 1), _mapSize);

    private void UpdateArea()
    {
        if (Lifecycle.IsBeingDestroyed)
            return;

        var previous = new Area(PrimaryPosition, Size);
        var area = AreaOf(CurrentSize);
        PrimaryPosition = area.Start;
        Size = area.Size;

        if (Lifecycle.IsCompleted && area.Equals(previous) is false)
            Resized(this, previous);
    }

    /// <summary>
    /// Whether doodads of two players can be created on one tile: not when either must be the only one there, and those
    /// of allies (or one player) only when both allow it.
    /// </summary>
    public static bool CanShareTile(Data.Doodad one, Data.Doodad other, bool areAllied)
        => one.OnlyOneCanExist is false && other.OnlyOneCanExist is false
                                        && (areAllied is false || (one.AlliesCanStack && other.AlliesCanStack));

    /// <inheritdoc/>
    public override ValidationResult CanBeTargetedBy(Entity source, bool allowSameTeamCombat) => CannotBeTargeted;

    public static ValidationResult CannotBeTargeted => ValidationResult.Invalid("This cannot be targeted.");
}
