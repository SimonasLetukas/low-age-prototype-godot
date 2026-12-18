using FluentAssertions;
using LowAgeCommon;

namespace LowAgeTests.Core;

using Doodad = LowAgeCore.Doodad;

/// <summary>Doodads and the effect creating them, where the scenarios (H17, H18) don't reach.</summary>
public class DoodadTests : GameTestBed
{
    private static Data.Doodad Blueprint(int size = 1, bool onlyOne = false, bool alliesStack = false)
        => new(new DoodadId("test-doodad"), "", "", size: size, onlyOneCanExist: onlyOne, alliesCanStack: alliesStack);

    [Theory]
    [InlineData(1, 4)]
    [InlineData(2, 3)]
    [InlineData(3, 3)]
    public void TheArea_ShouldHaveItsTargetInTheCentre(int size, int start)
        => Doodad.AreaAround(new Vector2Int(4, 4), Blueprint(size)).Should()
            .Be(new Area(new Vector2Int(start, start), Vector2Int.One * size));

    [Theory]
    [InlineData(false, false, false, true)] // two enemies' doodads share a tile
    [InlineData(false, false, true, false)] // two allied ones don't by default
    [InlineData(false, true, true, true)]
    [InlineData(true, true, false, false)]
    [InlineData(true, true, true, false)]
    public void SharingATile_ShouldDependOnBothDoodads(bool onlyOne, bool alliesStack, bool areAllied, bool expected)
    {
        var one = Blueprint(onlyOne: onlyOne, alliesStack: alliesStack);
        var other = Blueprint(alliesStack: alliesStack);

        Doodad.CanShareTile(one, other, areAllied).Should().Be(expected);
        Doodad.CanShareTile(other, one, areAllied).Should().Be(expected);
    }

    [Fact]
    public void Ids_ShouldBeTheSame_ForEveryoneWithTheSameSeed()
    {
        var one = new SharedRandom(7);
        var other = new SharedRandom(7);

        var ids = Enumerable.Range(0, 3).Select(_ => one.NextGuid()).ToList();

        ids.Should().OnlyHaveUniqueItems();
        Enumerable.Range(0, 3).Select(_ => other.NextGuid()).Should().Equal(ids);
    }

    [Fact]
    public void CreatingAUnitByAnEffect_ShouldBeRefused()
    {
        var effect = new Data.CreateEntity(new EffectId("test-create-unit"), Plain.Id);
        var game = new LowAgeCore.Game(new TestContent().With(Plain).With(effect).Build(),
            [CoreTestData.Uee, CoreTestData.Revelators], CoreTestData.Uee);
        game.CreateMap(new Vector2Int(3, 3), new FakeMapView()).Initialize(GrassTiles(3));
        var chain = new EffectChain(game.Effects, effect.Id, [game.Map!.Grid.GetTile(Vector2Int.Zero, false)!],
            CoreTestData.Uee, null);

        chain.ValidateLast().Message.Should().Be("Creating this is not implemented.");
        chain.ExecuteLast();
        game.Entities.All.Should().BeEmpty();
    }

    [Fact]
    public void ABuffWhoseFinalEffectDestroysItsOwner_ShouldEndOnce()
    {
        var destroy = new Data.Destroy(new EffectId("test-destroy"), target: Location.Self);
        var lose = new Data.ModifyPlayer(new EffectId("test-lose"), Location.Self,
            modifyFlags: [PlayerModificationFlag.GameLost]);
        var buff = new Data.Buff(new BehaviourId("test-buff"), "", "", finalEffects: [destroy.Id, lose.Id]);
        var game = new LowAgeCore.Game(new TestContent().With(Plain).With(destroy, lose).With(buff).Build(),
            [CoreTestData.Uee, CoreTestData.Revelators], CoreTestData.Uee);
        game.CreateMap(new Vector2Int(3, 3), new FakeMapView()).Initialize(GrassTiles(3));
        var unit = game.CreateEntity(Plain, CoreTestData.Uee, Guid.NewGuid(), []);
        unit.ForceCandidate(Vector2Int.Zero, 1);
        unit.TryPlace();
        var behaviour = new LowAgeCore.Buff(buff);
        unit.ApplyBehaviour(behaviour, new EffectChain(game.Effects, destroy.Id, [unit], unit.Player, unit), false);
        var ended = 0;
        var lost = 0;
        behaviour.Ended += _ => ended++;
        game.Effects.GameLost += _ => lost++;

        behaviour.Remove();

        game.Entities.All.Should().BeEmpty();
        ended.Should().Be(1);
        lost.Should().Be(1, "its final effects ran once");
    }
}
