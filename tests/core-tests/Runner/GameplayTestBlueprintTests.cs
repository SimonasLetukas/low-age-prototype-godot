using System.Collections;
using FluentAssertions;
using LowAgeCommon;
using LowAgeTests.Core;

namespace LowAgeTests.Runner;

using Game = LowAgeCore.Game;
using Actor = LowAgeCore.Actor;

/// <summary>
/// The gameplay test blueprint is consistent: every id it refers to exists, every definition creates its core object
/// for both factions, and a game with the default factions starts on the standard map.
/// </summary>
public class GameplayTestBlueprintTests
{
    private static readonly Blueprint Content = GameplayTestBlueprint.Content();

    [Fact]
    public void EveryReferencedId_ShouldExist()
    {
        var defined = new HashSet<Id>(Content.Abilities.Select(x => (Id)x.Id)
            .Concat(Content.Behaviours.Select(x => x.Id))
            .Concat(Content.Effects.Select(x => x.Id))
            .Concat(Content.Entities.Units.Select(x => x.Id))
            .Concat(Content.Entities.Structures.Select(x => x.Id))
            .Concat(Content.Entities.Doodads.Select(x => x.Id))
            .Concat(Content.Researches.Select(x => x.Id))
            .Concat(Content.Resources.Select(x => x.Id))
            .Concat(Content.Tiles.Select(x => x.Id))
            .Concat(Content.Masks.Select(x => x.Id))
            .Concat(Content.Factions.Select(x => x.Id))
            .Concat(Content.Factions.SelectMany(x => x.StartingSetups).Select(x => x.Id)));

        var definitions = Content.Abilities.Cast<object>().Concat(Content.Behaviours).Concat(Content.Effects)
            .Concat(Content.Entities.Units).Concat(Content.Entities.Structures).Concat(Content.Entities.Doodads)
            .Concat(Content.Resources)
            .Concat(Content.Factions);
        var missing = definitions
            .SelectMany(definition => References(definition).Select(id => $"{id} (in {DefinitionId(definition)})"))
            .Where(reference => defined.Contains(ReferencedId(reference)) is false)
            .ToList();

        missing.Should().BeEmpty();
        return;

        Id ReferencedId(string reference) => _references[reference];
    }

    [Fact]
    public void EveryAttackOverride_ShouldBeTheOnlyOneForAnAttackItsActorHas()
        => LowAgeCore.ContentChecks.AttackOverrideProblems(Content).Should().BeEmpty();

    [Fact]
    public void AnAttacksReach_ShouldBeUsedOnlyWhereItCanBe()
        => LowAgeCore.ContentChecks.AttackReachProblems(Content).Should().BeEmpty();

    [Fact]
    public void EveryCounter_ShouldBeCountedAsItCanBe()
        => LowAgeCore.ContentChecks.CounterProblems(Content).Should().BeEmpty();

    [Fact]
    public void EveryEntityNamed_ShouldBeOneOfItsChain()
        => LowAgeCore.ContentChecks.NamedEntityProblems(Content).Should().BeEmpty();

    [Fact]
    public void EveryDoodadWithABuffNeedingStats_ShouldCopyThem()
        => LowAgeCore.ContentChecks.DoodadStatsProblems(Content).Should().BeEmpty();

    [Fact]
    public void EveryCreationAndResearchGiven_ShouldBeOneTheRulesPlay()
        => LowAgeCore.ContentChecks.CreationProblems(Content).Should().BeEmpty();

    [Fact]
    public void EveryInterceptionSharingDamage_ShouldBeOneTheRulesPlay()
        => LowAgeCore.ContentChecks.InterceptionProblems(Content).Should().BeEmpty();

    [Fact]
    public void WhatEveryLastingAreaDoes_ShouldBeASearchTheRulesPlay()
        => LowAgeCore.ContentChecks.LastingAreaProblems(Content).Should().BeEmpty();

    [Fact]
    public void NoBehaviour_ShouldApplyItselfAsItStarts()
        => LowAgeCore.ContentChecks.EndlessStarts(Content).Should().BeEmpty();

    [Fact]
    public void EverySecondAim_ShouldBeOneTheRulesPlay()
        => LowAgeCore.ContentChecks.SecondAimProblems(Content).Should().BeEmpty();

    [Fact]
    public void EveryDoodadThatCanBeAttacked_ShouldHaveWhomThatHurts()
        => LowAgeCore.ContentChecks.AttackableDoodadProblems(Content).Should().BeEmpty();

    [Fact]
    public void EveryMask_ShouldBeOneTheRulesPlay_CreatedBySomeProvider()
        => LowAgeCore.ContentChecks.MaskProblems(Content).Should().BeEmpty();

    [Fact]
    public void EveryDurationModification_ShouldChangeADurationThatCountsDown()
        => LowAgeCore.ContentChecks.DurationModificationProblems(Content).Should().BeEmpty();

    [Fact]
    public void EveryAbilityAndBehaviour_ShouldCreateItsCoreObject()
    {
        var resources = new ResourceLedger(Content, [CoreTestData.Uee, CoreTestData.Revelators]);
        foreach (var blueprint in Content.Abilities)
            LowAgeCore.Ability.Create(blueprint, resources).Blueprint.Should().BeSameAs(blueprint);

        foreach (var blueprint in Content.Behaviours)
        {
            var behaviour = LowAgeCore.Behaviour.Create(blueprint);
            if (behaviour is not null)
                behaviour.Blueprint.Should().BeSameAs(blueprint);
        }
    }

    [Fact]
    public void EveryUnitAndStructure_ShouldBeCreatedAndSetUp_ForBothFactions()
    {
        var players = new List<Player> { CoreTestData.Revelators, CoreTestData.Uee };
        var game = new Game(Content, players, players[0]);

        foreach (var player in players)
        foreach (var blueprint in Content.Entities.Units.Cast<Data.Actor>().Concat(Content.Entities.Structures))
        {
            var actor = (Actor)game.CreateEntity(blueprint, player, Guid.NewGuid(), []);
            actor.Abilities.Select(a => a.Blueprint.Id).Should().BeEquivalentTo(blueprint.Abilities);
        }
    }

    [Fact]
    public void AGame_ShouldStart_WithEachFactionsStartingEntities_OnTheStandardMap()
    {
        var session = GameplayTestBlueprint.Scenario().Start();

        foreach (var peer in session.Peers)
        {
            peer.Game.Turns.CurrentTurn.Should().Be(1);
            Blueprints(peer, CoreTestData.Revelators).Should().BeEquivalentTo(
                [GameplayTestBlueprint.Leader.ToString(), GameplayTestBlueprint.Builder.ToString(),
                    GameplayTestBlueprint.Fighter.ToString()]);
            Blueprints(peer, CoreTestData.Uee).Should().BeEquivalentTo(
                [GameplayTestBlueprint.Core.ToString(), GameplayTestBlueprint.Builder.ToString(),
                    GameplayTestBlueprint.Fighter.ToString()]);
        }
    }

    private static IEnumerable<string> Blueprints(LowAgeRunner.Peer peer, Player owner) => peer.Game.Entities.All
        .Where(entity => entity.Player.Equals(owner) && entity.Lifecycle.IsCompleted)
        .Select(entity => entity.Blueprint.Id.ToString());

    private static readonly Dictionary<string, Id> _references = [];

    /// <summary>Every id a definition refers to (its own id aside), in its properties and nested values.</summary>
    private static IEnumerable<string> References(object definition)
    {
        var found = new List<Id>();
        Collect(definition, found, depth: 0, isRoot: true);
        foreach (var id in found)
        {
            var key = $"{id.GetType().Name} {id}";
            _references[$"{key} (in {DefinitionId(definition)})"] = id;
            yield return key;
        }
    }

    private static void Collect(object? value, List<Id> found, int depth, bool isRoot = false)
    {
        if (value is null || depth > 8)
            return;

        if (value is Id id)
        {
            found.Add(id);
            return;
        }

        if (value is string || value.GetType().IsPrimitive || value.GetType().IsEnum)
            return;

        if (value is IEnumerable items)
        {
            foreach (var item in items)
                Collect(item, found, depth + 1);
            return;
        }

        if (value.GetType().Namespace?.StartsWith("LowAgeData") is not true)
            return;

        foreach (var property in value.GetType().GetProperties(System.Reflection.BindingFlags.Public
                                                                   | System.Reflection.BindingFlags.Instance))
        {
            if (isRoot && property.Name == "Id" || property.GetIndexParameters().Length > 0)
                continue;

            Collect(property.GetValue(value), found, depth + 1);
        }
    }

    private static string DefinitionId(object definition)
        => definition.GetType().GetProperty("Id")?.GetValue(definition)?.ToString() ?? definition.ToString()!;
}
