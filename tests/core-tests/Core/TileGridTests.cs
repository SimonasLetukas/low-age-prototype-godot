using FluentAssertions;
using LowAgeCommon;
using MultipurposePathfinding;

namespace LowAgeTests.Core;

/// <summary>
/// Core tiles and the tile grid: lookups, terrain, high ground, occupation and vision, on real tile blueprints.
/// </summary>
public class TileGridTests
{
    private static int _nextPointId;

    private static Point PointAt(Vector2Int position, bool isHighGround = false) => new()
    {
        Id = _nextPointId++, Position = position, HighGroundAscensionLevel = 0, IsHighGround = isHighGround
    };

    private static TileGrid Grass(int size)
    {
        var grid = new TileGrid(new Vector2Int(size, size), TestContent.DefaultTiles);
        foreach (var position in IterateVector2Int.Positions(new Vector2Int(size, size)))
        {
            grid.AddGroundTile(position, TileId.Grass);
            grid.SetPoint(PointAt(position));
        }
        return grid;
    }

    private static LowAgeCore.Unit Unit(Player player) =>
        new(TestBlueprints.Unit(), player, Guid.NewGuid());

    [Fact]
    public void GetTile_ShouldFindGroundTiles_AndNothingOutsideTheMap()
    {
        var sut = Grass(3);

        sut.GetTile(new Vector2Int(1, 2), false)!.Terrain.Should().Be(Terrain.Grass);
        sut.GetTile(new Vector2Int(1, 2), true).Should().BeNull();
        sut.GetTile(new Vector2Int(3, 0), false).Should().BeNull();
        sut.GetTerrain(new Vector2Int(-1, 0)).Should().Be(Terrain.Mountains, "outside the map counts as mountains");
    }

    [Fact]
    public void HighGround_ShouldBeAddedOnce_AndBeVisibleWhenTheGroundBelowIs()
    {
        var sut = Grass(3);
        var added = new List<LowAgeCore.Tile>();
        var removed = new List<LowAgeCore.Tile>();
        sut.TileAdded += added.Add;
        sut.TileRemoved += removed.Add;
        var position = new Vector2Int(1, 1);

        var (tile, created) = sut.EnsureHighGroundTile(position);
        sut.EnsureHighGroundTile(position).Created.Should().BeFalse();
        var highPoint = PointAt(position, isHighGround: true);
        sut.OnHighGroundPointCreated(highPoint);

        created.Should().BeTrue();
        tile.Terrain.Should().Be(Terrain.HighGround);
        tile.Point.Should().Be(highPoint);
        sut.GetHighestTile(position).Should().BeSameAs(tile);
        added.Should().Equal(tile);

        tile.IsVisibleTo(CoreTestData.Uee).Should().BeFalse();
        sut.GetTile(position, false)!.AddVisibleTo(CoreTestData.Uee);
        tile.IsVisibleTo(CoreTestData.Uee).Should().BeTrue();

        sut.OnHighGroundPointRemoved(highPoint);
        removed.Should().Equal(tile);
        sut.GetHighestTile(position)!.IsHighGroundTile.Should().BeFalse();
    }

    [Fact]
    public void Occupation_ShouldIgnoreOccupantsBeingDestroyed()
    {
        var tile = Grass(1).GetTile(Vector2Int.Zero, false)!;
        var first = Unit(CoreTestData.Uee);
        var second = Unit(CoreTestData.Uee);

        tile.AddOccupant(first);
        tile.AddOccupant(second);
        tile.IsOccupiedBy<LowAgeCore.Unit>().Should().BeTrue();
        tile.IsOccupied(second).Should().BeTrue();

        first.Lifecycle.TryBeginDestroy();
        tile.GetOccupants().Should().Equal(second);
        tile.GetFirstOccupantOrNull().Should().BeNull("the first occupant is being destroyed");
        tile.IsOccupied().Should().BeFalse();
        tile.GetLastOccupantOrNull().Should().Be(second);

        tile.RemoveOccupant(first);
        tile.GetFirstOccupantOrNull().Should().Be(second);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void AVisionOfZero_ShouldRevealOnlyWhereItIsSeenFrom(bool useLineOfSight)
    {
        var sut = Grass(9);
        var at = new Vector2Int(4, 4);
        var revealed = new List<LowAgeCore.Tile>();

        sut.AddVision([new VisionSource(at, false)], 0, CoreTestData.Uee, useLineOfSight, revealed.Add);

        revealed.Select(tile => tile.Position).Should().Equal(at);
    }

    [Fact]
    public void AddVision_ShouldRevealACircle_ToThePlayer_AndClearVisionShouldHideAll()
    {
        var sut = Grass(9);
        var revealed = new List<LowAgeCore.Tile>();

        sut.AddVision([new VisionSource(new Vector2Int(4, 4), false)], 1, CoreTestData.Uee, useLineOfSight: false, revealed.Add);

        revealed.Should().NotBeEmpty();
        revealed.Should().OnlyContain(t => t.IsVisibleTo(CoreTestData.Uee) && t.IsVisibleTo(CoreTestData.Revelators) == false);
        revealed.Select(t => t.Position).Should().Contain(new Vector2Int(4, 4));
        revealed.Select(t => t.Position).Should().NotContain(new Vector2Int(0, 0));
        sut.RevealedTilesByAllPlayers.Should().BeEquivalentTo(revealed);

        var hidden = new List<LowAgeCore.Tile>();
        sut.ClearVision(hidden.Add);

        hidden.Should().BeEquivalentTo(revealed);
        revealed.Should().OnlyContain(t => t.IsVisibleTo(CoreTestData.Uee) == false);
        sut.RevealedTilesByAllPlayers.Should().BeEmpty();
    }

    [Fact]
    public void AddVision_AndClearVision_ShouldTellOfTheHighGroundAboveTheGround_SeenAndHiddenWithIt()
    {
        var sut = Grass(9);
        var position = new Vector2Int(4, 4);
        sut.EnsureHighGroundTile(position);
        sut.OnHighGroundPointCreated(PointAt(position, isHighGround: true));
        var above = sut.GetTile(position, true)!;
        var revealed = new List<LowAgeCore.Tile>();

        sut.AddVision([new VisionSource(position, false)], 1, CoreTestData.Uee, useLineOfSight: false, revealed.Add);

        revealed.Should().Contain(above).And.OnlyHaveUniqueItems();
        above.IsVisibleTo(CoreTestData.Uee).Should().BeTrue();
        sut.RevealedTilesByAllPlayers.Should().NotContain(above, "it is seen through the ground below");

        var hidden = new List<LowAgeCore.Tile>();
        sut.ClearVision(hidden.Add);

        hidden.Should().BeEquivalentTo(revealed, "whoever stands on the high ground is hidden too");
        above.IsVisibleTo(CoreTestData.Uee).Should().BeFalse();
    }

    [Fact]
    public void AddVision_WithLineOfSight_ShouldBeBlockedByMountains()
    {
        var sut = new TileGrid(new Vector2Int(7, 1), TestContent.DefaultTiles);
        for (var x = 0; x < 7; x++)
        {
            var position = new Vector2Int(x, 0);
            sut.AddGroundTile(position, x == 2 ? TileId.Mountains : TileId.Grass);
            sut.SetPoint(PointAt(position));
        }

        var revealed = new List<LowAgeCore.Tile>();
        sut.AddVision([new VisionSource(Vector2Int.Zero, false)], 5, CoreTestData.Uee, useLineOfSight: true, revealed.Add);

        revealed.Select(t => t.Position.X).Should().Contain(1).And.NotContain(4, "the mountain at 2 blocks the view");
    }

    [Theory]
    [InlineData(false, false)]
    [InlineData(true, true)]
    public void AddVision_WithLineOfSight_ShouldBeBlockedByHighGround_OnlyForASourceOnTheGround(bool fromHighGround,
        bool seesBeyond)
    {
        var sut = new TileGrid(new Vector2Int(7, 1), TestContent.DefaultTiles);
        for (var x = 0; x < 7; x++)
        {
            var position = new Vector2Int(x, 0);
            sut.AddGroundTile(position, TileId.Grass);
            sut.SetPoint(PointAt(position));
        }
        foreach (var x in new[] { 0, 1, 2 })
        {
            var position = new Vector2Int(x, 0);
            sut.EnsureHighGroundTile(position);
            sut.OnHighGroundPointCreated(PointAt(position, isHighGround: true));
        }

        var revealed = new List<LowAgeCore.Tile>();
        sut.AddVision([new VisionSource(Vector2Int.Zero, fromHighGround)], 5, CoreTestData.Uee, useLineOfSight: true,
            revealed.Add);

        revealed.Select(t => t.Position.X).Should().Contain(1);
        if (seesBeyond)
            revealed.Select(t => t.Position.X).Should().Contain([3, 4], "from high ground, the view goes over it");
        else
            revealed.Select(t => t.Position.X).Should().NotContain(3, "the high ground at 1 blocks the view");
    }

    [Fact]
    public void AddVision_WithLineOfSight_ShouldFollowTheHighGround_AsItComesAndGoes()
    {
        var sut = Grass(7);
        var highGround = PointAt(new Vector2Int(2, 0), isHighGround: true);
        List<int> SeenInTheRow()
        {
            var revealed = new List<LowAgeCore.Tile>();
            sut.AddVision([new VisionSource(Vector2Int.Zero, false)], 5, CoreTestData.Uee, useLineOfSight: true,
                revealed.Add);
            return revealed.Where(tile => tile.Position.Y == 0).Select(tile => tile.Position.X).ToList();
        }

        SeenInTheRow().Should().Contain(4);
        sut.OnHighGroundPointCreated(highGround);
        SeenInTheRow().Should().NotContain(4, "the new high ground at 2 blocks the view");
        sut.OnHighGroundPointRemoved(highGround);
        SeenInTheRow().Should().Contain(4, "it is gone");
    }

    [Fact]
    public void GetDilated_ShouldCoverSquaresFromThePoints_WithinTheMap()
    {
        var sut = Grass(4);

        sut.GetDilated([PointAt(new Vector2Int(2, 2)), PointAt(new Vector2Int(3, 3))], 2)
            .Select(t => t.Position)
            .Should().BeEquivalentTo([
                new Vector2Int(2, 2), new Vector2Int(3, 2), new Vector2Int(2, 3), new Vector2Int(3, 3)
            ]);
    }

    [Fact]
    public void PlacementRules_ShouldNeedTiles_Vision_ThePlacementArea_AndNoUnitsOrReservations()
    {
        var sut = Grass(2);
        IList<LowAgeCore.Tile?> tiles = [sut.GetTile(Vector2Int.Zero, false), sut.GetTile(Vector2Int.One, false)];

        PlacementRules.IsGenerallyValid([tiles[0], null], CoreTestData.Uee, null, false).Should().BeFalse();
        PlacementRules.IsGenerallyValid(tiles, CoreTestData.Uee, null, requiresVision: true).Should().BeFalse();
        tiles[1]!.AddVisibleTo(CoreTestData.Uee);
        PlacementRules.IsGenerallyValid(tiles, CoreTestData.Uee, null, requiresVision: true).Should().BeTrue();

        HashSet<LowAgeCore.Tile> area = [];
        PlacementRules.IsGenerallyValid(tiles, CoreTestData.Uee, area.Contains, false).Should().BeFalse();
        area.Add(tiles[0]!);
        PlacementRules.IsGenerallyValid(tiles, CoreTestData.Uee, area.Contains, false).Should().BeTrue();

        var coming = Unit(CoreTestData.Revelators);
        tiles[1]!.Reservation = new Reservation { Tile = tiles[1]!, For = coming, HoverTarget = coming };
        PlacementRules.IsGenerallyValid(tiles, CoreTestData.Uee, null, false).Should()
            .BeFalse("an entity is coming to a tile there");
        tiles[1]!.Reservation = null;

        tiles[0]!.AddOccupant(coming);
        PlacementRules.IsGenerallyValid(tiles, CoreTestData.Uee, null, false).Should().BeFalse();
    }
}
