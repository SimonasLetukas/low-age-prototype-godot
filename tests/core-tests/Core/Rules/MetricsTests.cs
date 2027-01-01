using FluentAssertions;
using LowAgeCommon;

namespace LowAgeTests.Core.Rules;

using Game = LowAgeCore.Game;

/// <summary>
/// The game's statistics: a row per player and turn and what happened, published when the next planning phase starts or
/// the game is over.
/// </summary>
public class MetricsTests : GameTestBed
{
    private readonly List<MetricsRow> _published = [];
    private readonly List<MetricsHappening> _happened = [];

    public MetricsTests()
    {
        Sut.Metrics.Published += _published.Add;
        Sut.Metrics.HappeningsPublished += _happened.AddRange;
    }

    [Fact]
    public void ATurnsRow_ShouldHoldEachPlayersStatistics_AndBePublishedAtTheNextPlanningPhase()
    {
        Sut.Apply(new ActionPhaseStartedEvent { Turn = 0 }, Host); // turn 0 ends right away: planning phase 1
        var own = PlacedUnit(CoreTestData.Uee, meleeAttack: 3);
        var enemy = PlacedUnit(CoreTestData.Revelators, meleeAttack: 2, at: new Vector2Int(1, 0));

        Sut.Apply(new EntityAttackedEvent { SourceId = own.InstanceId, TargetId = enemy.InstanceId,
            AttackType = AttackType.Melee }, Host);
        Sut.Apply(new EntityAttackedEvent { SourceId = enemy.InstanceId, TargetId = own.InstanceId,
            AttackType = AttackType.Melee }, Host);
        _published.Should().BeEmpty("turn 1 is not over yet");

        Sut.Apply(new ActionPhaseStartedEvent { Turn = 1 }, Host); // nobody can act: planning phase 2

        _published.Should().HaveCount(2, "one for each player").And.OnlyContain(row => row.Turn == 1);
        var row = _published.Single(each => each.PlayerStableId == CoreTestData.Uee.StableId);
        row.FinalMeleeDamageDone.Should().Be(3);
        row.MeleeDamageReceived.Should().Be(2);
        row.NumberOfUnits.Should().Be(0, "counted at the turn's start, before the units were placed");
        var other = _published.Single(each => each.PlayerStableId == CoreTestData.Revelators.StableId);
        (other.FinalMeleeDamageDone, other.MeleeDamageReceived).Should().Be((2, 3));
    }

    [Fact]
    public void WhoHurtWhom_ShouldBeOneHappeningATurn_WithAllItsDamage()
    {
        Sut.Apply(new ActionPhaseStartedEvent { Turn = 0 }, Host);
        var own = PlacedUnit(CoreTestData.Uee, meleeAttack: 3);
        var enemy = PlacedUnit(CoreTestData.Revelators, meleeAttack: 2, at: new Vector2Int(1, 0));

        for (var i = 0; i < 2; i++)
            Sut.Apply(new EntityAttackedEvent { SourceId = own.InstanceId, TargetId = enemy.InstanceId, AttackType = AttackType.Melee }, Host);
        Sut.Apply(new ActionPhaseStartedEvent { Turn = 1 }, Host);

        var hit = _happened.Should().ContainSingle(each => each.Kind == MetricsHappeningKind.Hit).Subject;
        (hit.PlayerStableId, hit.Turn, hit.InstanceId, hit.OtherInstanceId, hit.Amount, hit.IsAgainstEnemy).Should()
            .Be((CoreTestData.Uee.StableId, 1, own.InstanceId, enemy.InstanceId, 6, true));
        (hit.X, hit.Y).Should().Be((1, 0));
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void ALostGame_ShouldPublishItsLastTurn_TheDefeatedPlayersEntitiesBeingNoLossesOfTheirOwn(bool isResigned)
    {
        Sut.Apply(new ActionPhaseStartedEvent { Turn = 0 }, Host);
        PlacedUnit(CoreTestData.Uee, meleeAttack: 3);
        PlacedUnit(CoreTestData.Revelators, meleeAttack: 2, at: new Vector2Int(1, 0));

        Sut.Apply(isResigned ? new PlayerResignedEvent { PlayerStableId = CoreTestData.Revelators.StableId }
            : new GameLostEvent { PlayerStableId = CoreTestData.Revelators.StableId }, Host);

        _published.Select(row => (row.PlayerStableId, row.Turn)).Should().BeEquivalentTo([(0, 1), (1, 1)]);
        _happened.Should().ContainSingle(each => each.Kind == (isResigned ? MetricsHappeningKind.Resigned : MetricsHappeningKind.Defeated))
            .Which.PlayerStableId.Should().Be(CoreTestData.Revelators.StableId);
        _happened.Should().NotContain(each => each.Kind == MetricsHappeningKind.Lost);
    }

    [Fact]
    public void AGameWithoutAPerspective_ShouldPublishNothing()
    {
        var server = new Game(Content, [CoreTestData.Uee, CoreTestData.Revelators], null);
        var published = new List<MetricsRow>();
        server.Metrics.Published += published.Add;

        server.Apply(new ActionPhaseStartedEvent { Turn = 0 }, Host);
        server.Apply(new ActionPhaseStartedEvent { Turn = 1 }, Host);

        published.Should().BeEmpty();
    }
}
