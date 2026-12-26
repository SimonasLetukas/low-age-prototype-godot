using FluentAssertions;
using LowAgeCommon;
using LowAgeVisualData;

namespace LowAgeTests.Core;

/// <summary>The look a behaviour's visual gives its entity, by the behaviour's count.</summary>
public class BehaviourVisualTests
{
    private static readonly Sprite Own = new("res://own.png", Vector2Int.Zero);
    private static readonly Sprite OwnBack = new("res://own back.png", Vector2Int.Zero);
    private static readonly Sprite Empty = new("res://empty.png", Vector2Int.Zero);
    private static readonly Sprite One = new("res://one.png", Vector2Int.Zero);
    private static readonly Sprite OneBack = new("res://one back.png", Vector2Int.Zero);
    private static readonly Sprite Full = new("res://full.png", Vector2Int.Zero);

    private static BehaviourVisual Visual(Look? entityLook = null, Look? entityBackSide = null,
        IList<CountedLook>? byCount = null) => new(new BehaviourId("test-behaviour"), Icon.Placeholder,
        EntityLook: entityLook, EntityBackSide: entityBackSide, EntityLooksByCount: byCount);

    private static (Look Front, Look Back) Both(Look front, Look back) => (front, back);

    private static IList<CountedLook> FromOneAndThree => [new(3, Full), new(1, One, OneBack)];

    [Fact]
    public void ALookByCount_ShouldBeTheOneStartingAtTheHighestCountUpToIt()
    {
        var visual = Visual(byCount: FromOneAndThree);

        visual.EntityLookAt(1)!.Value.Front.Should().Be(One);
        visual.EntityLookAt(2)!.Value.Front.Should().Be(One);
        visual.EntityLookAt(3)!.Value.Front.Should().Be(Full);
        visual.EntityLookAt(7)!.Value.Front.Should().Be(Full);
    }

    [Fact]
    public void BelowTheLowestCount_ShouldBeTheBehavioursOwnEntityLook()
    {
        var visual = Visual(entityLook: Own, entityBackSide: OwnBack, byCount: FromOneAndThree);

        visual.EntityLookAt(0).Should().Be(Both(Own, OwnBack));
    }

    [Fact]
    public void BelowTheLowestCount_WithoutAnEntityLook_ShouldGiveNone()
    {
        var visual = Visual(byCount: FromOneAndThree);

        visual.EntityLookAt(0).Should().BeNull();
        visual.GivesEntityLook().Should().BeTrue();
    }

    [Fact]
    public void ALookFromZero_ShouldShowWithNothingLeft()
    {
        var visual = Visual(byCount: [new(0, Empty), new(1, One)]);

        visual.EntityLookAt(0)!.Value.Front.Should().Be(Empty);
    }

    [Fact]
    public void TheBackSide_ShouldBeTheGivenOne_OtherwiseTheFront()
    {
        var visual = Visual(byCount: FromOneAndThree);

        visual.EntityLookAt(1).Should().Be(Both(One, OneBack));
        visual.EntityLookAt(3).Should().Be(Both(Full, Full));
        Visual(entityLook: Own).EntityLookAt(0).Should().Be(Both(Own, Own));
    }

    [Fact]
    public void AVisualWithoutLooks_ShouldGiveNone()
    {
        var visual = Visual();

        visual.GivesEntityLook().Should().BeFalse();
        visual.EntityLookAt(2).Should().BeNull();
        Visual(byCount: []).GivesEntityLook().Should().BeFalse();
    }
}
