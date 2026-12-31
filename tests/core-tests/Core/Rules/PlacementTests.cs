using FluentAssertions;
using LowAgeCommon;

namespace LowAgeTests.Core.Rules;

using Game = LowAgeCore.Game;

/// <summary>
/// Placing entities: starting entities, cancelling candidates, the server's confirmations.
/// </summary>
public class PlacementTests : GameTestBed
{
    [Fact]
    public void PlaceStartingEntities_ShouldPlaceThePlayersFactionsStartingEntitiesAsCandidates_AndRequestThem()
    {
        var requests = new List<EntityPlacedRequestEvent>();
        Sut.EventRequested += gameEvent => requests.Add((EntityPlacedRequestEvent)gameEvent);
        var startingEntities = Content.Factions.First(f => f.Id.Equals(CoreTestData.Uee.Faction))
            .GetStartingSetup(null).Entities;

        Sut.LocalPlayer!.PlaceStartingEntities(new Area(new Vector2Int(0, 0), new Vector2Int(4, 4)));

        requests.Should().HaveCount(startingEntities.Count);
        requests.Select(r => r.BlueprintId).Should().Equal(startingEntities);
        foreach (var request in requests)
        {
            var entity = Sut.Entities.GetById(request.InstanceId)!;
            entity.Lifecycle.IsCandidate.Should().BeTrue();
            entity.Player.Should().Be(CoreTestData.Uee);
            request.ActorRotation.Should().Be(IsometricRotation.BottomLeft, 
                "the map's centre is diagonal (ties face along y)");
            Sut.Map!.Grid.GetTile(entity.PrimaryPosition, false)!.GetOccupants().Should().Contain(entity);
        }
        View.Log.Should().Contain(entry => entry.StartsWith("occupied"));
    }

    [Fact]
    public void AStartingEntity_ShouldBeJudgedOnTheTilesItCoversOnceTurned()
    {
        var wide = TestBlueprints.Structure("test-wide", size: new Vector2Int(3, 1));
        var content = new TestContent().With(Plain).With(wide, Big).With(StartingBuildable)
            .With(new Data.Faction(FactionId.Uee, "", "", [], TestBlueprints.Start([Big.Id, wide.Id]))).Build();
        foreach (var corner in new[] { new Vector2Int(0, 0), new Vector2Int(5, 0), new Vector2Int(0, 5), new Vector2Int(5, 5) })
        {
            var game = new Game(content, [CoreTestData.Uee, CoreTestData.Revelators], CoreTestData.Uee);
            game.CreateMap(new Vector2Int(MapSize, MapSize), View).Initialize(GrassTiles(MapSize));

            game.LocalPlayer!.PlaceStartingEntities(new Area(corner, new Vector2Int(3, 3)));

            game.Entities.All.Should().HaveCount(2);
            game.Entities.All.SelectMany(entity => entity.OccupyingPositions).Should()
                .OnlyHaveUniqueItems($"nothing overlaps in the corner at {corner}")
                .And.OnlyContain(position => position.IsInBoundsOf(new Vector2Int(MapSize, MapSize)));
        }
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void ApplyConfirmed_ShouldPlaceNothing_WhereAUnitCameInTheWayMeanwhile(bool isThisPeersCandidate)
    {
        var player = isThisPeersCandidate ? CoreTestData.Uee : CoreTestData.Revelators;
        var at = new Vector2Int(2, 2);
        var id = Guid.NewGuid();
        if (isThisPeersCandidate)
        {
            var candidate = Sut.CreateEntity(Plain, player, id, []);
            candidate.PrimaryPosition = at;
            candidate.Lifecycle.ForceCandidate();
        }
        var inTheWay = Sut.CreateEntity(Plain, CoreTestData.Revelators, Guid.NewGuid(), []);
        inTheWay.ForceCandidate(at, 1);
        inTheWay.TryPlace();

        Sut.Apply(new EntityPlacedResponseEvent
        {
            BlueprintId = Plain.Id, MapPosition = at, InstanceId = id, ActorRotation = IsometricRotation.BottomRight,
            PlayerStableId = player.StableId, CreationToken = 2, Cost = []
        }, Host);

        Sut.Entities.GetById(id).Should().BeNull();
        Sut.Map!.Grid.GetTile(at, false)!.GetOccupants().Should().Equal(inTheWay);
    }

    [Fact]
    public void CancelCandidate_ShouldDestroyThePlayersCandidate_AndRequestTheCancellationOnce()
    {
        var blueprint = Plain;
        var own = Sut.CreateEntity(blueprint, CoreTestData.Uee, Guid.NewGuid(), []);
        own.ForceCandidate(new Vector2Int(2, 2), 1);
        var others = Sut.CreateEntity(blueprint, CoreTestData.Revelators, Guid.NewGuid(), []);
        others.ForceCandidate(new Vector2Int(4, 4), 2);
        var requested = new List<IGameEvent>();
        Sut.EventRequested += requested.Add;

        Sut.LocalPlayer!.CancelCandidate(others).Message.Should().Be("Cannot execute actions for another player.");
        Sut.LocalPlayer!.CancelCandidate(own).IsValid.Should().BeTrue();

        others.Lifecycle.IsBeingDestroyed.Should().BeFalse("only the player's own candidates are cancelled");
        own.Lifecycle.IsBeingDestroyed.Should().BeTrue();
        requested.Should().ContainSingle().Which.Should().BeOfType<EntityCandidatePlacementCancelledEvent>()
            .Which.InstanceId.Should().Be(own.InstanceId);
    }

    [Fact]
    public void EntityPlaced_ShouldCreateAnotherPlayersEntity_FaceItsRotation_AndPlaceIt()
    {
        var blueprint = Plain;
        var instanceId = Guid.NewGuid();

        Sut.Apply(new EntityPlacedResponseEvent
        {
            BlueprintId = blueprint.Id, MapPosition = new Vector2Int(1, 1), Cost = [], InstanceId = instanceId,
            ActorRotation = IsometricRotation.TopLeft, PlayerStableId = CoreTestData.Revelators.StableId,
            CreationToken = 7
        }, Host).Should().BeTrue();

        var entity = (LowAgeCore.Unit)Sut.Entities.GetById(instanceId)!;
        entity.Player.Should().Be(CoreTestData.Revelators);
        entity.Rotation.Should().Be(IsometricRotation.TopLeft);
        entity.CreationToken.Should().Be(7);
        entity.PrimaryPosition.Should().Be(new Vector2Int(1, 1));
        entity.Lifecycle.IsCompleted.Should().BeTrue("an entity without a cost is placed complete");
        Sut.Map!.Grid.GetTile(new Vector2Int(1, 1), false)!.GetOccupants().Should().Equal(entity);
        View.Log.Should().Equal("occupied 1");
        Host.Log.Should().Equal("placed True");
    }
}
