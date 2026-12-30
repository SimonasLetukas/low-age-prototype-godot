using System;
using System.Collections.Generic;
using System.Linq;
using LowAgeCommon;
using LowAgeCommon.Extensions;
using MultipurposePathfinding;

namespace LowAgeCore;

/// <summary>
/// The tiles of one game: a ground tile per position plus high-ground tiles on top of structures that provide high
/// ground, with terrain queries, dilation and vision (which tiles each player has revealed).
/// </summary>
public class TileGrid
{
    public event Action<Tile> TileAdded = delegate { };
    public event Action<Tile> TileRemoved = delegate { };

    public Vector2Int Size { get; }
    public ICollection<Tile> RevealedTilesByAllPlayers => _revealedTilesByAllPlayers;

    private readonly IList<Data.Tile> _blueprints;

    /// <summary>The tiles by <see cref="IndexOf"/>: the ground's, then the high ground's.</summary>
    private readonly Tile?[] _tiles;
    private readonly HashSet<Tile> _revealedTilesByAllPlayers = [];

    /// <summary>
    /// What is seen with line of sight from where, as worked out since the tiles last changed: most entities see from
    /// where they did before.
    /// </summary>
    private Views _views = new();

    public TileGrid(Vector2Int size, IList<Data.Tile> blueprints)
    {
        Size = size;
        _blueprints = blueprints;
        _tiles = new Tile?[2 * size.X * size.Y];
    }

    public Data.Tile GetBlueprint(TileId of) => _blueprints.Single(x => x.Id.Equals(of));

    public Tile AddGroundTile(Vector2Int position, TileId blueprint)
    {
        var tile = new Tile(GetBlueprint(blueprint), position, false, this);
        Set(position, false, tile);
        return tile;
    }

    /// <summary>
    /// Assigns a ground tile its pathfinding point.
    /// </summary>
    public void SetPoint(Point point) => GetTile(point.Position, false)!.Point = point;

    /// <summary>
    /// High ground provided at a position: the existing high-ground tile, or a new one without a point yet.
    /// </summary>
    public (Tile Tile, bool Created) EnsureHighGroundTile(Vector2Int position)
    {
        var tile = GetTile(position, true);
        if (tile is not null)
            return (tile, false);

        tile = new Tile(GetBlueprint(TileId.HighGround), position, true, this) { TargetType = TargetType.None };
        Set(position, true, tile);
        return (tile, true);
    }

    /// <summary>
    /// A high-ground pathfinding point was created: its tile gets the point (and is created if missing).
    /// </summary>
    public void OnHighGroundPointCreated(Point point) => EnsureHighGroundTile(point.Position).Tile.Point = point;

    public void OnHighGroundPointRemoved(Point point)
    {
        if (GetTile(point.Position, true) is not { } tile)
            return;

        _tiles[IndexOf(point.Position, true)] = null;
        _views = new Views();
        TileRemoved(tile);
    }

    public Tile? GetTile(Vector2Int at, bool isHighGround) => at.IsInBoundsOf(Size)
        ? _tiles[IndexOf(at, isHighGround)]
        : null;

    private int IndexOf(Vector2Int at, bool isHighGround)
        => (isHighGround ? Size.X * Size.Y : 0) + at.X * Size.Y + at.Y;

    public Tile? GetTile(Point point) => GetTile(point.Position, point.IsHighGround);

    public Tile? GetHighestTile(Vector2Int at) => GetTile(at, true) ?? GetTile(at, false);

    public IList<Tile?> GetHighestTiles(IList<Vector2Int> at) => at.Select(GetHighestTile).ToList();

    /// <summary>The tile the entity's primary position is on, on its level.</summary>
    public Tile? GetTileOf(Entity entity) => GetTile(entity.PrimaryPosition, entity.IsPointOnHighGround);

    /// <summary>
    /// The tiles an entity occupies. A unit, or what stands in as one and occupies space: the tile of its primary
    /// position (on high ground if its point is), and the highest tile at each of its other positions, like its
    /// footprint in the pathfinding (so a larger unit on the low ground may stand partly on an ascendable high ground).
    /// Any other entity: those of its level (a structure's on the ground; a doodad's on its level, which it covers
    /// without occupying them unless it occupies space).
    /// </summary>
    /// <param name="entity">The entity.</param>
    /// <param name="highGroundLeavingAt">Positions whose high ground is about to leave (it doesn't count).</param>
    public IList<Tile> GetOccupiedTiles(Entity entity, ICollection<Vector2Int>? highGroundLeavingAt = null)
    {
        if (entity is not { CountsAsUnit: true, OccupiesSpace: true })
            return GetTiles(entity.OccupyingPositions
                    .Where(position => entity.IsPointOnHighGround is false
                                       || highGroundLeavingAt?.Contains(position) is not true)
                    .ToList(), entity.IsPointOnHighGround)
                .OfType<Tile>().ToList();

        return entity.OccupyingPositions
            .Select(position => position.Equals(entity.PrimaryPosition)
                ? GetTile(position, entity.IsPointOnHighGround)
                : highGroundLeavingAt?.Contains(position) is true
                    ? GetTile(position, false)
                    : GetHighestTile(position))
            .OfType<Tile>()
            .ToList();
    }

    private IReadOnlyDictionary<(MaskId, Team), HashSet<Vector2Int>> _masks =
        new Dictionary<(MaskId, Team), HashSet<Vector2Int>>();

    /// <summary>The positions each team has each mask on, as decided by <see cref="Masks"/>.</summary>
    internal void SetMasks(IReadOnlyDictionary<(MaskId, Team), HashSet<Vector2Int>> masks) => _masks = masks;

    /// <summary>The positions the team has the mask on (its own and its allies').</summary>
    public IReadOnlySet<Vector2Int> MaskedPositions(MaskId mask, Team team)
        => _masks.TryGetValue((mask, team), out var positions) ? positions : new HashSet<Vector2Int>();

    public bool HasMask(MaskId mask, Team team, Vector2Int at)
        => _masks.TryGetValue((mask, team), out var positions) && positions.Contains(at);

    /// <summary>
    /// The entities on the tile: those occupying it at its level and, for a high-ground tile, the one providing it
    /// (standing on the ground there).
    /// </summary>
    public IEnumerable<Entity> EntitiesOn(Tile tile)
    {
        var occupants = tile.GetOccupants();
        if (tile.IsHighGroundTile is false || GetTile(tile.Position, false) is not { } ground)
            return occupants;

        return occupants.Concat(ground.GetOccupants().Where(entity => entity.Behaviours.OfType<HighGroundProvider>()
            .Any(provider => provider.LevelByPosition.ContainsKey(tile.Position))));
    }

    /// <summary>
    /// The entity occupies its tiles (those it does not occupy yet).
    /// </summary>
    /// <returns>The tiles it newly occupies.</returns>
    public IList<Tile> AddOccupation(Entity entity, ICollection<Vector2Int>? highGroundLeavingAt = null)
    {
        var added = new List<Tile>();
        var occupied = GetOccupiedTiles(entity, highGroundLeavingAt);
        foreach (var tile in occupied)
        {
            if (tile.IsOccupied(entity))
                continue;

            tile.AddOccupant(entity);
            added.Add(tile);
        }

        entity.IsOnHighGround = occupied.Any(tile => tile.IsHighGroundTile);
        return added;
    }

    /// <summary>
    /// The entity leaves its tiles.
    /// </summary>
    /// <returns>The tiles it occupied.</returns>
    public IList<Tile> RemoveOccupation(Entity entity)
    {
        var tiles = GetOccupiedTiles(entity);
        foreach (var tile in tiles)
            tile.RemoveOccupant(entity);

        return tiles;
    }

    /// <summary>The doodad covers its tiles (those it does not cover yet).</summary>
    /// <returns>The tiles it newly covers.</returns>
    public IList<Tile> AddDoodad(Doodad doodad)
    {
        var covered = GetOccupiedTiles(doodad);
        var added = covered.Where(tile => tile.Doodads.Contains(doodad) is false).ToList();
        foreach (var tile in added)
            tile.AddDoodad(doodad);

        doodad.IsOnHighGround = covered.Any(tile => tile.IsHighGroundTile);
        return added;
    }

    /// <summary>The doodad covers its tiles now, and no longer those of its previous area.</summary>
    /// <returns>The tiles it no longer covers.</returns>
    public IList<Tile> UpdateDoodad(Doodad doodad, Area previous)
    {
        var covered = GetOccupiedTiles(doodad);
        var left = GetTiles(previous.ToList(), doodad.IsPointOnHighGround).OfType<Tile>()
            .Where(tile => covered.Contains(tile) is false).ToList();
        foreach (var tile in left)
            tile.RemoveDoodad(doodad);

        AddDoodad(doodad);
        return left;
    }

    /// <summary>The doodad no longer covers its tiles.</summary>
    /// <returns>The tiles it covered.</returns>
    public IList<Tile> RemoveDoodad(Doodad doodad)
    {
        var tiles = GetOccupiedTiles(doodad);
        foreach (var tile in tiles)
            tile.RemoveDoodad(doodad);

        return tiles;
    }

    public IList<Tile?> GetTiles(IList<Vector2Int> at, bool isHighGround)
        => at.Select(p => GetTile(p, isHighGround)).ToList();

    /// <summary>
    /// Terrain at a position; outside the map (or without a tile) it counts as mountains.
    /// </summary>
    public Terrain GetTerrain(Vector2Int at, bool isHighGround = false) => (at.IsInBoundsOf(Size)
        ? GetTile(at, isHighGround)?.Terrain
        : Terrain.Mountains) ?? Terrain.Mountains;

    /// <summary>
    /// The tiles an entity of the size covers with its primary position on the tile (on the tile's level, or the highest
    /// tile when that level has no tile there), in a fixed order.
    /// </summary>
    public IReadOnlyList<Tile> GetFootprint(Tile tile, Vector2Int size) => IterateVector2Int.Positions(size)
        .Select(offset => tile.Position + offset)
        .Where(position => position.IsInBoundsOf(Size))
        .Select(position => GetTile(position, tile.IsHighGroundTile) ?? GetHighestTile(position))
        .WhereNotNull()
        .ToList();

    /// <summary>
    /// Tiles covered by squares of the given size starting at the points (on the points' level, or the highest tile
    /// when that level has no tile there).
    /// </summary>
    public IEnumerable<Tile> GetDilated(IEnumerable<Point> points, int size)
    {
        var tileSearchSet = new HashSet<(Vector2Int, bool)>();
        foreach (var point in points)
        {
            foreach (var offset in IterateVector2Int.Positions(Vector2Int.One * size))
            {
                var resultingCoordinates = point.Position + offset;

                if (resultingCoordinates.IsInBoundsOf(Size))
                    tileSearchSet.Add((resultingCoordinates, point.IsHighGround));
            }
        }

        return tileSearchSet
            .Select(x => GetTile(x.Item1, x.Item2) ?? GetHighestTile(x.Item1))
            .WhereNotNull();
    }

    /// <summary>
    /// Reveals the ground tiles within the vision range of the sources to the player: a circle, or with line of
    /// sight, shadow casting where mountains, missing tiles and high ground block the view (high ground only for a
    /// source on the ground: from high ground, the view goes over it, any unit's there, an enemy's too). A high-ground
    /// tile is seen with the ground below it, so who stands on a remembered structure is seen only while its ground is
    /// (decided).
    /// </summary>
    /// <param name="onRevealed">Called right after each tile was revealed to the player, before the next one (e.g.
    /// to reveal the tile's occupants in a view), and for the high-ground tile above it, seen with it.</param>
    public void AddVision(IEnumerable<VisionSource> sources, int visionRange, Player player,
        bool useLineOfSight, Action<Tile>? onRevealed = null)
    {
        var revealedTiles = GetRevealedTiles(sources, visionRange, useLineOfSight);
        foreach (var revealedTile in revealedTiles)
        {
            revealedTile.AddVisibleTo(player);
            _revealedTilesByAllPlayers.Add(revealedTile);
            NotifyWithTileAbove(revealedTile, onRevealed);
        }
    }

    /// <summary>
    /// Hides every revealed tile from all players.
    /// </summary>
    /// <param name="onCleared">Called right after each tile was hidden, before the next one, and for the high-ground
    /// tile above it, hidden with it.</param>
    public void ClearVision(Action<Tile>? onCleared = null)
    {
        foreach (var tile in _revealedTilesByAllPlayers)
        {
            tile.ClearVisibleToPlayers();
            NotifyWithTileAbove(tile, onCleared);
        }
        _revealedTilesByAllPlayers.Clear();
    }

    private void NotifyWithTileAbove(Tile groundTile, Action<Tile>? notify)
    {
        if (notify is null)
            return;

        notify(groundTile);
        if (GetTile(groundTile.Position, true) is { } above)
            notify(above);
    }

    private IEnumerable<Tile> GetRevealedTiles(IEnumerable<VisionSource> sources, int visionRange,
        bool useLineOfSight)
    {
        var revealedTiles = new HashSet<Tile>();

        if (useLineOfSight is false)
        {
            foreach (var source in sources)
            {
                var foundTiles = new Circle(visionRange)
                    .ToPositions(source.Position, Size)
                    .Select(p => GetTile(p, false))
                    .WhereNotNull();

                foreach (var tile in foundTiles)
                    revealedTiles.Add(tile);
            }

            return revealedTiles;
        }

        // The views of one source are of different positions already
        var views = sources.Select(source => GetView(source, visionRange)).ToList();
        if (views.Count == 1)
            return views[0].Select(position => GetTile(position, false)).WhereNotNull();

        foreach (var view in views)
        foreach (var position in view)
            if (GetTile(position, false) is { } tile)
                revealedTiles.Add(tile);

        return revealedTiles;
    }

    /// <summary>The positions seen with line of sight from the source (see <see cref="AddVision"/>).</summary>
    private IReadOnlyList<Vector2Int> GetView(VisionSource source, int visionRange)
    {
        return _views.GetOrAdd((source, visionRange), _ => WorkOutView(source, visionRange));
    }

    private List<Vector2Int> WorkOutView(VisionSource source, int visionRange)
    {
        var size = new Vector2Int(visionRange + 1, visionRange + 1);
        var grid = new ShadowCastGrid(source.Position, size, (x, y) =>
            GetHighestTile(new Vector2Int(x, y)) is not { } tile
            || tile.Terrain.Equals(Terrain.Mountains)
            || (tile.IsHighGroundTile && source.OnHighGround is false));
        ShadowCast.ComputeVisibility(grid, size, visionRange + MovementRules.SearchIncrement);
        return grid.GetLitPositions().Distinct().ToList();
    }

    /// <summary>
    /// The views of one ground, which stay right as long as it does: when it changes, the grid starts new ones. So copies of
    /// a game share them (also at the same time) until the ground changes in one.
    /// </summary>
    private sealed class Views : System.Collections.Concurrent.ConcurrentDictionary<(VisionSource From, int Range),
        IReadOnlyList<Vector2Int>>, LowAgeCommon.Copying.ICopiesItself
    {
        public object CopyItself(LowAgeCommon.Copying.ObjectCopier copier) => this;
    }

    private void Set(Vector2Int position, bool isHighGround, Tile tile)
    {
        _tiles[IndexOf(position, isHighGround)] = tile;
        _views = new Views();
        TileAdded(tile);
    }
}
