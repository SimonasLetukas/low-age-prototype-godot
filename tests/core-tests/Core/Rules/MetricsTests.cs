using FluentAssertions;
using LowAgeCommon;

namespace LowAgeTests.Core.Rules;

using Game = LowAgeCore.Game;

/// <summary>
/// The game's statistics: a row per turn for this peer's player only, published when the next planning phase starts.
/// </summary>
public class MetricsTests : GameTestBed
{
    private readonly List<MetricsRow> _published = [];

    public MetricsTests() => Sut.Metrics.Published += _published.Add;

    [Fact]
    public void ATurnsRow_ShouldHoldThisPlayersStatistics_AndBePublishedAtTheNextPlanningPhase()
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

        var row = _published.Should().ContainSingle().Subject;
        row.PlayerStableId.Should().Be(CoreTestData.Uee.StableId);
        row.Turn.Should().Be(1);
        row.FinalMeleeDamageDone.Should().Be(3);
        row.MeleeDamageReceived.Should().Be(2);
        row.NumberOfUnits.Should().Be(0, "counted at the turn's start, before the units were placed");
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
