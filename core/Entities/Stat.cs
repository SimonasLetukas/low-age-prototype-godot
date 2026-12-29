using System;
using System.Collections.Generic;
using System.Linq;

namespace LowAgeCore;

/// <summary>
/// Runtime value of an actor's <see cref="Data.Stat"/>: base current/max amounts plus temporary
/// <see cref="Modification"/>s layered on top (set, then add/subtract, then multiply).
/// </summary>
public abstract class Stat : IClassFromBlueprint<Data.Stat>
{
    public event Action<Stat> Updated = delegate { };

    protected List<Modification> Modifications { get; } = [];

    public Data.Stat Blueprint { get; }
    private bool HasCurrent => Blueprint.HasCurrent;

    public float CurrentAmount => HasCurrent ? GetCurrent() : GetMax();
    public int MaxAmount => GetMax();

    protected float BaseCurrentAmount { get; set; }
    protected int BaseMaxAmount { get; set; }

    protected Stat(Data.Stat blueprint)
    {
        Blueprint = blueprint;
        BaseCurrentAmount = Blueprint.MaxAmount;
        BaseMaxAmount = Blueprint.MaxAmount;
    }

    /// <summary>
    /// Its lasting amounts become the other's present ones (temporary modifications included), and stay so whatever
    /// becomes of the other.
    /// </summary>
    /// <param name="other">A stat of the same blueprint.</param>
    public virtual void TakeAmountsOf(Stat other)
    {
        BaseCurrentAmount = other.CurrentAmount;
        BaseMaxAmount = other.MaxAmount;
    }

    public virtual void Apply(Change what, float amount) => Updated(this);

    public virtual void Apply(Modification modification, bool applyToBaseValue) => Updated(this);

    public virtual void Remove(Modification modification) => Updated(this);

    protected virtual float GetCurrent() => GetModified(BaseCurrentAmount, BaseMaxAmount, Modifications).NewCurrent;

    protected virtual int GetMax() => GetModified(BaseCurrentAmount, BaseMaxAmount, Modifications).NewMax;

    protected static (float NewCurrent, int NewMax) GetUpdated(Change what, float amount, float currentAmount,
        float maxAmount)
    {
        var (newCurrent, newMax) = what switch
        {
            _ when what.Equals(Change.AddMax) => (currentAmount, maxAmount + amount),
            _ when what.Equals(Change.AddCurrent) => (currentAmount + amount, maxAmount),
            _ when what.Equals(Change.SubtractMax) => (currentAmount, maxAmount - amount),
            _ when what.Equals(Change.SubtractCurrent) => (currentAmount - amount, maxAmount),
            _ when what.Equals(Change.SetMax) => (currentAmount, amount),
            _ when what.Equals(Change.SetCurrent) => (amount, maxAmount),
            _ when what.Equals(Change.MultiplyMax) => (currentAmount, maxAmount * amount),
            _ when what.Equals(Change.MultiplyCurrent) => (currentAmount * amount, maxAmount),
            _ => (currentAmount, maxAmount),
        };

        return (newCurrent, (int)newMax);
    }

    /// <summary>A maximum with the modifications on top of it, for what is no stat (e.g. a size).</summary>
    internal static int ModifiedMax(int maxAmount, IEnumerable<Modification> modifications)
        => WithModifications(maxAmount, maxAmount, modifications).NewMax;

    protected (float NewCurrent, int NewMax) GetModified(float currentAmount, int maxAmount,
        IEnumerable<Modification> modifications)
    {
        (currentAmount, maxAmount) = WithModifications(currentAmount, maxAmount, modifications);

        if (Blueprint.AllowsOverflow is false)
            currentAmount = Math.Min(currentAmount, maxAmount);

        return (currentAmount, maxAmount);
    }

    private static (float NewCurrent, int NewMax) WithModifications(float currentAmount, int maxAmount,
        IEnumerable<Modification> modifications)
    {
        foreach (var modification in modifications
                     .OrderByDescending(m => m.Change.DoesSet())
                     .ThenByDescending(m => m.Change.DoesAdd() || m.Change.DoesSubtract())
                     .ThenByDescending(m => m.Change.DoesMultiply()))
        {
            (currentAmount, maxAmount) = GetUpdated(modification.Change, modification.Amount, currentAmount, maxAmount);
        }

        return (currentAmount, maxAmount);
    }
}
