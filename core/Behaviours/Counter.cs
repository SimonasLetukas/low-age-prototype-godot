namespace LowAgeCore;

/// <summary>
/// Counts from nothing up to its maximum, changed by effects (<see cref="ModifyCounter"/>). Counting up to its trigger
/// amount (or a multiple of it, with <see cref="Data.Counter.TriggerAtMultiples"/>) runs its effects from its owner, once
/// for each such amount reached or passed; counting down runs nothing, so an amount counted up to again runs them again.
/// With <see cref="Data.Counter.SelfRemoveAfterAmountReached"/> it goes once at its maximum, after those effects. All
/// counts share its duration (<see cref="Data.Counter.SeparateDurations"/> isn't implemented, refused by a content
/// check).
/// </summary>
public class Counter : Behaviour, IClassFromBlueprint<Data.Counter>
{
    public new Data.Counter Blueprint { get; }

    /// <summary>How much it counted: nothing when it starts.</summary>
    public int Amount { get; private set; }

    public Counter(Data.Counter blueprint) : base(blueprint)
    {
        Blueprint = blueprint;
    }

    /// <summary>How much it counted (see <see cref="Behaviour.Count"/>).</summary>
    public override int Count => Amount;

    /// <summary>Counts to the amount, within nothing and its maximum.</summary>
    public void CountTo(int amount)
    {
        if (IsBeingDestroyed)
            return;

        var previous = Amount;
        Amount = Math.Clamp(amount, 0, Blueprint.MaxAmount);
        if (Amount == previous)
            return;

        var timesReached = TimesReachedBetween(previous, Amount);
        var isAtMaximum = Amount > previous && Amount == Blueprint.MaxAmount;
        RaiseCountChanged();

        for (var i = 0; i < timesReached && IsBeingDestroyed is false; i++)
            HandleEffects(Blueprint.TriggeredEffects);

        if (isAtMaximum && Blueprint.SelfRemoveAfterAmountReached && IsBeingDestroyed is false)
            Remove();
    }

    private int TimesReachedBetween(int previous, int current)
    {
        var trigger = Blueprint.TriggerAmount;
        if (trigger <= 0 || current <= previous)
            return 0;

        return Blueprint.TriggerAtMultiples
            ? current / trigger - previous / trigger
            : previous < trigger && trigger <= current ? 1 : 0;
    }
}
