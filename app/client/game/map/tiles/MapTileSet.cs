using System;
using System.Collections.Generic;
using System.Linq;
using Godot;
using LowAgeVisualData;

/// <summary>
/// The tile set of the map's layers, built from every tile look of the visual data (terrain, masks, map looks and
/// entities' patches): an atlas source for each look's image and a terrain for each look, whose connections come from
/// the look's layout.
/// </summary>
public class MapTileSet
{
    private static MapTileSet? _instance;

    /// <summary>The tile set of the game's visual data, built when first needed.</summary>
    public static MapTileSet Instance => _instance ??= new MapTileSet(VisualData.Instance.Blueprint);

    public TileSet TileSet { get; } = new()
    {
        TileShape = TileSet.TileShapeEnum.Isometric,
        TileLayout = TileSet.TileLayoutEnum.DiamondDown,
        TileSize = TileSize
    };

    private static readonly Vector2I TileSize = new(Constants.TileWidth, Constants.TileHeight);

    private readonly Dictionary<TileId, MapTiles> _tilesByTileId = new();
    private readonly Dictionary<MaskId, MapTiles> _tilesByMaskId = new();
    private readonly Dictionary<LookId, MapTiles> _tilesByLookId = new();
    private readonly Dictionary<(string Image, TileLayoutId Layout), MapTiles> _tilesOfPatches = new();

    public MapTileSet(VisualBlueprint visuals)
    {
        // One terrain set for each TileMatch
        TileSet.AddTerrainSet();
        TileSet.SetTerrainSetMode((int)TileMatch.Sides, TileSet.TerrainMode.Sides);
        TileSet.AddTerrainSet();
        TileSet.SetTerrainSetMode((int)TileMatch.Corners, TileSet.TerrainMode.Corners);

        var layouts = visuals.TileLayouts.ToDictionary(layout => layout.Id);
        foreach (var visual in visuals.Tiles)
            _tilesByTileId[visual.Id] = Add(visual.Id.ToString(), visual.Look, layouts[visual.Look.Layout]);
        foreach (var visual in visuals.Masks)
            _tilesByMaskId[visual.Id] = Add(visual.Id.ToString(), visual.Look, layouts[visual.Look.Layout])
                with { Tint = Color.FromHtml(visual.Tint) };
        foreach (var visual in visuals.Map)
            _tilesByLookId[visual.Id] = Add(visual.Id.ToString(), visual.Look, layouts[visual.Look.Layout]);
        foreach (var patch in visuals.Entities.Select(visual => visual.Look).OfType<Patch>())
        {
            if (_tilesOfPatches.ContainsKey(KeyOf(patch.Tiles)) is false)
                _tilesOfPatches[KeyOf(patch.Tiles)] = Add(patch.Tiles.Image, patch.Tiles, layouts[patch.Tiles.Layout]);
        }
    }

    public MapTiles Of(TileId id) => _tilesByTileId[id];

    public MapTiles Of(MaskId id) => _tilesByMaskId[id];

    public MapTiles Of(LookId id) => _tilesByLookId[id];

    /// <summary>The tiles of a patch's look (patches sharing an image share their tiles).</summary>
    public MapTiles Of(Patch patch) => _tilesOfPatches[KeyOf(patch.Tiles)];

    private static (string, TileLayoutId) KeyOf(TileLook look) => (look.Image, look.Layout);

    private MapTiles Add(string name, TileLook look, TileLayout layout)
    {
        var texture = CachedResources.Load<Texture2D>(look.Image);
        var source = new TileSetAtlasSource { Texture = texture, TextureRegionSize = TileSize };
        var sourceId = TileSet.AddSource(source);

        var terrainSet = (int)layout.Match;
        var terrain = TileSet.GetTerrainsCount(terrainSet);
        TileSet.AddTerrain(terrainSet);
        TileSet.SetTerrainName(terrainSet, terrain, name);

        var tiles = layout.TilesOf(look, texture.GetWidth() / TileSize.X, texture.GetHeight() / TileSize.Y);
        foreach (var tile in tiles)
        {
            var position = PositionOf(tile);
            source.CreateTile(position);
            var data = source.GetTileData(position, 0);
            data.TerrainSet = terrainSet;
            data.Terrain = terrain;
            data.Probability = tile.Weight;
            foreach (var (connection, neighbour) in Neighbours)
                if (tile.Connections.HasFlag(connection))
                    data.SetTerrainPeeringBit(neighbour, terrain);
        }

        var all = layout.Match is TileMatch.Sides ? TileConnections.Sides : TileConnections.Corners;
        var plain = tiles.FirstOrDefault(tile => tile.Connections == all) ?? tiles[0];
        var alone = tiles.FirstOrDefault(tile => tile.Connections is TileConnections.None);

        return new MapTiles(terrainSet, terrain, sourceId, PositionOf(plain), new AtlasTexture
        {
            Atlas = texture,
            Region = new Rect2(PositionOf(alone ?? plain) * TileSize, TileSize)
        }, HasEdges: alone is not null);
    }

    private static Vector2I PositionOf(LookTile tile) => new(tile.Column, tile.Row);

    private static readonly (TileConnections, TileSet.CellNeighbor)[] Neighbours =
    [
        (TileConnections.TopLeft, TileSet.CellNeighbor.TopLeftSide),
        (TileConnections.TopRight, TileSet.CellNeighbor.TopRightSide),
        (TileConnections.BottomLeft, TileSet.CellNeighbor.BottomLeftSide),
        (TileConnections.BottomRight, TileSet.CellNeighbor.BottomRightSide),
        (TileConnections.Top, TileSet.CellNeighbor.TopCorner),
        (TileConnections.Right, TileSet.CellNeighbor.RightCorner),
        (TileConnections.Bottom, TileSet.CellNeighbor.BottomCorner),
        (TileConnections.Left, TileSet.CellNeighbor.LeftCorner)
    ];
}
