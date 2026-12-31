using System.Linq;
using LowAgeCommon.Extensions;

/// <summary>
/// What the icons of the available actions tell when hovered: the action, and when it can still be taken, as the actor's
/// action economy has it.
/// </summary>
public static class ActionHints
{
    public static string Movement(ActionEconomy economy) => Lines("Can move.",
        "It may move several times, while at least 1 movement is left.",
        economy.Config.CanMoveAfterAnyAction ? "" : "It can't move after an attack or an ability.");

    public static string Attack(ActionEconomy economy, AttackType type)
    {
        var isMelee = type.Equals(AttackType.Melee);
        var afterAnyMove = isMelee
            ? economy.Config.MeleeAttackActionAllowedAfterMinimumMovement
            : economy.Config.RangedAttackActionAllowedAfterMinimumMovement;
        return Lines(isMelee ? "Can make a melee attack." : "Can make a ranged attack.",
            economy.Config.MovementAllowed is false ? ""
            : afterAnyMove ? "Also after moving."
            : $"Not after moving more than {Step(economy)}.",
            "Afterwards it can't move or take another kind of action.");
    }

    public static string Ability(ActionEconomy economy)
    {
        if (economy.IsPlanning)
            return Lines("Can use a planning ability.",
                "This is then its action for the turn: it doesn't act in the action phase.");

        return Lines("Can use an ability.",
            economy.Config.MovementAllowed is false ? ""
            : economy.MovedTooFarForAbilities
                ? $"It moved more than {Step(economy)}: only abilities with the movement icon on their button can still be used."
                : $"Not after moving more than {Step(economy)}, except abilities with the movement icon on their button.",
            "Afterwards it can't move or take another kind of action.");
    }

    private static string Step(ActionEconomy economy) => economy.Config.MinimumAllowedMovement is var tiles and 1
        ? $"{tiles} tile"
        : $"{economy.Config.MinimumAllowedMovement} tiles";

    private static string Lines(string title, params string[] rules) => $"{title}\n\n" + string.Join("\n", rules
        .Where(rule => rule.Length > 0).Select(rule => rule.WrapToLines(Constants.MaxTooltipCharCount)));
}
