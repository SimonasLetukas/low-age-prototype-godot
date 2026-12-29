namespace LowAgeCore;

/// <summary>
/// A unit's movement. What is left never exceeds its maximum as it is now by more than the search increment it is
/// restored with (<see cref="MovementRules.SearchIncrement"/>), so a unit slowed after its movement was restored is
/// slowed at once. It gets back what a slow took when the slow ends before it moves; a move is spent from what the slow
/// left, so it gets no further in several moves than in one. Movement given for a time (e.g. by a Temple, on top of the
/// maximum it raises) is spent as the rest: the lasting amount goes below 0 by as much, so what is left is never more
/// than was given and not yet used.
/// </summary>
public class MovementStat(Data.CombatStat blueprint) : CombatStat(blueprint)
{
    private float MostLeft => GetMax() + MovementRules.SearchIncrement;

    /// <summary>What temporary modifications give on top of the lasting amount.</summary>
    private float GivenForATime => Math.Max(GetModified(0, BaseMaxAmount, Modifications).NewCurrent, 0);

    protected override float LeastLastingAmount => base.LeastLastingAmount - GivenForATime;

    public override void Apply(Modification modification, bool applyToBaseValue)
    {
        if (applyToBaseValue && modification is StatModification { StatType: var type } && type.Equals(StatType))
            BaseCurrentAmount = Math.Min(BaseCurrentAmount, MostLeft - GivenForATime);

        base.Apply(modification, applyToBaseValue);
    }

    protected override float GetCurrent() => Math.Min(base.GetCurrent(), MostLeft);
}
