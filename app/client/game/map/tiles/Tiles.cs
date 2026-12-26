using System;
using Godot;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using LowAgeCommon;
using LowAgeCommon.Extensions;
using LowAgeVisualData;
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
    /// View of a core <see cref="Tile"/>: adds what only the engine needs (sprite offset, abilities targeting it) and
    /// mirrors the tile's occupants as nodes, revealing or hiding them for the local player.
    /// </summary>
    public class TileInstance : IEquatable<TileInstance>, ITargetable
    {
        public required Core.Tile Tile { get; init; }
        public Vector2Int Position => Tile.Position;
        public TileId Blueprint => Tile.Blueprint.Id;
        public Terrain Terrain => Tile.Terrain;
        public TargetType TargetType { get => Tile.TargetType; set => Tile.TargetType = value; }
        public Point Point { get => Tile.Point; set => Tile.Point = value; }
        public int YSpriteOffset { get; set; }
        /// <summary>Occupants that are not being destroyed (views of the core tile's occupants).</summary>
        public IEnumerable<EntityNode> GetOccupants() => Tile.GetOccupants().Select(occupant => occupant.ToNode());

        /// <summary>
        /// What is on the tile for the views: the doodads covering it, then its occupants (the rules keep doodads
        /// apart: they occupy nothing).
        /// </summary>
        public IEnumerable<EntityNode> GetEntities() => Tile.GetDoodads().Select(doodad => doodad.ToNode())
            .Concat(GetOccupants());

        public EntityNode? GetFirstOccupantOrNull() => Tile.GetFirstOccupantOrNull()?.ToNode();
        
        public EntityNode? GetLastOccupantOrNull() => Tile.GetLastOccupantOrNull()?.ToNode();
        
        /// <inheritdoc cref="Core.Tile.IsOccupied"/>
        public bool IsOccupied(EntityNode? by = null) => Tile.IsOccupied(by?.Entity);

        public bool IsOccupiedBy<TEntity>() where TEntity : EntityNode 
            => GetFirstOccupantOrNull() is not null && Tile.Occupants.Any(o => o.ToNode() is TEntity);

        /// <summary>
        /// The entity started occupying the tile: reveal it if the local player sees the tile.
        /// </summary>
        public void OnOccupied(EntityNode entity)
        {
            if (IsVisibleTo(Players.Instance.Current))
                entity.SetRevealed(true);
        }

        public bool IsVisibleTo(Player player) => Tile.IsVisibleTo(player);

        /// <summary>
        /// The tile was just revealed to a player: reveal the entities on it if the local player sees it.
        /// </summary>
        public void OnRevealed()
        {
            foreach (var entity in GetEntities())
            {
                if (IsVisibleTo(Players.Instance.Current))
                    entity.SetRevealed(true);
            }
        }

        /// <summary>
        /// The tile was just hidden from all players: hide the entities on it.
        /// </summary>
        public void OnHidden()
        {
            foreach (var entity in GetEntities())
                entity.SetRevealed(false);
        }

        public bool Equals(TileInstance? other)
        {
            if (other is null) return false;
            if (ReferenceEquals(this, other)) return true;
            return Tile.Equals(other.Tile);
        }

        public override bool Equals(object? obj)
        {
            if (obj is null) return false;
            if (ReferenceEquals(this, obj)) return true;
            if (obj.GetType() != GetType()) return false;
            return Equals((TileInstance)obj);
        }

        public override int GetHashCode() => Tile.GetHashCode();
        
        public override string ToString() => Tile.ToString();
    }

    public event Action FinishedInitialInitializing = delegate { };
    
    public StructureFoundations StructureFoundations { get; private set; } = null!;
    public ElevatableTiles Elevatable { get; private set; } = null!;

    /// <summary>
    /// Core tiles of this game; created in <see cref="Initialize"/>.
    /// </summary>
    public TileGrid Grid { get; private set; } = null!;
    private GameMap? _gameMap;
    public ICollection<TileInstance> RevealedTilesByAllPlayers => Grid.RevealedTilesByAllPlayers
        .Select(GetInstance).ToList();
    private readonly Dictionary<Core.Tile, TileInstance> _instances = 
        new(ReferenceEqualityComparer.Instance);
    private readonly HashSet<Vector2I> _revealedFogPositionsByCurrentPlayer = [];
    private Vector2Int _mapSize;
    private int _mountainsFillOffset;
    private readonly Dictionary<TileId, TileMapLayer> _terrain = new();
    private TileMapLayer _fog = null!;
    private bool _connectTerrain = Config.Instance.ConnectTerrain;

    private static readonly TileId Ground = TileId.Grass;
    private static readonly TileId OutsideTheMap = TileId.Mountains;

    private const int InitializationChunk = 2000;
    private bool _mainVisualsInitialized = false;
    private List<(Vector2Int, TileId)> _tilesForMainVisualsInitialization = null!;
    private bool _outsideVisualsInitialized = false;
    private List<Vector2Int> _positionsForOutsideVisualsInitialization = null!;
    private bool _initialInitializationDone = false;
    private bool _initialized = true;
    private readonly Stopwatch _stopwatch = new();

    public override void _Ready()
    {
        ProcessMode = ProcessModeEnum.Always;
        
        var terrain = GetNode<Node2D>("Terrain");
        foreach (var visual in VisualData.Instance.Blueprint.Tiles)
        {
            var layer = new TileMapLayer
            {
                Name = visual.Id.ToString(), 
                TileSet = MapTileSet.Instance.TileSet, 
                CollisionEnabled = false, 
                NavigationEnabled = false
            };
            terrain.AddChild(layer);
            _terrain[visual.Id] = layer;
        }
        
        _fog = GetNode<TileMapLayer>("Fog");
        _fog.TileSet = MapTileSet.Instance.TileSet;

        StructureFoundations = GetNode<StructureFoundations>($"{nameof(StructureFoundations)}");
        Elevatable = GetNode<ElevatableTiles>($"{nameof(ElevatableTiles)}");
    }

    public override void _ExitTree()
    {
        base._ExitTree();
        
        if (_gameMap is not null)
            _gameMap.HighGroundUpdated -= OnHighGroundUpdated;

        if (Grid is not null)
        {
            Grid.TileAdded -= OnTileAdded;
            Grid.TileRemoved -= OnTileRemoved;
        }
    }

    #region Initialization
    
    public void Initialize(GameMap gameMap, ICollection<(Vector2Int, TileId)> tiles)
    {
        var mapSize = gameMap.Size.ToGodotVector2();
        _mapSize = gameMap.Size;
        _gameMap = gameMap;
        _gameMap.HighGroundUpdated += OnHighGroundUpdated;
        Grid = gameMap.Grid;
        Grid.TileAdded += OnTileAdded;
        Grid.TileRemoved += OnTileRemoved;
        _mountainsFillOffset = (int)Mathf.Max(mapSize.X, mapSize.Y);
        Elevatable.Initialize(mapSize, this, gameMap);
        ClearTilemaps();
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

            break;
        }
        
        _stopwatch.Stop();
    }

    private void CheckInitialization()
    {
        if (_mainVisualsInitialized 
            && _outsideVisualsInitialized
            && _initialInitializationDone is false)
        {
            FinishedInitialInitializing();
            _initialInitializationDone = true;
            _initialized = true;
        }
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

        var (pos, tile) = _tilesForMainVisualsInitialization[0];
        _tilesForMainVisualsInitialization.RemoveAt(0);

        Vector2I[] position = [pos.ToGodotVector2I()];
        DrawTerrain(position, Ground);
        if (tile.Equals(Ground) is false)
            DrawTerrain(position, tile);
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
            .ToList();
        
        _positionsForOutsideVisualsInitialization.RemoveRange(0,
            Math.Min(InitializationChunk, _positionsForOutsideVisualsInitialization.Count));

        DrawTerrain(positions, OutsideTheMap);
        SetFogCells(positions, true);
    }
    
    
    #endregion Initialization

    public Vector2Int GetMapPositionFromGlobalPosition(Vector2 globalPosition)
    {
        var localPosition = ToLocal(globalPosition);
        return _fog.LocalToMap(localPosition).ToVector2();
    }

    public Vector2 GetGlobalPositionFromMapPosition(Vector2Int mapPosition) 
    {
        var adjustedMapPosition = mapPosition.ToGodotVector2I();
        var localPosition = _fog.MapToLocal(adjustedMapPosition);
        return _fog.ToGlobal(localPosition);
    }

    public IEnumerable<Vector2> GetGlobalPositionsFromTiles(IEnumerable<TileInstance> tiles) => tiles
        .Select(x => GetGlobalPositionFromMapPosition(x.Position) + Vector2.Up * 
            (x.YSpriteOffset > 0 && ClientState.Instance.Flattened 
                ? Constants.FlattenedHighGroundHeight 
                : x.YSpriteOffset));

    public Terrain GetTerrain(TileInstance? tile) => tile is null 
        ? Terrain.Mountains 
        : GetTerrain(tile.Position, tile.Point.IsHighGround);
    
    public Terrain GetTerrain(Vector2Int at, bool isHighGround = false) => Grid.GetTerrain(at, isHighGround);
    
    public IList<TileInstance?> GetHighestTiles(IList<Vector2Int> at) => at.Select(GetHighestTile).ToList();

    public TileInstance? GetHighestTile(Vector2Int at) => GetInstanceOrNull(Grid.GetHighestTile(at));

    public IList<TileInstance?> GetTiles(IList<Vector2Int> at, bool isHighGround) 
        => at.Select(p => GetTile(p, isHighGround)).ToList();
    
    public TileInstance? GetTile(Vector2Int at, bool isHighGround) => GetInstanceOrNull(Grid.GetTile(at, isHighGround));
    
    public TileInstance? GetTile(Point point) => GetTile(point.Position, point.IsHighGround);

    public TileInstance GetInstance(Core.Tile tile) => _instances[tile];

    private TileInstance? GetInstanceOrNull(Core.Tile? tile) => tile is null ? null : _instances[tile];

    /// <summary>
    /// Shows that the entity occupies the given tiles: revealed where the local player sees it.
    /// </summary>
    public void ShowOccupation(EntityNode entity, IList<Core.Tile> occupied)
    {
        foreach (var tile in occupied)
            GetInstance(tile).OnOccupied(entity);
        
        if (entity is StructureNode structure)
            StructureFoundations.AddOccupation(structure);
    }

    /// <summary>
    /// Shows that the entity left the given tiles.
    /// </summary>
    public void HideOccupation(EntityNode entity, IList<Core.Tile> left)
    {
        foreach (var _ in left)
            entity.SetRevealed(false);
        
        if (entity is StructureNode structure)
            StructureFoundations.RemoveOccupation(structure);
    }
    
    public IEnumerable<TileInstance> GetDilated(IEnumerable<Point> points, int size) 
        => Grid.GetDilated(points, size).Select(GetInstance);

    public void RevealMap(bool to) => _fog.Visible = to is false;

    /// <summary>
    /// The tiles were hidden from all players (by the core map): their occupants are hidden and the fog returns.
    /// </summary>
    public void HideVision(IList<Core.Tile> hidden)
    {
        foreach (var tile in hidden)
            GetInstance(tile).OnHidden();
        
        SetFogCells(_revealedFogPositionsByCurrentPlayer, true);
        _revealedFogPositionsByCurrentPlayer.Clear();
    }
    
    /// <summary>
    /// The tiles were revealed to the player (by the core map): their occupants are revealed if the local player
    /// sees them, and the local player's fog lifts.
    /// </summary>
    public void ShowVision(Player player, IList<Core.Tile> revealed)
    {
        var isCurrentPlayer = player.Equals(Players.Instance.Current);
        var fogToReveal = new List<Vector2I>();
        
        foreach (var revealedTile in revealed)
        {
            GetInstance(revealedTile).OnRevealed();

            if (isCurrentPlayer is false || revealedTile.IsHighGroundTile) 
                continue;
            
            var position = revealedTile.Position.ToGodotVector2I();
            fogToReveal.Add(position);
            _revealedFogPositionsByCurrentPlayer.Add(position);
        }
        
        SetFogCells(fogToReveal, false);
    }

    private void SetFogCells(ICollection<Vector2I> at, bool to)
    {
        var fog = MapTileSet.Instance.Of(LookId.Fog);
        switch (to)
        {
            case true when _connectTerrain:
                fog.DrawConnected(_fog, at);
                break;
            case true:
                fog.DrawPlain(_fog, at);
                break;
            case false when _connectTerrain:
                fog.EraseConnected(_fog, at);
                break;
            default:
                fog.ErasePlain(_fog, at);
                break;
        }
    }

    /// <summary>Draws the tile at the positions; one which isn't visual data (high ground) has nothing to draw.</summary>
    private void DrawTerrain(ICollection<Vector2I> at, TileId tile)
    {
        if (_terrain.TryGetValue(tile, out var layer) is false)
            return;

        var tiles = MapTileSet.Instance.Of(tile);
        if (_connectTerrain)
            tiles.DrawConnected(layer, at);
        else
            tiles.DrawPlain(layer, at);
    }

    private void ClearTilemaps()
    {
        Elevatable.ClearPath();
        Elevatable.ClearAvailableTiles(true);
        Elevatable.ClearAvailableTiles(false);
        Elevatable.ClearTargetTiles(true);
        Elevatable.ClearTargetTiles(false);
        foreach (var layer in _terrain.Values)
            layer.Clear();
        _fog.Clear();
    }

    private void OnHighGroundUpdated(HighGroundProvider provider, bool isAdded)
    {
        if (isAdded is false)
            return;

        foreach (var (position, level) in provider.LevelByPosition)
            GetInstance(Grid.GetTile(position, true)!).YSpriteOffset = 
                VisualData.Instance.GetHighGroundHeight(provider.Blueprint.Id, level);
    }

    private void OnTileAdded(Core.Tile tile)
    {
        var instance = new TileInstance { Tile = tile };
        _instances[tile] = instance;
        CoreViews.Register(tile, instance);
    }

    private void OnTileRemoved(Core.Tile tile) => _instances.Remove(tile);
}
