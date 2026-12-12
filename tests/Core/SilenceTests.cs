using FluentAssertions;
using LowAgeCommon;

namespace LowAgeTests.Core;

/// <summary>
/// "Abilities disabled" (silence) is the core actor's own rule: it disables the actor's abilities and cancels their
/// activations while the flag is on.
/// </summary>
public class SilenceTests : GameTestBed
{
    [Fact]
    public void AbilitiesDisabled_ShouldDisableTheAbilities_AndCancelTheirActivations_UntilRemoved()
    {
        var actor = ReadyActor(WithInstant, CoreTestData.Uee, new Vector2Int(2, 2));
        var instant = (LowAgeCore.Instant)actor.GetAbility(Instant.Id)!;
        Sut.LocalPlayer!.UseInstant(instant).IsValid.Should().BeTrue();
        instant.IsActivated.Should().BeTrue();

        actor.AddModificationFlag(EntityModificationFlag.AbilitiesDisabled);

        instant.Disabled.Should().BeTrue();
        instant.IsActivated.Should().BeFalse("disabling cancelled the activation");

        actor.RemoveModificationFlag(EntityModificationFlag.AbilitiesDisabled);

        instant.Disabled.Should().BeFalse();
    }
}
