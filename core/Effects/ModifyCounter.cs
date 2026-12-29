namespace LowAgeCore;

/// <summary>
/// Adds to, subtracts from or sets the named counters on its targets, each within nothing and its maximum (what counting
/// sets off: <see cref="Counter"/>). Changes of a counter's maximum and multiplications aren't implemented, refused by a
/// content check. Nothing in a dry run.
/// </summary>
public class ModifyCounter : Effect, IClassFromBlueprint<Data.ModifyCounter>
{
    public new Data.ModifyCounter Blueprint { get; }

    public ModifyCounter(Data.ModifyCounter blueprint, EffectChain history, IList<ITarget> initialTargets,
        Player initiatorPlayer, Entity? initiatorEntity)
        : base(blueprint, history, initialTargets, initiatorPlayer, initiatorEntity)
    {
        Blueprint = blueprint;
    }

    /// <summary>Whether counters can be changed so.</summary>
    public static bool IsSupported(Change change) => change.Equals(Change.AddCurrent)
                                                     || change.Equals(Change.SubtractCurrent)
                                                     || change.Equals(Change.SetCurrent);

    public override bool Execute()
    {
        if (IsValidated is false || IsSupported(Blueprint.Change) is false)
            return false;

        foreach (var counter in FoundTargets.OfType<Entity>().SelectMany(entity => entity.Behaviours)
                     .OfType<Counter>()
                     .Where(counter => Blueprint.CountersToModify.Contains(counter.Blueprint.Id))
                     .ToList())
            counter.CountTo(Changed(counter.Amount));

        return true;
    }

    private int Changed(int amount) => Blueprint.Change switch
    {
        var change when change.DoesAdd() => amount + Blueprint.Amount,
        var change when change.DoesSubtract() => amount - Blueprint.Amount,
        _ => Blueprint.Amount
    };

    protected override IList<IFilterItem> GetFilters() => Blueprint.Filters;
}
