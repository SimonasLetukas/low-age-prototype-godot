using System;
using System.Collections.Generic;
using System.Linq;
using LowAgeCommon;
using MultipurposePathfinding;

namespace LowAgeCore;

/// <summary>
/// A map tile: ground (one per position) or high ground (on top of a structure that provides it). Knows its
/// pathfinding point, how it can be targeted, which entities occupy it and which players see it.
/// </summary>
public class Tile : IClassFromBlueprint<Data.Tile>, IEquatable<Tile>, ITarget
{
    public Data.Tile Blueprint { get; }
    public Vector2Int Position { get; }
    public bool IsHighGroundTile { get; }
    public Terrain Terrain => Blueprint.Terrain;
    public TargetType TargetType { get; set; }

    /// <summary>
    /// Pathfinding point; a high-ground tile created for a structure that is still initialising its high ground has
    /// none yet.
    /// </summary>
    public Point Point { get; set; } = null!;

    public ISet<Ability> TargetedBy { get; } = new HashSet<Ability>();

    private readonly TileGrid _grid;
    private readonly List<Entity> _occupants = [];
    private readonly List<Doodad> _doodads = [];
    private readonly List<Player> _visibleTo = [];

    public Tile(Data.Tile blueprint, Vector2Int position, bool isHighGroundTile, TileGrid grid)
    {
        Blueprint = blueprint;
        Position = position;
        IsHighGroundTile = isHighGroundTile;
        _grid = grid;
    }

    /// <summary>
    /// Occupants that are not being destroyed.
    /// </summary>
    public IEnumerable<Entity> GetOccupants() => _occupants.Where(o => o.Lifecycle.IsBeingDestroyed is false);

    public Entity? GetFirstOccupantOrNull()
    {
        var occupant = _occupants.FirstOrDefault();
        return occupant is null || occupant.Lifecycle.IsBeingDestroyed ? null : occupant;
    }

    public Entity? GetLastOccupantOrNull()
    {
        var occupant = _occupants.LastOrDefault();
        return occupant is null || occupant.Lifecycle.IsBeingDestroyed ? null : occupant;
    }

    /// <summary>
    /// Occupied when the first occupant is not being destroyed; then by any (or the given) occupant, including
    /// ones being destroyed.
    /// </summary>
    public bool IsOccupied(Entity? by = null)
    {
        if (GetFirstOccupantOrNull() is null)
            return false;

        return by is null || _occupants.Contains(by);
    }

    public bool IsOccupiedBy<TEntity>() where TEntity : Entity
    {
        if (GetFirstOccupantOrNull() is null)
            return false;

        return _occupants.Any(o => o is TEntity);
    }

    /// <summary>
    /// As <see cref="IsOccupied"/>, by a unit or what the rules take as one (standing in as one, or for one when aimed at).
    /// </summary>
    public bool IsOccupiedByUnit() => IsOccupied() && _occupants.Any(occupant => occupant.AimedAt.CountsAsUnit);

    /// <summary>
    /// The doodads covering the tile that are not being destroyed. They are no occupants: the tile is as free as
    /// without them.
    /// </summary>
    public IEnumerable<Doodad> GetDoodads() => _doodads.Where(d => d.Lifecycle.IsBeingDestroyed is false);

    /// <summary>All doodads covering the tile, including ones being destroyed.</summary>
    public IReadOnlyList<Doodad> Doodads => _doodads;

    public void AddDoodad(Doodad doodad) => _doodads.Add(doodad);

    public void RemoveDoodad(Doodad doodad) => _doodads.Remove(doodad);

    /// <summary>The reservation holding the tile for an entity coming there, if any.</summary>
    public Reservation? Reservation { get; set; }

    /// <summary>Whether the team has the mask here (see <see cref="Masks"/>), at any height.</summary>
    public bool HasMask(MaskId mask, Team team) => _grid.HasMask(mask, team, Position);

    /// <summary>All occupants, including ones being destroyed.</summary>
    public IReadOnlyList<Entity> Occupants => _occupants;

    public void AddOccupant(Entity entity) => _occupants.Add(entity);

    public void RemoveOccupant(Entity entity) => _occupants.Remove(entity);

    /// <summary>
    /// A high-ground tile is visible when the ground tile below it is.
    /// </summary>
    // ReSharper disable once ConditionalAccessQualifierIsNonNullableAccordingToAPIContract
    public bool IsVisibleTo(Player player) => Point?.IsHighGround ?? false // Point is missing while loading a save
        ? _grid.GetTile(Position, false)?.IsVisibleTo(player) ?? false
        : _visibleTo.Contains(player);

    public void AddVisibleTo(Player player) => _visibleTo.Add(player);

    /// <summary>The players who see the tile (for a high-ground tile: those who see the ground below).</summary>
    public IEnumerable<Player> PlayersSeeing => Point?.IsHighGround ?? false
        ? _grid.GetTile(Position, false)?.PlayersSeeing ?? []
        : _visibleTo;

    public void ClearVisibleToPlayers() => _visibleTo.Clear();

    public bool Equals(Tile? other)
    {
        if (other is null) return false;
        if (ReferenceEquals(this, other)) return true;
        return Point.Id.Equals(other.Point.Id);
    }

    public override bool Equals(object? obj) => obj is Tile other && Equals(other);

    public override int GetHashCode() => HashCode.Combine(Position, Terrain);

    public override string ToString() => $"{Terrain.ToDisplayValue()} tile '{Point.Id}' at {Position}";
}
