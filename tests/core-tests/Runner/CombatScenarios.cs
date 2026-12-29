using FluentAssertions;
using LowAgeRunner;
using LowAgeTests.Core;
using static LowAgeTests.Runner.GameplayTestBlueprint;

namespace LowAgeTests.Runner;

using Actor = LowAgeCore.Actor;
using Build = LowAgeCore.Build;
using Point = MultipurposePathfinding.Point;
using Structure = LowAgeCore.Structure;
using Instant = LowAgeCore.Instant;
using Research = LowAgeCore.Research;
using Target = LowAgeCore.Target;
using Unit = LowAgeCore.Unit;

/// <summary>
/// Scenario section G (testing.md, "Scenario sections and names") (combat and damage), on the gameplay test blueprint. No leader
/// stands near the fighting units here: its aura lowers their melee attack.
/// </summary>
public class CombatScenarios
{
    private static Player A => CoreTestData.Revelators;
    private static Player B => CoreTestData.Uee;

    private const string HaulerMap = """
        0011
        0011
        """;

    [Fact]
    public void G8_AttacksOnTheCart_ShouldLandOnItsHauler_WithItsArmour_AsThePreviewSays()
    {
        var session = Scenario([Hauler, Fighter, Archer]).WithMap(HaulerMap).Start();
        var peerB = session.Peer(B);
        var cart = CartOf(peerB, A);
        var hauler = Play.EntityOf<Unit>(peerB, A, Hauler);
        var fighter = Play.EntityOf<Unit>(peerB, B, Fighter);
        var archer = Play.EntityOf<Unit>(peerB, B, Archer);
        cart.AimedAt.Should().Be(hauler, "its tether extends selection to the hauler");

        Play.UntilInAction(session, fighter);
        NextTo(session, fighter, cart);
        var meleePreview = ((Actor)cart.AimedAt).Vitals.ReceiveAttack(fighter, AttackType.Melee, true).Damage;
        meleePreview.Should().Be(3, "3 melee against the hauler's 1 melee armour, and 1 from its venom on hit");
        peerB.LocalPlayer.RequestAttack(fighter, cart, AttackType.Melee).IsValid.Should().BeTrue();
        session.Run();
        foreach (var peer in session.Peers)
        {
            var hit = Play.EntityOf<Unit>(peer, A, Hauler);
            hit.Stats.Health!.CurrentAmount.Should().Be(8 - meleePreview, "the attack landed on the hauler");
            hit.Behaviours.Should().Contain(behaviour => behaviour.Blueprint.Id.Equals(Poison),
                "the on-hit effects too");
        }

        Play.EndTurnOf(session, fighter);
        Play.UntilInAction(session, archer);
        var before = hauler.Stats.Health!.CurrentAmount;
        var rangedPreview = ((Actor)cart.AimedAt).Vitals.ReceiveAttack(archer, AttackType.Ranged, true).Damage;
        rangedPreview.Should().Be(1, "2 ranged against the hauler's 1 ranged armour");
        peerB.LocalPlayer.RequestAttack(archer, cart, AttackType.Ranged).IsValid.Should().BeTrue();
        session.Run();

        foreach (var peer in session.Peers)
            Play.EntityOf<Unit>(peer, A, Hauler).Stats.Health!.CurrentAmount.Should().Be(before - rangedPreview);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void G8_AnAlly_ShouldAttackTheCart_OnlyWhenSameTeamCombatIsAllowed(bool allowSameTeamCombat)
    {
        var session = Scenario([Hauler, Fighter, Archer]).WithMap(HaulerMap)
            .WithOptions(new GameOptions(AllowSameTeamCombat: allowSameTeamCombat, UseLineOfSight: false)).Start();
        var peerA = session.Peer(A);
        var archer = Play.EntityOf<Unit>(peerA, A, Archer);
        Play.UntilInAction(session, archer);

        var result = peerA.Game.Combat.ValidateAttack(archer, CartOf(peerA, A), AttackType.Ranged);

        result.IsValid.Should().Be(allowSameTeamCombat, "it is judged as its hauler, an ally");
    }

    [Fact]
    public void G8_AnAreaAbilityHittingTheCartAndItsHauler_ShouldHurtTheHaulerOnce()
    {
        var session = Scenario([Hauler, Brute]).WithMap("""
            00..11
            00..11
            00..11
            """).Start();
        var peerA = session.Peer(A);
        var peerB = session.Peer(B);
        var hauler = Play.EntityOf<Unit>(peerA, A, Hauler);
        Play.UntilInAction(session, hauler);
        var cartTile = peerA.Game.Map!.Grid.GetTileOf(CartOf(peerA, A))!;
        var awayFromTheCart = peerA.Game.Movement.GetMoveTargets(hauler)
            .First(point => IsNextTo(point.Position, cartTile.Position));
        peerA.LocalPlayer.RequestMove(hauler, awayFromTheCart).IsValid.Should().BeTrue();
        session.Run();
        Play.EndTurnOf(session, hauler);

        var brute = Play.EntityOf<Unit>(peerB, B, Brute);
        Play.UntilInAction(session, brute);
        var quake = (Target)brute.GetAbility(Quake)!;
        var cart = CartOf(peerB, A);
        var tile = peerB.Game.Map!.Grid.GetTileOf(cart)!;
        quake.GetEffects(tile, null).Single().Last.FoundTargets.Should()
            .Contain([Play.EntityOf<Unit>(peerB, A, Hauler), cart], "the hauler stands next to its cart");
        peerB.LocalPlayer.UseTarget(quake, tile, null).Message.Should().BeNullOrEmpty();
        Play.EndTurnOf(session, brute);

        foreach (var peer in session.Peers)
            Play.EntityOf<Unit>(peer, A, Hauler).Stats.Health!.CurrentAmount.Should()
                .Be(8 - 3, "3 pure, once, though the quake hit the hauler and its cart");
    }

    private static LowAgeCore.Doodad CartOf(Peer peer, Player owner) => peer.Game.Entities.All
        .OfType<LowAgeCore.Doodad>().Single(doodad => doodad.Blueprint.Id.Equals(Cart) && doodad.Player.Equals(owner));

    /// <summary>The unit moves next to the entity, unless it is there already.</summary>
    private static void NextTo(Session session, Unit unit, LowAgeCore.Entity entity)
    {
        if (IsNextTo(unit.PrimaryPosition, entity.PrimaryPosition))
            return;

        var peer = session.Peer(unit.Player);
        var target = peer.Game.Movement.GetMoveTargets(unit)
            .Where(point => IsNextTo(point.Position, entity.PrimaryPosition))
            .MinBy(point => Math.Abs(point.Position.X - unit.PrimaryPosition.X) + Math.Abs(point.Position.Y - unit.PrimaryPosition.Y));
        target.Should().NotBeNull($"{unit} can get next to {entity}");
        peer.LocalPlayer.RequestMove(unit, target!).IsValid.Should().BeTrue();
        session.Run();
    }

    private static bool IsNextTo(LowAgeCommon.Vector2Int a, LowAgeCommon.Vector2Int b)
        => Math.Max(Math.Abs(a.X - b.X), Math.Abs(a.Y - b.Y)) == 1;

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
        target.Vitals.ReceiveAttack(Play.EntityOf<Unit>(peerA, A, Builder), AttackType.Melee, true).Damage
            .Should().Be(1, "armour 2 keeps a 1 damage attack at 1");
        Play.UntilInAction(session, brute);

        var preview = target.Vitals.ReceiveAttack(brute, AttackType.Melee, true);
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
            target.Vitals.ReceiveAttack(archer, AttackType.Ranged, true).IsLethal.Should().Be(attack == 3);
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

        target.Vitals.ReceiveAttack(fighter, AttackType.Melee, true).Damage.Should().Be(4, "3 melee and 1 from venom");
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
    public void G2_AnAttackWhoseOnHitEffectKillsTheTarget_ShouldStillUseTheAttackersAction_OnEveryPeer()
    {
        var session = Scenario([Fighter]).WithMap("01").Start();
        var peerA = session.Peer(A);
        var fighter = Play.EntityOf<Unit>(peerA, A, Fighter);
        for (var turn = 1; turn <= 2; turn++)
        {
            Play.UntilInAction(session, fighter);
            Play.EndTurnOf(session, fighter);
        }

        Play.UntilInAction(session, fighter);
        fighter.ActionEconomy.MeleeAttackActions.Should().Be(1, "frenzy's extra attack is over");
        foreach (var peer in session.Peers)
            Play.EntityOf<Unit>(peer, B, Fighter).Stats.Health!.Apply(Change.SetCurrent, 1);

        peerA.LocalPlayer.RequestAttack(fighter, Play.EntityOf<Unit>(peerA, B, Fighter), AttackType.Melee)
            .IsValid.Should().BeTrue();
        session.Run();

        foreach (var peer in session.Peers)
        {
            peer.Game.Entities.All.OfType<Unit>().Where(unit => unit.Player.Equals(B))
                .Should().BeEmpty("venom's 1 damage, applied before the attack, kills it");
            var attacker = Play.EntityOf<Unit>(peer, A, Fighter);
            attacker.ActionEconomy.MeleeAttackActions.Should().Be(0);
            attacker.ActionEconomy.CanMeleeAttack.Should().BeFalse();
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
            var preview = target.Vitals.ReceiveAttack(attacker, AttackType.Melee, true).Damage;
            Play.EntityOf<Unit>(peerA, A, Brute).Vitals.ReceiveAttack(Play.EntityOf<Unit>(peerA, B, Brute),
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
    public void G5_ASpecialDamageType_ShouldUseOneInterceptionPerHit()
    {
        var session = Scenario([Archer, Brute]).WithMap("""
            00.11
            00.11
            00.11
            """).Start();
        var peerA = session.Peer(A);
        var peerB = session.Peer(B);
        peerB.LocalPlayer.UseInstant((Instant)Play.Own(peerB, Brute).GetAbility(Brace)!).IsValid.Should().BeTrue();
        Play.EndPlanningPhase(session);
        var archer = Play.EntityOf<Unit>(peerA, A, Archer);

        Play.UntilInAction(session, archer);
        peerA.LocalPlayer.UseTarget((Target)archer.GetAbility(Pierce)!, null, Play.EntityOf<Unit>(peerA, B, Brute))
            .IsValid.Should().BeTrue();
        Play.EndTurnOf(session, archer);

        foreach (var peer in session.Peers)
            Play.EntityOf<Unit>(peer, B, Brute).Behaviours.OfType<LowAgeCore.InterceptDamage>().Single()
                .InterceptionsLeft.Should().Be(1, "the pierce's attack part is sized without intercepting it");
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
        fighterA.Vitals.Heal(4, false).Should().BeNull("a hexed unit cannot be healed");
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

    [Fact]
    public void G7_Metrics_ShouldRecordTheDamageAfterInterception_OncePerHit()
    {
        var session = Scenario([Archer, Brute]).WithMap("""
            00.11
            00.11
            00.11
            """).Start();
        var rows = new List<LowAgeCore.MetricsRow>();
        foreach (var peer in session.Peers)
            peer.Game.Metrics.Published += rows.Add;
        var peerA = session.Peer(A);
        var peerB = session.Peer(B);
        peerB.LocalPlayer.UseInstant((Instant)Play.Own(peerB, Brute).GetAbility(Brace)!).IsValid.Should().BeTrue();
        Play.EndPlanningPhase(session);
        var archer = Play.EntityOf<Unit>(peerA, A, Archer);

        Play.UntilInAction(session, archer);
        peerA.LocalPlayer.UseTarget((Target)archer.GetAbility(Pierce)!, null, Play.EntityOf<Unit>(peerA, B, Brute))
            .IsValid.Should().BeTrue();
        Play.EndTurnOf(session, archer);
        Play.PlayActionPhase(session);

        foreach (var peer in session.Peers)
            Play.EntityOf<Unit>(peer, B, Brute).Stats.Shields!.CurrentAmount.Should().Be(3, "the ward dealt 1 instead");
        var rowOfA = rows.Single(row => row.PlayerStableId == A.StableId);
        var rowOfB = rows.Single(row => row.PlayerStableId == B.StableId);
        rowOfA.RawRangedDamageDone.Should().Be(1, "the archer's attack only sizes the pierce, it isn't dealt itself");
        rowOfA.FinalRangedDamageDone.Should().Be(1);
        rowOfB.RangedDamageReceived.Should().Be(1);
    }

    /// <summary>A tower in each start area, away from the map's edges, faction B's units close to faction A's tower.</summary>
    private const string Towers = """
        .........
        .000.....
        .000.....
        .000.111.
        .....111.
        .....111.
        .........
        """;

    [Fact]
    public void G3_Melee_ShouldReachAUnitOnHighGround_OnlyWhereTheAttackerCouldClimb()
    {
        var session = Scenario([Tower, Fighter, Fighter])
            .WithOptions(new GameOptions(UseLineOfSight: false, AllowSameTeamCombat: true))
            .WithMap(Towers).Start();
        var peerA = session.Peer(A);
        var peerB = session.Peer(B);
        var fighters = peerA.Game.Entities.All.OfType<Unit>()
            .Where(unit => unit.Player.Equals(A) && unit.Blueprint.Id.Equals(Fighter)).ToList();
        var (onTower, climber) = (fighters[0], fighters[1]);

        // The first fighter stands on the tower's path, the high ground point a unit can step onto from the low ground
        var entry = ClimbOntoTheEntry(session, onTower);
        foreach (var peer in session.Peers)
            ((Unit)peer.Game.Entities.GetById(onTower.InstanceId)!).IsPointOnHighGround.Should().BeTrue();

        // An ally next to the path could climb it: it may attack the unit on it (same team combat is on)
        WalkNextTo(session, climber, entry, (unit, target) => peerA.Game.Combat.IsInRange(unit, target,
            AttackType.Melee), onTower).Should().BeTrue("an ally next to the path can reach it");

        // The path is closed for enemies: next to it, faction B's fighter can't reach the unit on it
        var enemy = peerB.Game.Entities.All.OfType<Unit>()
            .First(unit => unit.Player.Equals(B) && unit.Blueprint.Id.Equals(Fighter));
        var target = peerB.Game.Entities.GetById(onTower.InstanceId)!;
        WalkNextTo(session, enemy, entry, (_, _) => false, target);
        Distance(enemy.PrimaryPosition, entry.Position).Should().BeLessThan(1.5f, "the enemy got next to the path");
        peerB.Game.Combat.IsInRange(enemy, target, AttackType.Melee)
            .Should().BeFalse("the path is closed for enemies, so it can't climb to the unit");
    }

    [Fact]
    public void G3_ARangedUnitOnHighGround_ShouldNotTargetWhatIsRightBelowIt()
    {
        var session = Scenario([Tower, Archer])
            .WithOptions(new GameOptions(UseLineOfSight: false, AllowSameTeamCombat: true))
            .WithMap(Towers).Start();
        var peerA = session.Peer(A);
        var archer = Play.EntityOf<Unit>(peerA, A, Archer);
        var tower = Play.EntityOf<Structure>(peerA, A, Tower);
        ClimbOntoTheEntry(session, archer);

        archer.IsPointOnHighGround.Should().BeTrue();
        archer.GetEntitiesBelow(peerA.Game.Map!.Grid).Should().Contain(tower);
        peerA.Game.Combat.IsInRange(archer, tower, AttackType.Ranged)
            .Should().BeFalse("the tower is right below it (even with same team combat on)");
    }

    [Fact]
    public void G3_AnEntityBeingBuilt_ShouldBeAttackable()
    {
        var session = Scenario([Builder, Fighter]).WithMap("""
            00s11
            00..1
            """).Start();
        var peerA = session.Peer(A);
        var preview = peerA.LocalPlayer.BeginPlacement((Build)Play.Own(peerA, Builder).GetAbility(Construct)!, Mine);
        _ = preview.PlacementArea.FirstOrDefault(tile => preview.MoveTo(tile.Position));
        peerA.LocalPlayer.ConfirmPlacement(preview).IsValid.Should().BeTrue();
        Play.EndPlanningPhase(session);

        var peerB = session.Peer(B);
        var mine = peerB.Game.Entities.GetById(preview.Entity.InstanceId)!;
        mine.Lifecycle.State.Should().Be(EntityLifecycleState.Placed, "it is being built");
        var health = ((Actor)mine).Stats.Health!.CurrentAmount;
        var fighter = Play.EntityOf<Unit>(peerB, B, Fighter);
        Play.UntilInAction(session, fighter);
        if (peerB.Game.Combat.IsInRange(fighter, mine, AttackType.Melee) is false)
        {
            peerB.LocalPlayer.RequestMove(fighter, peerB.Game.Movement.GetMoveTargets(fighter)
                .MinBy(point => Distance(point.Position, mine.PrimaryPosition))!).IsValid.Should().BeTrue();
            session.Run();
        }

        peerB.LocalPlayer.RequestAttack(fighter, mine, AttackType.Melee).IsValid.Should().BeTrue();
        session.Run();

        foreach (var peer in session.Peers)
        {
            var hit = (Actor?)peer.Game.Entities.GetById(mine.InstanceId);
            (hit is null || hit.Stats.Health!.CurrentAmount < health).Should().BeTrue("the attack damaged it");
        }
    }

    /// <summary>
    /// The unit moves (over turns) onto its tower's path: a high ground point next to a low ground tile from which a
    /// unit of its team can step onto it.
    /// </summary>
    private static Point ClimbOntoTheEntry(LowAgeRunner.Session session, Unit unit)
    {
        var peer = session.Peer(unit.Player);
        for (var turn = 0; turn < 4; turn++)
        {
            Play.UntilInAction(session, unit);
            var targets = peer.Game.Movement.GetMoveTargets(unit);
            var entry = targets.FirstOrDefault(point => point.IsHighGround && IsEntry(peer, point, unit.Player));
            if (entry is not null && unit.PrimaryPosition.Equals(entry.Position) is false)
            {
                peer.LocalPlayer.RequestMove(unit, entry).IsValid.Should().BeTrue();
                session.Run();
                Play.EndTurnOf(session, unit);
                return entry;
            }

            var closer = targets.Where(point => point.IsHighGround is false)
                .MinBy(point => targets.Where(high => high.IsHighGround)
                    .Select(high => Distance(point.Position, high.Position)).DefaultIfEmpty(99).Min());
            if (closer is not null)
            {
                peer.LocalPlayer.RequestMove(unit, closer);
                session.Run();
            }

            Play.EndTurnOf(session, unit);
        }

        throw new InvalidOperationException("The unit didn't reach its tower's path.");
    }

    /// <summary>Whether a unit of the player could step onto the high ground point from a low ground tile next to it.</summary>
    private static bool IsEntry(LowAgeRunner.Peer peer, Point point, Player player)
    {
        var map = peer.Game.Map!;
        for (var x = -1; x <= 1; x++)
        for (var y = -1; y <= 1; y++)
        {
            var position = point.Position + new LowAgeCommon.Vector2Int(x, y);
            if ((x == 0 && y == 0) || map.Grid.GetTile(position, false) is not { Point: { } low } || low.IsHighGround)
                continue;
            if (map.Pathfinding.GetAvailablePoints(position, 1 + MovementRules.SearchIncrement, false,
                    MultipurposePathfinding.LowHighGroundConnector.Default, player.Team, 1)
                .Any(reachable => reachable.Id == point.Id))
                return true;
        }

        return false;
    }

    /// <summary>
    /// The unit walks (over turns) to a low ground tile next to the point, until the condition holds against the
    /// target; returns whether it ever held.
    /// </summary>
    private static bool WalkNextTo(LowAgeRunner.Session session, Unit unit, Point point, Func<Unit, LowAgeCore.Entity, bool> holds,
        LowAgeCore.Entity target)
    {
        var peer = session.Peer(unit.Player);
        for (var turn = 0; turn < 4; turn++)
        {
            Play.UntilInAction(session, unit);
            if (holds(unit, target))
                return true;
            if (Distance(unit.PrimaryPosition, point.Position) < 1.5f)
            {
                Play.EndTurnOf(session, unit);
                return false;
            }

            var next = peer.Game.Movement.GetMoveTargets(unit).Where(candidate => candidate.IsHighGround is false)
                .MinBy(candidate => Distance(candidate.Position, point.Position));
            if (next is not null)
            {
                peer.LocalPlayer.RequestMove(unit, next);
                session.Run();
            }

            if (holds(unit, target))
                return true;
            if (Distance(unit.PrimaryPosition, point.Position) < 1.5f)
            {
                Play.EndTurnOf(session, unit);
                return false;
            }

            Play.EndTurnOf(session, unit);
        }

        return false;
    }

    private static float Distance(LowAgeCommon.Vector2Int a, LowAgeCommon.Vector2Int b)
        => MathF.Sqrt(MathF.Pow(a.X - b.X, 2) + MathF.Pow(a.Y - b.Y, 2));

    private const string PairMap = """
        ............
        ...00...11..
        ...00...11..
        ............
        ............
        """;

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void G9_AnAttackOnEitherOfAPair_ShouldHurtBoth_TheOneHitFirst_EachAsHitItself_AsPreviewed_OnEveryPeer(
        bool onTheLeech)
    {
        var session = Scenario([Leech, Fighter], [Tusker, Fighter]).WithMap(PairMap).Start();
        var peerA = session.Peer(A);
        var (leech, tusker) = Seized(session);
        Play.EndTurnOf(session, Play.EntityOf<Unit>(peerA, A, Leech));

        var attacker = onTheLeech ? B : A;
        var peer = session.Peer(attacker);
        var fighter = Play.EntityOf<Unit>(peer, attacker, Fighter);
        var hit = (Unit)peer.Game.Entities.GetById(onTheLeech ? leech.InstanceId : tusker.InstanceId)!;
        var other = onTheLeech ? tusker : leech;
        Approach(session, fighter, hit);
        var preview = hit.Vitals.PreviewAttack(fighter, AttackType.Melee);
        preview.Select(each => each.Entity.InstanceId).Should().Equal([hit.InstanceId, other.InstanceId],
            "the one hit first, then the one sharing its damage");
        preview.Select(each => each.Damage).Should().Equal([4, 4], "3 melee and 1 from its venom, each as hit itself");
        var before = Healths(peerA, hit, other);
        peer.LocalPlayer.RequestAttack(fighter, hit, AttackType.Melee).Message.Should().BeNullOrEmpty();
        session.Run();

        foreach (var each in session.Peers)
        {
            Healths(each, hit, other).Should().Equal([before[0] - 4, before[1] - 4], "each hurt once, nothing back");
            Poisoned(each, hit).Should().BeTrue("the other on-hit effects stay on the one hit");
            Poisoned(each, other).Should().BeFalse();
        }
    }

    [Fact]
    public void G9_TheOneSharingTheDamage_ShouldStillBeHurt_WhenTheOneHitDiesOfIt_AndBeFreed()
    {
        var session = Scenario([Leech], [Tusker, Archer]).WithMap(PairMap).Start();
        var peerB = session.Peer(B);
        var (leech, tusker) = Seized(session);
        Play.EndTurnOf(session, Play.EntityOf<Unit>(session.Peer(A), A, Leech));

        var fighter = Play.EntityOf<Unit>(peerB, B, Archer);
        Play.UntilInAction(session, fighter);
        var outOfItsReach = peerB.Game.Movement.GetMoveTargets(fighter).Where(point =>
                MultipurposePathfinding.Follower.FootprintDistance(point.Position, 1, tusker.PrimaryPosition, 2) >= 2
                && Distance(point.Position, leech.PrimaryPosition) <= 3)
            .MinBy(point => Distance(point.Position, fighter.PrimaryPosition));
        outOfItsReach.Should().NotBeNull("the archer can stand out of the seized tusker's reach");
        peerB.LocalPlayer.RequestMove(fighter, outOfItsReach!).IsValid.Should().BeTrue();
        session.Run();
        Play.EndTurnOf(session, fighter);
        for (var turn = 0; turn < 8 && peerB.Game.Entities.GetById(leech.InstanceId) is not null; turn++)
        {
            Play.UntilInAction(session, fighter);
            if (peerB.Game.Combat.ValidateAttack(fighter, peerB.Game.Entities.GetById(leech.InstanceId)!,
                    AttackType.Ranged).IsValid is false)
            {
                var closer = peerB.Game.Movement.GetMoveTargets(fighter)
                    .MinBy(point => Distance(point.Position, leech.PrimaryPosition));
                peerB.LocalPlayer.RequestMove(fighter, closer!).IsValid.Should().BeTrue();
                session.Run();
                Play.EndTurnOf(session, fighter);
                continue;
            }

            var tuskerBefore = Healths(peerB, tusker)[0];
            var preview = ((Unit)peerB.Game.Entities.GetById(leech.InstanceId)!).Vitals.PreviewAttack(fighter, AttackType.Ranged);
            peerB.LocalPlayer.RequestAttack(fighter, peerB.Game.Entities.GetById(leech.InstanceId)!, AttackType.Ranged)
                .Message.Should().BeNullOrEmpty();
            session.Run();
            foreach (var peer in session.Peers)
                Healths(peer, tusker)[0].Should().Be(tuskerBefore - preview[1].Damage,
                    "the tusker is hurt by every hit on its leech, the last one too");
            Play.EndTurnOf(session, fighter);
        }

        foreach (var peer in session.Peers)
        {
            peer.Game.Entities.GetById(leech.InstanceId).Should().BeNull("the leech died of the hits");
            var freed = Play.EntityOf<Unit>(peer, B, Tusker);
            freed.Behaviours.Should().BeEmpty("the tether and its buff end with the leech");
            freed.HasModificationFlag(EntityModificationFlag.MovementDisabled).Should().BeFalse();
        }
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void G9_AnAreaReachingBothOfAPair_ShouldHurtEachOnce_AndOneFindingOnlyOne_ShouldHurtTheOtherThroughIt(
        bool enemiesOnly)
    {
        var session = Scenario([Leech, Bomber], [Tusker]).WithMap(PairMap).Start();
        var peerA = session.Peer(A);
        var (leech, tusker) = Seized(session);
        Play.EndTurnOf(session, Play.EntityOf<Unit>(peerA, A, Leech));

        var bomber = Play.EntityOf<Unit>(peerA, A, Bomber);
        Approach(session, bomber, Play.EntityOf<Unit>(peerA, A, Leech));
        var before = Healths(peerA, leech, tusker);
        peerA.LocalPlayer.UseInstant((Instant)bomber.GetAbility(enemiesOnly ? Scorch : Blast)!).IsValid.Should()
            .BeTrue();
        session.Run();
        Play.EndTurnOf(session, bomber);

        foreach (var peer in session.Peers)
            Healths(peer, leech, tusker).Should().Equal([before[0] - 3, before[1] - 3], enemiesOnly
                ? "the scorch finds only the tusker, the leech hurt through it"
                : "the blast finds both, each hurt once, nothing shared");
    }

    [Fact]
    public void G9_AnAreaOverALargerPreysOtherTiles_ShouldHurtTheLeechThroughIt()
    {
        var session = Scenario([Leech, Brute], [Tusker]).WithMap(PairMap).Start();
        var peerA = session.Peer(A);
        var (leech, tusker) = Seized(session);
        Play.EndTurnOf(session, Play.EntityOf<Unit>(peerA, A, Leech));

        var held = Play.EntityOf<Unit>(peerA, B, Tusker);
        var leechAt = Play.EntityOf<Unit>(peerA, A, Leech).PrimaryPosition;
        var far = held.OccupyingPositions.MaxBy(position => Distance(position, leechAt));
        var aimed = far + new LowAgeCommon.Vector2Int(Math.Sign(far.X - leechAt.X), Math.Sign(far.Y - leechAt.Y));
        var tile = peerA.Game.Map!.Grid.GetTile(aimed, false)!;
        var quake = (Target)Play.EntityOf<Unit>(peerA, A, Brute).GetAbility(Quake)!;
        var brute = Play.EntityOf<Unit>(peerA, A, Brute);
        for (var turn = 0; turn < 5; turn++)
        {
            Play.UntilInAction(session, brute);
            if (quake.IsWithinTargetArea(tile, null))
                break;

            var closer = peerA.Game.Movement.GetMoveTargets(brute).MinBy(point => Distance(point.Position, aimed));
            closer.Should().NotBeNull("the brute can get closer");
            peerA.LocalPlayer.RequestMove(brute, closer!).IsValid.Should().BeTrue();
            session.Run();
            Play.EndTurnOf(session, brute);
        }

        var before = Healths(peerA, leech, tusker);
        peerA.LocalPlayer.UseTarget(quake, tile, null).Message.Should().BeNullOrEmpty();
        session.Run();
        Play.EndTurnOf(session, brute);

        foreach (var peer in session.Peers)
            Healths(peer, leech, tusker).Should().Equal([before[0] - 3, before[1] - 3],
                "the quake finds only the tusker's far tile, the leech hurt through it");
    }

    /// <summary>A's leech seizes B's tusker; both as seen from A's peer.</summary>
    private static (Unit Leech, Unit Tusker) Seized(Session session)
    {
        var peerA = session.Peer(A);
        var leech = Play.EntityOf<Unit>(peerA, A, Leech);
        var tusker = Play.EntityOf<Unit>(peerA, B, Tusker);
        MovementAndVisionScenarios.SeizeBeside(session, leech, tusker);
        return (leech, tusker);
    }

    /// <summary>
    /// The unit, in its action, gets beside the entity (on a tile next to one of its tiles), over its next actions if
    /// need be; it ends in its action there.
    /// </summary>
    internal static void Approach(Session session, Unit unit, LowAgeCore.Entity entity)
    {
        var peer = session.Peer(unit.Player);
        for (var turn = 0; turn < 5; turn++)
        {
            Play.UntilInAction(session, unit);
            if (IsBeside(unit.PrimaryPosition))
                return;

            var targets = peer.Game.Movement.GetMoveTargets(unit).ToList();
            var beside = targets.Where(point => IsBeside(point.Position))
                .MinBy(point => Distance(point.Position, unit.PrimaryPosition));
            var next = beside ?? targets.MinBy(point => Distance(point.Position, entity.PrimaryPosition));
            next.Should().NotBeNull($"{unit} can get closer to {entity}");
            peer.LocalPlayer.RequestMove(unit, next!).IsValid.Should().BeTrue();
            session.Run();
            if (beside is not null)
                return;

            Play.EndTurnOf(session, unit);
        }

        IsBeside(unit.PrimaryPosition).Should().BeTrue($"{unit} got beside {entity}");

        bool IsBeside(LowAgeCommon.Vector2Int position) => MultipurposePathfinding.Follower.FootprintDistance(position,
            unit.Size.X, entity.PrimaryPosition, entity.Size.X) == 1;
    }

    #region A grenadier's shells (ammunition, one area hit with the attack, like the Mortar's Deadly Ammunition)

    /// <summary>Without initiative rolls, so the grenadier acts first in each action phase.</summary>
    private static ScenarioBuilder ShellScenario(IList<EntityId> a, IList<EntityId> b)
        => Scenario(a, b).WithOptions(new GameOptions(DeterministicInitiative: true, UseLineOfSight: false,
            ResearchEnabled: true));

    private static int Shells(Peer peer, Unit grenadier) => ((Unit)peer.Game.Entities.GetById(grenadier.InstanceId)!)
        .Behaviours.OfType<LowAgeCore.Ammunition>().Single().Amount;

    private static LowAgeCore.Entity SeenBy(Peer peer, LowAgeCore.Entity entity) => peer.Game.Entities.GetById(
        entity.InstanceId)!;

    /// <summary>The attacker's player requests the attack, with the attacker and the target as its own peer sees them.</summary>
    private static ValidationResult Attack(Session session, Actor attacker, LowAgeCore.Entity target,
        AttackType attackType)
    {
        var peer = session.Peer(attacker.Player);
        var result = peer.LocalPlayer.RequestAttack((Actor)SeenBy(peer, attacker), SeenBy(peer, target), attackType);
        session.Run();
        return result;
    }

    /// <summary>How many times each actor took damage from now on, on each peer.</summary>
    private static Dictionary<Peer, Dictionary<Guid, int>> HitsFrom(Session session)
    {
        var hits = session.Peers.ToDictionary(peer => peer, _ => new Dictionary<Guid, int>());
        foreach (var peer in session.Peers)
            peer.Game.Entities.FinalDamageDone += (to, _, _, _) =>
                hits[peer][to.InstanceId] = hits[peer].GetValueOrDefault(to.InstanceId) + 1;
        return hits;
    }

    [Fact]
    public void G10_EachShell_ShouldUseUpARangedAttack_AThirdRefused_TheMeleeStaying_OnEveryPeer()
    {
        var session = ShellScenario([Fighter], [Grenadier]).WithMap("""
            ..0..
            .....
            ..1..
            """).Start();
        var peerB = session.Peer(B);
        var grenadier = Play.EntityOf<Unit>(peerB, B, Grenadier);
        var fighter = Play.EntityOf<Unit>(peerB, A, Fighter);
        foreach (var peer in session.Peers)
            Shells(peer, grenadier).Should().Be(2, "it starts full");

        foreach (var left in new[] { 1, 0 })
        {
            Play.UntilInAction(session, grenadier);
            Attack(session, grenadier, fighter, AttackType.Ranged).IsValid.Should().BeTrue();
            foreach (var peer in session.Peers)
                Shells(peer, grenadier).Should().Be(left, "each ranged attack uses a shell");
            Play.EndTurnOf(session, grenadier);
        }

        Play.UntilInAction(session, grenadier);
        Attack(session, grenadier, fighter, AttackType.Ranged).Message.Should().Be("Out of ammunition.");
        foreach (var peer in session.Peers)
        {
            var seen = (Unit)SeenBy(peer, grenadier);
            seen.ActionEconomy.RangedAttackActions.Should().Be(0, "no ranged attack without a shell");
            seen.ActionEconomy.MeleeAttackActions.Should().Be(1, "its melee attack doesn't use shells");
            ((Unit)SeenBy(peer, fighter)).Stats.Health!.CurrentAmount.Should().Be(10 - 3 - 3, "two shells landed");
        }
    }

    /// <summary>
    /// Faction A's three units in a row at (2, 1) to (4, 1); faction B's grenadier and builder at (2, 2) and (4, 2), both
    /// next to (3, 1).
    /// </summary>
    private const string ShellField = """
        .......
        ..000..
        ..1.1..
        .......
        """;

    [Fact]
    public void G10_AShell_ShouldHurtItsTarget_AndEveryUnitNextToIt_OfAnyPlayer_EachOnceByItsArmour_AsPreviewed()
    {
        var session = ShellScenario([Hoplite, Fighter, Archer], [Grenadier, Builder]).WithMap(ShellField).Start();
        var peerB = session.Peer(B);
        var grenadier = Play.EntityOf<Unit>(peerB, B, Grenadier);
        var units = peerB.Game.Entities.All.OfType<Unit>().Where(unit => unit.Equals(grenadier) is false).ToList();
        var target = units.Single(unit => unit.PrimaryPosition.Equals(new LowAgeCommon.Vector2Int(3, 1)));
        var hurt = units.Where(unit => Math.Max(Math.Abs(unit.PrimaryPosition.X - 3),
            Math.Abs(unit.PrimaryPosition.Y - 1)) <= 1).ToList();
        hurt.Should().HaveCount(4, "the target, the two next to it and the grenadier's own builder");

        Play.UntilInAction(session, grenadier);
        var preview = target.Vitals.PreviewAttack(grenadier, AttackType.Ranged)
            .ToDictionary(entry => entry.Entity.InstanceId, entry => entry.Damage);
        var health = hurt.ToDictionary(unit => unit.InstanceId, unit => unit.Stats.Health!.CurrentAmount);
        var hits = HitsFrom(session);
        Attack(session, grenadier, target, AttackType.Ranged).IsValid.Should().BeTrue();

        preview.Keys.Should().BeEquivalentTo(hurt.Select(unit => unit.InstanceId), "the preview lists every unit it hurts");
        foreach (var peer in session.Peers)
        foreach (var unit in hurt)
        {
            var expected = Math.Max(3 - (unit.Stats.RangedArmour?.MaxAmount ?? 0), 1);
            ((Unit)SeenBy(peer, unit)).Stats.Health!.CurrentAmount.Should().Be(health[unit.InstanceId] - expected,
                $"{unit.Blueprint.Id} takes the grenadier's ranged damage by its own ranged armour");
            preview[unit.InstanceId].Should().Be((int)expected, "as previewed");
            hits[peer].GetValueOrDefault(unit.InstanceId).Should().Be(1, "each unit is hurt once");
        }
    }

    [Fact]
    public void G10_AShell_ShouldHurtA2X2Target_AndAHaulerAndItsCartNextToIt_OnceEach()
    {
        var session = ShellScenario([Tusker, Hauler], [Grenadier]).WithMap("""
            ........
            ..00....
            ..000...
            ........
            ...1....
            """).Start();
        var peerB = session.Peer(B);
        var grenadier = Play.EntityOf<Unit>(peerB, B, Grenadier);
        var tusker = Play.EntityOf<Unit>(peerB, A, Tusker);
        var hauler = Play.EntityOf<Unit>(peerB, A, Hauler);
        var cart = CartOf(peerB, A);
        MultipurposePathfinding.Follower.FootprintDistance(hauler.PrimaryPosition, 1, tusker.PrimaryPosition, 2)
            .Should().Be(1, "the hauler stands next to the target");
        MultipurposePathfinding.Follower.FootprintDistance(cart.PrimaryPosition, 1, tusker.PrimaryPosition, 2)
            .Should().BeLessThanOrEqualTo(1, "its cart too, in the shell's area");

        Play.UntilInAction(session, grenadier);
        var hits = HitsFrom(session);
        var preview = tusker.Vitals.PreviewAttack(grenadier, AttackType.Ranged);
        Attack(session, grenadier, tusker, AttackType.Ranged).IsValid.Should().BeTrue();

        foreach (var peer in session.Peers)
        {
            hits[peer].GetValueOrDefault(tusker.InstanceId).Should().Be(1, "the target is hurt once, whatever its size");
            hits[peer].GetValueOrDefault(hauler.InstanceId).Should().Be(1,
                "the hauler and its cart, both in the area, are hurt once between them");
        }

        preview.Count(entry => entry.Entity.Equals(tusker)).Should().Be(1);
    }

    [Fact]
    public void G10_AShellsHitOnAMarkedUnit_ShouldConsumeTheMark_ItsSplashShouldNot()
    {
        var session = ShellScenario([Fighter, Builder], [Grenadier, Spotter, Spotter]).WithMap("""
            .......
            ..00...
            .......
            ..111..
            """).Start();
        var peerB = session.Peer(B);
        var grenadier = Play.EntityOf<Unit>(peerB, B, Grenadier);
        var spotters = peerB.Game.Entities.All.OfType<Unit>()
            .Where(unit => unit.Player.Equals(B) && unit.Blueprint.Id.Equals(Spotter)).ToList();
        var fighter = Play.EntityOf<Unit>(peerB, A, Fighter);
        var builder = Play.EntityOf<Unit>(peerB, A, Builder);
        foreach (var (spotter, marked) in new[] { (spotters[0], fighter), (spotters[1], builder) })
        {
            Play.UntilInAction(session, spotter);
            Attack(session, spotter, marked, AttackType.Ranged).IsValid.Should().BeTrue();
            Play.EndTurnOf(session, spotter);
        }

        Play.UntilInAction(session, grenadier);
        Attack(session, grenadier, fighter, AttackType.Ranged).IsValid.Should().BeTrue();
        foreach (var peer in session.Peers)
        {
            SeenBy(peer, fighter).Behaviours.Should().NotContain(behaviour => behaviour.Blueprint.Id.Equals(Spotted),
                "the shell's attack was aimed at it");
            SeenBy(peer, builder).Behaviours.Should().Contain(behaviour => behaviour.Blueprint.Id.Equals(Spotted),
                "the splash is no attack on it");
        }
    }

    [Fact]
    public void G10_AContinuedGame_ShouldKeepTheShellsLeft()
    {
        var session = ShellScenario([Fighter], [Grenadier]).WithMap("..0..\n.....\n..1..").Start();
        var peerB = session.Peer(B);
        Play.UntilInAction(session, Play.EntityOf<Unit>(peerB, B, Grenadier));
        Attack(session, Play.EntityOf<Unit>(peerB, B, Grenadier), Play.EntityOf<Unit>(peerB, A, Fighter),
            AttackType.Ranged).IsValid.Should().BeTrue();
        var save = LowAgeCore.Save.Of(peerB.Game, SaveReplay.Serializer.Serialize, "test", DateTimeOffset.UtcNow);

        var continued = ShellScenario([Fighter], [Grenadier]).WithMap("..0..\n.....\n..1..").Continuing(save).Start();
        var grenadier = Play.EntityOf<Unit>(continued.Peer(B), B, Grenadier);
        foreach (var peer in continued.Peers)
            Shells(peer, grenadier).Should().Be(1, "one shell left in the continued game too");

        Play.EndTurnOf(continued, grenadier);
        Play.UntilInAction(continued, grenadier);
        Attack(continued, grenadier, Play.EntityOf<Unit>(continued.Peer(B), A, Fighter), AttackType.Ranged)
            .IsValid.Should().BeTrue();
        foreach (var peer in continued.Peers)
            Shells(peer, grenadier).Should().Be(0);
    }

    /// <summary>
    /// Faction B's core at the top and its grenadier at (3, 5), two tiles from faction A's three hoplites in a row at
    /// (2, 3) to (4, 3).
    /// </summary>
    private const string PiercingField = """
        1111.....
        1111.....
        .........
        ..000....
        .........
        ...1.....
        """;

    /// <summary>The grenadier's ranged damage against the unit's ranged armour.</summary>
    private static int ByArmour(Unit unit) => Math.Max(3 - (unit.Stats.RangedArmour?.MaxAmount ?? 0), 1);

    private static bool Pierces(Peer peer, Unit grenadier) => ((Unit)SeenBy(peer, grenadier)).Behaviours
        .Any(behaviour => behaviour.Blueprint.Id.Equals(ShrapnelBuff));

    [Fact]
    public void G11_ResearchedWhileTheGrenadierLives_ItsShellsTarget_ShouldTakeTheAttackWithoutItsRangedArmour_TheUnitsNextToItWithTheirs_AsPreviewed()
    {
        var session = ShellScenario([Hoplite, Hoplite, Hoplite], [GameplayTestBlueprint.Core, Grenadier])
            .WithMap(PiercingField).Start();
        var peerB = session.Peer(B);
        var grenadier = Play.EntityOf<Unit>(peerB, B, Grenadier);
        var hoplites = peerB.Game.Entities.All.OfType<Unit>().Where(unit => unit.Player.Equals(A)).ToList();
        var target = hoplites.Single(unit => unit.PrimaryPosition.Equals(new LowAgeCommon.Vector2Int(3, 3)));
        target.Stats.RangedArmour!.MaxAmount.Should().BeGreaterThan(0);
        foreach (var peer in session.Peers)
            Pierces(peer, grenadier).Should().BeFalse("without the research");
        target.Vitals.PreviewAttack(grenadier, AttackType.Ranged).Single(entry => entry.Entity.Equals(target)).Damage
            .Should().Be(ByArmour(target), "without the research its armour applies");

        MovementAndVisionScenarios.GainResearch(session, B, Piercing);
        foreach (var peer in session.Peers)
        {
            Pierces(peer, grenadier).Should().BeTrue("born before the research, it got the passive's buff when it came");
            ((Unit)SeenBy(peer, grenadier)).Stats.RangedAttack!.IgnoresArmour.Should().BeTrue();
        }

        Play.UntilInAction(session, grenadier);
        var preview = target.Vitals.PreviewAttack(grenadier, AttackType.Ranged)
            .ToDictionary(entry => entry.Entity.InstanceId, entry => entry.Damage);
        var health = hoplites.ToDictionary(unit => unit.InstanceId, unit => unit.Stats.Health!.CurrentAmount);
        Attack(session, grenadier, target, AttackType.Ranged).IsValid.Should().BeTrue();

        foreach (var peer in session.Peers)
        foreach (var hoplite in hoplites)
        {
            var expected = hoplite.Equals(target) ? 3 : ByArmour(hoplite);
            ((Unit)SeenBy(peer, hoplite)).Stats.Health!.CurrentAmount.Should().Be(health[hoplite.InstanceId] - expected,
                hoplite.Equals(target)
                    ? "the attack ignores its target's ranged armour"
                    : "the splash keeps each unit's own ranged armour");
            preview[hoplite.InstanceId].Should().Be(expected, "as previewed");
        }
    }

    [Fact]
    public void G11_AContinuedGame_ShouldKeepTheArmourPiercingAttack()
    {
        var session = ShellScenario([Hoplite, Hoplite, Hoplite], [GameplayTestBlueprint.Core, Grenadier])
            .WithMap(PiercingField).Start();
        MovementAndVisionScenarios.GainResearch(session, B, Piercing);
        var save = LowAgeCore.Save.Of(session.Peer(B).Game, SaveReplay.Serializer.Serialize, "test",
            DateTimeOffset.UtcNow);

        var continued = ShellScenario([Hoplite, Hoplite, Hoplite], [GameplayTestBlueprint.Core, Grenadier])
            .WithMap(PiercingField).Continuing(save).Start();
        var peerB = continued.Peer(B);
        var grenadier = Play.EntityOf<Unit>(peerB, B, Grenadier);
        var target = peerB.Game.Entities.All.OfType<Unit>()
            .Single(unit => unit.PrimaryPosition.Equals(new LowAgeCommon.Vector2Int(3, 3)));
        var health = target.Stats.Health!.CurrentAmount;
        Play.UntilInAction(continued, grenadier);
        Attack(continued, grenadier, target, AttackType.Ranged).IsValid.Should().BeTrue();

        foreach (var peer in continued.Peers)
        {
            Pierces(peer, grenadier).Should().BeTrue();
            ((Unit)SeenBy(peer, target)).Stats.Health!.CurrentAmount.Should().Be(health - 3,
                "its attack still ignores the ranged armour");
        }
    }

    #endregion

    #region A grasp whose attacker dies on its way onto its prey (the Parasite onto Pyre's flames)

    /// <summary>
    /// Faction A's leech and hauler, faction B's tusker. After the first action phase's moves, as they act in it (the
    /// leech first, then the hauler, then the tusker), the leech stands beside the tusker in its next action, with 2
    /// health, the tusker on two embers the hauler's cart left (one where the leech would come onto it) and hurt by them:
    /// <code>
    ///   0123456
    /// 0 .......
    /// 1 .......
    /// 2 .e.....    e ember, c cart, h hauler
    /// 3 .LTTch.    L the leech (it came over the ember at (1, 2)), T the tusker, on embers at (2, 3) and (3, 3)
    /// 4 ..TT...
    /// </code>
    /// </summary>
    internal static (Session Session, Unit Leech, Unit Tusker) LeechBesideATuskerOnEmbers()
    {
        var session = Scenario([Leech, Hauler], [Tusker]).WithMap("""
            ............
            .00.........
            .00.........
            ............
            ...11.......
            ...11.......
            ............
            """).Start();
        var peerA = session.Peer(A);
        var hauler = Play.EntityOf<Unit>(peerA, A, Hauler);
        Play.UntilInAction(session, hauler);
        foreach (var step in new[] { (2, 3), (3, 3), (4, 3), (5, 3) })
            MovementAndVisionScenarios.Move(session, hauler, new LowAgeCommon.Vector2Int(step.Item1, step.Item2))
                .IsValid.Should().BeTrue($"the hauler steps to {step}");

        var tusker = Play.EntityOf<Unit>(session.Peer(B), B, Tusker);
        Play.UntilInAction(session, tusker);
        MovementAndVisionScenarios.Move(session, tusker, new LowAgeCommon.Vector2Int(2, 3)).IsValid.Should().BeTrue();

        var leech = Play.EntityOf<Unit>(peerA, A, Leech);
        Play.UntilInAction(session, leech);
        MovementAndVisionScenarios.Move(session, leech, new LowAgeCommon.Vector2Int(1, 3)).IsValid.Should().BeTrue();
        foreach (var peer in session.Peers)
        {
            ((Unit)SeenBy(peer, leech)).Stats.Health!.Apply(Change.SetCurrent, 2);
            peer.Game.Entities.All.OfType<LowAgeCore.Doodad>().Where(doodad => doodad.Blueprint.Id.Equals(Ember))
                .Select(doodad => doodad.PrimaryPosition).Should().Contain(new LowAgeCommon.Vector2Int(2, 3));
        }

        var seizing = peerA.Game.Content.Behaviours.OfType<Data.Tether>().Single(tether => tether.Id.Equals(LeechTether));
        peerA.Game.Movement.Joining(seizing, Play.EntityOf<Unit>(peerA, B, Tusker), leech).To!.Position.Should()
            .Be(new LowAgeCommon.Vector2Int(2, 3), "the leech would come onto the tusker's ember tile");
        return (session, leech, tusker);
    }

    [Fact]
    public void G12_ALeechKilledOnItsWayOntoItsPrey_ShouldNeitherHurtNorHoldIt_ThePreyFree()
    {
        var (session, leech, tusker) = LeechBesideATuskerOnEmbers();
        var healthBefore = Healths(session.Peer(B), tusker)[0];

        Attack(session, leech, tusker, AttackType.Melee).IsValid.Should().BeTrue();

        foreach (var peer in session.Peers)
        {
            peer.Game.Entities.GetById(leech.InstanceId).Should().BeNull("the ember it came onto killed it");
            var prey = (Unit)SeenBy(peer, tusker);
            prey.Stats.Health!.CurrentAmount.Should().Be(healthBefore,
                "an attacker destroyed before its attack applies (here by its own on-hit effects) deals nothing");
            prey.Behaviours.Should().NotContain(behaviour => behaviour.Blueprint.Id.Equals(LeechTether)
                                                             || behaviour.Blueprint.Id.Equals(Latched),
                "what holds it ends with the leech, even dead before it took hold");
            prey.ActionEconomy.MovementDisabled.Should().BeFalse();
            prey.HasModificationFlag(EntityModificationFlag.MustExecuteAttack).Should().BeFalse();
        }

        var peerB = session.Peer(B);
        var free = (Unit)SeenBy(peerB, tusker);
        Play.UntilInAction(session, free);
        peerB.Game.Movement.GetMoveTargets(free).Select(point => point.Position).Should()
            .Contain(position => position != free.PrimaryPosition, "it moves again");
    }

    #endregion

    private static float[] Healths(Peer peer, params Unit[] units) => units
        .Select(unit => ((Unit)peer.Game.Entities.GetById(unit.InstanceId)!).Stats.Health!.CurrentAmount).ToArray();

    private static bool Poisoned(Peer peer, Unit unit) => peer.Game.Entities.GetById(unit.InstanceId)!.Behaviours
        .Any(behaviour => behaviour.Blueprint.Id.Equals(Poison));

    /// <summary>A's crusher close to B's units, whose starting place holds all of them side by side.</summary>
    internal const string WardenField = """
        ............
        .0......111.
        .0......111.
        ........111.
        ........111.
        ............
        """;

    internal static List<Unit> Wardens(Peer peer) => peer.Game.Entities.All.OfType<Unit>()
        .Where(unit => unit.Blueprint.Id.Equals(Warden))
        .OrderBy(unit => unit.InstanceId)
        .ToList();

    [Theory]
    [InlineData(1)]
    [InlineData(2)]
    public void G13_AHitOnAUnitUnderWardens_ShouldBeHalvedOnce_EachWardenTakingHalfOfIt_AsPreviewed_OnEveryPeer(
        int wardens)
    {
        var session = Scenario([Crusher], [Fighter, .. Enumerable.Repeat(Warden, wardens)]).WithMap(WardenField).Start();
        var peerA = session.Peer(A);
        var crusher = Play.EntityOf<Unit>(peerA, A, Crusher);
        var fighter = Play.EntityOf<Unit>(peerA, B, Fighter);
        Approach(session, crusher, fighter);

        var expected = Wardens(peerA).Select(warden => (warden.InstanceId, 5)).Prepend((fighter.InstanceId, 4)).ToList();
        fighter.Vitals.PreviewAttack(crusher, AttackType.Melee).Select(entry => (entry.Entity.InstanceId, entry.Damage))
            .Should().BeEquivalentTo(expected);
        peerA.LocalPlayer.RequestAttack(crusher, fighter, AttackType.Melee).Message.Should().BeNullOrEmpty();
        session.Run();

        foreach (var peer in session.Peers)
        {
            LostOf(peer, fighter).Should().Be(4);
            Wardens(peer).Select(warden => LostOf(peer, warden)).Should().OnlyContain(lost => lost == 5)
                .And.HaveCount(wardens);
        }
    }

    [Fact]
    public void G13_AWardenHitUnderAnother_ShouldShareToo_AndARangedShareShouldMeetItsArmour()
    {
        var session = Scenario([Crusher], [Warden, Warden]).WithMap(WardenField).Start();
        var peerA = session.Peer(A);
        var crusher = Play.EntityOf<Unit>(peerA, A, Crusher);
        var (hit, other) = (Wardens(peerA)[0], Wardens(peerA)[1]);
        Approach(session, crusher, hit);
        Play.EndTurnOf(session, crusher);
        Play.UntilInAction(session, crusher);

        hit.Vitals.PreviewAttack(crusher, AttackType.Ranged).Select(entry => (entry.Entity.InstanceId, entry.Damage))
            .Should().Equal((hit.InstanceId, 2 - 1), (other.InstanceId, 3 - 1));
        peerA.LocalPlayer.RequestAttack(crusher, hit, AttackType.Ranged).Message.Should().BeNullOrEmpty();
        session.Run();
        Play.EndTurnOf(session, crusher);
        Play.UntilInAction(session, crusher);
        peerA.LocalPlayer.RequestAttack(crusher, hit, AttackType.Melee).Message.Should().BeNullOrEmpty();
        session.Run();

        foreach (var peer in session.Peers)
        {
            LostOf(peer, hit).Should().Be(1 + 4);
            LostOf(peer, other).Should().Be(2 + 5, "never shared back on");
        }
    }

    [Fact]
    public void G13_AWarden_ShouldFallByTheSharesItTakes_AndTheNextHitShouldBeWhole_InAContinuedGameToo()
    {
        ScenarioBuilder Field() => Scenario([Crusher], [Hauler, Warden]).WithMap(WardenField);
        var session = Field().Start();
        var peerA = session.Peer(A);
        var crusher = Play.EntityOf<Unit>(peerA, A, Crusher);
        var hauler = Play.EntityOf<Unit>(peerA, B, Hauler);
        var warden = Wardens(peerA).Single();
        Approach(session, crusher, warden);
        for (var turn = 0; turn < 3; turn++)
        {
            Approach(session, crusher, warden);
            peerA.LocalPlayer.RequestAttack(crusher, warden, AttackType.Melee).Message.Should().BeNullOrEmpty();
            session.Run();
            Play.EndTurnOf(session, crusher);
        }

        LostOf(peerA, warden).Should().Be(27);
        Play.UntilInAction(session, crusher);
        var save = LowAgeCore.Save.Of(peerA.Game, SaveReplay.Serializer.Serialize, "test", DateTimeOffset.UtcNow);
        foreach (var going in new[] { session, Field().Continuing(save).Start() })
        {
            var peer = going.Peer(A);
            var (attacker, target) = (Play.EntityOf<Unit>(peer, A, Crusher), Play.EntityOf<Unit>(peer, B, Hauler));
            target.Vitals.PreviewAttack(attacker, AttackType.Ranged)
                .Select(entry => (entry.Entity.Blueprint.Id, entry.IsLethal)).Should().Contain((Warden, false));
            Approach(going, attacker, target);
            target.Vitals.PreviewAttack(attacker, AttackType.Melee)
                .Select(entry => (entry.Entity.Blueprint.Id, entry.IsLethal)).Should().Contain((Warden, true));
            peer.LocalPlayer.RequestAttack(attacker, target, AttackType.Melee).Message.Should().BeNullOrEmpty();
            going.Run();
            foreach (var each in going.Peers)
            {
                Wardens(each).Should().BeEmpty("its share was its last");
                each.Game.Entities.All.OfType<Unit>().Where(unit => unit.Player.Equals(B))
                    .SelectMany(unit => unit.Behaviours.OfType<LowAgeCore.InterceptDamage>()).Should().BeEmpty();
            }
        }

        hauler.Lifecycle.IsBeingDestroyed.Should().BeFalse();
    }

    private static int LostOf(Peer peer, Unit unit)
    {
        var health = ((Unit)peer.Game.Entities.GetById(unit.InstanceId)!).Stats.Health!;
        return (int)(health.MaxAmount - health.CurrentAmount);
    }
}
