using System;
using System.Collections.Generic;

namespace LowAgeCore;

/// <summary>
/// Entity with stats, an action economy and attributes: a <see cref="Unit"/> or a <see cref="Structure"/>.
/// </summary>
public class Actor : Entity, IClassFromBlueprint<Data.Actor>
{
    public new Data.Actor Blueprint { get; }
    public ActorStats Stats { get; }
    public ActionEconomy ActionEconomy { get; }
    public IList<ActorAttribute> Attributes => Blueprint.ActorAttributes;
    public IsometricRotation Rotation { get; private set; } = IsometricRotation.BottomRight;

    public bool CannotBeHealed => HasModificationFlag(EntityModificationFlag.CannotBeHealed);
    public bool AbilitiesDisabled => HasModificationFlag(EntityModificationFlag.AbilitiesDisabled);

    /// <summary>
    /// The ability limits of the <see cref="ActionEconomy"/> (one ability action per phase when the actor has
    /// abilities for that phase) are configured by the owner once the actor's abilities exist.
    /// </summary>
    public Actor(Data.Actor blueprint, Player player, Guid instanceId) : base(blueprint, player, instanceId)
    {
        Blueprint = blueprint;
        Stats = new ActorStats(blueprint.Statistics);
        ActionEconomy = new ActionEconomy
        {
            Config =
            {
                MaxMeleeAttackActions = Stats.HasMeleeAttack ? 1 : 0,
                MaxRangedAttackActions = Stats.HasRangedAttack ? 1 : 0,
                MovementAllowed = this is Unit
            }
        };
    }

    public virtual void RotateClockwise() => Rotation = Rotation.RotatedClockwise();

    /// <returns>The amount that could actually be healed, or null when the actor cannot be healed or has no such
    /// stat.</returns>
    public int? Heal(int amount, bool isShields) => CannotBeHealed ? null : Stats.Heal(amount, isShields);
}
