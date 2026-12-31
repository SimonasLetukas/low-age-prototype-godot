using System.Buffers.Binary;
using System.Reflection;
using FluentAssertions;
using LowAgeVisualData;
using Newtonsoft.Json.Linq;

namespace LowAgeTests.Core;

/// <summary>
/// The real visuals (the committed data/visual.json) fit the real content: everything the game draws has its visual,
/// every visual belongs to existing content and every image exists.
/// </summary>
public class RealVisualsTests
{
    private const int TileWidth = 16;
    private const int TileHeight = 8;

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
    public void WhatTheRevelatorsShow_ShouldHaveIconsOfItsOwn_NotThePlaceholder()
        => ShouldHaveIconsOfTheirOwn(ReachedFrom(entity => entity["originalFaction"]?.Value<string>()
                                                          == FactionId.Revelators.ToString()), "the Revelators'");

    /// <summary>The UEE's entities whose content is done; the others wait for the UEE's milestone.</summary>
    private static readonly HashSet<string> DoneUeeEntities = [UnitId.Horrior.ToString(), UnitId.Surfer.ToString()];

    [Fact]
    public void WhatTheDoneUeeEntitiesShow_ShouldHaveIconsOfTheirOwn_NotThePlaceholder()
        => ShouldHaveIconsOfTheirOwn(ReachedFrom(entity => DoneUeeEntities.Contains(entity["id"]!.Value<string>()!)),
            "the done UEE entities'");

    /// <summary>
    /// No ability with a button and no behaviour among the ids reached uses the placeholder icon.
    /// </summary>
    private static void ShouldHaveIconsOfTheirOwn(HashSet<string> reached, string whose)
    {
        var placeholder = Icon.Placeholder;

        Visuals.Abilities
            .Where(visual => reached.Contains(visual.Id.ToString()) && visual.Look.Equals(placeholder))
            .Where(visual => Content.Abilities.Single(ability => ability.Id.Equals(visual.Id)).HasButton)
            .Select(visual => visual.Id.ToString())
            .Should().BeEmpty($"every ability with a button of {whose} content has its icon");
        Visuals.Behaviours
            .Where(visual => reached.Contains(visual.Id.ToString()) && visual.Look.Equals(placeholder))
            .Select(visual => visual.Id.ToString())
            .Should().BeEmpty($"every behaviour {whose} content applies has its icon");
    }

    /// <summary>
    /// The ids of every ability, effect and behaviour the chosen entities reach in the content, through any field that
    /// names one.
    /// </summary>
    private static HashSet<string> ReachedFrom(Func<JObject, bool> isChosen)
    {
        var content = JObject.Parse(RealContent.Json);
        var definitions = new[] { "abilities", "effects", "behaviours" }
            .SelectMany(kind => content[kind]!.Children<JObject>())
            .ToLookup(definition => definition["id"]!.Value<string>()!);
        var reached = new HashSet<string>();
        var toVisit = new Queue<JObject>(content["entities"]!.Children<JProperty>()
            .SelectMany(kind => kind.Value.Children<JObject>())
            .Where(isChosen));

        while (toVisit.Count > 0)
        {
            foreach (var value in toVisit.Dequeue().DescendantsAndSelf().OfType<JValue>()
                         .Where(value => value.Type == JTokenType.String))
            {
                var id = value.Value<string>()!;
                if (definitions.Contains(id) && reached.Add(id))
                    foreach (var definition in definitions[id])
                        toVisit.Enqueue(definition);
            }
        }

        return reached;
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
    public void EveryMask_ShouldHaveItsLook_AndItsTint()
    {
        Visuals.Masks.Select(visual => visual.Id).Should().BeEquivalentTo(Content.Masks.Select(mask => mask.Id));
        Visuals.Masks.Should().OnlyContain(visual => System.Text.RegularExpressions.Regex
            .IsMatch(visual.Tint, "^#[0-9a-fA-F]{6}$"), "an HTML colour");
    }

    [Fact]
    public void EveryTerrainTile_ShouldHaveItsLook()
        => Visuals.Tiles.Select(visual => visual.Id).Should().BeEquivalentTo(Content.Tiles
            .Where(tile => tile.Terrain.Equals(Data.Terrain.HighGround) is false) // drawn by its structure
            .Select(tile => tile.Id));

    [Fact]
    public void EverythingElseOnTheMap_ShouldHaveItsLook()
        => Visuals.Map.Select(visual => visual.Id).Should().BeEquivalentTo(typeof(LookId)
            .GetProperties(BindingFlags.Public | BindingFlags.Static)
            .Select(property => (LookId)property.GetValue(null)!));

    [Fact]
    public void EveryTileImage_ShouldFitItsLayout()
    {
        foreach (var look in TileLooks)
        {
            var (width, height) = PngSize(look.Image);
            width.Should().Match(x => x % TileWidth == 0, $"{look.Image} is made of whole tiles");
            height.Should().Match(x => x % TileHeight == 0, $"{look.Image} is made of whole tiles");

            var layout = Visuals.TileLayouts.Single(layout => layout.Id.Equals(look.Layout));
            layout.TilesOf(look, width / TileWidth, height / TileHeight).Should().NotBeEmpty();
        }
    }

    [Fact]
    public void TheEdgeLayout_ShouldHaveATileForEveryCombinationOfNeighbours()
    {
        var edges = Visuals.TileLayouts.Single(layout => layout.Id.Equals(TileLayoutId.Edges));

        edges.TilesOf(new TileLook("", edges.Id), 4, 5).Select(tile => (int)tile.Connections).Should()
            .BeEquivalentTo(Enumerable.Range(0, 16));
    }

    [Fact]
    public void EveryImage_ShouldExist()
    {
        var entityLooks = Visuals.Entities
            .SelectMany(visual => new[] { visual.Look, visual.BackSide, visual.Flattened })
            .Concat(Visuals.Behaviours.SelectMany(visual => new[] { visual.EntityLook, visual.EntityBackSide }))
            .Concat(Visuals.Behaviours.SelectMany(visual => (visual.EntityLooksByCount ?? [])
                .SelectMany(counted => new[] { counted.Look, counted.BackSide })));
        var icons = Visuals.Abilities.Select(visual => visual.Look)
            .Concat(Visuals.Behaviours.Select(visual => visual.Look))
            .Concat(Visuals.Researches.Select(visual => visual.Look))
            .Concat(Visuals.Resources.Select(visual => visual.Look))
            .Concat(Visuals.Behaviours.Select(visual => visual.Mark?.Overlay?.Sprite).OfType<Look>())
            .Concat(TileLooks);

        var images = entityLooks.OfType<Look>().Concat(icons).Select(look => look.Image).Distinct().ToList();

        images.Should().OnlyContain(image => image.StartsWith("res://"));
        images.Where(image => ExistsWithTheSameLetterCase(image["res://".Length..]) is false).Should().BeEmpty();
    }

    [Fact]
    public void EveryPreview_ShouldNameExistingRules_ThatFitItsArea()
    {
        var areas = Visuals.Abilities.SelectMany(visual => visual.Preview ?? [])
            .Concat(Visuals.Behaviours.SelectMany(visual => visual.Preview ?? [])).ToList();
        areas.Should().NotBeEmpty();
        Visuals.Behaviours.Should().Contain(visual => visual.Preview != null, "behaviours have previews too");

        foreach (var previewArea in areas)
        {
            switch (previewArea)
            {
                case EntityArea area:
                    EntityIds.Should().Contain(area.Entity);
                    if (area.With is not null)
                        Content.Behaviours.Should().ContainSingle(behaviour => behaviour.Id.Equals(area.With))
                            .Which.Should().BeOfType<Data.Buff>().Which.InitialModifications.OfType<Data.SizeModification>()
                            .Should().NotBeEmpty($"{area.With} names the size changes of {area.Entity}");
                    break;
                case SearchArea area:
                    Content.Effects.Should().ContainSingle(effect => effect.Id.Equals(area.Search))
                        .Which.Should().BeOfType<Data.Search>();
                    break;
                case ShapeArea area:
                    area.Shape.Should().NotBeNull();
                    break;
                default:
                    throw new InvalidOperationException($"{previewArea.GetType().Name} has no check.");
            }
        }
    }

    [Fact]
    public void EveryPassiveSearchingAroundItsOwner_ShouldShowWhereInItsPreview()
    {
        var searches = Content.Effects.OfType<Data.Search>().ToDictionary(search => search.Id);
        var passives = Content.Abilities.OfType<Data.Passive>()
            .Where(passive => passive.HasButton && passive.PeriodicSearchEffect is not null)
            .Where(passive => searches[passive.PeriodicSearchEffect!].Shape is not (Circle { Radius: 0 } or Data.Map))
            .ToList();

        passives.Should().NotBeEmpty();
        foreach (var passive in passives)
            Visuals.Abilities.Single(visual => visual.Id.Equals(passive.Id)).Preview.Should()
                .Contain(new SearchArea(passive.PeriodicSearchEffect!), $"{passive.Id} affects what is near");
    }

    [Fact]
    public void EveryMark_ShouldHaveAColour_AndAStrengthUpToFull()
    {
        var marks = Visuals.Behaviours.Select(visual => visual.Mark).OfType<Mark>().ToList();
        marks.Should().NotBeEmpty();

        foreach (var tint in marks.Select(mark => mark.Tint).OfType<MarkTint>())
        {
            tint.Colour.Should().MatchRegex("^#[0-9a-fA-F]{6}$");
            tint.Strength.Should().BeInRange(0, 1);
        }
    }

    [Fact]
    public void EveryPatchOnASearch_ShouldNameOneItsEntityRunsAroundItself()
    {
        foreach (var (id, search) in Visuals.Entities.Where(visual => visual.Look is Patch { Search: not null })
                     .Select(visual => (visual.Id, ((Patch)visual.Look).Search!)))
        {
            Content.Effects.Should().ContainSingle(effect => effect.Id.Equals(search))
                .Which.Should().BeOfType<Data.Search>().Which.Target.Should().Be(Location.Self);
            Content.Entities.Doodads.Should().ContainSingle(doodad => doodad.Id.Equals(id))
                .Which.PeriodicEffect.Should().Be(search, $"{id} is drawn where it acts");
        }
    }

    [Fact]
    public void OnlyADoodadsOwnLook_ShouldBeALikeness()
    {
        Visuals.Entities.Where(visual => visual.Look is Likeness).Select(visual => visual.Id).Should()
            .BeSubsetOf(Content.Entities.Doodads.Select(doodad => (EntityId)doodad.Id), "only they have a creator to look like");
        Visuals.Entities.SelectMany(visual => new[] { visual.BackSide, visual.Flattened })
            .Concat(Visuals.Behaviours.SelectMany(visual => new[]
                { visual.EntityLook, visual.EntityBackSide, visual.EntityLookWhileOpen }))
            .Concat(Visuals.Behaviours.SelectMany(visual => (visual.EntityLooksByCount ?? [])
                .SelectMany(counted => new[] { counted.Look, counted.BackSide })))
            .OfType<Likeness>().Should().BeEmpty("it is taken once, as its own look");
    }

    [Fact]
    public void EveryTransition_ShouldTakeSomeTime_UnlessItIsNone()
    {
        var transitions = Visuals.Entities.Select(visual => visual.Look).OfType<Patch>()
            .SelectMany(patch => new[] { patch.Appear, patch.Resize, patch.Disappear })
            .Concat(Sprites.SelectMany(sprite => new[] { sprite.Appear, sprite.Disappear }))
            .OfType<Transition>()
            .ToList();
        transitions.Should().NotBeEmpty();

        transitions.Where(transition => transition.Kind is not TransitionKind.None).Should()
            .OnlyContain(transition => transition.Steps > 0);
    }

    [Fact]
    public void EverySpriteTransition_ShouldBeAFade()
    {
        var transitions = Sprites.SelectMany(sprite => new[] { sprite.Appear, sprite.Disappear })
            .OfType<Transition>()
            .ToList();
        transitions.Should().NotBeEmpty();

        transitions.Should().OnlyContain(transition => transition.Kind == TransitionKind.Fade 
                                                       || transition.Kind == TransitionKind.None);
    }

    [Fact]
    public void EverySprite_ShouldBeMadeOfWholeFrames_AnchoredInAFrame_AndBeSeen()
    {
        Sprites.Should().Contain(sprite => sprite.Frames > 1);

        foreach (var sprite in Sprites)
        {
            sprite.Frames.Should().BeGreaterThan(0, sprite.Image);
            var (width, height) = PngSize(sprite.Image);
            width.Should().Match(x => x % sprite.Frames == 0, $"{sprite.Image} is made of {sprite.Frames} frames");
            if (sprite.Frames > 1)
                sprite.FrameSeconds.Should().BeGreaterThan(0, sprite.Image);
            sprite.Opacity.Should().BeInRange(0.01f, 1, sprite.Image);
            sprite.Anchor.X.Should().BeInRange(0, width / sprite.Frames, sprite.Image);
            sprite.Anchor.Y.Should().BeInRange(0, height, sprite.Image);
        }
    }

    [Fact]
    public void EveryLink_ShouldBelongToWhatTiesItsEntityToAnother_AndHaveAColour()
    {
        var linked = Visuals.Behaviours.Where(visual => visual.Link is not null).ToList();
        linked.Should().NotBeEmpty();

        foreach (var visual in linked)
        {
            Content.Behaviours.Single(behaviour => behaviour.Id.Equals(visual.Id)).Should()
                .Match<Data.Behaviour>(behaviour => behaviour is Data.Tether || behaviour.OwnerAllowed,
                    "a tether ties its entity to its source, a behaviour with an owner to that owner");
            visual.Link!.Colour.Should().MatchRegex("^#[0-9a-fA-F]{6}$");
            visual.Link.Sag.Should().BeGreaterThanOrEqualTo(0);
            visual.Link.Dot.Should().BePositive();
            visual.Link.Gap.Should().BeGreaterThanOrEqualTo(0);
        }
    }

    [Fact]
    public void EveryClingingPlace_ShouldBelongToATetherHoldingTheTwoOnTheSameTiles()
    {
        foreach (var visual in Visuals.Behaviours.Where(visual => visual.Clinging is not null))
        {
            var behaviour = Content.Behaviours.Single(behaviour => behaviour.Id.Equals(visual.Id));
            behaviour.Should().BeOfType<Data.Tether>("only a tether brings one entity onto another's tiles");
            var tether = (Data.Tether)behaviour;
            (tether.MaximumLeashRange == 0 && tether.CalculatedForSourcePathfinding).Should().BeTrue(
                $"{tether.Id}'s clinging place needs the two on the same tiles: a leash of 0, calculated for its " +
                "source's pathfinding");
        }
    }

    private static IEnumerable<Sprite> Sprites => Visuals.Entities
        .SelectMany(visual => new[] { visual.Look, visual.BackSide, visual.Flattened })
        .Concat(Visuals.Behaviours.SelectMany(visual => new[] { visual.EntityLook, visual.EntityBackSide }))
        .Concat(Visuals.Behaviours.SelectMany(visual => (visual.EntityLooksByCount ?? [])
            .SelectMany(counted => new[] { counted.Look, counted.BackSide })))
        .Concat(Visuals.Behaviours.Select(visual => visual.Mark?.Overlay?.Sprite))
        .OfType<Sprite>();

    private static IEnumerable<TileLook> TileLooks => Visuals.Tiles.Select(visual => visual.Look)
        .Concat(Visuals.Masks.Select(visual => visual.Look))
        .Concat(Visuals.Map.Select(visual => visual.Look))
        .Concat(Visuals.Entities.Select(visual => visual.Look).OfType<Patch>().Select(patch => patch.Tiles));

    /// <summary>The size written in the image's header.</summary>
    private static (int Width, int Height) PngSize(string image)
    {
        using var file = File.OpenRead(Path.Combine(RealContent.RepositoryRoot(), image["res://".Length..]));
        var header = new byte[24];
        file.ReadExactly(header);
        return (BinaryPrimitives.ReadInt32BigEndian(header.AsSpan(16)),
            BinaryPrimitives.ReadInt32BigEndian(header.AsSpan(20)));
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

    [Fact]
    public void WhatIsDrawnAboveTheMapsOverlays_ShouldBeADoodadLyingOnTheGround()
    {
        var lying = RealContent.Blueprint.Entities.Doodads.Where(doodad => doodad.OccupiesSpace is false)
            .Select(doodad => doodad.Id.ToString());

        Visuals.Entities.Where(visual => visual.AboveMapOverlays).Select(visual => visual.Id.ToString())
            .Should().NotBeEmpty().And.BeSubsetOf(lying, "anything standing on its tile is sorted with the units");
    }
}
