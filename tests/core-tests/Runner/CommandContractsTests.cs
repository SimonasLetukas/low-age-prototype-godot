using FluentAssertions;
using LowAgeCommon;
using LowAgeAI;
using LowAgeRunner;
using LowAgeTests.Core;
using static LowAgeTests.Runner.GameplayTestBlueprint;

namespace LowAgeTests.Runner;

using Actor = LowAgeCore.Actor;
using Build = LowAgeCore.Build;
using Target = LowAgeCore.Target;
using Unit = LowAgeCore.Unit;

/// <summary>
/// The command contracts the bot games check (<see cref="CommandContracts"/>): commands whose effect is broken on
/// purpose (as if the game had done it wrong) are each found, and commands played correctly have no findings.
/// </summary>
public class CommandContractsTests
{
    private static Player A => CoreTestData.Revelators;
    private static Player B => CoreTestData.Uee;

    private readonly List<string> _found = [];

    private (Session Session, CommandContracts Contracts) Start()
    {
        var session = Scenario([Leader, Fighter, Builder]).WithMap("""
            s00.....
            .00.....
            ........
            ........
            .....11.
            .....11.
            """).Start();
        var game = new BotGame(session, 1);
        var contracts = new CommandContracts(session, game.Controllers);
        contracts.Found += (_, finding) => _found.Add(finding.Kind);
        return (session, contracts);
    }

    /// <summary>Gives the command like a bot: the contracts see it before and after.</summary>
    private static ValidationResult Give(CommandContracts contracts, Peer peer, AiCommand command,
        Func<ValidationResult> give)
    {
        contracts.Issuing(peer, command);
        var result = give();
        contracts.Issued(peer, command, result);
        return result;
    }

    [Fact]
    public void CommandsPlayedCorrectly_ShouldHaveNoFindings()
    {
        var (session, contracts) = Start();
        var peer = session.Peer(A);
        var builder = Play.Own(peer, Builder);
        var construct = (Build)builder.GetAbility(Construct)!;
        var preview = peer.LocalPlayer.BeginPlacement(construct, Marker);
        _ = preview.PlacementArea.FirstOrDefault(tile => preview.MoveTo(tile.Position));
        Give(contracts, peer, new AiCommand("build") { Actor = builder, Ability = construct, Target = preview.Entity },
            () => peer.LocalPlayer.ConfirmPlacement(preview)).IsValid.Should().BeTrue();
        session.Run();
        contracts.Verify();
        Give(contracts, peer, new AiCommand("cancel own") { Actor = builder, Target = preview.Entity },
            () => peer.LocalPlayer.CancelCandidate(preview.Entity)).IsValid.Should().BeTrue();

        var fighter = (Unit)Play.Own(peer, Fighter);
        Play.UntilInAction(session, fighter);
        var destination = peer.LocalPlayer.GetMoveTargets(fighter)
            .First(point => point.Position.Equals(fighter.PrimaryPosition) is false);
        Give(contracts, peer, new AiCommand("move") { Actor = fighter, Destination = destination },
            () => peer.LocalPlayer.RequestMove(fighter, destination)).IsValid.Should().BeTrue();
        session.Run();
        contracts.Verify();

        _found.Should().BeEmpty();
        contracts.Checked.Should().ContainKeys("accepted placements are candidates",
            "cancelled candidates refund their payment", "moves end on their target with the path's cost spent");
    }

    [Fact]
    public void ARefusalWithoutAMessage_AndCommandsThatNeverReachTheGame_ShouldBeFound()
    {
        var (session, contracts) = Start();
        var peer = session.Peer(A);
        var fighter = (Unit)Play.Own(peer, Fighter);
        var leader = Play.Own(peer, Leader);
        var enemy = Play.EntityOf<Actor>(peer, B, Leader);

        Give(contracts, peer, new AiCommand("move") { Actor = fighter }, () => ValidationResult.Invalid(""));
        Give(contracts, peer, new AiCommand("move") { Actor = fighter, Destination = peer.LocalPlayer
            .GetMoveTargets(fighter).First() }, () => ValidationResult.Valid); // accepted, but nothing requested
        Give(contracts, peer,
            new AiCommand("attack") { Actor = fighter, Target = enemy, AttackType = AttackType.Melee },
            () => ValidationResult.Valid);
        Give(contracts, peer,
            new AiCommand("target") { Actor = leader, Ability = leader.GetAbility(Hex), Target = enemy },
            () => ValidationResult.Valid);
        session.Run();
        contracts.Verify();

        _found.Should().Contain([
            "Command: a refusal without a message",
            "Command: an accepted move never reached the game",
            "Command: an accepted attack never reached the game",
            "Command: an accepted ability wasn't queued"
        ]);
    }

    [Fact]
    public void AnActionThatMustAttackEndingOrRefusedForAnotherReason_ShouldBeFound()
    {
        var (session, contracts) = Start();
        var peer = session.Peer(A);
        var fighter = (Unit)Play.Own(peer, Fighter);

        Give(contracts, peer, new AiCommand("end forced") { Actor = fighter }, () => ValidationResult.Valid);
        Give(contracts, peer, new AiCommand("end forced") { Actor = fighter },
            () => ValidationResult.Invalid("This unit must attack."));
        _found.Should().Equal(["Command: an action that must attack ended"], "the refusal with its reason is right");

        Give(contracts, peer, new AiCommand("end forced") { Actor = fighter },
            () => ValidationResult.Invalid("It is not your turn!"));
        _found.Should().HaveCount(2).And.OnlyContain(kind => kind == "Command: an action that must attack ended");
    }

    [Fact]
    public void AnAbilityOfAnActorThatIsntComplete_AcceptedOrRefusedForAnotherReason_ShouldBeFound()
    {
        var (session, contracts) = Start();
        var peer = session.Peer(A);
        var preview = peer.LocalPlayer.BeginPlacement((Build)Play.Own(peer, Builder).GetAbility(Construct)!, Palisade);
        preview.PlacementArea.Any(tile => preview.MoveTo(tile.Position)).Should().BeTrue();
        peer.LocalPlayer.ConfirmPlacement(preview).IsValid.Should().BeTrue();
        var rot = (LowAgeCore.Toggle)((Actor)preview.Entity).GetAbility(Rot)!;
        var command = new AiCommand("toggle") { Actor = rot.Owner, Ability = rot };

        Give(contracts, peer, command, () => peer.LocalPlayer.UseToggle(rot)).IsValid.Should().BeFalse();
        _found.Should().BeEmpty("the refusal with its reason is right");
        contracts.Checked.Should().Contain(CommandContracts.IncompleteActorsRefused, 1);

        Give(contracts, peer, command, () => ValidationResult.Valid);
        Give(contracts, peer, command, () => ValidationResult.Invalid("Ability action is not available."));
        _found.Should().HaveCount(2).And
            .OnlyContain(kind => kind == "Command: an actor that isn't complete used an ability");
    }

    [Fact]
    public void AMoveThatEndsElsewhereOrSpendsTooMuch_ShouldBeFound()
    {
        var (session, contracts) = Start();
        var peer = session.Peer(A);
        var fighter = (Unit)Play.Own(peer, Fighter);
        Play.UntilInAction(session, fighter);
        var destination = peer.LocalPlayer.GetMoveTargets(fighter)
            .First(point => point.Position.Equals(fighter.PrimaryPosition) is false);

        Give(contracts, peer, new AiCommand("move") { Actor = fighter, Destination = destination },
            () => peer.LocalPlayer.RequestMove(fighter, destination));
        session.Run();
        ((Unit)Play.EntityOf<Actor>(session.Peer(B), A, Fighter)).PrimaryPosition = new LowAgeCommon.Vector2Int(7, 0);
        fighter.Movement.Apply(Change.SubtractCurrent, 1);
        contracts.Verify();

        _found.Should().Contain(["Command: a move didn't end on its target",
            "Command: a move didn't spend the path's cost"]);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void AMoveThroughAnEnemyUnit_ShouldBeFound_UnlessItsUnitPassesUnits(bool passesUnits)
    {
        var session = Scenario([GameplayTestBlueprint.Core, Hauler], [Fighter, Fighter]).WithMap("""
            ^^^^^^^^^^^^
            0011........
            00^^^^^^^^^^
            00^^^^^^^^^^
            ^^^^^^^^^^^^
            """).Start();
        var contracts = new CommandContracts(session, new BotGame(session, 1).Controllers);
        contracts.Found += (_, finding) => _found.Add(finding.Kind);
        var peer = session.Peer(A);
        var hauler = (Unit)Play.Own(peer, Hauler);
        Play.UntilInAction(session, hauler);
        hauler.AddModificationFlag(EntityModificationFlag.MovesThroughEnemyUnits);
        var destination = peer.LocalPlayer.GetMoveTargets(hauler)
            .First(point => point.Position.Equals(new LowAgeCommon.Vector2Int(5, 1)));

        Give(contracts, peer, new AiCommand("move") { Actor = hauler, Destination = destination }, () =>
        {
            var result = peer.LocalPlayer.RequestMove(hauler, destination);
            if (passesUnits is false)
                hauler.RemoveModificationFlag(EntityModificationFlag.MovesThroughEnemyUnits);
            return result;
        }).IsValid.Should().BeTrue();
        session.Run();
        contracts.Verify();

        contracts.Checked.Should().ContainKey(CommandContracts.MovesThroughEnemyUnits);
        _found.Contains("Command: a move went through an enemy unit").Should().Be(passesUnits is false);
    }

    [Theory]
    [InlineData(false, false)]
    [InlineData(true, false)]
    [InlineData(false, true)]
    public void DamageUnlikeItsPreview_ShouldBeFound_AHealOfAnotherActorNot(bool isUnlike, bool healsAnother)
    {
        var session = Scenario([Archer]).WithMap("0...1").Start();
        var contracts = new CommandContracts(session, new BotGame(session, 1).Controllers);
        contracts.Found += (_, finding) => _found.Add(finding.Kind);
        var peer = session.Peer(A);
        var archer = (Unit)Play.Own(peer, Archer);
        var enemy = Play.EntityOf<Unit>(peer, B, Archer);
        Play.UntilInAction(session, archer);
        foreach (var each in session.Peers)
        {
            var own = Play.EntityOf<Unit>(each, A, Archer);
            own.Stats.Health!.Apply(Change.SubtractCurrent, 2);
            each.Game.AbilityExecution.Executing += (_, _) =>
            {
                if (isUnlike)
                    Play.EntityOf<Unit>(each, B, Archer).Stats.Health!.Apply(Change.SubtractCurrent, 1);
                if (healsAnother)
                    own.Stats.Health.Apply(Change.AddCurrent, 1);
            };
        }

        peer.LocalPlayer.UseTarget((Target)archer.GetAbility(Pierce)!, null, enemy).IsValid.Should().BeTrue();
        session.Run();
        Play.EndTurnOf(session, archer);

        contracts.Checked.Should().ContainKey(CommandContracts.DamageAsPreviewed);
        _found.Contains("Command: an ability's damage isn't what its preview said").Should().Be(isUnlike);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void ACreatedDoodadMissingOnAPeer_ShouldBeFound(bool isMissing)
    {
        var session = Scenario([Leader, Archer]).Start();
        var contracts = new CommandContracts(session, new BotGame(session, 1).Controllers);
        contracts.Found += (_, finding) => _found.Add(finding.Kind);
        var peer = session.Peer(A);
        var archer = (Unit)Play.Own(peer, Archer);
        Play.UntilInAction(session, archer);
        var spill = (Target)archer.GetAbility(GameplayTestBlueprint.Spill)!;
        var tile = peer.Game.Map!.Grid.GetTile(archer.PrimaryPosition, false)!;

        if (isMissing)
            session.Peer(B).Game.Entities.Added += entity =>
            {
                if (entity.Blueprint.Id.Equals(Puddle))
                    session.Peer(B).Game.Entities.Remove(entity);
            };
        Give(contracts, peer, new AiCommand("target tile") { Actor = archer, Ability = spill, Tile = tile },
            () => peer.LocalPlayer.UseTarget(spill, tile, null)).Message.Should().BeNullOrEmpty();
        session.Run();
        contracts.Verify();
        var endingTheAction = () => Play.EndTurnOf(session, archer);
        if (isMissing)
            endingTheAction.Should().Throw<PeersDivergedException>("the session sees the peers differ too");
        else
            endingTheAction();
        contracts.Verify();

        _found.Should().Equal(isMissing ? ["Command: a created entity isn't on its tile"] : []);
        contracts.Checked.Should().ContainKey(CommandContracts.CreatedEntities);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void ACreatedUnitMissingOnAPeer_ShouldBeFound(bool isMissing)
    {
        var session = Scenario([Spawner], [Builder]).WithMap("""
            001...
            00....
            ......
            """).Start();
        var contracts = new CommandContracts(session, new BotGame(session, 1).Controllers);
        contracts.Found += (_, finding) => _found.Add(finding.Kind);
        var peer = session.Peer(A);
        var spawner = (Unit)Play.Own(peer, Spawner);
        var hatch = (Target)spawner.GetAbility(Hatch)!;
        var tile = peer.Game.Map!.Grid.GetTile(new LowAgeCommon.Vector2Int(2, 1), false)!;

        Give(contracts, peer, new AiCommand("target tile") { Actor = spawner, Ability = hatch, Tile = tile },
            () => peer.LocalPlayer.UseTarget(hatch, tile, null)).Message.Should().BeNullOrEmpty();
        session.Run();
        contracts.Verify();
        if (isMissing)
            session.Peer(B).Game.Entities.Added += entity =>
            {
                if (entity.Blueprint.Id.Equals(Grub))
                    session.Peer(B).Game.Entities.Remove(entity);
            };
        var endingThePlanningPhase = () => Play.EndPlanningPhase(session);
        if (isMissing)
            endingThePlanningPhase.Should().Throw<PeersDivergedException>("the session sees the peers differ too");
        else
            endingThePlanningPhase();
        contracts.Verify();

        _found.Should().Equal(isMissing ? ["Command: a created entity isn't on its tile"] : []);
        contracts.Checked.Should().ContainKey(CommandContracts.CreatedEntities);
    }

    [Fact]
    public void AToggleSilencedBeforeItSwitches_ShouldBeNoFinding()
    {
        var session = Scenario([Leader], [Fighter]).WithMap("""
            00..11
            00..11
            """).Start();
        var contracts = new CommandContracts(session, new BotGame(session, 1).Controllers);
        contracts.Found += (_, finding) => _found.Add(finding.Kind);
        var peerA = session.Peer(A);
        var peerB = session.Peer(B);
        peerA.LocalPlayer.UseTarget((Target)Play.Own(peerA, Leader).GetAbility(Hex)!, null,
            Play.EntityOf<Actor>(peerA, B, Fighter)).Message.Should().BeNullOrEmpty();

        var fighter = Play.Own(peerB, Fighter);
        var fury = (LowAgeCore.Toggle)fighter.GetAbility(Fury)!;
        Give(contracts, peerB, new AiCommand("toggle") { Actor = fighter, Ability = fury },
            () => peerB.LocalPlayer.UseToggle(fury)).Message.Should().BeNullOrEmpty();
        Play.EndPlanningPhase(session);
        contracts.Verify();

        fury.IsOn.Should().BeFalse("the hex landed first");
        _found.Should().BeEmpty("a silenced ability is skipped");
    }

    [Fact]
    public void ACreationWhoseUserDiesAtItsPlannedActionsStart_ShouldBeNoFinding()
    {
        var session = Scenario([Spawner], [Archer]).WithMap("""
            00.1..
            00....
            ......
            """).Start();
        var contracts = new CommandContracts(session, new BotGame(session, 1).Controllers);
        contracts.Found += (_, finding) => _found.Add(finding.Kind);
        var peer = session.Peer(A);
        var peerB = session.Peer(B);
        var spawner = (Unit)Play.Own(peer, Spawner);
        var archer = (Unit)Play.Own(peerB, Archer);
        Play.UntilInAction(session, archer);
        peerB.LocalPlayer.UseTarget((Target)archer.GetAbility(Spill)!,
            peerB.Game.Map!.Grid.GetTile(spawner.PrimaryPosition, false)!, null).Message.Should().BeNullOrEmpty();
        session.Run();
        Play.PlayActionPhase(session);
        foreach (var each in session.Peers)
            Play.EntityOf<Unit>(each, A, Spawner).Stats.Health!.Apply(Change.SetCurrent, 1);

        var hatch = (Target)spawner.GetAbility(Hatch)!;
        var tile = peer.Game.Map!.Grid.GetTile(new LowAgeCommon.Vector2Int(2, 1), false)!;
        Give(contracts, peer, new AiCommand("target tile") { Actor = spawner, Ability = hatch, Tile = tile },
            () => peer.LocalPlayer.UseTarget(hatch, tile, null)).Message.Should().BeNullOrEmpty();
        Play.EndPlanningPhase(session);
        contracts.Verify();

        peer.Game.Entities.GetById(spawner.InstanceId).Should()
            .BeNull("the mud killed it as its planned action started");
        _found.Should().BeEmpty("its effects never came to run");
        contracts.Checked[CommandContracts.CreatedEntities].Should().Be(1, "only the puddle was created");
    }

    [Fact]
    public void ACreationWhoseTileWasTakenByThen_ShouldCreateNothing_WithoutAFinding()
    {
        var session = Scenario([Spawner], [Builder]).WithMap("""
            001...
            00....
            ......
            """).Start();
        var contracts = new CommandContracts(session, new BotGame(session, 1).Controllers);
        contracts.Found += (_, finding) => _found.Add(finding.Kind);
        var peer = session.Peer(A);
        var peerB = session.Peer(B);
        var spawner = (Unit)Play.Own(peer, Spawner);
        var hatch = (Target)spawner.GetAbility(Hatch)!;
        var tile = peer.Game.Map!.Grid.GetTile(new LowAgeCommon.Vector2Int(2, 1), false)!;
        Give(contracts, peer, new AiCommand("target tile") { Actor = spawner, Ability = hatch, Tile = tile },
            () => peer.LocalPlayer.UseTarget(hatch, tile, null)).Message.Should().BeNullOrEmpty();
        var construct = (Build)Play.Own(peerB, Builder).GetAbility(Construct)!;
        var preview = peerB.LocalPlayer.BeginPlacement(construct, Marker);
        preview.MoveTo(tile.Position).Should().BeTrue();
        peerB.LocalPlayer.ConfirmPlacement(preview).IsValid.Should().BeTrue();

        Play.EndPlanningPhase(session);
        contracts.Verify();

        _found.Should().BeEmpty();
        contracts.Checked.Should().ContainKey(CommandContracts.CreatedNothing)
            .And.NotContainKey(CommandContracts.CreatedEntities);
    }

    [Fact]
    public void ATargetedDoodad_ShouldBeFound()
    {
        var (session, contracts) = Start();
        var peer = session.Peer(A);
        var blueprint = peer.Game.Content.Entities.Doodads.Single(doodad => doodad.Id.Equals(Puddle));
        var puddle = peer.Game.Effects.Host.CreateDoodad(blueprint, A, new LowAgeCommon.Vector2Int(7, 0), false,
            new EffectChain(peer.Game.Effects, new EffectId("test-spill"), [], A, null));
        var fighter = Play.Own(peer, Fighter);
        var command = new AiCommand("target")
        {
            Actor = fighter, Ability = fighter.GetAbility(Smite), Target = puddle
        };

        Give(contracts, peer, command, () => peer.LocalPlayer.UseTarget((Target)command.Ability!, null, puddle))
            .IsValid.Should().BeFalse();
        _found.Should().BeEmpty("the game refuses it");

        Give(contracts, peer, command, () => ValidationResult.Valid);
        _found.Should().Equal("Command: a doodad was targeted");
    }

    [Fact]
    public void AnAttackThatDoesntLandOrKeepsTheAction_ShouldBeFound()
    {
        var (session, contracts) = Start();
        var peer = session.Peer(A);
        var fighter = Play.Own(peer, Fighter);
        var enemy = Play.EntityOf<Actor>(peer, B, Leader);
        Play.UntilInAction(session, fighter);

        // The attack is relayed, but on B's game its target is gone (so it lands on nothing there)
        session.Peer(B).Game.Entities.Remove(Play.EntityOf<Actor>(session.Peer(B), B, Leader));
        Give(contracts, peer,
            new AiCommand("attack") { Actor = fighter, Target = enemy, AttackType = AttackType.Melee },
            () =>
            {
                peer.Game.Notifications.Request(new EntityAttackedEvent
                    { SourceId = fighter.InstanceId, TargetId = enemy.InstanceId, AttackType = AttackType.Melee });
                return ValidationResult.Valid;
            });
        session.Run();
        fighter.ActionEconomy.Restore(TurnPhase.Action); // as if it hadn't attacked
        contracts.Verify();

        _found.Should().Contain(["Command: an attack didn't land",
            "Command: an attack didn't use the attacker's action"]);
    }

    [Theory]
    [InlineData(1)]
    [InlineData(2)]
    [InlineData(3)]
    public void BotsAttackingThroughAbilitiesStandingInForAttacks_ShouldKeepEveryContractAndInvariant(int seed)
    {
        var session = Scenario([Duellist, Arbalest, Arbalest, Archer], [Duellist, Arbalest, Archer])
            .WithSeed(seed).WithMap("""
                000.....
                000.....
                00......
                ......11
                .....111
                .....111
                """).Start();
        var report = new BotReport("test", "");

        var content = session.Peers[0].Game.Content;
        var statistics = new BotStatistics();

        new BotGame(session, seed).PlayAndCheck(12, content, report, "test", "in order", "default",
            statistics: statistics);

        // Without a leader's stash the stockpiles at the start have no storage
        report.NewProblems.Where(problem => problem.Kind.StartsWith("Resources: more stored") is false).Select(problem => $"{problem.Kind}: {problem.Detail} ({problem.Where})").Should().BeEmpty();
        report.ToMarkdown().Should().Contain(CommandContracts.AttacksOverridden);
        statistics.ToMarkdown(content, [session.Peers[0].Player.Faction]).Should().NotContain($"- {TakeAim}: never");
        session.Log.OfType<AbilityExecutionRequestedEvent>().Should()
            .Contain(execution => execution.AbilityId.Equals(TakeAim));
    }

    [Fact]
    public void AnAttackAnAbilityStandsInFor_KeepingTheAction_OrNeverQueued_ShouldBeFound()
    {
        var session = Scenario([Leader, Arbalest], [Leader]).WithMap("""
            00.11...
            00.11...
            ........
            """).Start();
        var contracts = new CommandContracts(session, new BotGame(session, 1).Controllers);
        contracts.Found += (_, finding) => _found.Add(finding.Kind);
        var peer = session.Peer(A);
        var arbalest = Play.Own(peer, Arbalest);
        var enemy = Play.EntityOf<Actor>(peer, B, Leader);
        Play.UntilInAction(session, arbalest);

        Give(contracts, peer, new AiCommand("attack") { Actor = arbalest, Target = enemy, AttackType = AttackType.Ranged },
            () => ValidationResult.Valid); // accepted, but nothing done
        contracts.Verify();

        _found.Should().BeEquivalentTo("Command: an accepted ability wasn't queued",
            "Command: an attack didn't use the attacker's action");
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void AnAttackOnATile_ThatWasNeverQueued_ShouldBeFound(bool isQueued)
    {
        var session = Scenario([Leader, Bombard], [Leader]).WithMap("""
            0000....11
            0000....11
            ..........
            """).Start();
        var contracts = new CommandContracts(session, new BotGame(session, 1).Controllers);
        contracts.Found += (_, finding) => _found.Add(finding.Kind);
        var peer = session.Peer(A);
        var bombard = Play.Own(peer, Bombard);
        Play.UntilInAction(session, bombard);
        var tile = bombard.GetAttackableTiles(AttackType.Ranged, peer.Game.Map!).First();

        Give(contracts, peer, new AiCommand("attack tile")
                { Actor = bombard, Tile = tile, AttackType = AttackType.Ranged },
            () => isQueued
                ? peer.LocalPlayer.RequestAttack(bombard, tile, AttackType.Ranged)
                : ValidationResult.Valid).IsValid.Should().BeTrue();
        contracts.Verify();

        _found.Should().BeEquivalentTo(isQueued
            ? Array.Empty<string>()
            : ["Command: an accepted ability wasn't queued", "Command: an attack didn't use the attacker's action"]);
    }

    [Fact]
    public void AnAttackWhoseAttackerDiesOfItsOwnOnHitEffects_ShouldDoNothing_WithoutAFinding()
    {
        var (session, leech, tusker) = CombatScenarios.LeechBesideATuskerOnEmbers();
        var contracts = new CommandContracts(session, new BotGame(session, 1).Controllers);
        contracts.Found += (_, finding) => _found.Add(finding.Kind);
        var peer = session.Peer(A);

        Give(contracts, peer, new AiCommand("attack") { Actor = leech, Target = tusker, AttackType = AttackType.Melee },
            () => peer.LocalPlayer.RequestAttack(leech, tusker, AttackType.Melee)).IsValid.Should().BeTrue();
        session.Run();
        contracts.Verify();

        _found.Should().BeEmpty("its grasp brought it onto an ember that killed it before its attack applied");
        contracts.Checked.Should().ContainKey(CommandContracts.AttackerGoneFirst);
    }

    [Fact]
    public void AnActivationDroppedWithoutAReason_ShouldBeFound()
    {
        var (session, contracts) = Start();
        var peer = session.Peer(A);
        var fighter = Play.Own(peer, Fighter);
        var smite = (Target)fighter.GetAbility(Smite)!;
        var enemy = Play.EntityOf<Actor>(peer, B, Leader);
        Give(contracts, peer, new AiCommand("target") { Actor = fighter, Ability = smite, Target = enemy },
            () => peer.LocalPlayer.UseTarget(smite, null, enemy)).IsValid.Should().BeTrue();
        session.Run();
        contracts.Verify();

        smite.FocusQueue.Clear(); // neither executed nor cancelled
        contracts.Verify();

        _found.Should().Contain("Command: an ability's activation was dropped without executing");
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)] // e.g. what disabled it died within the same action
    public void ABuildStoppedByItsAbilityBeingDisabled_ShouldNotBeFound(bool isEnabledAgainAtOnce)
    {
        var (session, contracts) = Start();
        var peer = session.Peer(A);
        var builder = Play.Own(peer, Builder);
        var construct = (Build)builder.GetAbility(Construct)!;
        var preview = peer.LocalPlayer.BeginPlacement(construct, Mine); // several turns to build
        preview.PlacementArea.Any(tile => preview.MoveTo(tile.Position)).Should().BeTrue();
        Give(contracts, peer, new AiCommand("build") { Actor = builder, Ability = construct, Target = preview.Entity },
            () => peer.LocalPlayer.ConfirmPlacement(preview)).IsValid.Should().BeTrue();
        Play.EndPlanningPhase(session); // from then on, what it builds stays when the build stops
        contracts.Verify();

        builder.AddModificationFlag(EntityModificationFlag.PlanningAbilitiesDisabled);
        construct.FocusQueue.Should().BeEmpty("a disabled ability's activations are dropped");
        preview.Entity.CreationProgress!.ClearHelpers();
        if (isEnabledAgainAtOnce)
            builder.RemoveModificationFlag(EntityModificationFlag.PlanningAbilitiesDisabled);
        contracts.Verify();

        preview.Entity.Lifecycle.IsBeingDestroyed.Should().BeFalse("it stays, unfinished");
        _found.Should().NotContain("Command: a build stopped before its building was complete")
            .And.NotContain("Command: an ability's activation was dropped without executing");
    }

    [Fact]
    public void ABuildWhoseBuilderNoLongerReachesItsBuilding_ShouldNotBeFound()
    {
        var (session, contracts) = Start();
        var peer = session.Peer(A);
        var builder = Play.Own(peer, Builder);
        var construct = (Build)builder.GetAbility(Construct)!;
        var preview = peer.LocalPlayer.BeginPlacement(construct, Mine); // several turns to build
        preview.PlacementArea.Any(tile => preview.MoveTo(tile.Position)).Should().BeTrue();
        Give(contracts, peer, new AiCommand("build") { Actor = builder, Ability = construct, Target = preview.Entity },
            () => peer.LocalPlayer.ConfirmPlacement(preview)).IsValid.Should().BeTrue();
        session.Run();
        contracts.Verify();

        builder.PrimaryPosition += new Vector2Int(5, 5); // out of its construction area's reach
        construct.FocusQueue.Clear();
        preview.Entity.CreationProgress!.ClearHelpers();
        contracts.Verify();

        _found.Should().NotContain("Command: a build stopped before its building was complete");
    }

    [Fact]
    public void ABuildThatStopsBeforeItsBuildingIsComplete_ShouldBeFound()
    {
        var (session, contracts) = Start();
        var peer = session.Peer(A);
        var builder = Play.Own(peer, Builder);
        var construct = (Build)builder.GetAbility(Construct)!;
        var preview = peer.LocalPlayer.BeginPlacement(construct, Mine); // several turns to build
        preview.PlacementArea.Any(tile => preview.MoveTo(tile.Position)).Should().BeTrue();
        Give(contracts, peer, new AiCommand("build") { Actor = builder, Ability = construct, Target = preview.Entity },
            () => peer.LocalPlayer.ConfirmPlacement(preview)).IsValid.Should().BeTrue();
        session.Run();
        contracts.Verify();

        // As if the build had stopped by itself: its focus is gone and nobody builds the mine anymore
        construct.FocusQueue.Clear();
        preview.Entity.CreationProgress!.ClearHelpers();
        contracts.Verify();

        _found.Should().Contain("Command: a build stopped before its building was complete");
    }

    [Fact]
    public void BrokenPlacements_ShouldEachBeFound()
    {
        var (session, contracts) = Start();
        var peer = session.Peer(A);
        var builder = Play.Own(peer, Builder);
        var construct = (Build)builder.GetAbility(Construct)!;

        // Accepted, but what it names isn't a candidate
        Give(contracts, peer, new AiCommand("build") { Actor = builder, Ability = construct, Target = builder },
            () => ValidationResult.Valid);
        // A candidate that ends up elsewhere on A's game when the planning phase ends
        Place(contracts, peer, construct, builder).PrimaryPosition += new LowAgeCommon.Vector2Int(0, 1);
        session.Run();
        contracts.Verify();
        session.OnDivergence = _ => { }; // the moved candidate makes the peers differ, on purpose
        Play.EndPlanningPhase(session);

        _found.Should().Contain(["Command: an accepted placement isn't a candidate",
            "Command: a placement wasn't placed where it stood"]);
    }

    [Fact]
    public void APlacementDestroyedWhereItWasPlaced_ShouldNotBeFound()
    {
        var (session, contracts) = Start();
        var peer = session.Peer(A);
        var builder = Play.Own(peer, Builder);
        var construct = (Build)builder.GetAbility(Construct)!;
        foreach (var each in session.Peers)
            each.Game.Entities.EntityPlaced += entity => entity.Destroy(null, false);

        Place(contracts, peer, construct, builder);
        session.Run();
        contracts.Verify();
        Play.EndPlanningPhase(session);

        _found.Should().NotContain("Command: a placement wasn't placed where it stood");
        contracts.Checked.Should().ContainKey("placements destroyed where they were placed");
    }

    [Fact]
    public void ACancelWithoutRefund_ShouldBeFound()
    {
        var (session, contracts) = Start();
        var peer = session.Peer(A);
        var builder = Play.Own(peer, Builder);
        var construct = (Build)builder.GetAbility(Construct)!;
        var candidate = Place(contracts, peer, construct, builder);

        construct.FocusQueue.Clear(); // so cancelling refunds nothing
        Cancel(contracts, peer, builder, candidate, afterwards: () => { });

        _found.Should().Contain("Command: a cancel didn't refund the payment");
    }

    [Fact]
    public void ACancelThatKeepsTheAction_ShouldBeFound()
    {
        var (session, contracts) = Start();
        var peer = session.Peer(A);
        var builder = Play.Own(peer, Builder);
        var construct = (Build)builder.GetAbility(Construct)!;
        var candidate = Place(contracts, peer, construct, builder);

        Cancel(contracts, peer, builder, candidate, afterwards: () => builder.ActionEconomy.UsedAbilityAction());

        _found.Should().Contain("Command: a cancel didn't give the action back");
    }

    [Fact]
    public void StoppingABuildThatStaysQueuedAndCosts_ShouldBeFound()
    {
        var (session, contracts) = Start();
        var peer = session.Peer(A);
        var builder = Play.Own(peer, Builder);
        var construct = (Build)builder.GetAbility(Construct)!;
        Place(contracts, peer, construct, builder);

        Give(contracts, peer, new AiCommand("stop building") { Actor = builder, Ability = construct }, () =>
        {
            peer.Game.Resources.RequestPayment(A, [new LowAgeData.Payment(Material, 1)], false);
            return ValidationResult.Valid; // without cancelling anything
        });

        _found.Should().Contain(["Command: stopping a build left it queued",
            "Command: stopping a build cost resources"]);
    }

    [Fact]
    public void AnActorPutToSleep_ShouldPlanNothing_OrBeFound()
    {
        var (session, contracts) = Start();
        var peer = session.Peer(A);
        var builder = Play.Own(peer, Builder);
        var construct = (Build)builder.GetAbility(Construct)!;
        Place(contracts, peer, construct, builder);
        session.Run();
        contracts.Verify();

        Give(contracts, peer, new AiCommand("sleep") { Actor = builder }, () => peer.LocalPlayer.ChangeSleep(builder));
        session.Run();
        contracts.Verify();
        _found.Should().BeEmpty();
        contracts.Checked.Should().ContainKey(CommandContracts.Sleeping);

        Place(contracts, peer, construct, builder);
        Give(contracts, peer, new AiCommand("sleep") { Actor = builder }, () => ValidationResult.Valid);
        _found.Should().Contain("Command: an actor put to sleep still plans something");
    }

    private static LowAgeCore.Entity Place(CommandContracts contracts, Peer peer, Build construct, Actor builder)
    {
        var preview = peer.LocalPlayer.BeginPlacement(construct, Marker);
        preview.PlacementArea.Any(tile => preview.MoveTo(tile.Position)).Should().BeTrue();
        Give(contracts, peer, new AiCommand("build") { Actor = builder, Ability = construct, Target = preview.Entity },
            () => peer.LocalPlayer.ConfirmPlacement(preview)).IsValid.Should().BeTrue();
        return preview.Entity;
    }

    private static void Cancel(CommandContracts contracts, Peer peer, Actor builder, LowAgeCore.Entity candidate,
        Action afterwards) => Give(contracts, peer, new AiCommand("cancel own") { Actor = builder, Target = candidate },
        () =>
        {
            var result = peer.LocalPlayer.CancelCandidate(candidate);
            afterwards();
            return result;
        });

    [Theory]
    [InlineData(false)]
    [InlineData(true)] // it stopped among the planned actions, before what they paid was cleared
    public void AConsumableCostPaidAgain_WhileTheRestIsPaidOverTurns_ShouldBeFound_UnlessTheGameIsOver(bool gameIsOver)
    {
        var session = Scenario([Reactor], [Fighter]).WithMap(Fortifications.FortField).Start();
        var peer = session.Peer(A);
        var contracts = new CommandContracts(session, new BotGame(session, 1).Controllers);
        contracts.Found += (_, finding) => _found.Add(finding.Kind);
        var overhaul = (LowAgeCore.Instant)Play.Own(peer, Reactor).GetAbility(Overhaul)!;
        peer.LocalPlayer.UseInstant(overhaul).Message.Should().BeNullOrEmpty();
        contracts.Verify();
        Play.Turn(session);
        contracts.Verify();
        _found.Should().BeEmpty();

        var focus = overhaul.FocusQueue.Single();
        focus.Reservation = focus.Reservation with { ReservedConsumableResources = [new Payment(Material, 4)] };
        if (gameIsOver)
            peer.Game.Apply(new GameLostEvent { PlayerStableId = B.StableId }, peer.Host);
        contracts.Verify();
        _found.Contains("Command: a consumable cost paid again").Should().Be(gameIsOver is false);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void AnAttackWhoseShareNobodyTook_ShouldBeFound(bool isLost)
    {
        var session = Scenario([Crusher], [Fighter, Warden]).WithMap(CombatScenarios.WardenField).Start();
        var peer = session.Peer(A);
        var contracts = new CommandContracts(session, new BotGame(session, 1).Controllers);
        contracts.Found += (_, finding) => _found.Add(finding.Kind);
        var crusher = Play.EntityOf<Unit>(peer, A, Crusher);
        var fighter = Play.EntityOf<Unit>(peer, B, Fighter);
        CombatScenarios.Approach(session, crusher, fighter);

        Give(contracts, peer, new AiCommand("attack") { Actor = crusher, Target = fighter, AttackType = AttackType.Melee },
            () =>
            {
                foreach (var each in isLost ? session.Peers : [])
                    Play.EntityOf<Unit>(each, B, Fighter).Behaviours.OfType<LowAgeCore.InterceptDamage>().Single().Remove();
                return peer.LocalPlayer.RequestAttack(crusher, fighter, AttackType.Melee);
            }).Message.Should().BeNullOrEmpty();
        session.Run();
        contracts.Verify();

        _found.Distinct().Should().Equal(isLost ? ["Command: an attack didn't hurt whom its preview said"] : []);
    }
}
