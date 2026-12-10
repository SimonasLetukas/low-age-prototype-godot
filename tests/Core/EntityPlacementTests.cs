using FluentAssertions;
using LowAgeCommon;
using MultipurposePathfinding;

namespace LowAgeTests.Core;

using Tile = LowAgeCore.Tile;

/// <summary>
/// Creating core entities and placing them: validity (general rules and buildable placement validators),
/// candidates and confirmed placement.
/// </summary>
public class EntityPlacementTests
{
    private readonly TileGrid _grid = new(new Vector2Int(3, 1), CoreTestData.Blueprint.Tiles);
    private readonly ResourceLedger _resources = new(CoreTestData.Blueprint, [CoreTestData.Uee]);
    private readonly ResearchState _research = new(CoreTestData.Blueprint, [CoreTestData.Uee]);

    public EntityPlacementTests()
    {
        foreach (var x in Enumerable.Range(0, 3))
        {
            var position = new Vector2Int(x, 0);
            _grid.AddGroundTile(position, x == 2 ? TileId.Mountains : TileId.Grass);
            _grid.SetPoint(new Point { Id = x, Position = position, HighGroundAscensionLevel = 0, IsHighGround = false });
        }
    }

    private Tile? At(int x) => _grid.GetTile(new Vector2Int(x, 0), false);

    private LowAgeCore.Unit UnitInProduction()
    {
        var unit = (LowAgeCore.Unit)new EntityRegistry().Create(CoreTestData.Blueprint.Entities.Units.First(),
            CoreTestData.Uee, Guid.NewGuid());
        var buildable = (Data.Buildable)CoreTestData.Blueprint.Behaviours
            .First(b => b.Id.Equals(BehaviourId.Shared.UnitInProductionBuildable));
        unit.ApplyBehaviour(new Buildable<object>(buildable, _resources), null, false);
        return unit;
    }

    private bool Validity(LowAgeCore.Entity entity, Tile? tile, bool requiresTargetTiles = false)
        => entity.DeterminePlacementValidity([tile], requiresTargetTiles, false, _resources, _research,
            CoreTestData.Blueprint);

    [Fact]
    public void Create_ShouldBuildTheEntityOfTheBlueprintType_AndAddIt()
    {
        var registry = new EntityRegistry();
        var added = new List<LowAgeCore.Entity>();
        registry.Added += added.Add;
        var id = Guid.NewGuid();

        var created = registry.Create(CoreTestData.Blueprint.Entities.Structures.First(), CoreTestData.Uee, id);

        created.Should().BeOfType<LowAgeCore.Structure>();
        created.InstanceId.Should().Be(id);
        added.Should().Equal(created);
        registry.GetById(id).Should().BeSameAs(created);
    }

    [Fact]
    public void Validity_ShouldApplyTheBuildablesPlacementValidators()
    {
        var sut = UnitInProduction();
        sut.StartPlacement(canBePlacedOnTheWholeMap: true);

        Validity(sut, At(0)).Should().BeTrue();
        Validity(sut, At(2)).Should().BeFalse("units in production cannot be placed on mountains");
        Validity(sut, null).Should().BeFalse("the tile must exist");
    }

    [Fact]
    public void Validity_ShouldIgnoreTargetTiles_WhenTheEntityCanGoAnywhere()
    {
        var anywhere = UnitInProduction();
        anywhere.StartPlacement(canBePlacedOnTheWholeMap: true);
        var onTargets = UnitInProduction();
        onTargets.StartPlacement(canBePlacedOnTheWholeMap: false);

        Validity(anywhere, At(0), requiresTargetTiles: true).Should().BeTrue();
        Validity(onTargets, At(0), requiresTargetTiles: true).Should().BeFalse("the tile is not a target tile");
    }

    [Fact]
    public void Candidate_ShouldBeDestroyed_WhenItsPlacementIsInvalid()
    {
        var sut = UnitInProduction();
        sut.StartPlacement(false);
        Validity(sut, At(2));

        sut.TryBecomeCandidate().Should().BeFalse();
        sut.Lifecycle.IsBeingDestroyed.Should().BeTrue();
    }

    [Fact]
    public void Placing_ShouldNeedACandidate_AndOtherwiseDestroyTheEntity()
    {
        var notCandidate = UnitInProduction();
        notCandidate.TryPlace().Should().BeFalse();
        notCandidate.Lifecycle.IsBeingDestroyed.Should().BeTrue();

        var sut = UnitInProduction();
        sut.StartPlacement(false);
        Validity(sut, At(0));
        sut.TryBecomeCandidate().Should().BeTrue();
        sut.TryPlace().Should().BeTrue();
        sut.Lifecycle.IsCandidate.Should().BeFalse();
    }

    [Fact]
    public void ConfirmedPlacement_ShouldPlaceTheEntityWhereTheServerDecided()
    {
        var sut = UnitInProduction();

        sut.ForceCandidate(new Vector2Int(1, 0), creationToken: 7);

        sut.TryPlace().Should().BeTrue();
        sut.PrimaryPosition.Should().Be(new Vector2Int(1, 0));
        sut.CreationToken.Should().Be(7);
    }
}
