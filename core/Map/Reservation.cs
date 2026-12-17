namespace LowAgeCore;

/// <summary>
/// Tiles held for an entity that will come there (e.g. a teleport at the end of the action phase): from
/// <see cref="Tile"/> on its level, <see cref="Size"/> × <see cref="Size"/> tiles. No unit can stop there; when
/// <see cref="Passable"/>, units of every team can move through. Made and released by the rules
/// (<see cref="GameMap.Reserve"/>, <see cref="GameMap.Release"/>), so it is the same on every peer.
/// </summary>
public sealed class Reservation
{
    /// <summary>The reservation's own id in the pathfinding (each peer's own, not shared).</summary>
    public Guid Id { get; } = Guid.NewGuid();

    /// <summary>The first (top-left) tile held, on the level held.</summary>
    public required Tile Tile { get; init; }

    public int Size { get; init; } = 1;

    /// <summary>The entity the tiles are held for.</summary>
    public required Entity For { get; init; }

    /// <summary>Whether units (of every team) can move through the held tiles.</summary>
    public bool Passable { get; init; } = true;

    /// <summary>What hovering a held tile shows (e.g. the entity coming there).</summary>
    public required Entity HoverTarget { get; init; }
}
