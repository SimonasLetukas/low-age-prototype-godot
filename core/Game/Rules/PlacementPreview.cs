using LowAgeCommon;

namespace LowAgeCore;

/// <summary>
/// An entity the local player is about to build with a build ability, following the cursor: where it would stand,
/// its rotation and whether it can be placed there (inside the ability's placement area, unless it can go anywhere).
/// Confirmed or cancelled through <see cref="LocalPlayer"/>.
/// </summary>
public sealed class PlacementPreview
{
    public Build Ability { get; }
    public Entity Entity { get; }

    /// <summary>Whether it can be placed where it stands (as last determined).</summary>
    public bool IsValid => Entity.Lifecycle.CanBePlaced;

    private readonly GameWorld _world;
    private readonly HashSet<Tile> _placementArea;

    internal PlacementPreview(Build ability, Entity entity, GameWorld world)
    {
        Ability = ability;
        Entity = entity;
        _world = world;
        _placementArea = ability.WholeMapIsTargeted
            ? []
            : ability.GetTargetTiles()?.ToHashSet() ?? ability.GetTargetPositions()
                .Select(position => world.RequiredMap.Grid.GetTile(position, false))
                .OfType<Tile>()
                .ToHashSet();
    }

    /// <summary>
    /// The tiles of the ability's placement area: the ground tiles of its positions, or for an attack's reach the tiles
    /// it reaches at their levels (none when it can go anywhere).
    /// </summary>
    public IReadOnlyCollection<Tile> PlacementArea => _placementArea;

    /// <summary>The entity stands at the position: whether it can be placed there.</summary>
    public bool MoveTo(Vector2Int position)
    {
        Entity.PrimaryPosition = position;
        return DetermineValidity();
    }

    /// <summary>An actor turns clockwise.</summary>
    public void Rotate()
    {
        if (Entity is Actor actor)
            actor.RotateClockwise();
    }

    /// <summary>
    /// Whether it can be placed where it stands: on visible tiles inside the placement area, without units, as its
    /// buildables allow, and a unit where it can stand (<see cref="GameMap.CanStandWhereItIs"/>).
    /// </summary>
    public bool DetermineValidity() => Entity.DeterminePlacementValidity(
        _world.RequiredMap.Grid.GetHighestTiles(Entity.OccupyingPositions), _placementArea.Contains, true,
        _world.Resources, _world.Research, _world.Content, _world.RequiredMap.Grid.EntitiesOn,
        _world.RequiredMap.CanStandWhereItIs);
}
