using System.Runtime.CompilerServices;
using FluentAssertions;
using LowAgeData;
using Newtonsoft.Json;

namespace LowAgeTests.Core;

using Game = LowAgeCore.Game;

/// <summary>
/// The real content (the committed data/data.json) works with the core: it loads, its references exist and every
/// definition creates its core object. The only tests that read the real content; all others build their own
/// (<see cref="TestContent"/>).
/// </summary>
public class RealContentTests
{
    private static readonly Lazy<Blueprint> LazyContent = new(Load);

    private static Blueprint Content => LazyContent.Value;

    private static IEnumerable<Data.Actor> Actors => Content.Entities.Units.Cast<Data.Actor>()
        .Concat(Content.Entities.Structures);

    [Fact]
    public void Content_ShouldLoad_WithEveryKindOfDefinition()
    {
        Content.Factions.Should().NotBeEmpty();
        Content.Resources.Should().NotBeEmpty();
        Content.Tiles.Should().NotBeEmpty();
        Content.Entities.Units.Should().NotBeEmpty();
        Content.Entities.Structures.Should().NotBeEmpty();
        Content.Abilities.Should().NotBeEmpty();
        Content.Behaviours.Should().NotBeEmpty();
        Content.Effects.Should().NotBeEmpty();
    }

    [Fact]
    public void References_ShouldExist()
    {
        var abilityIds = Content.Abilities.Select(a => a.Id).ToHashSet();
        var entityIds = Content.Entities.Units.Select(u => (EntityId)u.Id)
            .Concat(Content.Entities.Structures.Select(s => (EntityId)s.Id))
            .ToHashSet();
        var resourceIds = Content.Resources.Select(r => r.Id).ToHashSet();

        foreach (var actor in Actors)
            actor.Abilities.Where(id => abilityIds.Contains(id) is false).Should()
                .BeEmpty($"{actor.Id}'s abilities exist");

        foreach (var faction in Content.Factions)
        {
            faction.StartingEntities.Where(id => entityIds.Contains(id) is false).Should()
                .BeEmpty($"{faction.Id}'s starting entities exist");
            faction.AvailableResources.Where(id => resourceIds.Contains(id) is false).Should()
                .BeEmpty($"{faction.Id}'s resources exist");
        }
    }

    [Fact]
    public void EveryAbility_ShouldCreateItsCoreAbility()
    {
        var resources = new ResourceLedger(Content, [CoreTestData.Uee, CoreTestData.Revelators]);

        foreach (var blueprint in Content.Abilities)
            LowAgeCore.Ability.Create(blueprint, resources).Blueprint.Should().BeSameAs(blueprint);
    }

    [Fact]
    public void EveryBehaviour_ShouldCreateItsCoreBehaviour_WhenItsTypeIsImplemented()
    {
        foreach (var blueprint in Content.Behaviours)
        {
            var behaviour = LowAgeCore.Behaviour.Create(blueprint);
            if (behaviour is not null)
                behaviour.Blueprint.Should().BeSameAs(blueprint);
        }
    }

    [Fact]
    public void EveryUnitAndStructure_ShouldBeCreatedAndSetUp_ForEveryFaction()
    {
        var players = Content.Factions
            .Select((faction, i) => CoreTestData.CreatePlayer(i, faction.Id))
            .ToList();
        var game = new Game(Content, players, players[0]);

        foreach (var player in players)
        foreach (var blueprint in Actors)
        {
            var entity = game.CreateEntity(blueprint, player, Guid.NewGuid(), []);

            entity.Blueprint.Should().BeSameAs(blueprint);
            if (entity is LowAgeCore.Actor actor)
                actor.Abilities.Select(a => a.Blueprint.Id).Should().BeSubsetOf(blueprint.Abilities);
        }
    }

    private static Blueprint Load()
    {
        var json = File.ReadAllText(Path.Combine(RepositoryRoot(), "data", "data.json"));
        return JsonConvert.DeserializeObject<Blueprint>(json, new JsonSerializerSettings
        {
            SerializationBinder = new KnownTypesBinder(),
            TypeNameHandling = TypeNameHandling.Auto
        })!;
    }

    // The test assembly is built outside the repository, so locate it from this source file instead.
    private static string RepositoryRoot([CallerFilePath] string sourceFile = "")
        => Path.GetFullPath(Path.Combine(Path.GetDirectoryName(sourceFile)!, "..", ".."));
}
