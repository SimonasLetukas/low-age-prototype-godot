using FluentAssertions;
using LowAgeCommon;

namespace LowAgeTests.Core;

using Actor = LowAgeCore.Actor;
using Doodad = LowAgeCore.Doodad;
using Game = LowAgeCore.Game;
using Target = LowAgeCore.Target;

/// <summary>
/// What an ability with a second aim previews (<see cref="Target.PreviewCreations"/>) and then creates, whatever chain of
/// behaviours leads there and however many it creates.
/// </summary>
public class SecondAimTests
{
    private static readonly Data.Doodad Post = new(new DoodadId("test-post"), "", "", occupiesSpace: true, size: 2);
    private static readonly Data.Doodad Puddle = new(new DoodadId("test-puddle"), "", "", size: 3);
    private static readonly Data.Effect[] Creates =
    [
        new Data.CreateEntity(new EffectId("test-create-post"), Post.Id, target: Location.Point),
        new Data.CreateEntity(new EffectId("test-create-puddle"), Puddle.Id, target: Location.Point)
    ];
    private static readonly Data.Buff First = Applying("first", new EffectId("test-apply-second"));
    private static readonly Data.Buff Second = Applying("second", new EffectId("test-apply-third"));
    private static readonly Data.Buff Third = Applying("third", Creates[0].Id, Creates[1].Id);
    private static readonly Data.Effect[] Applies = new[] { First, Second, Third }.Select(Data.Effect (buff)
        => new Data.ApplyBehaviour(new EffectId($"test-apply-{buff.Id.ToString()!["test-".Length..]}"), [buff.Id],
            target: Location.Entity)).ToArray();
    private static readonly Data.Target Ability = new(new AbilityId("test-twice"), TurnPhase.Action, "", "", new Circle(9),
        [Applies[0].Id], pointAreaAfterTarget: new Circle(4));
    private static readonly Data.Unit Plain = TestBlueprints.Unit("test-plain", abilities: [Ability.Id]);

    private readonly Game _game = new(new TestContent().With(Plain).With(First, Second, Third).With(Post).With(Puddle)
            .With([.. Creates, .. Applies]).With(Ability).Build(), [CoreTestData.Uee, CoreTestData.Revelators],
        CoreTestData.Uee);

    private static Data.Buff Applying(string name, params EffectId[] effects) => new(new BehaviourId($"test-{name}"), "", "",
        initialEffects: effects, endsAt: Data.EndsAt.Death, canStack: false, canResetDuration: false,
        alignment: Alignment.Neutral);

    [Fact]
    public void ThroughALongerChainOfBehaviours_EverythingShouldBePreviewedWhereItIsCreated()
    {
        _game.CreateMap(new Vector2Int(10, 10), new FakeMapView()).Initialize(IterateVector2Int
            .Positions(new Vector2Int(10, 10)).Select(position => (position, TileId.Grass)).ToList());
        var (user, aimedAt) = (Placed(new Vector2Int(1, 1)), Placed(new Vector2Int(4, 4)));
        var ability = user.Abilities.OfType<Target>().Single();
        var tile = _game.Map!.Grid.GetTile(new Vector2Int(6, 4), false)!;

        var previewed = ability.PreviewCreations(tile, aimedAt);

        previewed.Should().OnlyContain(creation => creation.Result.IsValid);
        previewed.Select(creation => (creation.Creation.Blueprint.Id, creation.Creation.Area)).Should().Equal(
            (Post.Id, new Area(6, 4, 2, 2)), (Puddle.Id, new Area(5, 3, 3, 3)));

        foreach (var effect in ability.GetEffects(tile, aimedAt))
        {
            effect.ValidateLast().IsValid.Should().BeTrue();
            effect.ExecuteLast();
        }

        _game.Entities.All.OfType<Doodad>()
            .Select(doodad => (doodad.Blueprint.Id, new Area(doodad.PrimaryPosition, doodad.Size)))
            .Should().BeEquivalentTo(previewed.Select(creation => (creation.Creation.Blueprint.Id, creation.Creation.Area)));
        ability.PreviewCreations(tile, aimedAt).Should().Contain(creation => creation.Result.IsValid == false, "it is taken");
    }

    private Actor Placed(Vector2Int at)
    {
        var actor = (Actor)_game.CreateEntity(Plain, CoreTestData.Uee, Guid.NewGuid(), []);
        actor.ForceCandidate(at, 1);
        actor.TryPlace().Should().BeTrue();
        return actor;
    }
}
