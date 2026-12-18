using FluentAssertions;
using LowAgeVisualData;

namespace LowAgeTests.Core;

/// <summary>
/// The real visuals (the committed data/visual.json) fit the real content: everything the game draws has its visual,
/// every visual belongs to existing content and every image exists.
/// </summary>
public class RealVisualsTests
{
    private static readonly string Json = File.ReadAllText(
        Path.Combine(RealContent.RepositoryRoot(), "data", "visual.json"));

    private static readonly VisualBlueprint Visuals = VisualBlueprint.FromJson(Json);
    private static Blueprint Content => RealContent.Blueprint;

    private static IEnumerable<EntityId> EntityIds => Content.Entities.Units.Cast<Data.Entity>()
        .Concat(Content.Entities.Structures)
        .Concat(Content.Entities.Doodads)
        .Select(entity => entity.Id);

    [Fact]
    public void TheFile_ShouldHoldWhatTheCollectionsDefine()
    {
        VisualBlueprint.FromCollections().ToJson().Should().Be(Json.ReplaceLineEndings(),
            "the data generator is run after every change under data/");
        Visuals.ToJson().Should().Be(Json.ReplaceLineEndings(), "nothing is lost when the file is read");
    }

    [Fact]
    public void EveryEntity_ShouldHaveItsVisual()
        => Visuals.Entities.Select(visual => visual.Id).Should().BeEquivalentTo(EntityIds);

    [Fact]
    public void EveryAbilityWithAButton_ShouldHaveItsIcon()
    {
        var ids = Visuals.Abilities.Select(visual => visual.Id).ToList();

        ids.Should().OnlyHaveUniqueItems().And.BeSubsetOf(Content.Abilities.Select(ability => ability.Id));
        Content.Abilities.Where(ability => ability.HasButton).Select(ability => ability.Id).Should().BeSubsetOf(ids);
    }

    [Fact]
    public void EveryBehaviourResearchAndResource_ShouldHaveItsIcon()
    {
        Visuals.Behaviours.Select(visual => visual.Id).Should()
            .BeEquivalentTo(Content.Behaviours.Select(behaviour => behaviour.Id).Distinct());
        Visuals.Researches.Select(visual => visual.Id).Should()
            .BeEquivalentTo(Content.Researches.Select(research => research.Id));
        Visuals.Resources.Select(visual => visual.Id).Should()
            .BeEquivalentTo(Content.Resources.Select(resource => resource.Id));
    }

    [Fact]
    public void HighGround_ShouldHaveAHeightForEachOfItsLevels()
    {
        foreach (var behaviour in Content.Behaviours)
        {
            var levels = behaviour switch
            {
                Data.HighGround highGround => highGround.HighGroundAreas.Count,
                Data.Ascendable ascendable => ascendable.Path.Count,
                _ => 0
            };

            (Visuals.Behaviours.First(visual => visual.Id.Equals(behaviour.Id)).HighGroundHeights?.Count ?? 0)
                .Should().Be(levels, $"{behaviour.Id} has {levels} levels of high ground");
        }
    }

    [Fact]
    public void EveryImage_ShouldExist()
    {
        var entityLooks = Visuals.Entities
            .SelectMany(visual => new[] { visual.Look, visual.BackSide, visual.Flattened });
        var icons = Visuals.Abilities.Select(visual => visual.Look)
            .Concat(Visuals.Behaviours.Select(visual => visual.Look))
            .Concat(Visuals.Researches.Select(visual => visual.Look))
            .Concat(Visuals.Resources.Select(visual => visual.Look));

        var images = entityLooks.OfType<Look>().Concat(icons).Select(look => look.Image).Distinct().ToList();

        images.Should().OnlyContain(image => image.StartsWith("res://"));
        images.Where(image => ExistsWithTheSameLetterCase(image["res://".Length..]) is false).Should().BeEmpty();
    }

    /// <summary>Windows finds a file whatever the case of its name; the exported game doesn't.</summary>
    private static bool ExistsWithTheSameLetterCase(string path)
    {
        var directory = RealContent.RepositoryRoot();
        foreach (var part in path.Split('/'))
        {
            if (Directory.EnumerateFileSystemEntries(directory, part)
                    .Any(entry => Path.GetFileName(entry) == part) is false)
                return false;

            directory = Path.Combine(directory, part);
        }

        return true;
    }
}
