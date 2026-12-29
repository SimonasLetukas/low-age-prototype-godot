using FluentAssertions;
using Godot;
using LowAgeVisualData;
using LowAgeVisualData.Collections;

namespace LowAgeTests;

/// <summary>The map's tile set, built from the visual data's collections and the images of the game.</summary>
public class MapTileSetTests
{
    private static readonly Vector2I[] Square = [new(0, 0), new(1, 0), new(0, 1), new(1, 1)];

    private static MapTileSet Build() => new(VisualBlueprint.FromCollections());

    private static TileMapLayer Layer(MapTileSet set) => new() { TileSet = set.TileSet };

    /// <summary>The patches of the entities, each once (those sharing an image share their tiles).</summary>
    private static IEnumerable<Patch> Patches => VisualBlueprint.FromCollections().Entities
        .Select(visual => visual.Look).OfType<Patch>()
        .DistinctBy(patch => (patch.Tiles.Image, patch.Tiles.Layout));

    [GodotFact]
    public void EveryLook_ShouldHaveItsOwnTerrainAndImage()
    {
        var sut = Build();

        var all = TileVisualsCollection.Get().Select(visual => sut.Of(visual.Id))
            .Concat(MaskVisualsCollection.Get().Select(visual => sut.Of(visual.Id)))
            .Concat(MapVisualsCollection.Get().Select(visual => sut.Of(visual.Id)))
            .Concat(Patches.Select(sut.Of))
            .ToList();

        all.Select(tiles => (tiles.TerrainSet, tiles.Terrain)).Should().OnlyHaveUniqueItems();
        all.Select(tiles => tiles.SourceId).Should().OnlyHaveUniqueItems();
        sut.TileSet.GetSourceCount().Should().Be(all.Count);
    }

    [GodotFact]
    public void EveryLook_ShouldDrawAllItsTiles_ConnectedAndPlain()
    {
        var sut = Build();
        var looks = TileVisualsCollection.Get().Select(visual => (Name: visual.Id.ToString(), Tiles: sut.Of(visual.Id)))
            .Concat(MaskVisualsCollection.Get().Select(visual => (visual.Id.ToString(), sut.Of(visual.Id))))
            .Concat(MapVisualsCollection.Get().Select(visual => (visual.Id.ToString(), sut.Of(visual.Id))))
            .Concat(Patches.Select(patch => (patch.Image, sut.Of(patch))));

        foreach (var (name, tiles) in looks)
        {
            using var connected = Layer(sut);
            using var plain = Layer(sut);

            tiles.DrawConnected(connected, Square);
            tiles.DrawPlain(plain, Square);

            connected.GetUsedCells().Should().BeEquivalentTo(Square, $"{name} is drawn everywhere, also at its edges");
            plain.GetUsedCells().Should().BeEquivalentTo(Square);
            Square.Select(plain.GetCellAtlasCoords).Should().OnlyContain(at => at == tiles.Plain);
        }
    }

    [GodotFact]
    public void Edges_ShouldConnectOnlyToTheirNeighbours()
    {
        var sut = Build();
        var marsh = sut.Of(TileId.Marsh);
        using var layer = Layer(sut);

        marsh.DrawConnected(layer, Square);

        var connections = Square.Select(position => Enum.GetValues<TileSet.CellNeighbor>()
            .Where(neighbour => layer.GetCellTileData(position).IsValidTerrainPeeringBit(neighbour)
                                && layer.GetCellTileData(position).GetTerrainPeeringBit(neighbour) == marsh.Terrain)
            .Select(neighbour => layer.GetNeighborCell(position, neighbour)));
        connections.Should().AllSatisfy(neighbours => neighbours.Should().HaveCount(2).And.BeSubsetOf(Square));
    }

    [GodotFact]
    public void ErasedFog_ShouldBeGone_AndTheRestShouldCloseUp()
    {
        var sut = Build();
        var fog = sut.Of(LookId.Fog);
        using var layer = Layer(sut);
        fog.DrawConnected(layer, Square);

        fog.EraseConnected(layer, [Square[0], Square[1], Square[2]]);

        layer.GetUsedCells().Should().Equal(Square[3]);
        layer.GetCellTileData(Square[3]).GetTerrainPeeringBit(TileSet.CellNeighbor.TopLeftSide).Should().Be(-1);
        layer.GetCellTileData(Square[3]).GetTerrainPeeringBit(TileSet.CellNeighbor.TopRightSide).Should().Be(-1);
    }

    [GodotFact]
    public void Weights_ShouldComeFromTheLook()
    {
        var sut = Build();
        var look = TileVisualsCollection.Get().First(visual => visual.Id.Equals(TileId.Grass)).Look;
        var source = (TileSetAtlasSource)sut.TileSet.GetSource(sut.Of(TileId.Grass).SourceId);

        var weights = Enumerable.Range(0, source.GetTilesCount())
            .Select(source.GetTileId)
            .OrderBy(at => at.Y).ThenBy(at => at.X)
            .Select(at => source.GetTileData(at, 0).Probability);

        weights.Should().Equal(look.Weights);
    }
}
