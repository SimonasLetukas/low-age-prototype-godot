using System;
using System.Collections.Generic;
using System.Linq;
using Godot;
using LowAgeCommon;
using LowAgeCommon.Extensions;
using LowAgeVisualData;
using MultipurposePathfinding;

public partial class ElevatableTiles : Node2D
{
    public enum TargetPurpose
    {
        AttackMelee,
        AttackRanged,
        Ability,
        /// <summary>
        /// A melee attack aimed at tiles: as <see cref="AbilityOnTiles"/>, in the melee attack's look.
        /// </summary>
        AttackMeleeOnTiles,
        /// <summary>
        /// An ability or a ranged attack aimed at tiles: only the tiles themselves are targets (not their occupants'
        /// footprints), and the focused tile follows them on every elevation (<see cref="GetTargetTileAtMousePosition"/>).
        /// </summary>
        AbilityOnTiles,
        Placement
    }

    /// <summary>
    /// Previews of an ability being aimed, previews that last, or masks (see <see cref="MapPreviews"/>).
    /// </summary>
    public enum PreviewKind
    {
        Aimed,
        Lasting,
        Mask
    }
    
    public FocusedTile Focused { get; private set; } = null!;

    private Tiles _tiles = null!;
    private Vector2 _tilemapOffset;
    private readonly HashSet<int> _preparedElevations = [0]; 
    private Node2D _alpha = null!;

    private readonly Dictionary<(Vector2Int, int), int> _zIndexesByPositionAndElevation = new();
    private readonly Dictionary<int, AvailableTiles> _availableTilesVisual = new();
    private readonly Dictionary<int, AvailableHoveringTiles> _availableTilesHovering = new();
    private IEnumerable<Tiles.TileInstance> _availableTilesCache = new List<Tiles.TileInstance>();
    private readonly Dictionary<int, TargetTiles> _targetNormalTileMaps = new();
    private readonly Dictionary<int, TargetMeleeTiles> _targetMeleeTileMaps = new();
    private readonly Dictionary<int, TargetTiles> _targetNormalTileMapsHovering = new();
    private readonly Dictionary<int, TargetMeleeTiles> _targetMeleeTileMapsHovering = new();
    private TileMapLayer _targetMapTiles = null!;
    private TileMapLayer _targetMapTilesHovering = null!;
    private readonly HashSet<Tiles.TileInstance> _targetNormalTileInstances = [];
    private readonly HashSet<Tiles.TileInstance> _targetMeleeTileInstances = [];
    private bool _meleeTilesAreTargeted;
    private bool _normalTilesAreTargeted;
    private readonly Dictionary<int, PathTiles> _pathTileMaps = new();
    private Node2D _previews = null!;
    private readonly Dictionary<(PreviewKind Kind, MapTiles Look, int Layer, int Elevation), ElevatableTileMap> 
        _previewTileMaps = new();

    /// <summary>How much of the previous layer's opacity each further layer of a preview keeps.</summary>
    private const float PreviewOpacityPerLayer = 0.5f;
    
    private Guid? _availableTilesCachedEntity = Guid.Empty;
    private Vector2Int _availableTilesCachedEntityPosition = Vector2Int.Zero;
    private Guid? _availableHoveringTilesCachedEntity = Guid.Empty;
    private Vector2Int _availableHoveringTilesCachedEntityPosition = Vector2Int.Zero;

    public override void _Ready()
    {
        base._Ready();

        _alpha = GetNode<Node2D>($"Alpha");
        _availableTilesVisual[0] = GetNode<AvailableTiles>($"Alpha/{nameof(AvailableTiles)}");
        _availableTilesHovering[0] = GetNode<AvailableHoveringTiles>($"Alpha/{nameof(AvailableHoveringTiles)}");
        _targetNormalTileMaps[0] = GetNode<TargetTiles>($"Alpha/{nameof(TargetTiles)}");
        _targetMeleeTileMaps[0] = GetNode<TargetMeleeTiles>($"Alpha/{nameof(TargetMeleeTiles)}");
        _targetNormalTileMapsHovering[0] = GetNode<TargetTiles>($"Alpha/{nameof(TargetTiles)}Hovering");
        _targetMeleeTileMapsHovering[0] = GetNode<TargetMeleeTiles>($"Alpha/{nameof(TargetMeleeTiles)}Hovering");
        _targetMapTiles = GetNode<TileMapLayer>("Alpha/TargetMap");
        _targetMapTiles.TileSet = MapTileSet.Instance.TileSet;
        _targetMapTilesHovering = GetNode<TileMapLayer>("Alpha/TargetMapHovering");
        _targetMapTilesHovering.TileSet = MapTileSet.Instance.TileSet;
        
        _pathTileMaps[0] = GetNode<PathTiles>($"{nameof(PathTiles)}");
        
        Focused = GetNode<FocusedTile>($"{nameof(FocusedTile)}");
        _previews = new Node2D { Name = "Previews" };
        AddChild(_previews);
        MoveChild(_previews, Focused.GetIndex());

        ClientState.Instance.EntityZIndexUpdated += OnEntityZIndexUpdated;
        
        ClearPath();
        ClearAvailableTiles(true);
        ClearAvailableTiles(false);
        ClearTargetTiles(true);
        ClearTargetTiles(false);
    }
    
    public override void _ExitTree()
    {
        base._ExitTree();

        ClientState.Instance.EntityZIndexUpdated -= OnEntityZIndexUpdated;
        if (_gameMap is not null)
            _gameMap.HighGroundUpdated -= OnHighGroundUpdated;
    }

    private GameMap? _gameMap;

    public void Initialize(Vector2 mapSize, Tiles parent, GameMap gameMap)
    {
        _gameMap = gameMap;
        _gameMap.HighGroundUpdated += OnHighGroundUpdated;
        _tiles = parent;
        Focused.Initialize(parent);
        _tilemapOffset = new Vector2(mapSize.X / 2, (mapSize.Y / 2) * -1);
    }

    public void SetMapWideTargetTiles(Vector2I at)
    {
        MapTileSet.Instance.Of(LookId.TargetNormal).DrawPlain(_targetMapTiles, [at]);
        MapTileSet.Instance.Of(LookId.TargetNormalHovering).DrawPlain(_targetMapTilesHovering, [at]);
    }

    public void SetAvailableTiles(EntityNode entity, IEnumerable<Point> availablePoints, int size, bool hovering)
    {
        if (AvailableTilesCachedFor(entity, hovering))
        {
            ShowCachedAvailableTiles(hovering);
            return;
        }

        ClearAvailableTilesCache(hovering);
        ClearAvailableTiles(hovering);

        // Points where the unit can stand (decided by the core, see Movement.WhereItCanStand)
        var availablePointsSource = availablePoints.ToList();
        
        var dilatedPoints = _tiles.GetDilated(availablePointsSource, size).ToList();
        var pointsByElevation = SplitIntoElevations(dilatedPoints);
        var tileMapsByElevation = GetAndPrepareAllElevationsOfAvailableTileMaps(pointsByElevation.Keys);
        
        foreach (var tileMapsByElevationEntry in tileMapsByElevation)
        {
            var (availableTiles, availableHoveringTiles) = tileMapsByElevationEntry.Value;

            var availablePositions = pointsByElevation
                .Where(x => x.Key == tileMapsByElevationEntry.Key)
                .SelectMany(x => x.Value, (_, point) => 
                    (point.Position.ToGodotVector2I(), GetZIndexAt(point.Position, tileMapsByElevationEntry.Key)))
                .ToList();
            
            if (hovering)
            {
                availableHoveringTiles.SetTiles(availablePositions, LookId.Available);
                continue;
            }
            
            availableTiles.SetTiles(availablePositions, LookId.Available);
        }

        var availableTileInstances = availablePointsSource
            .Select(x => _tiles.GetTile(x.Position, x.IsHighGround))
            .WhereNotNull();
        CacheAvailableTiles(entity, hovering, availableTileInstances);
    }

    public (int, Tiles.TileInstance?) GetElevationAndAvailableTileAtMousePosition()
    {
        var highestElevation = -1;
        Tiles.TileInstance? foundTile = null;
        
        if (_availableTilesVisual.Values.Any(x => x.Visible is false))
            return (highestElevation, foundTile);
        
        var mousePosition = GetGlobalMousePosition();
        foreach (var (elevation, availableTiles) in _availableTilesVisual)
        {
            if (elevation <= highestElevation)
                continue;

            var position = GetMapPositionFromGlobalPosition(mousePosition, availableTiles);
            var tileExists = _availableTilesCache.Any(x => x.Position.Equals(position) 
                                                           && x.YSpriteOffset.Equals(elevation));
            if (tileExists is false) 
                continue;
            
            foundTile = _availableTilesCache.First(x => x.Position.Equals(position) 
                                                        && x.YSpriteOffset.Equals(elevation));
            highestElevation = elevation;
        }

        return (highestElevation, foundTile);
    }

    public void SetTargetTiles(IEnumerable<Tiles.TileInstance> targets, bool wholeMapIsTargeted, 
        bool hovering, TargetPurpose purpose)
    {
        if (wholeMapIsTargeted)
        {
            if (hovering)
            {
                _targetMapTilesHovering.Visible = true;
                return;
            }
            
            _targetMapTiles.Visible = true;
            return;
        }
        
        ClearTargetTiles(hovering, purpose);
        if (hovering is false)
        {
            if (IsMelee(purpose))
                _meleeTilesAreTargeted = purpose is TargetPurpose.AttackMeleeOnTiles;
            else
                _normalTilesAreTargeted = purpose is TargetPurpose.AbilityOnTiles;
        }

        var targetTileInstances = GetUpdatedTargetTileInstances(targets, hovering, purpose);
        var pointsByElevation = SplitIntoElevations(targetTileInstances);
        var tileMapsByElevation = GetAndPrepareAllElevationsOfTargetTileMap(
            pointsByElevation.Keys, hovering, IsMelee(purpose));
        
        foreach (var entry in tileMapsByElevation)
        {
            var targetPositions = pointsByElevation
                .Where(x => x.Key == entry.Key)
                .SelectMany(x => x.Value, (_, point) => 
                    (point.Position.ToGodotVector2I(), GetZIndexAt(point.Position, entry.Key)))
                .ToList();
            
            entry.Value.SetTiles(targetPositions, hovering, IsMelee(purpose));
        }
    }
    
    /// <summary>
    /// The target tile under the mouse, the highest one first, while an ability or an attack aimed at tiles shows its
    /// targets (<see cref="TargetPurpose.AbilityOnTiles"/>, <see cref="TargetPurpose.AttackMeleeOnTiles"/>, a melee
    /// attack's before the others); null otherwise.
    /// </summary>
    public Tiles.TileInstance? GetTargetTileAtMousePosition()
        => (_meleeTilesAreTargeted ? GetTileAtMousePosition(_targetMeleeTileMaps, _targetMeleeTileInstances) : null)
           ?? (_normalTilesAreTargeted ? GetTileAtMousePosition(_targetNormalTileMaps, _targetNormalTileInstances) : null);

    private Tiles.TileInstance? GetTileAtMousePosition<TMap>(Dictionary<int, TMap> tileMaps,
        ICollection<Tiles.TileInstance> tiles) where TMap : ElevatableTileMap
    {
        var mousePosition = GetGlobalMousePosition();
        foreach (var (elevation, targetTiles) in tileMaps.OrderByDescending(x => x.Key))
        {
            var position = GetMapPositionFromGlobalPosition(mousePosition, targetTiles);
            var tile = tiles.FirstOrDefault(x => x.Position.Equals(position) && x.YSpriteOffset.Equals(elevation));
            if (tile is not null)
                return tile;
        }

        return null;
    }
    
    public void SetPathTiles(IEnumerable<Point> pathPoints, int size)
    {
        ClearPath();
        
        var dilatedPoints = _tiles.GetDilated(pathPoints, size).ToList();
        var pointsByElevation = SplitIntoElevations(dilatedPoints);
        var tileMapsByElevation = GetAndPrepareAllElevationsOfPathTileMap(pointsByElevation.Keys);
        
        foreach (var entry in tileMapsByElevation)
        {
            var pathPositions = pointsByElevation
                .Where(x => x.Key == entry.Key)
                .SelectMany(x => x.Value, (_, point) => 
                    (point.Position.ToGodotVector2I(), GetZIndexAt(point.Position, entry.Key)));
            
            entry.Value.SetTiles(pathPositions, LookId.Path);
        }
    }
    
    /// <summary>
    /// Shows the kind's previews in place of what the kind showed before: each layer's tiles in its look, the first
    /// layer of a preview strongest and each next one fainter, below the stronger ones.
    /// </summary>
    /// <param name="layers">The look and tiles of each layer, with its place in its preview (0 for the first).</param>
    public void SetPreviews(PreviewKind kind,
        IEnumerable<(MapTiles Look, int Layer, IEnumerable<Tiles.TileInstance> Tiles)> layers)
    {
        ClearPreviews(kind);
        foreach (var onLayer in layers.GroupBy(x => (x.Look, x.Layer), x => x.Tiles))
        {
            var (look, layer) = onLayer.Key;
            var tilesByElevation = SplitIntoElevations(onLayer.SelectMany(x => x).Distinct());
            foreach (var (elevation, onElevation) in tilesByElevation)
            {
                GetPreviewTileMap(kind, look, layer, elevation).SetTiles(onElevation
                    .Select(tile => (tile.Position.ToGodotVector2I(), GetZIndexAt(tile.Position, elevation)))
                    .ToList(), look);
            }
        }
    }

    public void ClearPreviews(PreviewKind kind)
    {
        foreach (var ((ofKind, _, _, _), tileMap) in _previewTileMaps)
        {
            if (ofKind == kind)
                tileMap.Clear();
        }
    }

    /// <summary>The tile map of a layer of the kind's previews on an elevation, created when first needed.</summary>
    private ElevatableTileMap GetPreviewTileMap(PreviewKind kind, MapTiles look, int layer, int elevation)
    {
        if (_previewTileMaps.TryGetValue((kind, look, layer, elevation), out var tileMap))
            return tileMap;

        tileMap = new ElevatableTileMap
        {
            CollisionEnabled = false,
            NavigationEnabled = false,
            Modulate = new Color(look.Tint, Mathf.Pow(PreviewOpacityPerLayer, layer))
        };
        _previews.AddChild(tileMap);
        tileMap.SetElevation(elevation);
        _previewTileMaps[(kind, look, layer, elevation)] = tileMap;

        foreach (var (_, map) in _previewTileMaps
                     .OrderByDescending(entry => entry.Key.Kind is PreviewKind.Mask)
                     .ThenByDescending(entry => entry.Key.Layer))
            _previews.MoveChild(map, -1);
        return tileMap;
    }

    public void ClearAvailableTiles(bool hovering)
    {
        if (hovering)
        {
            foreach (var availableTilesHovering in _availableTilesHovering.Values)
            {
                if (_availableHoveringTilesCachedEntity != null)
                {
                    availableTilesHovering.Visible = false;
                    continue;
                }
                
                availableTilesHovering.Clear();
                availableTilesHovering.Visible = true;
            }
            return;
        }
        
        foreach (var availableTilesVisual in _availableTilesVisual.Values)
        {
            if (_availableTilesCachedEntity != null)
            {
                availableTilesVisual.Visible = false;
                continue;
            }
            
            availableTilesVisual.Clear();
            availableTilesVisual.Visible = true;
        }
    }
    
    private static bool IsMelee(TargetPurpose purpose)
        => purpose is TargetPurpose.AttackMelee or TargetPurpose.AttackMeleeOnTiles;

    public void ClearTargetTiles(bool hovering)
    {
        ClearTargetTiles(hovering, TargetPurpose.AttackMelee);
        ClearTargetTiles(hovering, TargetPurpose.AttackRanged); // implicitly covers TargetPurpose.Ability
    }

    public void ClearTargetTiles(bool hovering, TargetPurpose purpose)
    {
        if (hovering)
        {
            _targetMapTilesHovering.Visible = false;

            if (IsMelee(purpose))
            {
                foreach (var targetTiles in _targetMeleeTileMapsHovering.Values)
                    targetTiles.Clear();
            }
            else
            {
                foreach (var targetTiles in _targetNormalTileMapsHovering.Values) 
                    targetTiles.Clear();
            }
            
            return;
        }
        
        _targetMapTiles.Visible = false;

        if (IsMelee(purpose))
        {
            foreach (var targetTiles in _targetMeleeTileMaps.Values)
                targetTiles.Clear();
            
            foreach (var tileInstance in _targetMeleeTileInstances) 
                tileInstance.TargetType = TargetType.None;
            
            _targetMeleeTileInstances.Clear();
            _meleeTilesAreTargeted = false;
        }
        else
        {
            foreach (var targetTiles in _targetNormalTileMaps.Values) 
                targetTiles.Clear();
            
            foreach (var tileInstance in _targetNormalTileInstances) 
                tileInstance.TargetType = TargetType.None;
            
            _targetNormalTileInstances.Clear();
            _normalTilesAreTargeted = false;
        }
    }
    
    public void ClearPath()
    {
        foreach (var tileMap in _pathTileMaps.Values)
        {
            tileMap.Clear();
        }
    }
    
    public void ClearCache()
    {
        ClearAvailableTilesCache(true);
        ClearAvailableTilesCache(false);
    }
    
    private Vector2Int GetMapPositionFromGlobalPosition(Vector2 globalPosition, ElevatableTileMap tileMap) 
        => (tileMap.LocalToMap(globalPosition - tileMap.Position + tileMap.Offset) - _tilemapOffset)
            .ToVector2();
    
    private HashSet<Tiles.TileInstance> GetUpdatedTargetTileInstances(IEnumerable<Tiles.TileInstance> targets, 
        bool hovering, TargetPurpose purpose)
    {
        var targetTileInstances = IsMelee(purpose) 
            ? _targetMeleeTileInstances 
            : _targetNormalTileInstances;

        if (hovering) 
            return targetTileInstances;
        
        foreach (var target in targets)
        {
            var targetType = IsMelee(purpose) ? TargetType.Melee : TargetType.Normal;

            target.TargetType = targetType;
            targetTileInstances.Add(target);

            if (purpose is TargetPurpose.Placement or TargetPurpose.AbilityOnTiles
                or TargetPurpose.AttackMeleeOnTiles)
                continue;
            
            foreach (var occupant in target.GetOccupants())
            {
                foreach (var occupiedTile in occupant.EntityOccupyingTiles)
                {
                    occupiedTile.TargetType = targetType;
                    targetTileInstances.Add(occupiedTile);
                }
            }
        }
        
        return targetTileInstances;
    }
    
    private static Dictionary<int, ICollection<Tiles.TileInstance>> SplitIntoElevations(
        IEnumerable<Tiles.TileInstance> tiles)
    {
        var result = new Dictionary<int, ICollection<Tiles.TileInstance>>();
        foreach (var tile in tiles)
        {
            var elevation = tile.YSpriteOffset;
            if (result.ContainsKey(elevation) is false)
                result[elevation] = new List<Tiles.TileInstance>();

            result[elevation].Add(tile);
        }

        return result;
    }
    
    private Dictionary<int, (AvailableTiles, AvailableHoveringTiles)> GetAndPrepareAllElevationsOfAvailableTileMaps(
        IEnumerable<int> elevations)
    {
        var result = new Dictionary<int, (AvailableTiles, AvailableHoveringTiles)>();
        foreach (var elevation in elevations)
        {
            PrepareElevation(elevation);
            result[elevation] = (_availableTilesVisual[elevation], _availableTilesHovering[elevation]);
        }

        return result;
    }
    
    private Dictionary<int, TargetTiles> GetAndPrepareAllElevationsOfTargetTileMap(IEnumerable<int> elevations, 
        bool hovering, bool isMelee)
    {
        var result = new Dictionary<int, TargetTiles>();
        foreach (var elevation in elevations)
        {
            PrepareElevation(elevation);
            result[elevation] = hovering switch
            {
                false when isMelee => _targetMeleeTileMaps[elevation],
                false when isMelee is false => _targetNormalTileMaps[elevation],
                true when isMelee => _targetMeleeTileMapsHovering[elevation],
                true when isMelee is false => _targetNormalTileMapsHovering[elevation],
                _ => _targetNormalTileMaps[elevation],
            };
        }

        return result;
    }
    
    private Dictionary<int, PathTiles> GetAndPrepareAllElevationsOfPathTileMap(IEnumerable<int> elevations)
    {
        var result = new Dictionary<int, PathTiles>();
        foreach (var elevation in elevations)
        {
            PrepareElevation(elevation);
            result[elevation] = _pathTileMaps[elevation];
        }

        return result;
    }
    
    private void PrepareElevation(int elevation)
    {
        if (_preparedElevations.Add(elevation) is false) 
            return;
        
        // Available tiles
        var availableTiles = AvailableTiles.InstantiateAsChild(_alpha);
        var availableHoveringTiles = AvailableHoveringTiles.InstantiateAsChild(_alpha);
            
        availableTiles.SetElevation(elevation);
        availableHoveringTiles.SetElevation(elevation);
        
        _availableTilesVisual[elevation] = availableTiles;
        _availableTilesHovering[elevation] = availableHoveringTiles;
        
        // Target tiles
        var targetTiles = TargetTiles.InstantiateAsChild(_alpha);
        var targetTilesHovering = TargetTiles.InstantiateAsChild(_alpha);
        var targetMeleeTiles = TargetMeleeTiles.InstantiateAsChild(_alpha);
        var targetMeleeTilesHovering = TargetMeleeTiles.InstantiateAsChild(_alpha);
        
        targetTiles.SetElevation(elevation);
        targetTilesHovering.SetElevation(elevation);
        targetMeleeTiles.SetElevation(elevation);
        targetMeleeTilesHovering.SetElevation(elevation);
            
        _targetNormalTileMaps[elevation] = targetTiles;
        _targetNormalTileMapsHovering[elevation] = targetTilesHovering;
        _targetMeleeTileMaps[elevation] = targetMeleeTiles;
        _targetMeleeTileMapsHovering[elevation] = targetMeleeTilesHovering;
        
        // Path tiles
        var pathTiles = PathTiles.InstantiateAsChild(this);
        pathTiles.SetElevation(elevation);
        _pathTileMaps[elevation] = pathTiles;
    }
    
    
    private bool AvailableTilesCachedFor(EntityNode entity, bool hovering) => hovering
        ? _availableHoveringTilesCachedEntity != null 
          && _availableHoveringTilesCachedEntity.Equals(entity.InstanceId) 
          && _availableHoveringTilesCachedEntityPosition.Equals(entity.EntityPrimaryPosition)
        : _availableTilesCachedEntity != null 
          && _availableTilesCachedEntity.Equals(entity.InstanceId) 
          && _availableTilesCachedEntityPosition.Equals(entity.EntityPrimaryPosition);

    private void ShowCachedAvailableTiles(bool hovering)
    {
        foreach (var tileMap in hovering 
                     ? _availableTilesHovering.Values.Cast<TileMapLayer>() 
                     : _availableTilesVisual.Values)
            tileMap.Visible = true;
    }

    private void ClearAvailableTilesCache(bool hovering)
    {
        if (hovering)
        {
            _availableHoveringTilesCachedEntity = null;
            return;
        }

        _availableTilesCache = [];
        _availableTilesCachedEntity = null;
    }
    
    private void CacheAvailableTiles(EntityNode entity, bool hovering, IEnumerable<Tiles.TileInstance> availableTiles)
    {
        if (hovering)
        {
            _availableHoveringTilesCachedEntity = entity.InstanceId;
            _availableHoveringTilesCachedEntityPosition = entity.EntityPrimaryPosition;
            return;
        }

        _availableTilesCachedEntity = entity.InstanceId;
        _availableTilesCachedEntityPosition = entity.EntityPrimaryPosition;
        _availableTilesCache = availableTiles;
    }

    private int GetZIndexAt(Vector2Int position, int elevation) 
        => _zIndexesByPositionAndElevation.ContainsKey((position, elevation))
            ? _zIndexesByPositionAndElevation[(position, elevation)] 
            : 0;

    private void OnEntityZIndexUpdated(EntityNode entity, int to)
    {
        var positionsWithElevation = entity.ProvidedHighGroundHeightByOccupyingPosition;
        foreach (var (position, elevation) in positionsWithElevation)
        {
            if (elevation is 0)
                continue;
            
            _zIndexesByPositionAndElevation[(position, elevation)] = to;
            
            if (_preparedElevations.Contains(elevation) is false)
                continue;

            var godotPosition = position.ToGodotVector2();
            _availableTilesVisual[elevation].SetTileZIndex(godotPosition, to);
            _availableTilesHovering[elevation].SetTileZIndex(godotPosition, to);
            _targetNormalTileMaps[elevation].SetTileZIndex(godotPosition, to);
            _pathTileMaps[elevation].SetTileZIndex(godotPosition, to);
            foreach (var ((_, _, _, ofElevation), tileMap) in _previewTileMaps)
            {
                if (ofElevation == elevation)
                    tileMap.SetTileZIndex(godotPosition, to);
            }
        }
    }
    
    private void OnHighGroundUpdated(HighGroundProvider provider, bool isAdded) => ClearCache();
}
