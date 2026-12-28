using FluentAssertions;
using LowAgeCommon;

namespace LowAgeTests.Core.Rules;

/// <summary>
/// A closing path's lock (<see cref="LowAgeCore.Locks"/>): who stands on its owner decides it, looked at once every
/// applied event is over.
/// </summary>
public class LockTests : GameTestBed
{
    private static readonly Data.Doodad Crate = new(new DoodadId("test-crate"), "", "", occupiesSpace: true);

    /// <summary>A UEE structure 2×1 whose tiles are high ground and a closing path of one step up.</summary>
    private readonly LowAgeCore.Structure _gate;

    private readonly LowAgeCore.Ascendable _path;

    public LockTests()
    {
        _gate = HighGroundStructure(new Vector2Int(2, 2), new Vector2Int(2, 1), ascendable: true);
        _path = _gate.Behaviours.OfType<LowAgeCore.Ascendable>().Single();
    }

    private bool Opened => _path.Opened;

    private void LookAtTheLocks() => Sut.Locks.Update();

    private LowAgeCore.Unit OnTheGate(Player player, int x) => PlacedUnit(player, at: new Vector2Int(x, 2),
        onHighGround: true);

    [Fact]
    public void AClosingPath_ShouldStartLocked_AndStayLocked_WithNobodyOnIt()
    {
        LookAtTheLocks();

        Opened.Should().BeFalse();
    }

    [Fact]
    public void Enemies_AloneOnItsOwner_ShouldOpenIt_ForEveryoneAfterTheyLeft_UntilItsSideAloneLocksIt()
    {
        var enemy = OnTheGate(CoreTestData.Revelators, 2);
        LookAtTheLocks();
        Opened.Should().BeTrue("only an enemy stands on it");

        enemy.Destroy(null);
        LookAtTheLocks();
        Opened.Should().BeTrue("nobody on it changes nothing");

        OnTheGate(CoreTestData.Uee, 3);
        LookAtTheLocks();
        Opened.Should().BeFalse("only its side stands on it");
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void BothSidesOnItsOwner_ShouldChangeNothing(bool openBefore)
    {
        OnTheGate(openBefore ? CoreTestData.Revelators : CoreTestData.Uee, 2);
        LookAtTheLocks();
        Opened.Should().Be(openBefore);

        OnTheGate(openBefore ? CoreTestData.Uee : CoreTestData.Revelators, 3);
        LookAtTheLocks();

        Opened.Should().Be(openBefore, "a mix keeps the lock as it was");
    }

    [Fact]
    public void AnOccupyingDoodadStandingForAnEnemyUnit_ShouldCountAsThatUnit()
    {
        var enemy = PlacedUnit(CoreTestData.Revelators, at: new Vector2Int(6, 6));
        var crate = (LowAgeCore.Doodad)Sut.Entities.Create(Crate, CoreTestData.Revelators, Guid.NewGuid());
        crate.CreateAround(new Vector2Int(2, 2), true, new Vector2Int(MapSize, MapSize), null);
        crate.ApplyBehaviour(new LowAgeCore.Tether(new Data.Tether(new BehaviourId("test-tied"), "", "",
                source: Location.Origin, extendsSelection: true)),
            new LowAgeCore.EffectChain(Sut.Effects, TeleportToHighGround.Id, [crate], enemy.Player, enemy), false);
        crate.Lifecycle.RemoveCost();
        crate.ForceCandidate(new Vector2Int(2, 2), 0);
        crate.TryPlace();
        crate.AimedAt.Should().Be(enemy);

        LookAtTheLocks();

        Opened.Should().BeTrue("the crate stands for the enemy unit");
    }

    [Fact]
    public void ALockChange_ShouldLetEnemiesOntoThePath_AndShutThemOutAgain()
    {
        var enemyMover = PlacedUnit(CoreTestData.Revelators, at: new Vector2Int(2, 4));
        bool EnemyReachesThePath() => Sut.Movement.GetReach(enemyMover)
            .Any(point => point.IsHighGround && point.Position.Equals(new Vector2Int(2, 2)));
        EnemyReachesThePath().Should().BeFalse("locked");

        var enemy = OnTheGate(CoreTestData.Revelators, 3);
        LookAtTheLocks();
        EnemyReachesThePath().Should().BeTrue("open");

        enemy.Destroy(null);
        OnTheGate(CoreTestData.Uee, 3);
        LookAtTheLocks();
        EnemyReachesThePath().Should().BeFalse("locked again");
    }
}
