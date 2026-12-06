using System;
using Godot;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using Godot.Collections;
using LowAgeData.Domain.Common;
using LowAgeData.Domain.Tiles;
using LowAgeCommon;
using LowAgeCommon.Extensions;
using LowAgeData.Domain.Common.Shape;
using MultipurposePathfinding;

/// <summary>
/// Responsible for: <para />
/// - Keeping track of all tiles data <para />
/// - Handling all tile-map related visuals <para />
/// - Conversions between global and map positions
/// </summary>
public partial class Tiles : Node2D
{
    /// <summary>
    /// Wrapper of <see cref="Point"/>.
    /// </summary>
    public class TileInstance : IEquatable<TileInstance>, ITargetable
    {
        public Vector2Int Position { get; init; }
        public required TileId Blueprint { get; init; }
        public required Terrain Terrain { get; init; }
        public TargetType TargetType { get; set; }
        public Point Point { get; set; } = null!;
        public int YSpriteOffset { get; set; }
        public HashSet<IAbilityNode> TargetedBy { get; set; } = [];
        public Tiles Owner { get; init; } = null!;
        private List<EntityNode> Occupants { get; } = [];
        private List<Player> VisibleTo { get; } = [];

        public IEnumerable<EntityNode> GetOccupants()
        {
            foreach (var occupant in Occupants)
            {
                if (occupant.IsBeingDestroyed is false)
                    yield return occupant;
            }
        }

        public EntityNode? GetFirstOccupantOrNull()
        {
            var occupant = Occupants.FirstOrDefault();
            if (occupant == null)
                return null;
            if (occupant.IsBeingDestroyed)
                return null;
            return occupant;
        }
        
        public EntityNode? GetLastOccupantOrNull()
        {
            var occupant = Occupants.LastOrDefault();
            if (occupant == null)
                return null;
            if (occupant.IsBeingDestroyed)
                return null;
            return occupant;
        }
        
        public bool IsOccupied(EntityNode? by = null)
        {
            if (GetFirstOccupantOrNull() is null)
                return false;
            
            return by is null || Occupants.Contains(by);
        }

        public bool IsOccupiedBy<TEntity>() where TEntity : EntityNode
        {
            if (GetFirstOccupantOrNull() is null)
                return false;
            
            return Occupants.Any(o => o is TEntity);
        }
        
        public void AddOccupant(EntityNode entity)
        {
            Occupants.Add(entity);
            
            if (IsVisibleTo(Players.Instance.Current))
                entity.SetRevealed(true);
        }

        public void RemoveOccupant(EntityNode entity)
        {
            Occupants.Remove(entity);
            
            entity.SetRevealed(false);
        }

        // ReSharper disable once ConditionalAccessQualifierIsNonNullableAccordingToAPIContract
        public bool IsVisibleTo(Player player) => Point?.IsHighGround ?? false // Nullability check needed when loading save
            ? Owner.GetTile(Position, false)?.IsVisibleTo(player) ?? false 
            : VisibleTo.Contains(player);

        public void AddVisibleTo(Player player)
        {
            VisibleTo.Add(player);

            foreach (var occupant in GetOccupants())
            {
                if (IsVisibleTo(Players.Instance.Current))
                    occupant.SetRevealed(true);
            }
        }

        public void ClearVisibleToPlayers()
        {
            VisibleTo.Clear();

            foreach (var occupant in GetOccupants())
                occupant.SetRevealed(false);
        }

        public bool Equals(TileInstance? other)
        {
            if (other is null) return false;
            if (ReferenceEquals(this, other)) return true;
            return Point.Id.Equals(other.Point.Id);
        }

        public override bool Equals(object? obj)
        {
            if (obj is null) return false;
            if (ReferenceEquals(this, obj)) return true;
            if (obj.GetType() != GetType()) return false;
            return Equals((TileInstance)obj);
        }

        public override int GetHashCode() => HashCode.Combine(Position, Terrain);
        
        public override string ToString() => $"{Terrain.ToDisplayValue()} tile '{Point.Id}' at {Position}";
    }
    
    public event Action FinishedInitialInitializing = delegate { };
    public event Action FinishedPointInitialization = delegate { };
    
    public StructureFoundations StructureFoundations { get; private set; } = null!;
    public ElevatableTiles Elevatable { get; private set; } = null!;

    private readonly System.Collections.Generic.Dictionary<(Vector2Int, bool), TileInstance> _tiles = new();
    private readonly HashSet<TileInstance> _revealedTilesByAllPlayers = [];
    public ICollection<TileInstance> RevealedTilesByAllPlayers => _revealedTilesByAllPlayers;
    private readonly HashSet<Vector2I> _revealedFogPositionsByCurrentPlayer = [];
    private IList<Tile> _tilesBlueprint = null!;
    private Vector2Int _mapSize;
    private int _mountainsFillOffset;
    private TileMapLayer _grass = null!;
    private TileMapLayer _scraps = null!;
    private TileMapLayer _marsh = null!;
    private TileMapLayer _mountains = null!;
    private TileMapLayer _fog = null!;
    private bool _connectTerrain = Config.Instance.ConnectTerrain;

    private const int SourceId = 0;
    private const int TerrainSetIndex = 0;
    private const int TileMapGrassIndex = 10;
    private readonly Vector2I _tileMapGrassAtlasPosition = new(2, 0);
    private const int TileMapCelestiumIndex = 2;
    private readonly Vector2I _tileMapCelestiumAtlasPosition = new(12, 0);
    private const int TileMapScrapsIndex = 3;
    private readonly Vector2I _tileMapScrapsAtlasPosition = new(0, 18);
    private const int TileMapMarshIndex = 4;
    private readonly Vector2I _tileMapMarshAtlasPosition = new(0, 8);
    private const int TileMapMountainsIndex = 5;
    private readonly Vector2I _tileMapMountainsAtlasPosition = new(0, 13);
    private const int TileMapFogIndex = 13;
    private readonly Vector2I _tileMapFogAtlasPosition = new(8, 22);
    
    private readonly System.Collections.Generic.Dictionary<Terrain, int> _tileMapIndexesByTerrain = new()
    {
        { Terrain.Grass,     TileMapGrassIndex },
        { Terrain.Mountains, TileMapMountainsIndex },
        { Terrain.Marsh,     TileMapMarshIndex },
        { Terrain.Scraps,    TileMapScrapsIndex },
        { Terrain.Celestium, TileMapCelestiumIndex }
    };

    private const int InitializationChunk = 2000;
    private bool _dataInitialized = false;
    private List<(Vector2Int, TileId)> _tilesForDataInitialization = null!;
    private bool _mainVisualsInitialized = false;
    private List<(Vector2Int, TileId)> _tilesForMainVisualsInitialization = null!;
    private bool _outsideVisualsInitialized = false;
    private List<Vector2Int> _positionsForOutsideVisualsInitialization = null!;
    private bool _initialInitializationDone = false;
    private List<Point> _pointsForInitialization = null!;
    private bool _pointsStartedInitializing = false;
    private bool _pointsInitialized = false;
    private bool _initialized = true;
    private readonly Stopwatch _stopwatch = new();

    public override void _Ready()
    {
        ProcessMode = ProcessModeEnum.Always;
        
        _grass = GetNode<TileMapLayer>("Grass");
        _scraps = GetNode<TileMapLayer>("Scraps");
        _marsh = GetNode<TileMapLayer>("Marsh");
        _mountains = GetNode<TileMapLayer>("Stone");
        _fog = GetNode<TileMapLayer>("Fog");

        StructureFoundations = GetNode<StructureFoundations>($"{nameof(StructureFoundations)}");
        Elevatable = GetNode<ElevatableTiles>($"{nameof(ElevatableTiles)}");


        EventBus.Instance.PathfindingUpdating += OnPathfindingUpdating;
        EventBus.Instance.HighGroundPointCreated += OnHighGroundPointCreated;
        EventBus.Instance.HighGroundPointRemoved += OnHighGroundPointRemoved;
    }

    public override void _ExitTree()
    {
        base._ExitTree();
        
        EventBus.Instance.PathfindingUpdating -= OnPathfindingUpdating;
        EventBus.Instance.HighGroundPointCreated -= OnHighGroundPointCreated;
        EventBus.Instance.HighGroundPointRemoved -= OnHighGroundPointRemoved;
    }

    #region Initialization
    
    public void Initialize(Vector2 mapSize, ICollection<(Vector2Int, TileId)> tiles)
    {
        _tilesBlueprint = Data.Instance.Blueprint.Tiles;
        _mapSize = new Vector2Int((int)mapSize.X, (int)mapSize.Y);
        _mountainsFillOffset = (int)Mathf.Max(mapSize.X, mapSize.Y);
        Elevatable.Initialize(mapSize, this);
        ClearTilemaps();
        _tilesForDataInitialization = tiles.ToList();
        _tilesForMainVisualsInitialization = tiles.ToList();
        _positionsForOutsideVisualsInitialization = GetOutsideVisualPositions();
        
        _initialized = false;
    }

    public override void _Process(double delta)
    {
        base._Process(delta);
        if (_initialized)
            return;
        
        CheckInitialization();

        _stopwatch.Reset();
        _stopwatch.Start();

        while (Iterate.Allowed(_stopwatch.ElapsedMilliseconds))
        {
            if (_dataInitialized is false)
            {
                IterateDataInitialization();
                continue;
            }

            if (_mainVisualsInitialized is false)
            {
                IterateVisualInitialization();
                continue;
            }

            if (_outsideVisualsInitialized is false)
            {
                IterateOutsideVisualInitialization();
                continue;
            }

            if (_pointsInitialized is false && _pointsStartedInitializing)
            {
                IteratePointInitialization();
            }
        }
        
        _stopwatch.Stop();
    }

    private void CheckInitialization()
    {
        if (_pointsInitialized && _pointsStartedInitializing)
        {
            FinishedPointInitialization();
            _initialized = true;
            return;
        }

        if (_dataInitialized 
            && _mainVisualsInitialized 
            && _outsideVisualsInitialized
            && _initialInitializationDone is false)
        {
            FinishedInitialInitializing();
            _initialInitializationDone = true;
        }
    }

    private void IterateDataInitialization()
    {
        if (_tilesForDataInitialization.IsEmpty())
        {
            Log.Info(nameof(Tiles), nameof(IterateDataInitialization),
                $"{DateTimeOffset.UtcNow.ToUnixTimeMilliseconds()} completed.");
            _dataInitialized = true;
            return;
        }

        var (position, blueprintId) = _tilesForDataInitialization[0];
        _tilesForDataInitialization.RemoveAt(0);
        var tile = new TileInstance
        {
            Owner = this,
            Position = position,
            Blueprint = blueprintId,
            Terrain = GetBlueprint(blueprintId).Terrain,
        };
        _tiles[(position, false)] = tile;
    }

    private void IterateVisualInitialization()
    {
        if (_tilesForMainVisualsInitialization.IsEmpty())
        {
            Log.Info(nameof(Tiles), nameof(IterateVisualInitialization),
                $"{DateTimeOffset.UtcNow.ToUnixTimeMilliseconds()} completed.");
            _mainVisualsInitialized = true;
            return;
        }

        var (pos, _) = _tilesForMainVisualsInitialization[0];
        _tilesForMainVisualsInitialization.RemoveAt(0);

        var position = new Array<Vector2I>{ pos.ToGodotVector2I() };
        if (_connectTerrain)
            _grass.SetCellsTerrainConnect(position, TerrainSetIndex, TileMapGrassIndex, false);
        else
            _grass.SetCell(pos.ToGodotVector2I(), SourceId, _tileMapGrassAtlasPosition);
        
        SetCells(position, GetTerrain(pos));
        Elevatable.SetMapWideTargetTiles(pos.ToGodotVector2I());
        
        SetFogCells(position, true);
    }
    
    private List<Vector2Int> GetOutsideVisualPositions()
    {
        var positions = new List<Vector2Int>();
        for (var y = _mountainsFillOffset * -1; y < _mapSize.Y + _mountainsFillOffset; y++) 
        for (var x = _mountainsFillOffset * -1; x < _mapSize.X + _mountainsFillOffset; x++) 
            if (x < 0 || x >= _mapSize.X || y < 0 || y >= _mapSize.Y)
                positions.Add(new Vector2Int(x, y));

        return positions;
    }
    
    private void IterateOutsideVisualInitialization()
    {
        if (_positionsForOutsideVisualsInitialization.IsEmpty())
        {
            Log.Info(nameof(Tiles), nameof(IterateOutsideVisualInitialization),
                $"{DateTimeOffset.UtcNow.ToUnixTimeMilliseconds()} completed.");
            _outsideVisualsInitialized = true;
            return;
        }
        
        var positions = _positionsForOutsideVisualsInitialization.Take(InitializationChunk)
            .Select(x => x.ToGodotVector2I())
            .ToGodotArray();
        
        _positionsForOutsideVisualsInitialization.RemoveRange(0, InitializationChunk);

        if (_connectTerrain)
        {
            _mountains.SetCellsTerrainConnect(
                positions, 
                TerrainSetIndex, TileMapMountainsIndex);
        }
        else
        {
            foreach (var position in positions)
            {
                _mountains.SetCell(position, SourceId, _tileMapMountainsAtlasPosition);
            }
        }
        
        SetFogCells(positions, true);
    }
    
    public void AddPoints(IEnumerable<Point> points)
    {
        _pointsForInitialization = points.ToList();
        _pointsStartedInitializing = true;
    }
    
    private void IteratePointInitialization()
    {
        if (_pointsForInitialization.IsEmpty())
        {
            Log.Info(nameof(Tiles), nameof(IteratePointInitialization),
                $"{DateTimeOffset.UtcNow.ToUnixTimeMilliseconds()} completed.");
            _pointsInitialized = true;
            return;
        }

        var point = _pointsForInitialization[0];
        _pointsForInitialization.RemoveAt(0);
        
        var tile = GetTile(point.Position, false);
        tile!.Point = point;
    }

    #endregion Initialization

    public Vector2Int GetMapPositionFromGlobalPosition(Vector2 globalPosition)
    {
        var localPosition = ToLocal(globalPosition);
        return _grass.LocalToMap(localPosition).ToVector2();
    }

    public Vector2 GetGlobalPositionFromMapPosition(Vector2Int mapPosition) 
    {
        var adjustedMapPosition = mapPosition.ToGodotVector2I();
        var localPosition = _grass.MapToLocal(adjustedMapPosition);
        return _grass.ToGlobal(localPosition);
    }

    public IEnumerable<Vector2> GetGlobalPositionsFromTiles(IEnumerable<TileInstance> tiles) => tiles
        .Select(x => GetGlobalPositionFromMapPosition(x.Position) + Vector2.Up * 
            (x.YSpriteOffset > 0 && ClientState.Instance.Flattened 
                ? Constants.FlattenedHighGroundHeight 
                : x.YSpriteOffset));

    public Terrain GetTerrain(TileInstance? tile) => tile is null 
        ? Terrain.Mountains 
        : GetTerrain(tile.Position, tile.Point.IsHighGround);
    
    public Terrain GetTerrain(Vector2Int at, bool isHighGround = false) => (at.IsInBoundsOf(_mapSize)
        ? GetTile(at, isHighGround)?.Terrain
        : Terrain.Mountains) ?? Terrain.Mountains;
    
    public IList<TileInstance?> GetHighestTiles(IList<Vector2Int> at) => at.Select(GetHighestTile).ToList();

    public TileInstance? GetHighestTile(Vector2Int at) => GetTile(at, true) ?? GetTile(at, false);

    public IList<TileInstance?> GetTiles(IList<Vector2Int> at, bool isHighGround) 
        => at.Select(p => GetTile(p, isHighGround)).ToList();
    
    public TileInstance? GetTile(Vector2Int at, bool isHighGround) => at.IsInBoundsOf(_mapSize) 
        ? _tiles.ContainsKey((at, isHighGround)) 
            ? _tiles[(at, isHighGround)] 
            : null 
        : null;
    
    public TileInstance? GetTile(Point point) => GetTile(point.Position, point.IsHighGround);

    public Tile GetBlueprint(TileId of) => _tilesBlueprint.Single(x => x.Id.Equals(of));

    public void AddOccupation(EntityNode entity)
    {
        foreach (var tile in entity.EntityOccupyingTiles)
        {
            if (tile.IsOccupied(entity))
                continue;
            
            tile.AddOccupant(entity);
        }
        
        if (entity is StructureNode structure)
            StructureFoundations.AddOccupation(structure);
    }

    public void RemoveOccupation(EntityNode entity)
    {
        foreach (var tile in entity.EntityOccupyingTiles)
        {
            tile.RemoveOccupant(entity);
        }
        
        if (entity is StructureNode structure)
            StructureFoundations.RemoveOccupation(structure);
    }
    
    public IEnumerable<TileInstance> GetDilated(IEnumerable<Point> points, int size)
    {
        var tileSearchSet = new HashSet<(Vector2Int, bool)>();
        foreach (var point in points)
        {
            foreach (var offset in IterateVector2Int.Positions(Vector2Int.One * size))
            {
                var resultingCoordinates = point.Position + offset;
                    
                if (resultingCoordinates.IsInBoundsOf(_mapSize))
                    tileSearchSet.Add((resultingCoordinates, point.IsHighGround));
            }
        }

        return tileSearchSet
            .Select(x => GetTile(x.Item1, x.Item2) ?? GetHighestTile(x.Item1))
            .WhereNotNull();
    }

    public void RevealMap(bool to) => _fog.Visible = to is false;

    public void AddVision(EntityNode entity, IEnumerable<TileInstance> path)
    {
        if (entity is not ActorNode actor || actor.HasVision is false)
            return;

        var vision = (int)actor.Vision!.CurrentAmount;
        var player = actor.Player;

        var searchPositions = actor.EntityOccupyingPositions.ToHashSet();
        foreach (var tile in path)
            searchPositions.Add(tile.Position);
        
        AddVision(searchPositions, vision, player);
    }
    
    public void AddVision(EntityNode entity)
    {
        if (entity is not ActorNode actor || actor.HasVision is false)
            return;
        
        var vision = (int)actor.Vision!.CurrentAmount;
        var player = actor.Player;

        var searchPositions = actor.EntityOccupyingPositions.ToHashSet();
        
        AddVision(searchPositions, vision, player);
    }

    public void ClearVision()
    {
        foreach (var tile in _revealedTilesByAllPlayers) 
            tile.ClearVisibleToPlayers();
        _revealedTilesByAllPlayers.Clear();
        
        SetFogCells(_revealedFogPositionsByCurrentPlayer, true);
        _revealedFogPositionsByCurrentPlayer.Clear();
    }
    
    private void AddVision(IEnumerable<Vector2Int> searchPositions, int visionRange, Player player)
    {
        var revealedTiles = GetRevealedTiles(searchPositions, visionRange);

        var isCurrentPlayer = player.Equals(Players.Instance.Current);
        var fogToReveal = new List<Vector2I>();
        foreach (var revealedTile in revealedTiles)
        {
            revealedTile.AddVisibleTo(player);
            _revealedTilesByAllPlayers.Add(revealedTile);

            if (isCurrentPlayer is false) 
                continue;
            
            var position = revealedTile.Position.ToGodotVector2I();
            fogToReveal.Add(position);
            _revealedFogPositionsByCurrentPlayer.Add(position);
        }
        
        SetFogCells(fogToReveal, false);
    }

    private IEnumerable<TileInstance> GetRevealedTiles(IEnumerable<Vector2Int> searchPositions, int visionRange)
    {
        var revealedTiles = new HashSet<TileInstance>();

        var useShadowCast = Config.Instance.UseLineOfSight;
        if (useShadowCast is false)
        {
            foreach (var searchPosition in searchPositions)
            {
                var foundTiles = new Circle(visionRange)
                    .ToPositions(searchPosition, _mapSize)
                    .Select(p => GetTile(p, false))
                    .WhereNotNull();

                foreach (var tile in foundTiles)
                {
                    revealedTiles.Add(tile);
                }
            }

            return revealedTiles;
        }
        
        foreach (var searchPosition in searchPositions)
        {
            var size = new Vector2Int(visionRange + 1, visionRange + 1);
            var grid = new ShadowCastGrid(
                searchPosition,
                size,
                (x, y) =>
                {
                    var tile = GetHighestTile(new Vector2Int(x, y));
                
                    if (tile is null)
                        return true;

                    if (tile.Terrain.Equals(Terrain.Mountains))
                        return true;

                    if (tile.Point.IsHighGround)
                        return true;

                    return false;
                });
            
            ShadowCast.ComputeVisibility(grid, size, visionRange + Constants.Pathfinding.SearchIncrement);
            
            foreach (var tile in grid.GetLitPositions()
                         .Select(p => GetTile(p, false))
                         .WhereNotNull())
            {
                revealedTiles.Add(tile);
            }
        }

        return revealedTiles;
    }

    private void SetFogCells(IEnumerable<Vector2I> at, bool to)
    {
        var positions = at.ToGodotArray();
        
        if (_connectTerrain)
        {
            var index = to ? TileMapFogIndex : -1;
            _fog.SetCellsTerrainConnect(positions, TerrainSetIndex, index);
        }
        else
        {
            var index = to ? SourceId : -1;
            foreach (var position in positions)
            {
                _fog.SetCell(position, index, _tileMapFogAtlasPosition);
            }
        }
    }

    private void SetCells(IList<Vector2I> at, Terrain terrain)
    {
        var tilemapIndex = GetTilemapIndexFrom(terrain);
        var positions = at.ToGodotArray();
        
        switch (tilemapIndex)
        {
            case TileMapMountainsIndex:
                if (_connectTerrain)
                    _mountains.SetCellsTerrainConnect(positions, TerrainSetIndex, TileMapMountainsIndex);
                else
                {
                    foreach (var position in positions)
                    {
                        _mountains.SetCell(position, SourceId, _tileMapMountainsAtlasPosition);
                    }
                }
                break;
            case TileMapMarshIndex:
                if (_connectTerrain)
                    _marsh.SetCellsTerrainConnect(positions, TerrainSetIndex, TileMapMarshIndex);
                else
                {
                    foreach (var position in positions)
                    {
                        _marsh.SetCell(position, SourceId, _tileMapMarshAtlasPosition);
                    }
                }
                break;
            case TileMapScrapsIndex:
                if (_connectTerrain)
                    _scraps.SetCellsTerrainConnect(positions, TerrainSetIndex, TileMapScrapsIndex);
                else
                {
                    foreach (var position in positions)
                    {
                        _scraps.SetCell(position, SourceId, _tileMapScrapsAtlasPosition);
                    }
                }
                break;
            case TileMapCelestiumIndex:
                if (_connectTerrain)
                    _grass.SetCellsTerrainConnect(positions, TerrainSetIndex, TileMapCelestiumIndex);
                else
                {
                    foreach (var position in positions)
                    {
                        _grass.SetCell(position, SourceId, _tileMapCelestiumAtlasPosition);
                    }
                }
                break;
            case TileMapGrassIndex:
            default:
                if (_connectTerrain)
                    _grass.SetCellsTerrainConnect(positions, TerrainSetIndex, TileMapGrassIndex);
                else
                {
                    foreach (var position in positions)
                    {
                        _grass.SetCell(position, SourceId, _tileMapGrassAtlasPosition);
                    }
                }
                break;
        }
    }

    private int GetTilemapIndexFrom(Terrain terrain) 
        => _tileMapIndexesByTerrain.GetValueOrDefault(terrain, TileMapGrassIndex);
    
    private void ClearTilemaps()
    {
        Elevatable.ClearPath();
        Elevatable.ClearAvailableTiles(true);
        Elevatable.ClearAvailableTiles(false);
        Elevatable.ClearTargetTiles(true);
        Elevatable.ClearTargetTiles(false);
        _grass.Clear();
        _scraps.Clear();
        _marsh.Clear();
        _mountains.Clear();
        _fog.Clear();
    }

    private void OnPathfindingUpdating(IPathfindingUpdatable data, bool isAdded)
    {
        if (isAdded is false)
            return;

        foreach (var (position, ySpriteOffset) in data.FlattenedPositions)
        {
            var tile = GetTile(position, true);
            if (tile is null)
            {
                tile = new TileInstance
                {
                    Owner = this,
                    Position = position,
                    Blueprint = TileId.HighGround,
                    Terrain = Terrain.HighGround, 
                    TargetType = TargetType.None,
                    Point = null!,
                    YSpriteOffset = ySpriteOffset
                };
                _tiles[(position, true)] = tile;
                
                continue;
            }
            
            tile.YSpriteOffset = ySpriteOffset;
        }
    }

    private void OnHighGroundPointCreated(Point point)
    {
        var tile = GetTile(point.Position, true);
        if (tile is null)
        {
            tile = new TileInstance
            {
                Owner = this,
                Position = point.Position,
                Blueprint = TileId.HighGround,
                Terrain = Terrain.HighGround,
                TargetType = TargetType.None,
                Point = point,
                YSpriteOffset = 0
            };
            _tiles[(point.Position, true)] = tile;

            return;
        }

        tile.Point = point;
    }

    private void OnHighGroundPointRemoved(Point point) => _tiles.Remove((point.Position, true));
}
