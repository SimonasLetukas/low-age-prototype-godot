using FluentAssertions;
using LowAgeCommon;
using LowAgeRunner;
using LowAgeTests.Core;
using static LowAgeTests.Runner.GameplayTestBlueprint;

namespace LowAgeTests.Runner;

using Build = LowAgeCore.Build;
using Entity = LowAgeCore.Entity;
using Structure = LowAgeCore.Structure;
using Unit = LowAgeCore.Unit;

/// <summary>
/// Scenario section E (testing.md, "Scenario sections and names"): an entity placed, but not confirmed by the server yet,
/// is only on its player's peer. A passive's effect that every peer applies meanwhile (at the start of the planning phase,
/// arriving after a quick player placed something) must do the same everywhere, whatever the content makes it do.
/// </summary>
public class UnconfirmedPlacementScenarios
{
    private static readonly AbilityId Restless = new("test-restless");
    private static readonly UnitId Herald = new("test-herald");
    private static readonly UnitId Grown = new("test-grown");

    private static Player A => CoreTestData.Revelators;
    private static Player B => CoreTestData.Uee;

    /// <summary>
    /// The gameplay content with a herald, whose passive searches around it as each planning phase starts and runs the
    /// effect on what it finds.
    /// </summary>
    private static ScenarioBuilder With(Data.Effect effect, IList<IFilterItem> finds, int within, EntityId[] factionA,
        EntityId[] factionB, string map)
    {
        var content = Content(factionA, factionB);
        content.Effects.Add(effect);
        content.Effects.Add(new Data.Search(new EffectId("test-restless-search"), new Circle(within), SearchHeight.All,
            finds, [SearchTriggerFlag.AppliedOnPlanningPhaseStart], [effect.Id], Location.Self));
        content.Abilities.Add(new Data.Passive(Restless, "Restless", "",
            periodicSearchEffect: new EffectId("test-restless-search")));
        content.Entities.Units.Add(TestBlueprints.Unit(Herald.ToString(), abilities: [Restless]));
        content.Entities.Units.Add(TestBlueprints.Unit(Grown.ToString(), size: 2));
        return new ScenarioBuilder(content).WithPlayers(A, B).WithMap(map)
            .WithOptions(new GameOptions(UseLineOfSight: false, ResearchEnabled: true));
    }

    /// <summary>
    /// The player acts at once when the turn's planning phase starts, before any peer's passives have arrived.
    /// </summary>
    private static void AtOnceIn(int turn, Peer peer, Action act)
    {
        var acted = false;
        peer.EventApplied += (_, _, _) =>
        {
            if (acted || peer.Game.Turns.CurrentTurn != turn
                      || peer.Game.Turns.CurrentPhase.Equals(TurnPhase.Planning) is false)
                return;
            acted = true;
            act();
        };
    }

    private static Entity Place(Peer peer, Build build, EntityId what, Vector2Int at)
    {
        var preview = peer.LocalPlayer.BeginPlacement(build, what);
        preview.MoveTo(at).Should().BeTrue($"{what} can be placed at {at}");
        peer.LocalPlayer.ConfirmPlacement(preview).Message.Should().BeNullOrEmpty();
        return preview.Entity;
    }

    /// <summary>What was placed no longer fits: it is cancelled, on its player's peer too, and what it cost is back.</summary>
    private static void ShouldHaveLostItsPlace(LowAgeRunner.Session session, Entity placed, int material)
    {
        foreach (var peer in session.Peers)
        {
            peer.Game.Entities.GetById(placed.InstanceId).Should().BeNull();
            Play.Stockpile(peer, A, Material).Should().Be(material);
        }

        session.Log.OfType<EntityCandidatePlacementCancelledEvent>().Should()
            .ContainSingle(cancelled => cancelled.InstanceId.Equals(placed.InstanceId));
    }

    private static void PlayOn(LowAgeRunner.Session session)
    {
        Play.EndPlanningPhase(session);
        Play.PlayActionPhase(session);
        Play.Turn(session);
    }

    private const string Together = """
        ..........
        ..........
        ..00......
        ..00......
        ....11....
        ....11....
        ..........
        ..........
        """;

    /// <summary>
    /// The game without a placement (where the unit stands after the passives), then the same game with a marker placed
    /// on a tile the unit is about to take.
    /// </summary>
    /// <returns>The session, the marker and where the unit stands in the game without it.</returns>
    private static (LowAgeRunner.Session Session, Entity Marker, HashSet<Vector2Int> Expected) WithTheWayBlocked(Func<ScenarioBuilder> scenario,
        EntityId unit)
    {
        var free = scenario().Start().Peer(A);
        var after = Play.EntityOf<Unit>(free, A, unit).OccupyingPositions.ToHashSet();

        var session = scenario().Build();
        var peerA = session.Peer(A);
        Entity? marker = null;
        AtOnceIn(1, peerA, () =>
        {
            var build = (Build)Play.Own(peerA, Builder).GetAbility(Construct)!;
            var at = after.First(position => peerA.Game.Map!.Grid.GetTile(position, false)!.IsOccupied() is false);
            marker = Place(peerA, build, Marker, at);
        });
        session.Start();
        marker.Should().NotBeNull();
        return (session, marker!, after);
    }

    [Fact]
    public void E23_AUnitReplacedByALargerOne_ShouldGrowAlikeOnEveryPeer_WhateverItsPlayerJustPlacedNextToIt()
    {
        var (session, marker, expected) = WithTheWayBlocked(() => With(
            new Data.CreateEntity(new EffectId("test-grow"), Grown, replaces: true),
            [new SpecificFlag(FilterFlag.Self)], 0, [Builder, Herald], [Fighter], Together), Grown);

        ShouldHaveLostItsPlace(session, marker, 17);
        foreach (var peer in session.Peers)
            Play.EntityOf<Unit>(peer, A, Grown).OccupyingPositions.Should().BeEquivalentTo(expected);
        PlayOn(session);
    }

    [Fact]
    public void E23_APush_ShouldGoAsFarOnEveryPeer_WhateverThePushedUnitsPlayerJustPlacedBehindIt()
    {
        var (session, marker, expected) = WithTheWayBlocked(() => With(
            new Data.Force(new EffectId("test-push"), Location.Origin, 1),
            [new SpecificEntity(Fighter)], 9, [Fighter, Builder], [Herald], Together), Fighter);

        ShouldHaveLostItsPlace(session, marker, 17);
        foreach (var peer in session.Peers)
            Play.EntityOf<Unit>(peer, A, Fighter).OccupyingPositions.Should().BeEquivalentTo(expected);
        PlayOn(session);
    }

    [Fact]
    public void E23_ATowerFalling_ShouldCancelWhatItsPlayerJustPlacedOnIt_WithoutHurtingIt()
    {
        var session = With(new Data.Damage(new EffectId("test-blight"), DamageType.Pure, new Data.Amount(1)),
            [new SpecificEntity(Belfry)], 20, [GameplayTestBlueprint.Yard, Leader, Mechanic, Fighter], [Herald],
            Fortifications.FortField).Start();
        var peerA = session.Peer(A);
        Fortifications.RaiseSteps(peerA, new Vector2Int(3, 4), new Vector2Int(4, 4));
        Fortifications.RaiseOn(peerA, Rampart, new Vector2Int(5, 4));
        Fortifications.RaiseOn(peerA, Belfry, new Vector2Int(6, 4));
        Play.EndPlanningPhase(session);
        SetBelfrysHealth(session, 5);
        var mechanic = PlacementAndBuildingScenarios.Mechanics(peerA)[0];
        Fortifications.WalkTo(session, mechanic, new Vector2Int(5, 4), highGround: true);
        SetBelfrysHealth(session, 1);
        LowAgeCore.Actor? turret = null;
        var health = 0f;
        var material = Play.Stockpile(peerA, A, Material);
        AtOnceIn(peerA.Game.Turns.CurrentTurn + 1, peerA, () =>
        {
            turret = (LowAgeCore.Actor)Place(peerA, PlacementAndBuildingScenarios.AssembleOf(mechanic), Turret, new Vector2Int(6, 4));
            health = turret.Stats.Health!.CurrentAmount;
        });
        Play.PlayActionPhase(session);

        ShouldHaveLostItsPlace(session, turret!, material);
        turret!.Stats.Health!.CurrentAmount.Should().Be(health, "it never fell: only its player's peer had it");
        foreach (var peer in session.Peers)
            peer.Game.Entities.All.Should().NotContain(entity => entity.Blueprint.Id.Equals(Belfry));
        PlayOn(session);
    }

    private static void SetBelfrysHealth(LowAgeRunner.Session session, int health)
    {
        foreach (var peer in session.Peers)
        {
            var stat = Play.EntityOf<Structure>(peer, A, Belfry).Stats.Health!;
            stat.Apply(Change.SetMax, health);
            stat.Apply(Change.SetCurrent, health);
        }
    }
}
