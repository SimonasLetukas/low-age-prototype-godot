using FluentAssertions;
using LowAgeRunner;
using LowAgeTests.Core;
using static LowAgeTests.Runner.GameplayTestBlueprint;

namespace LowAgeTests.Runner;

using Actor = LowAgeCore.Actor;
using Instant = LowAgeCore.Instant;
using Research = LowAgeCore.Research;
using Target = LowAgeCore.Target;
using Unit = LowAgeCore.Unit;

/// <summary>
/// Catalogue section G of the headless runner plan (combat and damage), on the gameplay test blueprint. No leader
/// stands near the fighting units here: its aura lowers their melee attack.
/// </summary>
public class CombatScenarios
{
    private static Player A => CoreTestData.Revelators;
    private static Player B => CoreTestData.Uee;

    [Fact]
    public void G1_AMeleeAttack_ShouldDealItsPreview_ShieldsFirst_ArmourDownToAtLeast1_OnEveryPeer()
    {
        var session = Scenario([Brute, Builder]).WithMap("""
            0011
            0011
            0011
            """).Start();
        var peerA = session.Peer(A);
        var brute = Play.EntityOf<Unit>(peerA, A, Brute);
        var target = Play.EntityOf<Unit>(peerA, B, Brute);
        target.ReceiveAttack(Play.EntityOf<Unit>(peerA, A, Builder), AttackType.Melee, true).Damage
            .Should().Be(1, "armour 2 keeps a 1 damage attack at 1");
        Play.UntilInAction(session, brute);

        var preview = target.ReceiveAttack(brute, AttackType.Melee, true);
        preview.Damage.Should().Be(2, "4 melee against 2 armour");
        peerA.LocalPlayer.RequestAttack(brute, target, AttackType.Melee).IsValid.Should().BeTrue();
        session.Run();

        foreach (var peer in session.Peers)
        {
            var hit = Play.EntityOf<Unit>(peer, B, Brute);
            hit.Stats.Shields!.CurrentAmount.Should().Be(4 - preview.Damage, "shields take the damage first");
            hit.Stats.Health!.CurrentAmount.Should().Be(12);
        }
    }

    [Fact]
    public void G1_RangedAttacks_ShouldKillTheTarget_WhenLethal_OnEveryPeer()
    {
        var session = Scenario([Archer]).WithMap("0...1").Start();
        var peerA = session.Peer(A);
        var archer = Play.EntityOf<Unit>(peerA, A, Archer);
        var target = Play.EntityOf<Unit>(peerA, B, Archer);

        for (var attack = 1; attack <= 3; attack++)
        {
            Play.UntilInAction(session, archer);
            target.ReceiveAttack(archer, AttackType.Ranged, true).IsLethal.Should().Be(attack == 3);
            peerA.LocalPlayer.RequestAttack(archer, target, AttackType.Ranged).IsValid.Should().BeTrue();
            session.Run();
            Play.EndTurnOf(session, archer);
        }

        foreach (var peer in session.Peers)
            peer.Game.Entities.GetById(target.InstanceId).Should().BeNull("three hits of 2 kill 6 health");
    }

    [Fact]
    public void G2_AnOnHitPassive_ShouldBeInThePreview_AndApply_OnEveryPeer()
    {
        var session = Scenario([Fighter]).WithMap("01").Start();
        var peerA = session.Peer(A);
        var fighter = Play.EntityOf<Unit>(peerA, A, Fighter);
        var target = Play.EntityOf<Unit>(peerA, B, Fighter);
        Play.UntilInAction(session, fighter);

        target.ReceiveAttack(fighter, AttackType.Melee, true).Damage.Should().Be(4, "3 melee and 1 from venom");
        peerA.LocalPlayer.RequestAttack(fighter, target, AttackType.Melee).IsValid.Should().BeTrue();
        session.Run();

        foreach (var peer in session.Peers)
        {
            var hit = Play.EntityOf<Unit>(peer, B, Fighter);
            hit.Stats.Health!.CurrentAmount.Should().Be(6);
            hit.Behaviours.Select(behaviour => behaviour.Blueprint.Id).Should().Contain(Poison);
            hit.Movement.MaxAmount.Should().Be(2, "poison takes 1 movement");
        }
    }

    [Fact]
    public void G3_Attacks_ShouldBeRefused_OutOfRange_OnTheSameTeam_WithoutAction_NotOnTheirTurn_AndUnseen()
    {
        var session = Scenario([Fighter, Builder])
            .WithOptions(new GameOptions(UseLineOfSight: true))
            .WithMap("""
                00.11...........
                """).Start();
        var peerA = session.Peer(A);
        var fighter = Play.EntityOf<Unit>(peerA, A, Fighter);
        var builder = Play.EntityOf<Unit>(peerA, A, Builder);
        var enemies = peerA.Game.Entities.All.OfType<Unit>().Where(unit => unit.Player.Equals(B)).ToList();
        var near = enemies.MinBy(enemy => enemy.PrimaryPosition.X)!;
        var far = enemies.MaxBy(enemy => enemy.PrimaryPosition.X)!;

        peerA.LocalPlayer.RequestAttack(fighter, near, AttackType.Melee).Message
            .Should().Be("It is not your turn!", "it is the planning phase");
        Play.UntilInAction(session, fighter);

        peerA.LocalPlayer.RequestAttack(fighter, builder, AttackType.Melee).Message
            .Should().Be("Target cannot be on the same team!");
        peerA.Game.Combat.ValidateAttack(fighter, far, AttackType.Melee).Message
            .Should().Be("Invalid attack target.", "melee reaches adjacent tiles only");

        var adjacent = fighter.PrimaryPosition.X == 1 ? near : null;
        if (adjacent is not null)
        {
            peerA.LocalPlayer.RequestAttack(fighter, adjacent, AttackType.Melee).IsValid.Should().BeTrue();
            session.Run();
            peerA.LocalPlayer.RequestAttack(fighter, adjacent, AttackType.Melee).Message
                .Should().Be("This unit has no action for a melee attack.");
        }

        var sameTeamCombat = Scenario([Fighter, Builder])
            .WithOptions(new GameOptions(UseLineOfSight: false, AllowSameTeamCombat: true))
            .WithMap("00.11").Start();
        var peer = sameTeamCombat.Peer(A);
        Play.EntityOf<Unit>(peer, A, Builder).CanBeTargetedBy(Play.EntityOf<Unit>(peer, A, Fighter),
            peer.Game.Options.AllowSameTeamCombat).IsValid.Should().BeTrue("same team combat is allowed");
    }

    [Fact]
    public void G3_OnlyWhatThePlayerSees_ShouldBeAttackable()
    {
        var session = Scenario([Archer])
            .WithOptions(new GameOptions(UseLineOfSight: true))
            .WithMap("0..........1").Start();
        var peerA = session.Peer(A);
        var archer = Play.EntityOf<Unit>(peerA, A, Archer);
        Play.UntilInAction(session, archer);

        peerA.LocalPlayer.RequestAttack(archer, Play.EntityOf<Unit>(peerA, B, Archer), AttackType.Ranged).Message
            .Should().Be("The target is not visible.");
    }

    [Fact]
    public void G4_SpecialDamage_ShouldResolve_CurrentRanged_AndHealthScaled()
    {
        var session = Scenario([GameplayTestBlueprint.Core, Archer, Fighter]).WithMap("""
            00.11
            00.11
            00.11
            """).Start();
        var peerA = session.Peer(A);
        var archer = Play.EntityOf<Unit>(peerA, A, Archer);
        var target = Play.EntityOf<Unit>(peerA, B, Fighter);

        Play.UntilInAction(session, archer);
        peerA.LocalPlayer.UseTarget((Target)archer.GetAbility(Pierce)!, null, target).IsValid.Should().BeTrue();
        Play.EndTurnOf(session, archer);
        foreach (var peer in session.Peers)
            Play.EntityOf<Unit>(peer, B, Fighter).Stats.Health!.CurrentAmount
                .Should().Be(7, "current ranged damage: 1 added to the archer's 2");

        Play.UntilInAction(session, archer);
        peerA.LocalPlayer.UseTarget((Target)archer.GetAbility(Drain)!, null, target).IsValid.Should().BeTrue();
        Play.EndTurnOf(session, archer);
        foreach (var peer in session.Peers)
            Play.EntityOf<Unit>(peer, B, Fighter).Stats.Health!.CurrentAmount
                .Should().Be(6, "half the missing 3 health, rounded down");
    }

    [Fact]
    public void G4_ADamageBonus_ShouldApplyAgainstItsAttribute()
    {
        var session = Scenario([GameplayTestBlueprint.Core, Brute, Archer]).WithMap("""
            000.111
            000.111
            000.111
            000.111
            """).Start();
        var peerA = session.Peer(A);
        peerA.LocalPlayer.Research((Research)Play.Own(peerA, GameplayTestBlueprint.Core).GetAbility(Study)!,
            Sharpening).IsValid.Should().BeTrue();
        for (var turn = 0; turn < 3 && peerA.Game.Research.GetResearchByPlayer(A).Count == 0; turn++)
            Play.Turn(session);
        var archer = Play.EntityOf<Unit>(peerA, A, Archer);
        var brute = Play.EntityOf<Unit>(peerA, B, Brute);

        Play.UntilInAction(session, archer);
        peerA.LocalPlayer.UseTarget((Target)archer.GetAbility(Strike)!, null, brute).IsValid.Should().BeTrue();
        Play.EndTurnOf(session, archer);

        foreach (var peer in session.Peers)
        {
            var hit = Play.EntityOf<Unit>(peer, B, Brute);
            hit.Stats.Shields!.CurrentAmount.Should().Be(0, "3 ranged + 2 against armoured, 1 ranged armour: 4");
            hit.Stats.Health!.CurrentAmount.Should().Be(12);
        }
    }

    [Fact]
    public void G5_DamageInterception_ShouldReplaceTheDamage_UntilItsLast_AndAPreviewShouldNotUseItUp()
    {
        var session = Scenario([Brute]).WithMap("""
            0011
            0011
            """).Start();
        var peerA = session.Peer(A);
        var peerB = session.Peer(B);
        peerA.LocalPlayer.UseInstant((Instant)Play.Own(peerA, Brute).GetAbility(Brace)!).IsValid.Should().BeTrue();
        Play.EndPlanningPhase(session);
        var attacker = Play.EntityOf<Unit>(peerB, B, Brute);

        for (var attack = 1; attack <= 3; attack++)
        {
            Play.UntilInAction(session, attacker);
            var target = Play.EntityOf<Unit>(peerB, A, Brute);
            var preview = target.ReceiveAttack(attacker, AttackType.Melee, true).Damage;
            Play.EntityOf<Unit>(peerA, A, Brute).ReceiveAttack(Play.EntityOf<Unit>(peerA, B, Brute),
                AttackType.Melee, true); // a hover on the other peer, too
            var shields = target.Stats.Shields!.CurrentAmount;
            peerB.LocalPlayer.RequestAttack(attacker, target, AttackType.Melee).IsValid.Should().BeTrue();
            session.Run();

            foreach (var peer in session.Peers)
            {
                var hit = Play.EntityOf<Unit>(peer, A, Brute);
                hit.Stats.Shields!.CurrentAmount.Should().Be(shields - preview);
                var ward = hit.Behaviours.OfType<LowAgeCore.InterceptDamage>().SingleOrDefault();
                if (attack < 2)
                    ward!.InterceptionsLeft.Should().Be(2 - attack, "previews don't use interceptions up");
                else
                    ward.Should().BeNull("the ward ends after its last interception");
            }

            preview.Should().Be(attack <= 2 ? 1 : 2, attack <= 2 ? "intercepted: 1 instead" : "4 against armour 2");
            Play.EndTurnOf(session, attacker);
        }
    }

    [Fact]
    public void G6_Healing_ShouldStopAtTheMaximum_AndNotHealWhatCannotBeHealed()
    {
        var session = Scenario([Leader, Fighter]).WithMap("""
            00.11
            00.11
            """).Start();
        var peerA = session.Peer(A);
        var peerB = session.Peer(B);
        var fighterB = Play.EntityOf<Unit>(peerB, B, Fighter);
        var fighterA = Play.EntityOf<Unit>(peerA, A, Fighter);
        var leaderA = Play.EntityOf<Unit>(peerA, A, Leader);

        // B's fighter hurts A's fighter, A's leader heals it up to its maximum
        Play.UntilInAction(session, fighterB);
        var targetOfB = Play.EntityOf<Unit>(peerB, A, Fighter);
        if (peerB.Game.Combat.IsInRange(fighterB, targetOfB, AttackType.Melee) is false)
            peerB.LocalPlayer.RequestMove(fighterB, peerB.Game.Movement.GetMoveTargets(fighterB)
                .MinBy(point => Math.Abs(point.Position.X - targetOfB.PrimaryPosition.X)
                                + Math.Abs(point.Position.Y - targetOfB.PrimaryPosition.Y))!).IsValid
                .Should().BeTrue();
        session.Run();
        peerB.LocalPlayer.RequestAttack(fighterB, targetOfB, AttackType.Melee).IsValid.Should().BeTrue();
        session.Run();
        Play.EndTurnOf(session, fighterB);
        var hurt = fighterA.Stats.Health!.CurrentAmount;
        hurt.Should().BeLessThan(10);

        Play.UntilInAction(session, leaderA);
        peerA.LocalPlayer.UseTarget((Target)leaderA.GetAbility(Mend)!, null, fighterA).IsValid.Should().BeTrue();
        Play.EndTurnOf(session, leaderA);
        foreach (var peer in session.Peers)
            Play.EntityOf<Unit>(peer, A, Fighter).Stats.Health!.CurrentAmount.Should().Be(Math.Min(10, hurt + 4));

        // Hexed: it cannot be healed
        Play.PlayActionPhase(session);
        peerB.LocalPlayer.UseTarget((Target)Play.Own(peerB, Leader).GetAbility(Hex)!, null,
            Play.EntityOf<Unit>(peerB, A, Fighter)).IsValid.Should().BeTrue();
        Play.EndPlanningPhase(session);
        Play.UntilInAction(session, fighterB);
        if (peerB.Game.Combat.IsInRange(fighterB, targetOfB, AttackType.Melee))
            peerB.LocalPlayer.RequestAttack(fighterB, targetOfB, AttackType.Melee);
        session.Run();
        Play.EndTurnOf(session, fighterB);
        var hexed = fighterA.Stats.Health!.CurrentAmount;
        fighterA.CannotBeHealed.Should().BeTrue();
        fighterA.Heal(4, false).Should().BeNull("a hexed unit cannot be healed");
        fighterA.Stats.Health!.CurrentAmount.Should().Be(hexed);
    }

    [Fact]
    public void G7_Metrics_ShouldRecordDamageDoneAndReceived_OneRowPerPlayerPerTurn()
    {
        var session = Scenario([Fighter]).WithMap("01").Start();
        var rows = new List<LowAgeCore.MetricsRow>();
        foreach (var peer in session.Peers)
            peer.Game.Metrics.Published += rows.Add;
        var peerA = session.Peer(A);
        var fighter = Play.EntityOf<Unit>(peerA, A, Fighter);
        Play.UntilInAction(session, fighter);
        peerA.LocalPlayer.RequestAttack(fighter, Play.EntityOf<Unit>(peerA, B, Fighter), AttackType.Melee)
            .IsValid.Should().BeTrue();
        session.Run();
        Play.PlayActionPhase(session); // the next planning phase publishes the turn's rows

        rows.Should().HaveCount(2, "one row per player per turn");
        var rowOfA = rows.Single(row => row.PlayerStableId == A.StableId);
        var rowOfB = rows.Single(row => row.PlayerStableId == B.StableId);
        rowOfA.FinalMeleeDamageDone.Should().Be(3);
        rowOfA.FinalPureDamageDone.Should().Be(1, "venom");
        rowOfB.MeleeDamageReceived.Should().Be(3);
        rowOfB.PureDamageReceived.Should().Be(1);
    }
}
