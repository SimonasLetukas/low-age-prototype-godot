namespace LowAgeCore;

/// <summary>
/// A unit's movement. What is left never exceeds its maximum as it is now by more than the search increment it is
/// restored with (<see cref="MovementRules.SearchIncrement"/>), so a unit slowed after its movement was restored is
/// slowed at once. It gets back what a slow took when the slow ends before it moves; a move is spent from what the slow
/// left, so it gets no further in several moves than in one.
/// </summary>
public class MovementStat(Data.CombatStat blueprint) : CombatStat(blueprint)
{
    private float MostLeft => GetMax() + MovementRules.SearchIncrement;

    public override void Apply(Modification modification, bool applyToBaseValue)
    {
        if (applyToBaseValue && modification is StatModification { StatType: var type } && type.Equals(StatType))
            BaseCurrentAmount = Math.Min(BaseCurrentAmount, MostLeft);

        base.Apply(modification, applyToBaseValue);
    }

    protected override float GetCurrent() => Math.Min(base.GetCurrent(), MostLeft);
}
