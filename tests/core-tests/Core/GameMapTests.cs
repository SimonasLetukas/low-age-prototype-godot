using FluentAssertions;
using LowAgeCommon;
using MultipurposePathfinding;

namespace LowAgeTests.Core;

using Game = LowAgeCore.Game;

/// <summary>
/// The core game map: tiles and pathfinding kept in step with occupation and high ground.
/// </summary>
public class GameMapTests
{
    private const int Size = 6;

    private readonly Game _game = new(new TestContent().With(TestBlueprints.Unit(vision: 4)).Build(), 
        [CoreTestData.Uee, CoreTestData.Revelators],
        CoreTestData.Uee);
    private readonly GameMap _sut;

    public GameMapTests()
    {
        _sut = _game.CreateMap(new Vector2Int(Size, Size), new FakeMapView());
        _sut.Initialize(IterateVector2Int.Positions(new Vector2Int(Size, Size))
            .Select(position => (position, TileId.Grass))
            .ToList());
    }

    private LowAgeCore.Unit Unit(Player player, Vector2Int at) =>
        new(TestBlueprints.Unit(vision: 4), player, Guid.NewGuid())
        {
            PrimaryPosition = at
        };

    private bool CanReach(Vector2Int to, Team team) => _sut.Pathfinding
        .GetAvailablePoints(Vector2Int.Zero, Size * 2, false, LowHighGroundConnector.Default, team, 1)
        .Any(point => point.Position.Equals(to));

    [Fact]
    public void CreateMap_ShouldSetTheMapSize_AndCreateItsGrid()
    {
        _game.Map.Should().BeSameAs(_sut);
        _game.MapSize.Should().Be(new Vector2Int(Size, Size));
        _sut.Grid.Size.Should().Be(new Vector2Int(Size, Size));
    }

    [Fact]
    public void Occupation_ShouldBlockEnemies_UntilTheEntityLeaves()
    {
        var blocker = Unit(CoreTestData.Revelators, new Vector2Int(2, 2));

        _sut.AddOccupation(blocker).Should().ContainSingle();
        _sut.Pathfinding.ClearCache();
        CanReach(new Vector2Int(2, 2), CoreTestData.Uee.Team).Should().BeFalse();

        _sut.RemoveOccupation(blocker).Should().ContainSingle();
        _sut.Pathfinding.ClearCache();
        CanReach(new Vector2Int(2, 2), CoreTestData.Uee.Team).Should().BeTrue();
    }

    [Fact]
    public void HighGround_ShouldCreateHighGroundTiles_AndNotifyTheViews()
    {
        var structure = new LowAgeCore.Structure(
            TestBlueprints.Structure(size: new Vector2Int(2, 2)),
            CoreTestData.Uee, Guid.NewGuid()) { PrimaryPosition = new Vector2Int(1, 1) };
        var highGround = new LowAgeCore.HighGround(new Data.HighGround(new BehaviourId("test-high-ground"), "", "",
            [new Area(Vector2Int.Zero, Vector2Int.One)]));
        structure.ApplyBehaviour(highGround, null, false);
        var updates = new List<bool>();
        _sut.HighGroundUpdated += (_, added) => updates.Add(added);

        _sut.AddHighGround(highGround);
        _sut.RemoveHighGround(highGround);

        _sut.Grid.GetTile(new Vector2Int(1, 1), true).Should().NotBeNull();
        updates.Should().Equal(true, false);
    }

    [Fact]
    public void UpdateVision_ShouldHideEverything_ThenRevealWhatEachActorSees()
    {
        var unit = Unit(CoreTestData.Uee, new Vector2Int(0, 0));
        var view = new FakeMapView();
        _sut.AddVision(unit, null, view);
        _sut.Grid.GetTile(new Vector2Int(0, 0), false)!.IsVisibleTo(CoreTestData.Uee).Should().BeTrue();

        view.Log.Clear();
        _sut.UpdateVision([], view);

        _sut.Grid.GetTile(new Vector2Int(0, 0), false)!.IsVisibleTo(CoreTestData.Uee).Should().BeFalse();
        view.Log.Should().ContainSingle().Which.Should().StartWith("hidden ").And.NotBe("hidden 0");

        view.Log.Clear();
        _sut.UpdateVision([unit], view);

        view.Log.Should().Equal("hidden 0", "vision");
        _sut.Grid.GetTile(new Vector2Int(0, 0), false)!.IsVisibleTo(CoreTestData.Uee).Should().BeTrue();
        _sut.Grid.GetTile(new Vector2Int(0, 0), false)!.IsVisibleTo(CoreTestData.Revelators).Should().BeFalse();
    }

    [Fact]
    public void MoveUnit_ShouldSeeLeaveMoveAndOccupy_InThatOrder_AndReportTheMove()
    {
        var unit = Unit(CoreTestData.Uee, new Vector2Int(0, 0));
        unit.RestoreMovement();
        _game.Entities.Add(unit);
        _sut.AddOccupation(unit);
        var moved = new List<float>();
        var passed = new List<Vector2Int>();
        _game.Entities.UnitMoved += (_, spent, tiles) =>
        {
            moved.Add(spent);
            passed.AddRange(tiles.Select(tile => tile.Position));
        };
        var view = new FakeMapView();
        var path = new[] { new Vector2Int(0, 0), new Vector2Int(1, 0), new Vector2Int(2, 0) }
            .Select(position => _sut.Grid.GetTile(position, false)!.Point.Id);

        var spent = _sut.MoveUnit(unit, path, view).MovementSpent;

        view.Log.Should().Equal("vision", "left 1", "moved 3", "occupied 1");
        spent.Should().Be(2f);
        moved.Should().Equal(2f);
        passed.Should().BeEquivalentTo([new Vector2Int(0, 0), new Vector2Int(1, 0), new Vector2Int(2, 0)]);
        unit.PrimaryPosition.Should().Be(new Vector2Int(2, 0));
        _sut.Grid.GetTile(new Vector2Int(2, 0), false)!.GetOccupants().Should().Equal(unit);
        _sut.Grid.GetTile(new Vector2Int(0, 0), false)!.IsOccupied().Should().BeFalse();
    }
}
