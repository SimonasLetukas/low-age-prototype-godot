namespace LowAgeCore;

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

    /// <summary>Its owner (an actor) gets the extra attack.</summary>
    public override void StartInGame(GameNotifications notifications)
    {
        if (Owner is Actor actor)
            GrantTo(actor.ActionEconomy);
    }

    /// <summary>The extra attack is revoked, then it stops listening.</summary>
    protected override void LeaveGame(GameNotifications notifications)
    {
        if (Owner is Actor actor)
            RevokeFrom(actor.ActionEconomy);
        base.LeaveGame(notifications);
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
