using FluentAssertions;
using LowAgeCommon;
using LowAgeRunner;
using LowAgeTests.Core;
using static LowAgeTests.Runner.GameplayTestBlueprint;

namespace LowAgeTests.Runner;

using Actor = LowAgeCore.Actor;
using Build = LowAgeCore.Build;
using Entity = LowAgeCore.Entity;
using Structure = LowAgeCore.Structure;
using Target = LowAgeCore.Target;
using Unit = LowAgeCore.Unit;

/// <summary>
/// Scenario section E (testing.md, "Scenario sections and names") (entities, placement and building), on the gameplay test
/// blueprint. The test mine (on a material tile, 80 essence, up to 2 builders) takes 3 turns with faction A's 30
/// essence a turn.
/// </summary>
public class PlacementAndBuildingScenarios
{
    /// <summary>Material tiles and a mountain around faction A's start, faction B in sight.</summary>
    private const string Yard = """
        s..^....
        .00^....
        s00.....
        ........
        ........
        ......11
        ......11
        """;

    private static Player A => CoreTestData.Revelators;
    private static Player B => CoreTestData.Uee;

    [Fact]
    public void E1_StartingEntities_ShouldGrowAroundTheirPlayersStartArea_FacingTheCentre_NotOverlapping_AndComplete()
    {
        var session = Scenario().Start();

        foreach (var peer in session.Peers)
        {
            var map = peer.Game.Map!;
            map.StartingAreas[A.StableId].Should().NotBe(map.StartingAreas[B.StableId]);
            var centres = map.StartingAreas.ToDictionary(pair => pair.Key,
                pair => StartingPlacement.AreaCenter(pair.Value));
            var occupied = new HashSet<Vector2Int>();
            foreach (var entity in peer.Game.Entities.All.OfType<Actor>())
            {
                // Placement grows the entities around the start area (they may reach past it), so each is nearest
                // to its own player's area
                var area = map.StartingAreas[entity.Player.StableId];
                centres.MinBy(pair => Distance(entity.PrimaryPosition, pair.Value)).Key
                    .Should().Be(entity.Player.StableId, $"{entity.Blueprint.Id} grows around its player's start area");
                entity.OccupyingPositions.Should().OnlyContain(position => occupied.Add(position), "nothing overlaps");
                entity.Lifecycle.IsCompleted.Should().BeTrue();
                entity.Stats.Health!.CurrentAmount.Should().Be(entity.Stats.Health.MaxAmount);
                entity.Rotation.Should().Be(StartingPlacement.Facing(StartingPlacement.MapCenter(map.Size),
                    StartingPlacement.AreaCenter(area)), "it faces the map centre");
            }

            Play.Stockpile(peer, A, Storage).Should().Be(20, "the leader's stash (a passive) works");
        }
    }

    [Fact]
    public void E2_APlacementPreview_ShouldBeValidOnlyOnFreeTilesInTheArea_RefusedOutside_AndCancellable()
    {
        var session = Scenario([Leader, Builder]).WithMap(Yard).Start();
        var peerA = session.Peer(A);
        var construct = (Build)Play.Own(peerA, Builder).GetAbility(Construct)!;
        var material = Play.Stockpile(peerA, A, Material);
        var preview = peerA.LocalPlayer.BeginPlacement(construct, Marker);

        var area = preview.PlacementArea.ToList();
        preview.MoveTo(area.First(tile => tile.GetOccupants().Any() is false && tile.Terrain.Equals(Terrain.Grass))
            .Position).Should().BeTrue("a free grass tile in the area");
        preview.MoveTo(area.First(tile => tile.IsOccupiedBy<Unit>()).Position).Should().BeFalse("a unit stands there");
        preview.MoveTo(area.First(tile => tile.Terrain.Equals(Terrain.Mountains)).Position)
            .Should().BeFalse("mountains");
        var outside = new Vector2Int(7, 0);
        area.Should().NotContain(tile => tile.Position.Equals(outside));
        preview.MoveTo(outside).Should().BeFalse("outside the build area");

        peerA.LocalPlayer.ConfirmPlacement(preview).IsValid.Should().BeFalse();
        Play.Stockpile(peerA, A, Material).Should().Be(material, "nothing is paid");
        preview.Entity.Lifecycle.State.Should().Be(EntityLifecycleState.InPlacement, "it keeps placing");

        peerA.LocalPlayer.CancelPlacement(preview);
        peerA.Game.Entities.All.Should().NotContain(preview.Entity);
        Play.EndPlanningPhase(session);
        foreach (var peer in session.Peers)
            peer.Game.Entities.All.Should().NotContain(entity => entity.Blueprint.Id.Equals(Marker));
    }

    [Fact]
    public void E3_ACandidate_ShouldBePlacedAfterThePlanningPhase_AtTheSamePlaceAndRotation_OnEveryPeer()
    {
        var session = Scenario([Leader, Builder]).WithMap(Field).Start();
        var peerA = session.Peer(A);
        var preview = peerA.LocalPlayer.BeginPlacement((Build)Play.Own(peerA, Builder).GetAbility(Construct)!, Hall);
        preview.Rotate();
        TryPlace(peerA, preview).IsValid.Should().BeTrue();
        var hall = (Structure)preview.Entity;
        hall.Lifecycle.IsCandidate.Should().BeTrue();
        session.Peer(B).Game.Entities.GetById(hall.InstanceId).Should().BeNull("candidates are the player's own");

        Play.EndPlanningPhase(session);

        foreach (var peer in session.Peers)
        {
            var placed = (Structure)peer.Game.Entities.GetById(hall.InstanceId)!;
            placed.Lifecycle.IsCandidate.Should().BeFalse();
            placed.PrimaryPosition.Should().Be(hall.PrimaryPosition);
            placed.Rotation.Should().Be(hall.Rotation);
        }
    }

    [Fact]
    public void E4_AnEntityWithoutABuildTime_ShouldBeCompleteAtOnce()
    {
        var session = Scenario([Leader, Builder]).WithMap(Yard).Start();
        var peerA = session.Peer(A);
        var preview = peerA.LocalPlayer.BeginPlacement((Build)Play.Own(peerA, Builder).GetAbility(Construct)!, Marker);
        TryPlace(peerA, preview).IsValid.Should().BeTrue();

        Play.EndPlanningPhase(session);

        foreach (var peer in session.Peers)
        {
            var marker = peer.Game.Entities.GetById(preview.Entity.InstanceId)!;
            marker.Lifecycle.IsCompleted.Should().BeTrue();
            marker.CreationProgress.Should().BeNull();
        }
    }

    [Fact]
    public void E5_RotatingAMultiTileStructure_ShouldTurnItsFootprint_AndUnitsShouldStandOnlyOnItsWalkableTiles()
    {
        var session = Scenario([Leader, Builder]).WithMap(Field).Start();
        var peerA = session.Peer(A);
        var preview = peerA.LocalPlayer.BeginPlacement((Build)Play.Own(peerA, Builder).GetAbility(Construct)!, Hall);
        var hall = (Structure)preview.Entity;
        var walkable = hall.Footprint.WalkablePositions.ToList();
        preview.Rotate();
        hall.Footprint.WalkablePositions.Should().NotBeEquivalentTo(walkable, "the walkable column turns with it");
        TryPlace(peerA, preview).IsValid.Should().BeTrue();
        for (var turn = 0; turn < 3 && peerA.Game.Entities.GetById(hall.InstanceId)!.Lifecycle.IsCompleted is false;
             turn++)
            Play.Turn(session);

        foreach (var peer in session.Peers)
        {
            var placed = (Structure)peer.Game.Entities.GetById(hall.InstanceId)!;
            placed.Lifecycle.IsCompleted.Should().BeTrue();
            var walkableTiles = placed.Footprint.WalkablePositionsAt(placed.PrimaryPosition).ToHashSet();
            walkableTiles.Should().HaveCount(3);
            var blocked = placed.OccupyingPositions.Where(position => walkableTiles.Contains(position) is false);
            var targets = peer.Game.Movement.GetMoveTargets(Play.EntityOf<Unit>(peer, A, Builder))
                .Select(point => point.Position).ToHashSet();
            targets.Should().NotIntersectWith(blocked, "only the hall's walkable tiles can be stood on");
        }
    }

    [Fact]
    public void E6_BuildProgress_ShouldGrowTheVitals_KeepVisionAt1_AndCompleteAfterThePredictedTurns()
    {
        var session = Scenario([Leader, Builder]).WithMap(Yard).Start();
        var peerA = session.Peer(A);
        var mine = PlaceMine(peerA, Builders(peerA)[0]);
        var predicted = RemainingTurns(peerA, mine);
        predicted.Should().Be(3, "80 essence at 30 a turn");

        var health = 0f;
        for (var turn = 1; turn < predicted; turn++)
        {
            Play.Turn(session);
            foreach (var peer in session.Peers)
            {
                var building = (Actor)peer.Game.Entities.GetById(mine.InstanceId)!;
                building.Lifecycle.IsCompleted.Should().BeFalse($"after {turn} of {predicted} turns");
                building.Stats.Health!.CurrentAmount.Should().BeGreaterThan(health, "the vitals grow with progress");
                building.Stats.Vision!.CurrentAmount.Should().Be(1, "vision is 1 while being built");
            }

            health = ((Actor)peerA.Game.Entities.GetById(mine.InstanceId)!).Stats.Health!.CurrentAmount;
        }

        Play.Turn(session);

        foreach (var peer in session.Peers)
        {
            var building = (Actor)peer.Game.Entities.GetById(mine.InstanceId)!;
            building.Lifecycle.IsCompleted.Should().BeTrue("completed after the predicted turns");
            building.Stats.Health!.CurrentAmount.Should().Be(building.Stats.Health.MaxAmount);
            building.Stats.Vision!.CurrentAmount.Should().Be(2, "full vision once complete");
        }
    }

    [Fact]
    public void E6_Helpers_ShouldSpeedUpTheBuild_WithDiminishingEfficiency_UpToTheHelperLimit()
    {
        // A material tile in the middle of each start area: every builder is within reach of the mine
        var session = Scenario([Leader, Builder, Builder, Builder]).WithMap("""
            000.....
            0s0.....
            000.....
            ........
            .....111
            .....1s1
            .....111
            """).Start();
        var peerA = session.Peer(A);
        var builders = Builders(peerA);
        var mine = PlaceMine(peerA, builders[0]);
        RemainingTurns(peerA, mine).Should().Be(3, "80 essence at 30 a turn");

        peerA.LocalPlayer.HelpBuild(builders[0], mine).Message
            .Should().Be("Ability action is not available.", "it is building already (its action is taken)");
        peerA.LocalPlayer.HelpBuild(builders[1], mine).IsValid.Should().BeTrue();
        mine.CreationProgress!.CalculateEfficiencyFactor([]).Should().Be(0.75f, "the helper works at half efficiency");
        peerA.LocalPlayer.HelpBuild(builders[2], mine).Message
            .Should().Be("Maximum amount of workers are already working on this.");
        RemainingTurns(peerA, mine).Should().Be(2, "two builders at 0.75 each pay 45 essence a turn");

        Play.Turn(session);
        foreach (var peer in session.Peers)
            peer.Game.Entities.GetById(mine.InstanceId)!.Lifecycle.IsCompleted.Should().BeFalse("45 of 80");
        Play.EndPlanningPhase(session);

        foreach (var peer in session.Peers)
            peer.Game.Entities.GetById(mine.InstanceId)!.Lifecycle.IsCompleted.Should().BeTrue();
    }

    [Fact]
    public void E6_ABuildingDestroyedBeforeItsBuildersWork_ShouldLeaveTheBuilderItsAction_OnEveryPeer()
    {
        var session = Scenario([Fighter, Builder], [Leader]).WithMap(Yard).Start();
        var peerA = session.Peer(A);
        var mine = PlaceMine(peerA, Builders(peerA)[0]);
        Play.Turn(session); // 30 of 80

        // The smite lands before the builder's next step (both when the planning phase ends)
        peerA.LocalPlayer.UseTarget((Target)Play.Own(peerA, Fighter).GetAbility(Smite)!, null, mine)
            .Message.Should().BeNullOrEmpty();
        Play.EndPlanningPhase(session);

        foreach (var peer in session.Peers)
        {
            peer.Game.Entities.GetById(mine.InstanceId).Should().BeNull();
            var builder = Play.EntityOf<Actor>(peer, A, Builder);
            builder.WorkingOn.Should().BeEmpty();
            peer.Game.Turns.CurrentInitiativeQueue.Should().Contain(builder, "it still has its action");
        }

        Play.PlayActionPhase(session);
    }

    [Fact]
    public void E6_Helping_ShouldBeRefused_WhenOneTurnIsEnough_AndBuildingShouldStopAndResume()
    {
        var session = Scenario([Leader, Builder, Builder]).WithMap(Yard).Start();
        var peerA = session.Peer(A);
        var builders = Builders(peerA);
        var mine = PlaceMine(peerA, builders[0]);
        Play.Turn(session); // 30 of 80
        Play.Turn(session); // 60 of 80

        peerA.LocalPlayer.HelpBuild(builders[1], mine).Message
            .Should().Be("There is enough help to finish this in 1 turn.");

        peerA.LocalPlayer.CancelActivations(builders[0]).IsValid.Should().BeTrue("the builder stops");
        Play.Turn(session);
        foreach (var peer in session.Peers)
            peer.Game.Entities.GetById(mine.InstanceId)!.Lifecycle.IsCompleted
                .Should().BeFalse("nobody builds it");

        peerA.LocalPlayer.HelpBuild(builders[0], mine).IsValid.Should().BeTrue("the builder resumes");
        Play.EndPlanningPhase(session);
        foreach (var peer in session.Peers)
            peer.Game.Entities.GetById(mine.InstanceId)!.Lifecycle.IsCompleted.Should().BeTrue();
    }

    [Fact]
    public void E6_AnotherBuilder_ShouldContinueABuildNobodyWorksOn()
    {
        var session = Scenario([Leader, Builder, Builder]).WithMap("""
            000.....
            0s0.....
            000.....
            ........
            .....111
            .....1s1
            .....111
            """).Start();
        var peerA = session.Peer(A);
        var builders = Builders(peerA);
        var mine = PlaceMine(peerA, builders[0]);
        Play.Turn(session); // 30 of 80
        peerA.LocalPlayer.CancelActivations(builders[0]).IsValid.Should().BeTrue("its builder stops");
        mine.CreationProgress!.Helpers.Should().BeEmpty();
        Play.Turn(session);
        foreach (var peer in session.Peers)
            peer.Game.Entities.GetById(mine.InstanceId)!.CreationProgress!.PaidSoFar.Sum(payment => payment.Amount)
                .Should().Be(30, "nobody builds it");

        peerA.LocalPlayer.HelpBuild(builders[1], mine).IsValid.Should().BeTrue("another builder takes it over");
        for (var turn = 0; turn < 3 && peerA.Game.Entities.GetById(mine.InstanceId)!.Lifecycle.IsCompleted is false;
             turn++)
            Play.Turn(session);

        foreach (var peer in session.Peers)
            peer.Game.Entities.GetById(mine.InstanceId)!.Lifecycle.IsCompleted.Should().BeTrue();
    }

    [Fact]
    public void E7_CancellingTheOnlyBuilder_ShouldRemoveTheCandidateAndRefund()
    {
        var session = Scenario([Leader, Builder]).WithMap(Yard).Start();
        var peerA = session.Peer(A);
        var builder = Builders(peerA)[0];
        var material = Play.Stockpile(peerA, A, Material);
        var mine = PlaceMine(peerA, builder);
        Play.Stockpile(peerA, A, Material).Should().Be(material - 4);

        peerA.LocalPlayer.CancelActivations(builder).IsValid.Should().BeTrue();

        peerA.Game.Entities.GetById(mine.InstanceId).Should().BeNull("the candidate nobody builds is removed");
        Play.Stockpile(peerA, A, Material).Should().Be(material, "refunded");
        Play.EndPlanningPhase(session);
        foreach (var peer in session.Peers)
        {
            peer.Game.Entities.GetById(mine.InstanceId).Should().BeNull();
            Play.Stockpile(peer, A, Material).Should().Be(material);
        }
    }

    [Fact]
    public void E7_DestroyingAnEntityBeingBuilt_ShouldStopItsBuilders()
    {
        var session = Scenario([Leader, Builder, Fighter]).WithMap(SmallYard).Start();
        var peerA = session.Peer(A);
        var mine = PlaceMine(peerA, Builders(peerA)[0]);
        Play.Turn(session);

        var peerB = session.Peer(B);
        var smite = (Target)Play.Own(peerB, Fighter).GetAbility(Smite)!;
        peerB.LocalPlayer.UseTarget(smite, null, peerB.Game.Entities.GetById(mine.InstanceId)).IsValid
            .Should().BeTrue();
        Play.Turn(session);

        foreach (var peer in session.Peers)
        {
            peer.Game.Entities.GetById(mine.InstanceId).Should().BeNull("destroyed");
            var construct = (Build)Play.EntityOf<Actor>(peer, A, Builder).GetAbility(Construct)!;
            construct.FocusQueue.Should().BeEmpty("the builder stopped");
        }
    }

    [Fact]
    public void E6_ABuildThatCantBeHelped_ShouldGoOnAlone_UntilItsEntityIsComplete()
    {
        // The hall's production takes no action and can't be helped (like a core building a structure); an archer
        // takes several turns
        var session = Scenario([Hall, Leader]).WithMap(Field).Start();
        var peerA = session.Peer(A);
        var train = (Build)Play.EntityOf<Structure>(peerA, A, Hall).GetAbility(Train)!;
        train.CasterConsumesAction.Should().BeFalse();
        train.Blueprint.CanHelp.Should().BeFalse();
        var preview = peerA.LocalPlayer.BeginPlacement(train, Archer);
        TryPlace(peerA, preview).IsValid.Should().BeTrue();

        var turns = 0;
        for (; turns < 6 && peerA.Game.Entities.GetById(preview.Entity.InstanceId)!.Lifecycle.IsCompleted is false;
             turns++)
        {
            Play.Turn(session);
            var archer = peerA.Game.Entities.GetById(preview.Entity.InstanceId)!;
            if (archer.Lifecycle.IsCompleted)
                break;

            train.FocusQueue.Should().ContainSingle("the hall goes on building the archer (turn {0})", turns + 1)
                .Which.EntityToBuildId.Should().Be(archer.InstanceId);
            archer.CreationProgress!.Helpers.Should().ContainKey(train, "the hall still builds it alone");
        }

        turns.Should().BeGreaterThan(0, "the archer takes more than one turn (otherwise this checks nothing)");
        foreach (var peer in session.Peers)
            peer.Game.Entities.GetById(preview.Entity.InstanceId)!.Lifecycle.IsCompleted.Should()
                .BeTrue("the hall finished it");
        train.FocusQueue.Should().BeEmpty("the build is done");
    }

    [Fact]
    public void E10_AStructure_ShouldNotPlaceALargerUnit_WhereItsTilesCoverWhatItCantStandOn()
    {
        // The hall's walkable area is one column wide: a 2x2 unit on it always covers the hall's other tiles
        var session = Scenario([Hall, Leader]).WithMap(Field).Start();
        var peerA = session.Peer(A);
        var train = (Build)Play.EntityOf<Structure>(peerA, A, Hall).GetAbility(Train)!;

        var brute = peerA.LocalPlayer.BeginPlacement(train, Brute);
        brute.PlacementArea.Should().NotBeEmpty();
        brute.PlacementArea.Where(tile => brute.MoveTo(tile.Position)).Should()
            .BeEmpty("a 2x2 unit on the walkable column covers the hall");
        peerA.LocalPlayer.CancelPlacement(brute);

        var fighter = peerA.LocalPlayer.BeginPlacement(train, Fighter);
        fighter.PlacementArea.Should().Contain(tile => fighter.MoveTo(tile.Position), "a 1x1 unit fits on it");
    }

    [Fact]
    public void E4_E8_E9_AStructure_ShouldProduceAUnitOntoItsWalkableTiles_ThatIsCompleteAndActsInTheNextActionPhase()
    {
        var session = Scenario([Hall, Leader]).WithMap(Field).Start();
        var peerA = session.Peer(A);
        var hall = Play.EntityOf<Structure>(peerA, A, Hall);
        var train = (Build)hall.GetAbility(Train)!;
        var preview = peerA.LocalPlayer.BeginPlacement(train, Fighter);
        preview.PlacementArea.Select(tile => tile.Position)
            .Should().BeEquivalentTo(hall.Footprint.WalkablePositionsAt(hall.PrimaryPosition), "its walkable tiles");
        TryPlace(peerA, preview).IsValid.Should().BeTrue();

        Play.EndPlanningPhase(session);

        foreach (var peer in session.Peers)
        {
            var fighter = (Unit)peer.Game.Entities.GetById(preview.Entity.InstanceId)!;
            fighter.Lifecycle.IsCompleted.Should().BeTrue("a unit without a non-consumable cost completes at once");
            fighter.CreationProgress.Should().BeNull("the build progress is gone");
            Play.Stockpile(peer, A, Weapons).Should().Be(3, "it cost one weapon");
        }

        var actors = new List<Actor>();
        for (var actions = 0; actions < 20 && peerA.Game.Turns.CurrentPhase.Equals(TurnPhase.Action); actions++)
        {
            var actor = peerA.Game.Turns.ActorInAction!;
            actors.Add(actor);
            session.Peer(actor.Player).LocalPlayer.EndTurn();
            session.Run();
        }

        actors.Should().Contain(actor => actor.InstanceId.Equals(preview.Entity.InstanceId),
            "the new fighter acts in the action phase after it was produced");
    }

    [Fact]
    public void E9_OnCompletion_OnBirthPassivesShouldTrigger()
    {
        var session = Scenario([Leader, Builder]).WithMap(Yard).Start();
        var peerA = session.Peer(A);
        var mine = PlaceMine(peerA, Builders(peerA)[0]);
        for (var turn = 0; turn < 3; turn++)
            Play.Turn(session);

        foreach (var peer in session.Peers)
        {
            var built = peer.Game.Entities.GetById(mine.InstanceId)!;
            built.Lifecycle.IsCompleted.Should().BeTrue();
            built.CreationProgress.Should().BeNull();
            built.Behaviours.Select(behaviour => behaviour.Blueprint.Id).Should().Contain(MineIncome,
                "its on-birth passive gave it its income");
        }
    }

    [Fact]
    public void E11_CancellingACandidate_ShouldSendExactlyOneCancellation_AndItShouldNeverBePlaced()
    {
        var session = Scenario([Leader, Builder]).WithMap(Yard).Start();
        var peerA = session.Peer(A);
        var preview = peerA.LocalPlayer.BeginPlacement((Build)Play.Own(peerA, Builder).GetAbility(Construct)!, Marker);
        TryPlace(peerA, preview).IsValid.Should().BeTrue();

        peerA.LocalPlayer.CancelCandidate(preview.Entity);
        Play.EndPlanningPhase(session);

        session.Log.OfType<EntityCandidatePlacementCancelledEvent>()
            .Where(cancellation => cancellation.InstanceId.Equals(preview.Entity.InstanceId))
            .Should().ContainSingle();
        session.Log.OfType<EntityPlacedResponseEvent>()
            .Should().NotContain(placed => placed.InstanceId.Equals(preview.Entity.InstanceId));
        foreach (var peer in session.Peers)
            peer.Game.Entities.GetById(preview.Entity.InstanceId).Should().BeNull();
    }

    /// <summary>Like <see cref="Yard"/>, small enough for faction B to see and reach faction A's start.</summary>
    private const string SmallYard = """
        s..^..
        .00^..
        s00...
        ......
        ....11
        ....11
        """;

    /// <summary>Room for a hall next to faction A's start, faction B in sight.</summary>
    internal const string Field = """
        00......
        00......
        ........
        ........
        ........
        ......11
        ......11
        """;

    private static float Distance(Vector2Int position, (float X, float Y) point)
        => MathF.Sqrt(MathF.Pow(position.X - point.X, 2) + MathF.Pow(position.Y - point.Y, 2));

    internal static ScenarioBuilder MechanicScenario(params EntityId[] factionA)
        => Scenario([GameplayTestBlueprint.Yard, Leader, .. factionA], [Fighter]).WithMap(Fortifications.FortField);

    internal static IList<Unit> Mechanics(Peer peer) => peer.Game.Entities.All.OfType<Unit>()
        .Where(unit => unit.Player.Equals(peer.Player) && unit.Blueprint.Id.Equals(Mechanic))
        .ToList();

    internal static Build AssembleOf(Unit mechanic) => (Build)mechanic.GetAbility(Assemble)!;

    //   0123456789
    // 4 ....MRRM..    four mechanics M around a rig R being placed: the first places it, two help, the fourth is
    // 5 ....MRRM..    refused (the rig takes 3); the three sit out the action phases until it is assembled
    [Fact]
    public void E12_AMachine_ShouldBeAssembledOverTurns_ByMechanicsReachingIt_UpToItsLimit_SittingOutTheActionPhases()
    {
        var session = MechanicScenario(Mechanic, Mechanic, Mechanic, Mechanic).Start();
        var peerA = session.Peer(A);
        var mechanics = Mechanics(peerA);
        Vector2Int[] spots = [new(4, 4), new(4, 5), new(7, 4), new(7, 5)];
        foreach (var (mechanic, spot) in mechanics.Zip(spots))
            Fortifications.WalkTo(session, mechanic, spot, highGround: false);
        Play.PlayActionPhase(session);

        var preview = peerA.LocalPlayer.BeginPlacement(AssembleOf(mechanics[0]), Rig);
        preview.MoveTo(new Vector2Int(5, 4)).Should().BeTrue("its tiles next to the mechanic, in its crowbar's reach");
        peerA.LocalPlayer.ConfirmPlacement(preview).Message.Should().BeNullOrEmpty();
        var rig = preview.Entity;
        peerA.LocalPlayer.HelpBuild(AssembleOf(mechanics[1]), rig).Message.Should().BeNullOrEmpty();
        peerA.LocalPlayer.HelpBuild(AssembleOf(mechanics[2]), rig).Message.Should().BeNullOrEmpty();
        peerA.LocalPlayer.HelpBuild(AssembleOf(mechanics[3]), rig).Message
            .Should().Be("Maximum amount of workers are already working on this.", "the rig takes 3");
        RemainingTurns(peerA, rig).Should().Be(2, "120 essence, 30 a turn from each of the three");

        var started = new List<Guid>();
        session.Peers[0].Game.Turns.AfterInitiativeActionStarted += actor => started.Add(actor.InstanceId);
        Play.Turn(session);
        foreach (var peer in session.Peers)
            peer.Game.Entities.GetById(rig.InstanceId)!.Lifecycle.IsCompleted.Should().BeFalse("90 of 120");
        started.Should().NotContain(mechanics.Take(3).Select(mechanic => mechanic.InstanceId),
            "the assembling mechanics sit out the action phase")
            .And.Contain(mechanics[3].InstanceId, "the one refused acts");

        Play.EndPlanningPhase(session);
        foreach (var peer in session.Peers)
            peer.Game.Entities.GetById(rig.InstanceId)!.Lifecycle.IsCompleted.Should().BeTrue();
    }

    //   0123456789
    // 4 ...ssRB...    steps s up to a rampart R next to a belfry B; one mechanic on the rampart, another below the
    // 5 ......m...    belfry (m): the turret goes onto the belfry only from up next to it, never onto the ground; it
    //                 stands there with the belfry's buff, also in a continued game, and falls with it
    [Fact]
    public void E13_AMachineForATower_ShouldBeAssembledOnlyOntoIt_ByAMechanicUpNextToIt_AndFallWithIt()
    {
        var session = MechanicScenario(Mechanic, Mechanic, Fighter).Start();
        var peerA = session.Peer(A);
        Fortifications.RaiseSteps(peerA, new Vector2Int(3, 4), new Vector2Int(4, 4));
        Fortifications.RaiseOn(peerA, Rampart, new Vector2Int(5, 4));
        Fortifications.RaiseOn(peerA, Belfry, new Vector2Int(6, 4));
        Play.EndPlanningPhase(session);
        var mechanics = Mechanics(peerA);
        var (up, below) = (mechanics[0], mechanics[1]);
        Fortifications.WalkTo(session, up, new Vector2Int(5, 4), highGround: true);
        Fortifications.WalkTo(session, below, new Vector2Int(6, 5), highGround: false);
        Play.PlayActionPhase(session);
        var belfryTop = new Vector2Int(6, 4);

        var fromBelow = peerA.LocalPlayer.BeginPlacement(AssembleOf(below), Turret);
        fromBelow.MoveTo(belfryTop).Should().BeFalse("from the ground below, its crowbar doesn't reach the top");
        fromBelow.MoveTo(new Vector2Int(7, 5)).Should().BeFalse("only onto a tower");
        peerA.LocalPlayer.CancelPlacement(fromBelow);

        var preview = peerA.LocalPlayer.BeginPlacement(AssembleOf(up), Turret);
        preview.MoveTo(belfryTop).Should().BeTrue("onto the belfry, from up next to it");
        peerA.LocalPlayer.ConfirmPlacement(preview).Message.Should().BeNullOrEmpty();
        var turret = preview.Entity;
        Play.EndPlanningPhase(session);

        foreach (var peer in session.Peers)
        {
            var built = (Unit)peer.Game.Entities.GetById(turret.InstanceId)!;
            built.Lifecycle.IsCompleted.Should().BeTrue("30 essence in a turn");
            built.PrimaryPosition.Should().Be(belfryTop);
            built.IsOnHighGround.Should().BeTrue();
            Fortifications.CountOf(built, Overlooking).Should().Be(1, "the belfry's buff");
            built.Stats.RangedAttack!.MaximumDistance.Should().Be(5);
        }

        var save = LowAgeCore.Save.Of(peerA.Game, SaveReplay.Serializer.Serialize, "test", DateTimeOffset.UtcNow);
        var continued = MechanicScenario(Mechanic, Mechanic, Fighter).Continuing(save).Start();
        var continuedTurret = (Unit)continued.Peer(A).Game.Entities.GetById(turret.InstanceId)!;
        continuedTurret.IsOnHighGround.Should().BeTrue("in a continued game too");
        Fortifications.CountOf(continuedTurret, Overlooking).Should().Be(1);

        Play.PlayActionPhase(continued);
        var continuedA = continued.Peer(A);
        var belfry = continuedA.Game.Entities.All.OfType<Structure>().Single(each => each.Blueprint.Id.Equals(Belfry));
        continuedA.LocalPlayer.UseTarget((Target)Play.Own(continuedA, Fighter).GetAbility(Smite)!, null, belfry)
            .Message.Should().BeNullOrEmpty("A smites its own belfry");
        Play.EndPlanningPhase(continued);
        foreach (var peer in continued.Peers)
        {
            var fallen = (Unit)peer.Game.Entities.GetById(turret.InstanceId)!;
            fallen.IsOnHighGround.Should().BeFalse("it fell with the belfry");
            fallen.Stats.Health!.CurrentAmount.Should().Be(3, "half its maximum health");
            Fortifications.CountOf(fallen, Overlooking).Should().Be(0);
        }
    }

    [Fact]
    public void E14_AStructureNeedingAMask_ShouldBeRaisedOnlyOnItsSidesOwn_AndShowWhatItWouldAdd()
    {
        var session = Scenario([GameplayTestBlueprint.Yard, Dynamo]).WithMap(Fortifications.FortField).Start();
        var peerA = session.Peer(A);
        var game = peerA.Game;
        var powered = game.Map!.Grid.MaskedPositions(Current, A.Team);
        var preview = peerA.LocalPlayer.BeginPlacement((Build)Play.Own(peerA, GameplayTestBlueprint.Yard).GetAbility(Raise)!, Mast);
        bool CanStand(Vector2Int at) => preview.MoveTo(at);

        var free = IterateVector2Int.Positions(14, 10)
            .Where(at => game.Map.Grid.GetHighestTile(at)!.IsOccupied() is false
                         && game.Map.Grid.GetTile(at, false)!.IsVisibleTo(A)).ToList();
        free.Where(CanStand).Should().BeEquivalentTo(free.Where(powered.Contains))
            .And.NotBeEmpty().And.HaveCountLessThan(free.Count, "A sees farther than its current reaches");
        game.Map.Grid.MaskedPositions(Current, B.Team).Should().NotBeEmpty().And.NotIntersectWith(powered);

        var edge = free.Where(powered.Contains).MaxBy(at => at.X + at.Y);
        CanStand(edge).Should().BeTrue();
        var shown = game.Masks.AreasFor(preview.Entity, A).Should().ContainSingle().Subject;
        shown.Covered.Should().BeEquivalentTo(powered);
        shown.Added.Should().NotBeEmpty().And.NotIntersectWith(powered);

        var beyond = shown.Added.First(free.Contains);
        CanStand(beyond).Should().BeFalse("the mast that would power it isn't there");
        game.Masks.AreasFor(preview.Entity, A).Single().Added.Should().BeEmpty("without current it passes none on");
        peerA.LocalPlayer.ConfirmPlacement(preview).IsValid.Should().BeFalse();

        CanStand(edge).Should().BeTrue();
        peerA.LocalPlayer.ConfirmPlacement(preview).Message.Should().BeNullOrEmpty();
        game.Map.Grid.HasMask(Current, A.Team, beyond).Should().BeFalse("a candidate passes nothing on yet");
        Play.EndPlanningPhase(session);
        foreach (var peer in session.Peers)
            peer.Game.Map!.Grid.MaskedPositions(Current, A.Team).Should()
                .BeEquivalentTo(powered.Concat(shown.Added), "as shown");
    }

    [Fact]
    public void E15_AStartingEntityNeedingAMask_ShouldStandOnWhatThoseBeforeItProvide_OrNotAtAll()
    {
        var session = Scenario([Dynamo, Mast, Kiln], [Kiln, Fighter]).WithMap(Fortifications.FortField).Start();

        foreach (var peer in session.Peers)
        {
            var grid = peer.Game.Map!.Grid;
            peer.Game.Entities.All.Where(entity => entity.Player.Equals(A)).Select(entity => entity.Blueprint.Id)
                .Should().Equal(Dynamo, Mast, Kiln);
            Play.EntityOf<Structure>(peer, A, Kiln).OccupyingPositions.Should()
                .OnlyContain(at => grid.HasMask(Current, A.Team, at));
            peer.Game.Entities.All.Should().NotContain(entity => entity.Player.Equals(B)
                                                                 && entity.Blueprint.Id.Equals(Kiln), "B has no dynamo");
            grid.MaskedPositions(Current, B.Team).Should().BeEmpty();
        }
    }

    private static IList<Build> Builders(Peer peer) => peer.Game.Entities.All.OfType<Actor>()
        .Where(actor => actor.Player.Equals(peer.Player) && actor.Blueprint.Id.Equals(Builder))
        .Select(builder => (Build)builder.GetAbility(Construct)!)
        .ToList();

    private static Entity PlaceMine(Peer peer, Build construct)
    {
        var preview = peer.LocalPlayer.BeginPlacement(construct, Mine);
        TryPlace(peer, preview).IsValid.Should().BeTrue();
        return preview.Entity;
    }

    private static int RemainingTurns(Peer peer, Entity entity) => entity.CreationProgress!
        .GetRemainingProductionLength(peer.Game.Resources.GetNonConsumableResources(
            peer.Game.Resources.GetCurrentPlayerStockpile(peer.Player)), []);

    /// <summary>The preview moves to the first tile where it can be placed and is confirmed.</summary>
    internal static ValidationResult TryPlace(Peer peer, PlacementPreview preview)
    {
        _ = preview.PlacementArea.FirstOrDefault(tile => preview.MoveTo(tile.Position));
        return peer.LocalPlayer.ConfirmPlacement(preview);
    }

    /// <summary>
    /// A's reactor is overhauled over the turns it takes, with what is done in each planning phase before it ends; until
    /// the action phase of the last turn started.
    /// </summary>
    internal static void Overhauled(LowAgeRunner.Session session, Action<int>? inPlanningPhase = null)
    {
        var peerA = session.Peer(A);
        peerA.LocalPlayer.UseInstant((LowAgeCore.Instant)Play.Own(peerA, Reactor).GetAbility(Overhaul)!).Message.Should()
            .BeNullOrEmpty();
        for (var turn = 1; turn <= 8; turn++)
        {
            inPlanningPhase?.Invoke(turn);
            Play.EndPlanningPhase(session);
            if (peerA.Game.Entities.All.Any(entity => entity.Blueprint.Id.Equals(ReactorPrime)))
                return;

            Play.PlayActionPhase(session);
        }

        throw new InvalidOperationException("The overhaul never finished.");
    }

    private static Entity RaiseFrom(Peer peer, EntityId builder, EntityId structure)
    {
        var preview = peer.LocalPlayer.BeginPlacement((Build)Play.Own(peer, builder).GetAbility(Raise)!, structure);
        IterateVector2Int.Positions(14, 10).Any(preview.MoveTo).Should().BeTrue();
        peer.LocalPlayer.ConfirmPlacement(preview).Message.Should().BeNullOrEmpty();
        return preview.Entity;
    }

    [Fact]
    public void E16_AStructureReplacingAnother_ShouldStandInItsPlace_New_AndGoOnWithItsBuilds_TheCurrentNeverGone()
    {
        ScenarioBuilder Field() => Scenario([Reactor, Kiln], [Fighter]).WithMap(Fortifications.FortField);
        var session = Field().Start();
        var peerA = session.Peer(A);
        var reactor = (Structure)Play.Own(peerA, Reactor);
        foreach (var peer in session.Peers)
            Play.EntityOf<Structure>(peer, A, Reactor).Stats.Health!.Apply(Change.SubtractCurrent, 7);
        var wentCold = 0;
        Play.Own(peerA, Kiln).BehaviourStarted += behaviour => wentCold += behaviour.Blueprint.Id.Equals(StokeCold) ? 1 : 0;
        Entity? early = null, late = null;

        Overhauled(session, turn =>
        {
            if (turn == 2)
                early = RaiseFrom(peerA, Reactor, Chapel);
            if (turn == 4)
                late = RaiseFrom(peerA, Reactor, Chapel);
        });

        foreach (var peer in session.Peers)
        {
            var prime = Play.EntityOf<Structure>(peer, A, ReactorPrime);
            prime.PrimaryPosition.Should().Be(reactor.PrimaryPosition);
            prime.Rotation.Should().Be(reactor.Rotation);
            prime.OccupyingPositions.Should().BeEquivalentTo(reactor.OccupyingPositions);
            prime.Stats.Health!.CurrentAmount.Should().Be(40, "a new one, whatever the old one had lost");
            prime.Lifecycle.IsCompleted.Should().BeTrue();
            peer.Game.Entities.GetById(reactor.InstanceId).Should().BeNull();
            peer.Game.Research.GetResearchByPlayer(A).Should().Contain(Masonry);
        }

        wentCold.Should().Be(0, "its current is there as it comes");
        var progress = new[] { early!, late! }.ToDictionary(entity => entity, PaidFor);
        progress.Values.Should().OnlyContain(paid => paid > 0);

        // The builds of the turn it was replaced in, which were still on their way to the old one, went on too
        var raise = (Build)Play.Own(peerA, ReactorPrime).GetAbility(Raise)!;
        raise.FocusQueue.Select(focus => focus.EntityToBuildId).Should()
            .BeEquivalentTo([early!.InstanceId, late!.InstanceId]);
        foreach (var entity in progress.Keys)
            entity.CreationProgress!.Helpers.Keys.Should().Equal(raise);

        Play.PlayActionPhase(session);
        var save = LowAgeCore.Save.Of(peerA.Game, SaveReplay.Serializer.Serialize, "test", DateTimeOffset.UtcNow);
        var turns = 0;
        for (; turns < 12 && new[] { early, late }.Any(entity => entity.Lifecycle.IsCompleted is false); turns++)
            Play.Turn(session);
        turns.Should().BeInRange(1, 11, "both are built without a command from their player");
        foreach (var peer in session.Peers)
            peer.Game.Entities.GetById(early.InstanceId)!.Lifecycle.IsCompleted.Should().BeTrue();

        var continued = Field().Continuing(save).Start().Peer(A);
        Play.Own(continued, ReactorPrime).PrimaryPosition.Should().Be(reactor.PrimaryPosition);
        PaidFor(continued.Game.Entities.GetById(early.InstanceId)!).Should().Be(progress[early]);
        return;

        static int PaidFor(Entity entity) => entity.CreationProgress?.PaidSoFar.Sum(payment => payment.Amount) ?? 0;
    }

    [Theory]
    [InlineData(1)]
    [InlineData(3)]
    public void E17_ABuildOverSeveralTurns_ShouldGoOnInAContinuedGame_WithoutPayingItsConsumablePartAgain(int turnsBefore)
    {
        ScenarioBuilder Field() => Scenario([Reactor], [Fighter]).WithMap(Fortifications.FortField);
        var session = Field().Start();
        var peerA = session.Peer(A);
        var material = Play.Stockpile(peerA, A, Material);
        var chapel = RaiseFrom(peerA, Reactor, Chapel).InstanceId;
        for (var turn = 0; turn < turnsBefore; turn++)
            Play.Turn(session);

        var saves = session.Peers.Select(peer => LowAgeCore.Save.Of(peer.Game, SaveReplay.Serializer.Serialize, "test",
            DateTimeOffset.UtcNow)).ToList();
        var turnsTaken = new List<int>();
        foreach (var going in saves.Select(save => Field().Continuing(save).Start()).Prepend(session))
        {
            var turns = turnsBefore;
            for (; turns < 15 && going.Peer(A).Game.Entities.GetById(chapel)!.Lifecycle.IsCompleted is false; turns++)
                Play.Turn(going);

            turnsTaken.Add(turns);
            foreach (var peer in going.Peers)
            {
                peer.Game.Entities.GetById(chapel)!.Lifecycle.IsCompleted.Should().BeTrue();
                Play.Stockpile(peer, A, Material).Should().Be(material - 1);
            }
        }

        turnsTaken.Distinct().Should().ContainSingle("a continued game builds as the one it continues");
    }

    /// <summary>
    /// A's barracks start training the unit inside them (on the tile, if given), placed when the planning phase ends.
    /// </summary>
    private static Guid StartTraining(Peer peer, EntityId unit, Vector2Int? at = null)
    {
        var barracks = (Structure)Play.Own(peer, Barracks);
        var preview = peer.LocalPlayer.BeginPlacement((Build)barracks.GetAbility(Muster)!, unit);
        barracks.Footprint.WalkablePositionsAt(barracks.PrimaryPosition)
            .Where(position => at is null || position.Equals(at)).Any(preview.MoveTo).Should().BeTrue();
        peer.LocalPlayer.ConfirmPlacement(preview).Message.Should().BeNullOrEmpty();
        return preview.Entity.InstanceId;
    }

    private static int Paid(Entity entity) => entity.CreationProgress?.PaidSoFar.Sum(payment => payment.Amount) ?? 0;

    [Fact]
    public void E18_AUnitInTraining_ShouldStop_WhenItsStructureStarves_AndGoOnOnceTakenUpAgain_WithTheCurrentBack()
    {
        var session = Scenario([GameplayTestBlueprint.Yard, Dynamo], [Fighter])
            .WithMap(BehaviourScenarios.CurrentField).Start();
        var (mast, _) = BehaviourScenarios.RaiseALine(session, Barracks, new Vector2Int(3, 2));
        Play.PlayActionPhase(session);
        var peerA = session.Peer(A);
        var muster = (Build)Play.Own(peerA, Barracks).GetAbility(Muster)!;
        BehaviourScenarios.FellTheMastInAnActionPhase(session);
        Play.PlayActionPhase(session);
        var brute = StartTraining(peerA, Brute); // It plans once more
        Play.EndPlanningPhase(session);
        Play.PlayActionPhase(session);
        muster.Disabled.Should().BeTrue();
        muster.IsActivated.Should().BeFalse();
        var paid = Paid(peerA.Game.Entities.GetById(brute)!);
        paid.Should().BeInRange(1, 99);

        peerA.LocalPlayer.HelpBuild(muster, peerA.Game.Entities.GetById(brute)).Message.Should().Be("Ability is disabled.");
        Fortifications.RaiseOn(peerA, Mast, mast);
        Play.Turn(session);
        foreach (var peer in session.Peers)
            Paid(peer.Game.Entities.GetById(brute)!).Should().Be(paid, "nobody trains it");

        muster.Disabled.Should().BeFalse("the current is back");
        var material = Play.Stockpile(peerA, A, Material);
        peerA.LocalPlayer.HelpBuild(muster, peerA.Game.Entities.GetById(brute)).Message.Should().BeNullOrEmpty();
        for (var turn = 0; turn < 6 && peerA.Game.Entities.GetById(brute)!.Lifecycle.IsCompleted is false; turn++)
            Play.Turn(session);
        foreach (var peer in session.Peers)
        {
            peer.Game.Entities.GetById(brute)!.Lifecycle.IsCompleted.Should().BeTrue();
            Play.Stockpile(peer, A, Material).Should().Be(material, "its material was paid as it was placed");
        }

        Play.UntilInAction(session, (Unit)peerA.Game.Entities.GetById(brute)!);
    }

    [Fact]
    public void E19_AUnitInTraining_ShouldBeLostWithItsStructure_AndOneThatIsTrainedShouldNot()
    {
        var session = Scenario([Dynamo, Barracks], [Fighter]).WithMap(BehaviourScenarios.CurrentField).Start();
        var peerA = session.Peer(A);
        var trained = StartTraining(peerA, Archer);
        for (var turn = 0; turn < 6 && peerA.Game.Entities.GetById(trained)!.Lifecycle.IsCompleted is false; turn++)
            Play.Turn(session);
        var inTraining = StartTraining(peerA, Archer);
        Play.EndPlanningPhase(session);

        BehaviourScenarios.FellInAnActionPhase(session, Barracks);

        foreach (var peer in session.Peers)
        {
            peer.Game.Entities.GetById(inTraining).Should().BeNull("it was inside");
            peer.Game.Entities.GetById(trained)!.Lifecycle.IsCompleted.Should().BeTrue();
        }

        Play.PlayActionPhase(session);
        Play.Turn(session);
    }

    [Fact]
    public void E19_AStructureOnlyBeingPlaced_ShouldLeaveWhatIsntFinishedAlone_WhereverItsPlacementIsCancelled()
    {
        var session = Scenario([GameplayTestBlueprint.Yard, Dynamo, Barracks], [Fighter]).WithMap(Fortifications.FortField)
            .Start();
        var peerA = session.Peer(A);
        var inTraining = StartTraining(peerA, Archer);
        Play.Turn(session);
        var at = peerA.Game.Entities.GetById(inTraining)!.PrimaryPosition;

        var preview = peerA.LocalPlayer.BeginPlacement((Build)Play.Own(peerA, GameplayTestBlueprint.Yard).GetAbility(Raise)!,
            Barracks);
        preview.MoveTo(at - new Vector2Int(1, 0));
        ((Structure)preview.Entity).Footprint.WalkablePositionsAt(preview.Entity.PrimaryPosition).Should().Contain(at);
        peerA.LocalPlayer.CancelPlacement(preview);
        peerA.Game.Entities.GetById(inTraining).Should().NotBeNull("it only hovered over it");

        for (var turn = 0; turn < 6; turn++)
            Play.Turn(session);
        foreach (var peer in session.Peers)
            peer.Game.Entities.GetById(inTraining)!.Lifecycle.IsCompleted.Should().BeTrue();
    }

    //   012345
    // 1 .dd...
    // 2 .dd...    a dynamo d, and barracks b training a mechanic m on their walkable side, a free place r for a rig in
    // 3 bbbrr.    its reach: only its training keeps it from assembling one
    // 4 bbmrr.
    [Fact]
    public void E20_AUnitInTraining_ShouldUseNoAbility_AlikeOnEveryPeer_UntilItIsTrained()
    {
        var session = Scenario([Dynamo, Barracks], [Fighter]).WithMap(Fortifications.FortField).Start();
        var peerA = session.Peer(A);
        var mechanic = (Unit)peerA.Game.Entities.GetById(StartTraining(peerA, Mechanic, new Vector2Int(2, 4)))!;
        var material = Play.Stockpile(peerA, A, Material);

        var refused = 0;
        for (; refused < 10 && mechanic.Lifecycle.IsCompleted is false; refused++)
        {
            var (refusal, unplaced) = AssembleARig();
            refusal.Message.Should().Be("Ability cannot be activated until test-mechanic is completed.");
            peerA.LocalPlayer.CancelPlacement(unplaced);
            Play.Stockpile(peerA, A, Material).Should().Be(material, "nothing is paid");
            Play.Turn(session);
        }

        refused.Should().BeInRange(3, 9, "from its placement on, over the turns of its training");
        foreach (var peer in session.Peers)
        {
            var trained = (Unit)peer.Game.Entities.GetById(mechanic.InstanceId)!;
            trained.Lifecycle.IsCompleted.Should().BeTrue();
            trained.WorkingOn.Should().BeEmpty();
            trained.ActionEconomy.AbilityActions.Should().Be(1);
        }

        var (accepted, placed) = AssembleARig();
        accepted.Message.Should().BeNullOrEmpty();
        var rig = placed.Entity;
        for (var turn = 0; turn < 8 && rig.Lifecycle.IsCompleted is false; turn++)
            Play.Turn(session);
        foreach (var peer in session.Peers)
            peer.Game.Entities.GetById(rig.InstanceId)!.Lifecycle.IsCompleted.Should().BeTrue();
        return;

        (ValidationResult Result, PlacementPreview Preview) AssembleARig()
        {
            var preview = peerA.LocalPlayer.BeginPlacement(AssembleOf(mechanic), Rig);
            preview.MoveTo(new Vector2Int(3, 4)).Should().BeTrue();
            return (peerA.LocalPlayer.ConfirmPlacement(preview), preview);
        }
    }

    //   01234567
    // 1 ........    faction A's mechanic m assembles a rig R over the embers e that faction B's hauler left, and B's
    // 2 .m.RR.HH    marker is confirmed first: that moment's embers must not hurt the rig on A's peer, the only one
    // 3 ..eReee.    that has it yet, or the peers part
    [Fact]
    public void E22_AnEntityNotConfirmedYet_ShouldNotBeHurtByWhatItIsPlacedIn_BeforeEveryPeerHasIt()
    {
        var session = Scenario([Leader, Mechanic], [Hauler, Builder]).WithMap("""
            00......
            00....11
            00....11
            ........
            ........
            """).Start();
        var (peerA, peerB) = (session.Peer(A), session.Peer(B));
        var hauler = Play.EntityOf<Unit>(peerB, B, Hauler);
        var mechanic = Mechanics(peerA)[0];
        Fortifications.WalkTo(session, mechanic, new Vector2Int(2, 2), highGround: false);
        Play.PlayActionPhase(session);
        Play.EndPlanningPhase(session);
        Fortifications.WalkTo(session, hauler, new Vector2Int(3, 3), highGround: false);
        Fortifications.WalkTo(session, hauler, new Vector2Int(6, 4), highGround: false);
        Play.PlayActionPhase(session);

        var embers = peerA.Game.Entities.All.OfType<LowAgeCore.Doodad>()
            .Where(doodad => doodad.Blueprint.Id.Equals(Ember))
            .Select(ember => ember.PrimaryPosition).ToHashSet();
        var marker = peerB.LocalPlayer.BeginPlacement((Build)Play.Own(peerB, Builder).GetAbility(Construct)!, Marker);
        TryPlace(peerB, marker).Message.Should().BeNullOrEmpty();
        peerB.LocalPlayer.EndTurn();
        session.Run();
        var rig = peerA.LocalPlayer.BeginPlacement(AssembleOf(mechanic), Rig);
        rig.PlacementArea.Any(tile => rig.MoveTo(tile.Position)
                                      && rig.Entity.OccupyingPositions.Any(at => embers.Contains(at)))
            .Should().BeTrue("the mechanic reaches a place on the embers");
        peerA.LocalPlayer.ConfirmPlacement(rig).Message.Should().BeNullOrEmpty();
        rig.Entity.Stats.Health!.CurrentAmount.Should().BeLessThanOrEqualTo(2, "the embers would kill it");
        var hurtUnconfirmed = false;
        rig.Entity.Destroyed += (entity, _, _) => hurtUnconfirmed |= entity.Lifecycle.IsCandidate;
        peerA.LocalPlayer.EndTurn();
        session.Run();

        hurtUnconfirmed.Should().BeFalse();
        session.Log.OfType<EntityPlacedResponseEvent>().Select(placed => placed.InstanceId).TakeLast(2).Should()
            .Equal([marker.Entity.InstanceId, rig.Entity.InstanceId], "the marker is confirmed before the rig");
        foreach (var peer in session.Peers)
            peer.Game.Entities.GetById(rig.Entity.InstanceId).Should().BeNull("the embers killed it once it was placed");
        Play.PlayActionPhase(session);
        Play.Turn(session);
    }

    [Fact]
    public void E21_TheSessionsStartingSetup_ShouldBeWhatEveryPlayerStartsWith_AlikeOnEveryPeer_AndInItsSave()
    {
        var session = Scenario().WithOptions(new GameOptions(UseLineOfSight: false, StartingSetup: OtherSetup)).Start();

        foreach (var peer in session.Peers)
            ShouldHaveStarted(peer.Game);

        var save = Save.Of(session.Peers[0].Game, SaveReplay.Serializer.Serialize, "", DateTimeOffset.UnixEpoch);
        ShouldHaveStarted(SaveReplay.Replay(Content(), Save.FromJson(save.ToJson()), B.StableId));

        void ShouldHaveStarted(LowAgeCore.Game game)
        {
            Started(game, A).Should().BeEquivalentTo(new EntityId[] { Leader, Fighter, Fighter });
            Started(game, B).Should().BeEquivalentTo(new EntityId[] { GameplayTestBlueprint.Core, Archer });
            Amount(game, A).Should().Be(5);
            Amount(game, B).Should().Be(6);
        }

        IEnumerable<EntityId> Started(LowAgeCore.Game game, Player player) => game.Entities.All
            .Where(entity => entity.Player.Equals(player)).Select(entity => entity.Blueprint.Id);
        int Amount(LowAgeCore.Game game, Player player) => game.Resources.GetCurrentPlayerStockpile(player)
            .Single(payment => payment.Resource.Equals(Material)).Amount;
    }

    [Fact]
    public void E20_EveryKindOfAbility_ShouldBeRefused_UntilItsActorIsCompleted()
    {
        var peerA = Scenario([Fighter]).Start().Peer(A);
        var game = peerA.Game;
        var fighter = Play.Own(peerA, Fighter);
        var kinds = new HashSet<Type>();
        foreach (var blueprint in game.Content.Entities.Units.Cast<Data.Actor>()
                     .Concat(game.Content.Entities.Structures))
        {
            var actor = (Actor)game.CreateEntity(blueprint, A, Guid.NewGuid(), []);
            var refusal = $"Ability cannot be activated until {blueprint.DisplayName} is completed.";
            var usable = actor.Abilities.Where(ability => ability is not LowAgeCore.Passive).ToList();
            kinds.UnionWith(usable.Select(ability => ability.GetType()));
            foreach (var requeued in new[] { false, true })
                usable.Where(ability => Use(ability, requeued).Message != refusal).Should().BeEmpty();

            actor.Complete();
            usable.Where(ability => Use(ability, false).Message == refusal).Should().BeEmpty();
        }

        kinds.Should().BeEquivalentTo([typeof(Build), typeof(LowAgeCore.Research), typeof(Target),
            typeof(LowAgeCore.AttackOverride), typeof(LowAgeCore.Instant), typeof(LowAgeCore.Toggle)]);
        return;

        ValidationResult Use(LowAgeCore.Ability ability, bool requeued) => ability switch
        {
            Build build => build.ValidateActivation(new BuildRequest
            {
                IsRequeued = requeued, EntityToBuild = fighter, EntityAlreadyPlaced = true, UseConsumableResources = false
            }),
            LowAgeCore.Research research => research.ValidateActivation(new ResearchRequest
                { IsRequeued = requeued, ResearchId = research.Selection[0].Name, UseConsumableResources = false }),
            Target target => target.ValidateActivation(new TargetRequest
                { IsRequeued = requeued, Tile = null, Entity = fighter }),
            LowAgeCore.Instant instant => instant.ValidateActivation(new InstantRequest { IsRequeued = requeued }),
            LowAgeCore.Toggle toggle => toggle.ValidateActivation(new ToggleRequest
                { IsRequeued = requeued, UseConsumableResources = false }),
            _ => throw new ArgumentOutOfRangeException(nameof(ability), ability.GetType().Name, "How is it used?")
        };
    }
}
