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
    [InlineData(4, 4, 1, 4, 4, 1, 1)]
    [InlineData(4, 4, 2, 3, 3, 2, 2)]
    [InlineData(4, 4, 3, 3, 3, 3, 3)]
    [InlineData(0, 4, 3, 0, 3, 2, 3)] // an edge of the map
    [InlineData(7, 7, 3, 6, 6, 2, 2)] // a corner
    public void TheArea_ShouldHaveItsCentreInTheMiddle_AndStayOnTheMap(int x, int y, int size, int startX, int startY,
        int width, int height)
        => Doodad.AreaAround(new Vector2Int(x, y), size, new Vector2Int(MapSize, MapSize)).Should()
            .Be(new Area(startX, startY, width, height));

    [Fact]
    public void ASizeChange_ShouldMoveItOnItsTiles_AndBeRestored()
    {
        var sut = (Doodad)Sut.Entities.Create(Blueprint(), CoreTestData.Uee, Guid.NewGuid());
        sut.CreateAround(new Vector2Int(0, 4), false, new Vector2Int(MapSize, MapSize), null);
        sut.Lifecycle.RemoveCost();
        sut.ForceCandidate(sut.PrimaryPosition, 0);
        sut.TryPlace();
        var grow = new SizeModification(Change.SetMax, 3);
        Covered().Should().Equal(new Vector2Int(0, 4));

        sut.Apply(grow, applyToBaseValue: false);
        Covered().Should().BeEquivalentTo(new Area(0, 3, 2, 3).ToList());

        sut.Restore(grow);
        Covered().Should().Equal([new Vector2Int(0, 4)], "also at the edge it shrinks back to its centre");

        sut.Destroy(null);
        sut.Apply(grow, applyToBaseValue: false);
        Covered().Should().BeEmpty("a destroyed doodad covers nothing anymore");
        return;

        IEnumerable<Vector2Int> Covered() => IterateVector2Int.Positions(new Vector2Int(MapSize, MapSize))
            .Where(position => Sut.Map!.Grid.GetTile(position, false)!.Doodads.Contains(sut));
    }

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

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void AKindAnyOtherMayStackOn_ShouldShareItsTile_ItsOwnKindGoingByItsOwnRule(bool areAllied)
    {
        var alone = Blueprint(onlyOne: true);
        var mark = new Data.Doodad(new DoodadId("test-mark"), "", "", otherKindsCanStack: true);

        Doodad.CanShareTile(alone, mark, areAllied).Should().BeTrue();
        Doodad.CanShareTile(mark, alone, areAllied).Should().BeTrue();
        Doodad.CanShareTile(mark, mark, areAllied).Should().Be(areAllied is false, "allied ones of a kind don't stack");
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
    public void CreatingAStructureByAnEffect_ShouldBeRefused()
    {
        var structure = TestBlueprints.Structure("test-created-structure");
        var effect = new Data.CreateEntity(new EffectId("test-create-structure"), structure.Id, target: Location.Point);
        var game = new LowAgeCore.Game(new TestContent().With(Plain).With(structure).With(effect).Build(),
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
