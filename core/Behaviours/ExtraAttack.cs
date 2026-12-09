using LowAgeCore.Common;
using LowAgeCore.Entities;
using LowAgeData.Domain.Common;
using Data = LowAgeData.Domain.Behaviours;

namespace LowAgeCore.Behaviours;

/// <summary>
/// Gives an actor an additional melee and/or ranged attack action per phase while it lasts.
/// </summary>
public class ExtraAttack : Behaviour, IClassFromBlueprint<Data.ExtraAttack>
{
    public new Data.ExtraAttack Blueprint { get; }

    public ExtraAttack(Data.ExtraAttack blueprint) : base(blueprint)
    {
        Blueprint = blueprint;
    }

    public void GrantTo(ActionEconomy actionEconomy) => Change(actionEconomy, 1);

    public void RevokeFrom(ActionEconomy actionEconomy) => Change(actionEconomy, -1);

    private void Change(ActionEconomy actionEconomy, int by)
    {
        var config = actionEconomy.Config;
        foreach (var attackType in Blueprint.AttackTypes)
        {
            if (attackType.Equals(AttackType.Melee))
                config.MaxMeleeAttackActions += by;

            if (attackType.Equals(AttackType.Ranged))
                config.MaxRangedAttackActions += by;
        }
    }
}
