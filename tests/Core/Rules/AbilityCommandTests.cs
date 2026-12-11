using FluentAssertions;
using LowAgeCommon;

namespace LowAgeTests.Core.Rules;

/// <summary>
/// The local player using abilities: instants, and building with a placement preview (its area, validity,
/// confirmation and cancellation).
/// </summary>
[Collection(SharedRandomCollection.Name)]
public class AbilityCommandTests : GameTestBed
{
    private LowAgeCore.Build BuildAbilityOf(LowAgeCore.Actor builder) 
        => builder.Abilities.OfType<LowAgeCore.Build>().Single();

    [Fact]
    public void UseInstant_ShouldActivateIt_OnlyWhenItCanBeUsed()
    {
        var actor = ReadyActor(WithInstant, CoreTestData.Uee, new Vector2Int(1, 1));
        var instant = actor.Abilities.OfType<LowAgeCore.Instant>().Single();

        Sut.LocalPlayer!.UseInstant(instant).IsValid.Should().BeTrue();
        instant.IsActivated.Should().BeTrue();

        StartActionOf(actor);
        Sut.LocalPlayer.UseInstant(instant).Message.Should().Be("This ability cannot be used now.");
    }

    [Fact]
    public void Placement_ShouldBeValid_InsideTheBuildAbilitysArea_OnVisibleFreeTiles()
    {
        var builder = ReadyActor(Builder, CoreTestData.Uee, new Vector2Int(3, 3));

        var preview = Sut.LocalPlayer!.BeginPlacement(BuildAbilityOf(builder), Small.Id);

        preview.Entity.Blueprint.Should().BeSameAs(Small);
        preview.Entity.Player.Should().Be(CoreTestData.Uee);
        preview.PlacementArea.Should().NotBeEmpty();
        preview.MoveTo(new Vector2Int(4, 3)).Should().BeTrue("it is next to its builder");
        preview.MoveTo(new Vector2Int(7, 7)).Should().BeFalse("it is outside the area");
        preview.MoveTo(new Vector2Int(3, 3)).Should().BeFalse("its builder stands there");
    }

    [Fact]
    public void ConfirmPlacement_ShouldActivateTheBuild_AndPlaceTheCandidate()
    {
        var builder = ReadyActor(Builder, CoreTestData.Uee, new Vector2Int(3, 3));
        var build = BuildAbilityOf(builder);
        var preview = Sut.LocalPlayer!.BeginPlacement(build, Small.Id);
        preview.MoveTo(new Vector2Int(4, 3));
        var requested = new List<IGameEvent>();
        Sut.EventRequested += requested.Add;

        Sut.LocalPlayer.ConfirmPlacement(preview).Message.Should().BeNullOrEmpty();

        build.IsActivated.Should().BeTrue();
        preview.Entity.Lifecycle.IsCandidate.Should().BeTrue();
        requested.OfType<EntityPlacedRequestEvent>().Should().ContainSingle()
            .Which.InstanceId.Should().Be(preview.Entity.InstanceId);
    }

    [Fact]
    public void ConfirmPlacement_OutsideTheArea_ShouldActivateNothing_AndKeepPlacing()
    {
        var builder = ReadyActor(Builder, CoreTestData.Uee, new Vector2Int(3, 3));
        var build = BuildAbilityOf(builder);
        var preview = Sut.LocalPlayer!.BeginPlacement(build, Small.Id);
        preview.MoveTo(new Vector2Int(7, 7));

        Sut.LocalPlayer.ConfirmPlacement(preview).IsValid.Should().BeFalse();

        build.IsActivated.Should().BeFalse();
        preview.Entity.Lifecycle.IsBeingDestroyed.Should().BeFalse("it is still being placed");
        preview.Entity.Lifecycle.IsCandidate.Should().BeFalse();
    }

    [Fact]
    public void CancelPlacement_ShouldDestroyThePreviewedEntity_WithoutRequestingAnything()
    {
        var builder = ReadyActor(Builder, CoreTestData.Uee, new Vector2Int(3, 3));
        var preview = Sut.LocalPlayer!.BeginPlacement(BuildAbilityOf(builder), Small.Id);
        var requested = new List<IGameEvent>();
        Sut.EventRequested += requested.Add;

        Sut.LocalPlayer.CancelPlacement(preview);

        preview.Entity.Lifecycle.IsBeingDestroyed.Should().BeTrue();
        requested.Should().BeEmpty("it was never a candidate");
    }
}
