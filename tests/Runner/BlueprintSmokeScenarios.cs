using FluentAssertions;
using LowAgeCommon;
using LowAgeTests.Core;
using static LowAgeTests.Runner.GameplayTestBlueprint;

namespace LowAgeTests.Runner;

using Actor = LowAgeCore.Actor;
using Build = LowAgeCore.Build;
using Instant = LowAgeCore.Instant;
using Structure = LowAgeCore.Structure;
using Target = LowAgeCore.Target;

/// <summary>
/// One smoke scenario per concept group of the gameplay test blueprint (factions and resources, entities, abilities,
/// behaviours): the concepts work in a whole game on every peer. The detailed scenarios per catalogue item come with the
/// scenario packs (milestone 4 of the headless runner plan).
/// </summary>
public class BlueprintSmokeScenarios
{
    /// <summary>Faction A starts top left, faction B bottom right, close enough to see each other.</summary>
    private const string CloseQuarters = """
        000....
        000....
        000....
        .......
        ....111
        ....111
        ....111
        """;

    /// <summary>A small map for two small armies, within each other's vision and ability ranges.</summary>
    private const string Skirmish = """
        00...
        00...
        .....
        ...11
        ...11
        """;

    private static Player A => CoreTestData.Revelators;
    private static Player B => CoreTestData.Uee;

    [Fact]
    public void FactionsAndResources_StartWithTheirEntitiesAndBonuses_AndLosingTheKeyStructureLosesTheGame()
    {
        var session = Scenario().WithMap(CloseQuarters).Start();
        var peerA = session.Peer(A);

        foreach (var peer in session.Peers)
        {
            Stockpile(peer, A, Material).Should().Be(17);
            Stockpile(peer, B, Material).Should().Be(17);
            Stockpile(peer, A, Storage).Should().Be(20, "the leader's stash");
            Stockpile(peer, A, Weapons).Should().Be(4, "the starting bonus, stored in the stash");
        }

        var smite = (Target)Play.Own(peerA, Fighter).GetAbility(Smite)!;
        var core = Play.EntityOf<Structure>(peerA, B, GameplayTestBlueprint.Core);
        peerA.LocalPlayer.UseTarget(smite, null, core).IsValid.Should().BeTrue();
        Play.EndPlanningPhase(session);

        foreach (var peer in session.Peers)
        {
            peer.Game.Defeat.IsDefeated(B).Should().BeTrue("faction B's core was destroyed");
            peer.Game.Defeat.IsGameOver.Should().BeTrue();
            peer.Game.Entities.All.Where(entity => entity.Player.Equals(B)).Should().BeEmpty();
            peer.Game.Entities.All.Where(entity => entity.Player.Equals(A)).Should().HaveCount(3);
        }
    }

    [Fact]
    public void Entities_ABuilderBuildsAnIncomeStructureOnAMaterialTile_ThatCompletesAndProduces()
    {
        var session = Scenario([Leader, Builder]).WithMap("""
            s.s.....
            .00.....
            s.s.....
            ........
            ........
            ........
            .....11.
            ........
            """).Start();
        var peerA = session.Peer(A);
        var construct = (Build)Play.Own(peerA, Builder).GetAbility(Construct)!;

        var preview = peerA.LocalPlayer.BeginPlacement(construct, Mine);
        var materialTiles = preview.PlacementArea.Where(tile => tile.Blueprint.Id.Equals(TileId.Scraps)).ToList();
        var grassTile = preview.PlacementArea.First(tile => tile.Blueprint.Id.Equals(TileId.Grass)
                                                            && tile.GetOccupants().Any() is false);
        materialTiles.Should().NotBeEmpty();
        preview.MoveTo(grassTile.Position).Should().BeFalse("a mine is built on a material tile");
        preview.MoveTo(materialTiles[0].Position).Should().BeTrue();
        peerA.LocalPlayer.ConfirmPlacement(preview).IsValid.Should().BeTrue();

        for (var turn = 0; turn < 6 && Mines(peerA).Any(mine => mine.Lifecycle.IsCompleted) is false; turn++)
            Play.Turn(session);

        foreach (var peer in session.Peers)
            Mines(peer).Should().ContainSingle().Which.Lifecycle.IsCompleted.Should().BeTrue();

        var weapons = Stockpile(peerA, A, Weapons);
        Play.Turn(session);
        foreach (var peer in session.Peers)
            Stockpile(peer, A, Weapons).Should().BeGreaterThan(weapons, "the mine produces weapons each turn");
    }

    [Fact]
    public void Abilities_ASelfBuffWithACooldown_AndSilencingAnEnemy()
    {
        var session = Scenario([Fighter, Leader]).WithMap(Skirmish).Start();
        var peerA = session.Peer(A);
        var peerB = session.Peer(B);
        var rally = (Instant)Play.Own(peerA, Fighter).GetAbility(Rally)!;
        var hex = (Target)Play.Own(peerB, Leader).GetAbility(Hex)!;
        peerA.LocalPlayer.UseInstant(rally).IsValid.Should().BeTrue();
        peerB.LocalPlayer.UseTarget(hex, null, Play.EntityOf<Actor>(peerB, A, Leader)).IsValid.Should().BeTrue();

        Play.EndPlanningPhase(session);

        foreach (var peer in session.Peers)
        {
            var fighter = Play.EntityOf<Actor>(peer, A, Fighter);
            fighter.Stats.MeleeAttack!.MaxAmount.Should().Be(5, "rallied: 3 + 2");
            fighter.GetAbility(Rally)!.Cooldown.HasCompleted().Should().BeFalse();
            var leader = Play.EntityOf<Actor>(peer, A, Leader);
            leader.AbilitiesDisabled.Should().BeTrue("hexed");
            leader.Abilities.Where(ability => ability is not LowAgeCore.Passive)
                .Should().OnlyContain(ability => ability.Disabled);
        }
    }

    [Fact]
    public void Behaviours_DamageInterception_AndATriggeredSpreadingDebuff()
    {
        var session = Scenario([Brute, Leader]).WithMap(Skirmish).Start();
        var peerA = session.Peer(A);
        var peerB = session.Peer(B);
        var brace = (Instant)Play.Own(peerA, Brute).GetAbility(Brace)!;
        var plague = (Target)Play.Own(peerB, Leader).GetAbility(Plague)!;
        peerA.LocalPlayer.UseInstant(brace).IsValid.Should().BeTrue();
        peerB.LocalPlayer.UseTarget(plague, null, Play.EntityOf<Actor>(peerB, A, Leader)).IsValid.Should().BeTrue();

        Play.EndPlanningPhase(session); // the action phase starts: the plague triggers

        foreach (var peer in session.Peers)
        {
            var brute = Play.EntityOf<Actor>(peer, A, Brute);
            brute.Behaviours.OfType<LowAgeCore.InterceptDamage>().Should().ContainSingle()
                .Which.InterceptionsLeft.Should().Be(2);
            var leader = Play.EntityOf<Actor>(peer, A, Leader);
            leader.Behaviours.Select(behaviour => behaviour.Blueprint.Id).Should().Contain(Plagued);
            leader.Stats.Health!.CurrentAmount.Should().Be(14, "the plague dealt 1 at the action phase's start");
        }
    }

    private static int Stockpile(LowAgeRunner.Peer peer, Player player, ResourceId resource)
        => peer.Game.Resources.GetCurrentPlayerStockpile(player)
            .Where(payment => payment.Resource.Equals(resource))
            .Sum(payment => payment.Amount);

    private static IEnumerable<Structure> Mines(LowAgeRunner.Peer peer) => peer.Game.Entities.All
        .OfType<Structure>()
        .Where(structure => structure.Blueprint.Id.Equals(Mine));
}
