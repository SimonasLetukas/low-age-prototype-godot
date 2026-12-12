using System;
using System.Collections.Generic;
using System.Linq;

namespace LowAgeCore;

/// <summary>
/// Progress of an entity being built (the <see cref="Data.Buildable"/> behaviour): its cost, what has been paid so far and the helpers
/// building it, each with their own help efficiency. Every progress step pays part of the non-consumable cost from
/// the builder's stockpile, scaled by the helpers' combined efficiency, and grows the entity's vitals proportionally.
/// </summary>
/// <typeparam name="THelper">Whatever is helping to build (the build ability).</typeparam>
public class Buildable<THelper> : Behaviour, IClassFromBlueprint<Data.Buildable> where THelper : notnull
{
    /// <summary>A progress step paid part of the cost; the entity's vitals grew by these amounts.</summary>
    public event Action<int, int> ProgressUpdated = delegate { };

    /// <summary>The cost is paid completely (raised again by a step after completion).</summary>
    public event Action Completed = delegate { };

    /// <summary>A helper started or stopped helping.</summary>
    public event Action HelpersChanged = delegate { };

    public new Data.Buildable Blueprint { get; }
    public Dictionary<THelper, float> Helpers { get; } = new();
    public List<Payment> TotalCost { get; private set; } = [];
    public IReadOnlyList<Payment> PaidSoFar => _paidCost;

    private readonly IResourceService _resources;
    private List<Payment> _nonConsumableCost = [];
    private List<Payment> _paidCost = [];

    public Buildable(Data.Buildable blueprint, IResourceService resources) : base(blueprint)
    {
        Blueprint = blueprint;
        _resources = resources;
    }

    public void SetTotalCost(IList<Payment> cost)
    {
        TotalCost = cost.ToList();
        _nonConsumableCost = _resources.GetNonConsumableResources(cost).ToList();
    }

    /// <summary>The helper helps with the given efficiency.</summary>
    public void AddHelper(THelper helper, float efficiency)
    {
        Helpers[helper] = efficiency;
        HelpersChanged();
    }

    public void RemoveHelper(THelper helper)
    {
        Helpers.Remove(helper);
        HelpersChanged();
    }

    public void ClearHelpers() => Helpers.Clear();

    /// <summary>
    /// Pays the next part of the cost from the stockpile (see <see cref="Advance"/>) for the entity being built, and
    /// tells how its vitals grew and whether it is complete.
    /// </summary>
    public void UpdateProgress(IList<Payment> nonConsumableStockpile, float? efficiencyFactor)
    {
        var maxHealth = 0;
        var maxShields = 0;
        if (Owner is Actor actor)
        {
            maxHealth = actor.Stats.HasHealth ? actor.Stats.Health!.MaxAmount : 0;
            maxShields = actor.Stats.HasShields ? actor.Stats.Shields!.MaxAmount : 0;
        }

        var step = Advance(nonConsumableStockpile, efficiencyFactor, maxHealth, maxShields);

        if (step.WasAlreadyComplete)
        {
            Completed();
            return;
        }

        ProgressUpdated(step.DeltaGainedHealth, step.DeltaGainedShields);

        if (step.Completed)
            Completed();
    }

    /// <summary>
    /// Only checks the amount of helpers, not whether a specific helper is already helping.
    /// </summary>
    public bool CanAddNewHelper() => Blueprint.MaximumHelpers < 0 || Helpers.Count < Blueprint.MaximumHelpers;

    public IList<Payment> GetRemainingCost() => _resources.SubtractResources(_nonConsumableCost, _paidCost, true);

    /// <returns>Number of progress steps (turns) until the cost is paid, <see cref="int.MaxValue"/> if never.</returns>
    public int GetRemainingProductionLength(IList<Payment> nonConsumableStockpile, HashSet<THelper> skippedHelpers)
    {
        if (GetResourcesSum(nonConsumableStockpile) <= 0)
            return int.MaxValue;

        var isPaymentComplete = _resources.IsPaymentComplete(_nonConsumableCost, _paidCost);
        if (isPaymentComplete)
            return 0;

        var helpers = Helpers
            .Where(h => skippedHelpers.Contains(h.Key) is false)
            .ToDictionary();

        if (helpers.Count <= 0)
            return int.MaxValue;

        var simulatedPaidCost = _paidCost.ToList();
        var counter = 0;

        while (_resources.IsPaymentComplete(_nonConsumableCost, simulatedPaidCost) is false)
        {
            for (var i = 0; i < helpers.Count; i++)
            {
                var progress = CalculateProgressStep(simulatedPaidCost, nonConsumableStockpile, null,
                    skippedHelpers);

                simulatedPaidCost = progress.NewPaidSoFar.ToList();
            }

            if (counter > 100)
            {
                counter = int.MaxValue;
                break;
            }

            counter++;
        }

        return counter;
    }

    /// <summary>
    /// Average efficiency factor of all the current helpers: the main builder (the most efficient one) works at full
    /// efficiency, each further helper adds its efficiency multiplied by all the previous ones.
    /// </summary>
    public float CalculateEfficiencyFactor(HashSet<THelper> skippedHelpers)
    {
        var helpers = Helpers
            .Where(h => skippedHelpers.Contains(h.Key) is false)
            .ToDictionary();

        var helperEfficiencies = helpers.Values
            .OrderDescending()
            .Skip(1); // First one is the main builder so it does not suffer from efficiency loss

        float currentProductionFactor = 1;
        float summedProductionBonus = 1;

        foreach (var helperEfficiency in helperEfficiencies)
        {
            currentProductionFactor *= helperEfficiency;
            summedProductionBonus += currentProductionFactor;
        }

        return MathF.Round(summedProductionBonus / helpers.Count, 4);
    }

    /// <summary>
    /// Pays the next part of the cost from the stockpile.
    /// </summary>
    /// <param name="efficiencyFactor">Null to calculate it from the current helpers.</param>
    /// <param name="maxHealth">Maximum health of the entity being built (0 if it has none).</param>
    /// <param name="maxShields">Maximum shields of the entity being built (0 if it has none).</param>
    public Step Advance(IList<Payment> nonConsumableStockpile, float? efficiencyFactor, int maxHealth, int maxShields)
    {
        if (_resources.IsPaymentComplete(_nonConsumableCost, _paidCost))
            return new Step { WasAlreadyComplete = true, Completed = true };

        var previousPaidCost = _paidCost;
        var progress = CalculateProgressStep(_paidCost, nonConsumableStockpile, efficiencyFactor, []);
        _paidCost = progress.NewPaidSoFar.ToList();

        return new Step
        {
            WasAlreadyComplete = false,
            Completed = progress.Completed,
            DeltaGainedHealth = CalculateDeltaGainedValue(maxHealth, previousPaidCost, progress.Completed),
            DeltaGainedShields = CalculateDeltaGainedValue(maxShields, previousPaidCost, progress.Completed),
        };
    }

    /// <summary>
    /// Income the builder's player currently puts into this entity: the non-consumable part of their actual income
    /// for the cost's resources.
    /// </summary>
    public List<Payment> GetAppliedIncome(Player player)
    {
        var efficiencyFactor = CalculateEfficiencyFactor([]);
        var actualIncome = _resources.GetActualPlayerIncome(player, efficiencyFactor, Helpers.Count);
        var nonConsumableIncome = _resources.GetNonConsumableResources(actualIncome);
        var filteredIncome = nonConsumableIncome
            .Where(i => _nonConsumableCost.Any(c => c.Resource.Equals(i.Resource)))
            .ToList();

        return filteredIncome;
    }

    private ProgressStep CalculateProgressStep(IList<Payment> paidSoFar, IList<Payment> nonConsumableStockpile,
        float? efficiencyFactor, HashSet<THelper> skippedHelpers)
    {
        var isPaymentComplete = _resources.IsPaymentComplete(_nonConsumableCost, paidSoFar);
        if (isPaymentComplete)
            return new ProgressStep
            {
                NewPaidSoFar = paidSoFar,
                Completed = true
            };

        efficiencyFactor ??= CalculateEfficiencyFactor(skippedHelpers);
        var (_, updatedPaidSoFar) = _resources.SimulatePayment(_nonConsumableCost,
            nonConsumableStockpile, paidSoFar, efficiencyFactor.Value);

        return new ProgressStep
        {
            NewPaidSoFar = updatedPaidSoFar,
            Completed = _resources.IsPaymentComplete(_nonConsumableCost, updatedPaidSoFar)
        };
    }

    /// <summary>
    /// How much of a vital (health, shields) is gained for the newly paid resources. The entity starts with 1, so
    /// that point is not gained again on completion.
    /// </summary>
    private int CalculateDeltaGainedValue(int maxValue, IList<Payment> previousPaidCost, bool completed)
    {
        var previousPaidCostSum = GetResourcesSum(previousPaidCost);
        var paidCostSum = GetResourcesSum(_paidCost);
        var totalCostSum = GetResourcesSum(_nonConsumableCost);

        var previouslyGainedValue = (maxValue * previousPaidCostSum) / totalCostSum;
        var newGainedValue = (maxValue * paidCostSum) / totalCostSum;
        var completedOffset = completed ? 1 : 0;
        var deltaGainedValue = Math.Max(newGainedValue - previouslyGainedValue - completedOffset, 0);
        return deltaGainedValue;
    }

    private static int GetResourcesSum(IEnumerable<Payment> resources) => resources
        .Select(r => r.Amount)
        .Sum();

    public readonly struct Step
    {
        /// <summary>The cost was already paid before this step, nothing was paid or gained.</summary>
        public required bool WasAlreadyComplete { get; init; }
        public required bool Completed { get; init; }
        public int DeltaGainedHealth { get; init; }
        public int DeltaGainedShields { get; init; }
    }

    private readonly struct ProgressStep
    {
        public required IList<Payment> NewPaidSoFar { get; init; }
        public required bool Completed { get; init; }
    }
}
