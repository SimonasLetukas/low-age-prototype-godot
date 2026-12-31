using System.Reflection;
using FluentAssertions;
using LowAgeRunner;
using LowAgeTests.Core;
using static LowAgeTests.Runner.GameplayTestBlueprint;

namespace LowAgeTests.Runner;

using Ability = LowAgeCore.Ability;
using Actor = LowAgeCore.Actor;
using Behaviour = LowAgeCore.Behaviour;
using Build = LowAgeCore.Build;
using EndsAt = LowAgeCore.EndsAt;
using Target = LowAgeCore.Target;
using Unit = LowAgeCore.Unit;

/// <summary>
/// The bot's rule invariant checks (<see cref="BotChecks"/>) find each broken invariant (states broken on purpose),
/// and a correct game has none; the report lists what was found.
/// </summary>
public class BotChecksTests
{
    private static Player A => CoreTestData.Revelators;
    private static Player B => CoreTestData.Uee;

    private static LowAgeRunner.Session Start() => Scenario([Leader, Fighter, Builder]).WithMap("""
        000.....
        000.....
        ........
        ........
        .....111
        .....111
        """).Start();

    [Fact]
    public void ACorrectGame_ShouldHaveNoFindings()
    {
        var session = Start();
        Play.Turn(session);

        foreach (var peer in session.Peers)
            BotChecks.Check(peer.Game).Should().BeEmpty();
    }

    [Fact]
    public void BrokenInvariants_ShouldEachBeFound()
    {
        var session = Start();
        var game = session.Peer(A).Game;
        var fighter = Play.EntityOf<Unit>(session.Peer(A), A, Fighter);
        var builder = Play.EntityOf<Unit>(session.Peer(A), A, Builder);

        fighter.ActionEconomy.UsedAbilityAction();
        fighter.ActionEconomy.UsedAbilityAction();
        fighter.Stats.Health!.Apply(Change.SubtractCurrent, 50);
        game.Resources.RequestGain(A, [new Payment(Material, -100)]);
        builder.PrimaryPosition = fighter.PrimaryPosition; // without moving it on the map
        fighter.IsOnHighGround = true; // without high ground under it

        BotChecks.Check(game).Select(finding => finding.Kind).Should().Contain([
            "Position: on high ground unlike its tiles",
            "Action economy: actions below 0",
            "Vitals: an entity without health",
            "Resources: stockpile below 0",
            "Occupation: two units on one tile",
            "Occupation: a tile doesn't list its occupant",
            "Occupation: a tile lists an entity that isn't on it"
        ]);
    }

    [Fact]
    public void ABehaviourKeptThatAGameEventsTriggerRemoves_ShouldBeFound()
    {
        var session = Scenario([Captain, Archer], [Fighter]).WithMap("""
            .0......
            .0....1.
            ........
            """).Start();
        var peerA = session.Peer(A);
        var game = peerA.Game;
        var captain = Play.EntityOf<Unit>(peerA, A, Captain);
        var archer = Play.EntityOf<Unit>(peerA, A, Archer);
        var lead = new EffectChain(game.Effects, new EffectId("test-inspired-apply"), [archer], A, captain);
        lead.ValidateLast().IsValid.Should().BeTrue();
        lead.ExecuteLast();
        archer.Behaviours.Should().Contain(behaviour => behaviour.Blueprint.Id.Equals(Inspired));
        BotChecks.Check(game).Where(finding => finding.Kind.StartsWith("Triggers")).Should()
            .BeEmpty("next to its captain");

        archer.PrimaryPosition = new LowAgeCommon.Vector2Int(4, 2); // not moved on the map: nothing looks at it

        BotChecks.Check(game).Select(finding => finding.Kind).Should()
            .Contain("Triggers: a behaviour kept that a game event's trigger removes");
    }

    [Fact]
    public void ABrokenHighGroundBonus_ShouldBeFound()
    {
        var session = Scenario([Mound, Archer]).WithMap("""
            ..............
            ..0000........
            ..0000........
            ..0000.1111...
            .......1111...
            .......1111...
            ..............
            """).Start();
        var peerA = session.Peer(A);
        var game = peerA.Game;
        var archer = Play.EntityOf<Unit>(peerA, A, Archer);
        var mound = game.Entities.All.OfType<LowAgeCore.Structure>()
            .Single(structure => structure.Blueprint.Id.Equals(Mound) && structure.Player.Equals(B));
        var search = (LowAgeCore.Search)new EffectChain(game.Effects, new EffectId("test-elevated-search"), [mound], B,
            mound).Last;

        search.Validate().IsValid.Should().BeTrue();
        search.ExecuteOn([archer]);
        BotChecks.Check(game).Select(finding => finding.Kind).Should()
            .Contain("High ground: a unit off it with its bonus", "the archer stands on low ground");

        archer.Behaviours.Single(behaviour => behaviour.Blueprint.Id.Equals(Elevated)).TakeOff();
        var moundTiles = mound.OccupyingPositions.ToHashSet();
        for (var turn = 0; turn < 6 && (archer.IsPointOnHighGround && moundTiles.Contains(archer.PrimaryPosition)) is false;
             turn++)
        {
            Play.UntilInAction(session, archer);
            var targets = game.Movement.GetMoveTargets(archer).ToList();
            var target = targets.FirstOrDefault(point => point.IsHighGround && moundTiles.Contains(point.Position))
                         ?? targets.MinBy(point => Math.Abs(point.Position.X - mound.PrimaryPosition.X - 1)
                                                   + Math.Abs(point.Position.Y - mound.PrimaryPosition.Y - 1))!;
            peerA.LocalPlayer.RequestMove(archer, target);
            session.Run();
            Play.EndTurnOf(session, archer);
        }

        BotChecks.Check(game).Where(finding => finding.Kind.StartsWith("High ground")).Should()
            .BeEmpty("on the mound with its bonus");
        archer.Behaviours.Single(behaviour => behaviour.Blueprint.Id.Equals(Elevated)).TakeOff();
        BotChecks.Check(game).Select(finding => finding.Kind).Should()
            .Contain("High ground: a unit on it without its bonus");
    }

    [Fact]
    public void ABrokenMask_ShouldBeFound()
    {
        var session = Scenario([Dynamo, Fighter]).WithMap(Fortifications.FortField).Start();
        var game = session.Peer(A).Game;
        IEnumerable<string> Found() => BotChecks.Check(game).Select(finding => finding.Kind)
            .Where(kind => kind.StartsWith("Masks"));
        Found().Should().BeEmpty();

        var dynamo = Play.EntityOf<LowAgeCore.Structure>(session.Peer(A), A, Dynamo);
        dynamo.Behaviours.OfType<LowAgeCore.MaskProvider>().Single().Provides = false;
        Found().Should().Equal("Masks: a provider unlike its network");

        dynamo.Behaviours.Single(behaviour => behaviour.Blueprint.Id.Equals(Generating)).TakeOff();
        Found().Should().Equal("Masks: a side's mask unlike its providers");
    }

    [Fact]
    public void BrokenDoodads_ShouldEachBeFound()
    {
        var session = Start();
        var game = session.Peer(A).Game;
        var blueprint = game.Content.Entities.Doodads.Single(doodad => doodad.Id.Equals(Puddle));
        var free = game.Map!.Grid.GetTile(new LowAgeCommon.Vector2Int(7, 0), false)!;
        var other = game.Map.Grid.GetTile(new LowAgeCommon.Vector2Int(7, 1), false)!;
        var puddle = game.Effects.Host.CreateDoodad(blueprint, A, free.Position, false,
            new EffectChain(game.Effects, new EffectId("test-spill"), [free], A, null));
        BotChecks.Check(game).Should().BeEmpty("a doodad on its tile is fine");

        free.RemoveDoodad(puddle);
        other.AddDoodad(puddle);
        free.AddOccupant(puddle);

        BotChecks.Check(game).Select(finding => finding.Kind).Should().BeEquivalentTo([
            "Occupation: a tile doesn't list its doodad",
            "Occupation: a tile lists a doodad that isn't on it",
            "Occupation: a doodad occupies a tile"
        ]);
    }

    [Fact]
    public void AnOccupyingDoodad_ShouldShareATileOnlyWithWhatItIsTetheredTo()
    {
        var session = Scenario([Leader, Hauler, Fighter]).WithMap("""
            000.....
            000.....
            ........
            ........
            .....111
            .....111
            """).Start();
        var game = session.Peer(A).Game;
        var cart = game.Entities.All.OfType<LowAgeCore.Doodad>().Single(doodad => doodad.Player.Equals(A));
        var fighter = Play.EntityOf<Unit>(session.Peer(A), A, Fighter);
        BotChecks.Check(game).Select(finding => $"{finding.Kind}: {finding.Detail}").Should()
            .BeEmpty("the cart is created on its hauler's tile");

        var tile = game.Map!.Grid.GetTileOf(cart)!;
        game.Map.Grid.GetTileOf(fighter)!.RemoveOccupant(fighter);
        fighter.PrimaryPosition = cart.PrimaryPosition;
        tile.AddOccupant(fighter);
        tile.AddDoodad(cart);

        BotChecks.Check(game).Select(finding => finding.Kind).Should().Contain([
            "Occupation: a unit on an occupying doodad",
            "Occupation: an occupying doodad covers a tile"
        ]);
    }

    [Fact]
    public void AFollowerOutOfItsLeash_ShouldBeFound()
    {
        var session = Scenario([Leader, Hauler, Fighter]).WithMap("""
            000.....
            000.....
            ........
            ........
            .....111
            .....111
            """).Start();
        var game = session.Peer(A).Game;
        var cart = game.Entities.All.OfType<LowAgeCore.Doodad>().Single(doodad => doodad.Player.Equals(A));
        BotChecks.Check(game).Select(finding => finding.Kind).Should().NotContain("Occupation: a follower out of its leash");

        var grid = game.Map!.Grid;
        grid.GetTileOf(cart)!.RemoveOccupant(cart);
        cart.PrimaryPosition = new LowAgeCommon.Vector2Int(7, 0);
        grid.GetTileOf(cart)!.AddOccupant(cart);

        BotChecks.Check(game).Select(finding => finding.Kind).Should().Contain("Occupation: a follower out of its leash");
    }

    [Fact]
    public void BrokenReservations_ShouldEachBeFound()
    {
        var session = Start();
        var game = session.Peer(A).Game;
        var map = game.Map!;
        var fighter = Play.EntityOf<Unit>(session.Peer(A), A, Fighter);
        var builder = Play.EntityOf<Unit>(session.Peer(A), A, Builder);
        var view = new LowAgeRunner.RecordingMapView();

        map.Reserve(new LowAgeCore.Reservation
        {
            Tile = map.Grid.GetTile(builder.PrimaryPosition, false)!, For = fighter, HoverTarget = fighter
        }, view);
        var stale = new LowAgeCore.Reservation
        {
            Tile = map.Grid.GetTile(new LowAgeCommon.Vector2Int(3, 3), false)!, For = fighter, HoverTarget = fighter
        };
        stale.Tile.Reservation = stale;

        BotChecks.Check(game).Select(finding => finding.Kind).Should().Contain([
            "Reservations: held for an entity that doesn't wait",
            "Reservations: a unit stands on a reserved tile",
            "Reservations: a tile held by a released reservation"
        ]);
    }

    [Fact]
    public void APopulationDeficit_ShouldNotBeFound_ButAnyOtherStockpileBelowZeroShould()
    {
        var revelators = CoreTestData.Revelators;
        var session = new ScenarioBuilder(RealContent.Blueprint).WithPlayers(revelators, CoreTestData.Uee).Start();
        var game = session.Peer(revelators).Game;

        game.Resources.RequestGain(revelators,
            [new Payment(ResourceId.Population, -3), new Payment(ResourceId.Scraps, -500)]);

        BotChecks.Check(game).Where(finding => finding.Kind == "Resources: stockpile below 0")
            .Should().ContainSingle("more units than supported population is a deficit the content defines (they take "
                                    + "double damage)")
            .Which.Detail.Should().Contain(ResourceId.Scraps.ToString());
    }

    [Fact]
    public void BrokenReferencesAbilitiesAndBehaviours_ShouldEachBeFound()
    {
        var session = Start();
        var game = session.Peer(A).Game;
        var leader = Play.EntityOf<Actor>(session.Peer(A), A, Leader);
        var fighter = Play.EntityOf<Actor>(session.Peer(A), A, Fighter);
        var builder = Play.EntityOf<Actor>(session.Peer(A), A, Builder);
        var hex = (Target)leader.GetAbility(Hex)!;
        var construct = (Build)builder.GetAbility(Construct)!;
        var reservation = new AbilityReservationResult
            { PlayerStableId = A.StableId, ActionWasReserved = false, ReservedConsumableResources = [] };

        // An ability whose owner isn't in the game
        var gone = (Actor)LowAgeCore.Entity.Create(leader.Blueprint, A, Guid.NewGuid());
        var goneHex = Ability.Create(hex.Blueprint, game.Resources);
        goneHex.Owner = gone;

        fighter.TargetedBy.Add(hex); // no queued focus
        builder.TargetedBy.Add(goneHex);
        game.Map!.Grid.GetTile(new LowAgeCommon.Vector2Int(4, 2), false)!.TargetedBy.Add(hex);
        construct.FocusQueue.Add(new BuildFocus { Reservation = reservation, EntityToBuildId = Guid.NewGuid() });
        leader.AddWorkingOnAbility(hex, TurnPhase.Planning, true);
        fighter.AddWorkingOnAbility(hex, TurnPhase.Planning, true);
        var progress = new LowAgeCore.Buildable<Ability>(game.Content.Behaviours.OfType<Data.Buildable>().First(),
            game.Resources);
        fighter.CreationProgress = progress; // as if it were being built
        progress.AddHelper(goneHex, 1);
        SetCounter(hex.Cooldown, -1);

        var stackable = game.Content.Behaviours.OfType<Data.Buff>().First(buff => buff.CanStack);
        var single = game.Content.Behaviours.OfType<Data.Buff>().First(buff => buff.CanStack is false);
        foreach (var behaviour in new[] { new Behaviour(single), new Behaviour(single) })
            AddWithoutApplying(builder, behaviour, builder);
        var first = new Behaviour(stackable);
        AddWithoutApplying(leader, first, leader);
        first.InitializeStack(leader.Behaviours);
        AddWithoutApplying(leader, new Behaviour(stackable), leader); // not stacked with the first
        var elsewhere = new Behaviour(single);
        AddWithoutApplying(fighter, elsewhere, leader);
        SetCounter(elsewhere.Duration, -2);

        BotChecks.Check(game).Select(finding => finding.Kind).Should().Contain([
            "References: a targeted-by mark without a queued focus",
            "References: a targeted-by mark of an ability that is gone",
            "References: a queued focus on an entity that is gone",
            "References: a build helper that is gone",
            "Abilities: working on an ability without a queued focus",
            "Abilities: working on another actor's ability",
            "Abilities: cooldown below 0",
            "Behaviours: a behaviour that doesn't stack is there twice",
            "Behaviours: a stack that doesn't match its instances",
            "Behaviours: a behaviour that isn't its entity's",
            "Behaviours: duration below 0"
        ]);
    }

    [Fact]
    public void ADefeatedPlayersEntity_ShouldBeFound()
    {
        var session = Start();
        var game = session.Peer(A).Game;
        var defeated = (HashSet<Player>)typeof(Defeat).GetField("_defeated",
            BindingFlags.NonPublic | BindingFlags.Instance)!.GetValue(game.Defeat)!;

        defeated.Add(game.Players.Single(player => player.Equals(B))); // without destroying their entities

        BotChecks.Check(game).Select(finding => finding.Kind).Should()
            .Contain("Defeat: a defeated player's entity is still in the game");
    }

    [Fact]
    public void AnActionThatMustAttackWithNothingToDo_NotEnded_ShouldBeFound()
    {
        var session = Start();
        var game = session.Peer(A).Game;
        var fighter = Play.EntityOf<Actor>(session.Peer(A), A, Fighter);
        Play.UntilInAction(session, fighter);
        var checks = new BotChecks(game);
        var actionStarts = new ActionEndedResponseEvent { ActorInAction = fighter.InstanceId };

        fighter.AddModificationFlag(EntityModificationFlag.MustExecuteAttack);
        while (fighter.ActionEconomy.CanMeleeAttack)
            fighter.ActionEconomy.Attacked(AttackType.Melee);
        ((Unit)fighter).ActionEconomy.Moved(10, false);

        checks.After(actionStarts).Select(finding => finding.Kind).Should()
            .Contain("Turn flow: an action with nothing to do wasn't ended", "its player's peer didn't end it");
    }

    [Fact]
    public void AnActionItsBehavioursTakeUp_ShouldBeFine_OnlyWhereItsPlayersPeerEndsIt()
    {
        var session = Start();
        var fighter = Play.EntityOf<Actor>(session.Peer(A), A, Fighter);
        Play.UntilInAction(session, fighter);
        var actionStarts = new ActionEndedResponseEvent { ActorInAction = fighter.InstanceId };

        foreach (var peer in session.Peers)
        {
            var seen = Play.EntityOf<Actor>(peer, A, Fighter);
            seen.AddModificationFlag(EntityModificationFlag.CannotAttack);
            seen.AddModificationFlag(EntityModificationFlag.MovementDisabled);
            seen.ActionEconomy.NumberOfPossibleActions.Should().Be(0);
        }

        new BotChecks(session.Peer(B).Game).After(actionStarts).Should().BeEmpty("its player's peer ends it");
        new BotChecks(session.Peer(A).Game).After(actionStarts).Select(finding => finding.Kind).Should()
            .Equal("Turn flow: an action with nothing to do wasn't ended");
    }

    [Fact]
    public void OrdersTakenOnceThePhaseOrActionEnded_ShouldBeFound()
    {
        var session = Start();
        var game = session.Peer(A).Game;
        const string found = "Turn flow: orders taken after the phase or action was ended";

        // As if the phase had ended, but its orders were still taken
        new BotChecks(game).After(new PlannedActionsEndedEvent { Turn = 1 }).Select(finding => finding.Kind).Should()
            .HaveCount(3).And.OnlyContain(kind => kind == found, "each of the player's actors");

        var fighter = Play.EntityOf<Actor>(session.Peer(A), A, Fighter);
        Play.UntilInAction(session, fighter);
        new BotChecks(game).After(new ActionEndedRequestEvent { ActorInAction = fighter.InstanceId })
            .Select(finding => finding.Kind).Should().Contain(found);
    }

    [Fact]
    public void BrokenTurnFlowAndVision_ShouldEachBeFound()
    {
        var session = Start();
        var game = session.Peer(A).Game;
        var fighter = Play.EntityOf<Actor>(session.Peer(A), A, Fighter);
        Play.UntilInAction(session, fighter);
        var checks = new BotChecks(game);
        var actionStarts = new ActionEndedResponseEvent { ActorInAction = fighter.InstanceId };
        checks.After(actionStarts).Should().BeEmpty("the fighter's action just started in a correct game");

        // It has done all it can: attacked (it has an extra attack) and moved as far as it could
        while (fighter.ActionEconomy.CanMeleeAttack)
            fighter.ActionEconomy.Attacked(AttackType.Melee);
        ((Unit)fighter).ActionEconomy.Moved(10, false);
        game.Map!.Grid.GetTile(fighter.PrimaryPosition, false)!.ClearVisibleToPlayers();
        var kinds = checks.After(actionStarts).Select(finding => finding.Kind).ToList();

        fighter.Stats.Health!.Apply(Change.SubtractCurrent, 50);
        kinds.AddRange(checks.After(actionStarts).Select(finding => finding.Kind));
        typeof(TurnFlow<Actor>).GetProperty(nameof(TurnFlow<Actor>.CurrentTurn))!.SetValue(game.Turns,
            game.Turns.CurrentTurn - 1);
        kinds.AddRange(checks.After(actionStarts).Select(finding => finding.Kind));

        kinds.Should().Contain([
            "Turn flow: the actor whose action starts has no actions",
            "Vision: a player doesn't see where their own entity stands",
            "Turn flow: the actor whose action starts can't act",
            "Turn flow: the turn went back"
        ]);
    }

    [Fact]
    public void AChangeAfterTheGameIsOver_ShouldBeFound()
    {
        var session = Start();
        var game = session.Peer(A).Game;
        var checks = new BotChecks(game);
        var lost = new GameLostEvent { PlayerStableId = B.StableId };
        game.Defeat.Apply(lost);
        checks.After(lost).Should().NotContain(finding => finding.Kind.StartsWith("Game over"));

        var fighter = Play.EntityOf<Actor>(session.Peer(A), A, Fighter);
        fighter.Stats.Health!.Apply(Change.SubtractCurrent, 1);

        checks.After(new ActionEndedResponseEvent { ActorInAction = fighter.InstanceId })
            .Select(finding => finding.Kind).Should().Contain("Game over: the game changed after it ended");
    }

    private static void AddWithoutApplying(LowAgeCore.Entity entity, Behaviour behaviour, LowAgeCore.Entity owner)
    {
        behaviour.Attach(owner, null);
        entity.AddBehaviour(behaviour);
    }

    private static void SetCounter(EndsAt endsAt, int counter)
        => typeof(EndsAt).GetProperty(nameof(EndsAt.Counter))!.SetValue(endsAt, counter);

    [Fact]
    public void TheReport_ShouldGroupProblemsByKind_CountRepeats_AndListKnownIssuesApart()
    {
        var report = new BotReport("Bot games", "test content",
            [new BotReport.KnownIssue("a known bug", "the plan", problem => problem.Kind.StartsWith("Occupation"))]);
        report.Add(3, "Vitals: health outside 0..maximum", "fighter", "f1", "health 60 of 10", "turn 2");
        report.Add(3, "Vitals: health outside 0..maximum", "fighter", "f1", "health 61 of 10", "turn 3");
        report.Add(5, "Resources: stockpile below 0", "player 0", "0/scraps", "player 0 has -3 scraps", "turn 4");
        report.Add(7, "Occupation: a unit inside a structure", "leader", "l1", "it stands in the core", "turn 9");
        report.AddGame(new BotReport.GameRow(3, "group 0", "in order", "default", 30, false, "turn limit",
            TimeSpan.FromSeconds(2), ""));

        var markdown = report.ToMarkdown();

        report.Problems.Should().HaveCount(3, "a repeated problem on the same subject is counted");
        report.NewProblems.Should().HaveCount(2, "the known issue isn't new");
        markdown.Should().Contain("2 new problems of 2 kinds")
            .And.Contain("Known issues seen (not counted as new)")
            .And.Contain("### Vitals: health outside 0..maximum")
            .And.Contain("**Game 3**: fighter: health 60 of 10 (seen 2 times)")
            .And.Contain("known: a known bug (the plan)")
            .And.Contain("| group 0 | 1 |");
    }

    [Fact]
    public void AResearchWorkedOnAtTwoPlaces_ShouldBeFound_ButNotTwoPlayersOwn()
    {
        var session = Scenario([Dynamo, Academy, Academy], [Dynamo, Academy]).WithMap(Fortifications.FortField).Start();
        var game = session.Peer(A).Game;
        List<LowAgeCore.Research> Ponders(Player player) => game.Entities.All.OfType<Actor>()
            .Where(actor => actor.Player.Equals(player) && actor.Blueprint.Id.Equals(Academy))
            .Select(actor => (LowAgeCore.Research)actor.GetAbility(Ponder)!)
            .ToList();
        Focus(Ponders(A)[0], Masonry);
        Focus(Ponders(A)[1], Rope);
        Focus(Ponders(B)[0], Masonry);
        BotChecks.Check(game).Select(finding => finding.Kind).Should()
            .NotContain("Research: worked on at several places at once");

        Focus(Ponders(A)[1], Masonry);
        BotChecks.Check(game).Select(finding => finding.Kind).Should()
            .Contain("Research: worked on at several places at once");
        return;

        static void Focus(LowAgeCore.Research ability, ResearchId research) => ability.FocusQueue.Add(new ResearchFocus
        {
            ResearchId = research,
            Reservation = new AbilityReservationResult
            {
                PlayerStableId = ability.Owner.Player.StableId, ActionWasReserved = false, ReservedConsumableResources = []
            }
        });
    }
}
