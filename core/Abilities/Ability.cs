using System.Collections.Generic;

namespace LowAgeCore;

/// <summary>
/// Runtime state of an actor's <see cref="Data.Ability"/>: its cooldown, whether it is disabled (e.g. silenced) and
/// its cost split into consumable resources (paid upfront) and non-consumable ones (paid over time).
/// </summary>
public class Ability : IClassFromBlueprint<Data.Ability>
{
    public Data.Ability Blueprint { get; }
    public EndsAt Cooldown { get; }
    public bool Disabled { get; private set; }
    public IList<Payment> ConsumableCost { get; }
    public IList<Payment> NonConsumableCost { get; }

    /// <summary>The actor the ability belongs to; set when it is added.</summary>
    public Actor Owner { get; internal set; } = null!;

    /// <summary>The game's services the ability uses; set when it is added.</summary>
    public AbilityServices Services { get; internal set; } = null!;

    /// <summary>
    /// The core ability for a blueprint (types whose rules are not core yet get the base ability).
    /// </summary>
    public static Ability Create(Data.Ability blueprint, IResourceService resources) => blueprint switch
    {
        Data.Instant instant => new Instant(instant, resources),
        Data.Target target => new Target(target, resources),
        _ => new Ability(blueprint, resources)
    };

    public Ability(Data.Ability blueprint, IResourceService resources)
    {
        Blueprint = blueprint;
        Cooldown = new EndsAt(blueprint.Cooldown);
        ConsumableCost = resources.GetConsumableResources(blueprint.Cost);
        NonConsumableCost = resources.GetNonConsumableResources(blueprint.Cost);
    }

    public void SetDisabled(bool disabled) => Disabled = disabled;

    public void StartCooldown() => Cooldown.ResetDuration();
}
