using System;
using System.Collections.Generic;
using System.Linq;
using Godot;
using LowAgeCommon.Extensions;
using LowAgeData.Domain.Behaviours;
using LowAgeData.Domain.Common;
using Newtonsoft.Json;

public partial class BuildableNode : BehaviourNode, INodeFromBlueprint<Buildable>
{
    private const string ScenePath = @"res://app/shared/game/behaviours/BuildableNode.tscn";
    private static BuildableNode Instance() => (BuildableNode) GD.Load<PackedScene>(ScenePath).Instantiate();
    public static BuildableNode InstantiateAsChild(Buildable blueprint, Node parentNode, EntityNode parentEntity)
    {
        var behaviour = Instance();
        parentNode.AddChild(behaviour);
        behaviour.Parent = parentEntity;
        behaviour.SetBlueprint(blueprint);
        return behaviour;
    }
    
    public event Action<(int DeltaGainedHealth, int DeltaGainedShields)> Updated = delegate { };
    public event Action Completed = delegate { };
    
    public Dictionary<BuildNode, float> Helpers { get; } = new();
    public List<Payment> TotalCost { get; private set; } = [];
    private List<Payment> NonConsumableCost { get; set; } = [];
    private List<Payment> PaidCost { get; set; } = [];
    public IReadOnlyList<Payment> PaidSoFar => PaidCost;

    private Buildable Blueprint { get; set; } = null!;
    
    public void SetBlueprint(Buildable blueprint)
    {
        Blueprint = blueprint;
        base.SetBlueprint(blueprint);
    }

    public void SetTotalCost(IList<Payment> cost)
    {
        TotalCost = cost.ToList();
        NonConsumableCost = Context.Resources.GetNonConsumableResources(cost).ToList();
    }

    public ValidationResult IsPlacementValid(IList<Tiles.TileInstance?> tiles) => ValidationHandler
        .Validate(Blueprint.PlacementValidators, Context)
        .With(tiles.WhereNotNull())
        .Handle();

    /// <summary>
    /// This method assumes that <see cref="Helpers"/> was already checked to see if the desired helper is already
    /// helping, i.e. this method only checks for the amount of helpers, not whether a specific helper is helping.
    /// </summary>
    public bool CanAddNewHelper() => Blueprint.MaximumHelpers < 0 || Helpers.Count < Blueprint.MaximumHelpers;
    
    public int GetRemainingProductionLength(IList<Payment> nonConsumableStockpile, HashSet<BuildNode> skippedHelpers)
    {
        if (GetResourcesSum(nonConsumableStockpile) <= 0)
            return int.MaxValue;
        
        var isPaymentComplete = Context.Resources.IsPaymentComplete(NonConsumableCost, PaidCost);
        if (isPaymentComplete)
            return 0;

        var helpers = Helpers
            .Where(h => skippedHelpers.Contains(h.Key) is false)
            .ToDictionary();
        
        if (helpers.Count <= 0)
            return int.MaxValue;
        
        var simulatedPaidCost = PaidCost.ToList();
        var counter = 0;

        while (Context.Resources.IsPaymentComplete(NonConsumableCost, simulatedPaidCost) is false)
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

    public void UpdateDescription(IList<Payment> nonConsumableStockpile)
    {
        var helperText = Helpers.Count == 1 ? "1 helper is" : $"{Helpers.Count} helpers are";
        var remainingUpdateCount = GetRemainingProductionLength(nonConsumableStockpile, []);
        var remainingUpdateText = remainingUpdateCount == int.MaxValue ? "too many" : remainingUpdateCount.ToString();
        var appliedIncomeText = Context.Resources.StringifyResources(GetAppliedIncome());
        var remainingCostText = Context.Resources.StringifyResources(Context.Resources.SubtractResources(NonConsumableCost, 
            PaidCost, true));
        
        var allyText = $"{helperText} currently working to finish this in " +
                       $"{remainingUpdateText} turns (with a combined production of " +
                       $"{appliedIncomeText}, which is used to cover " + 
                       $"the remaining {remainingCostText} production).\n\n" + Blueprint.Description;
        var enemyText = $"{helperText} currently working to finish this by covering " + 
                        $"the remaining {remainingCostText} production.\n\n" + Blueprint.Description;
        Description = Players.Instance.IsCurrentPlayerAllyTo(Parent.Player) ? allyText : enemyText;
    }
    
    /// <summary>
    /// Calculates the average efficiency factor given all the current helpers
    /// </summary>
    public float CalculateEfficiencyFactor(HashSet<BuildNode> skippedHelpers)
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
    
    public void UpdateProgress(IList<Payment> nonConsumableStockpile, float? efficiencyFactor)
    {
        var isPaymentComplete = Context.Resources.IsPaymentComplete(NonConsumableCost, PaidCost);
        
        if (Log.DebugEnabled)
            Log.Info(nameof(BuildableNode), nameof(UpdateProgress), 
                $"A helper wants to update building progress on {this}: stockpile " +
                $"'{JsonConvert.SerializeObject(nonConsumableStockpile)}', paid cost " +
                $"'{JsonConvert.SerializeObject(PaidCost)}', total cost '{JsonConvert.SerializeObject(TotalCost)}', " +
                $"is payment complete {isPaymentComplete}, helpers {Helpers.Count}, efficiency factor " +
                $"{CalculateEfficiencyFactor([])}");
        
        if (isPaymentComplete)
        {
            UpdateDescription(nonConsumableStockpile);
            Completed();
            return;
        }

        var previousPaidCost = PaidCost;
        var progress = CalculateProgressStep(PaidCost, nonConsumableStockpile, efficiencyFactor, []);
        PaidCost = progress.NewPaidSoFar.ToList();
        
        if (Log.DebugEnabled)
            Log.Info(nameof(BuildableNode), nameof(UpdateProgress), 
                $"Updated building progress on {this}: {JsonConvert.SerializeObject(progress)}");

        UpdateVitals(previousPaidCost, progress.Completed);
        UpdateDescription(nonConsumableStockpile);
        
        if (progress.Completed)
            Completed();
    }
    
    private ProgressStep CalculateProgressStep(IList<Payment> paidSoFar, IList<Payment> nonConsumableStockpile,
        float? efficiencyFactor, HashSet<BuildNode> skippedHelpers)
    {
        var isPaymentComplete = Context.Resources.IsPaymentComplete(NonConsumableCost, paidSoFar);
        if (isPaymentComplete)
            return new ProgressStep
            {
                NewPaidSoFar = paidSoFar,
                Completed = true
            };

        efficiencyFactor ??= CalculateEfficiencyFactor(skippedHelpers);
        var (_, updatedPaidSoFar) = Context.Resources.SimulatePayment(NonConsumableCost,
            nonConsumableStockpile, paidSoFar, efficiencyFactor.Value);

        return new ProgressStep
        {
            NewPaidSoFar = updatedPaidSoFar,
            Completed = Context.Resources.IsPaymentComplete(NonConsumableCost, updatedPaidSoFar)
        };
    }

    private void UpdateVitals(IList<Payment> previousPaidCost, bool completed)
    {
        var maxHealth = 0;
        var maxShields = 0;
        if (Parent is ActorNode actor)
        {
            maxHealth = actor.HasHealth ? actor.Health!.MaxAmount : 0;
            maxShields = actor.HasShields ? actor.Shields!.MaxAmount : 0;
        }
        
        var deltaGainedHealth = CalculateDeltaGainedValue(maxHealth, previousPaidCost, completed);
        var deltaGainedShields = CalculateDeltaGainedValue(maxShields, previousPaidCost, completed);
        
        if (Log.DebugEnabled)
            Log.Info(nameof(BuildableNode), nameof(UpdateVitals), 
                $"Building progress updates vitals on {this}: previous paid cost " +
                $"'{JsonConvert.SerializeObject(previousPaidCost)}', current paid cost " +
                $"{JsonConvert.SerializeObject(PaidCost)}, is complete {completed}. Gained health " +
                $"{deltaGainedHealth} and shields {deltaGainedShields}.");
        
        Updated((deltaGainedHealth, deltaGainedShields));
    }

    /// <summary>
    /// Calculates how much value of vitals should be gained depending on the amount of paid resources
    /// </summary>
    private int CalculateDeltaGainedValue(int maxValue, IList<Payment> previousPaidCost, bool completed)
    {
        var previousPaidCostSum = GetResourcesSum(previousPaidCost);
        var paidCostSum = GetResourcesSum(PaidCost);
        var totalCostSum = GetResourcesSum(NonConsumableCost);
        
        var previouslyGainedValue = (maxValue * previousPaidCostSum) / totalCostSum;
        var newGainedValue = (maxValue * paidCostSum) / totalCostSum;
        var completedOffset = completed ? 1 : 0;
        var deltaGainedValue = Math.Max(newGainedValue - previouslyGainedValue - completedOffset, 0);
        return deltaGainedValue;
    }

    private static int GetResourcesSum(IList<Payment> resources) => resources
        .Select(r => r.Amount)
        .Sum();

    private List<Payment> GetAppliedIncome()
    {
        var efficiencyFactor = CalculateEfficiencyFactor([]);
        var actualIncome = Context.Resources.GetActualPlayerIncome(Parent.Player, efficiencyFactor, Helpers.Count);
        var nonConsumableIncome = Context.Resources.GetNonConsumableResources(actualIncome);
        var filteredIncome = nonConsumableIncome
            .Where(i => NonConsumableCost.Any(c => c.Resource.Equals(i.Resource)))
            .ToList();
        
        return filteredIncome;
    }
    
    private readonly struct ProgressStep
    {
        public required IList<Payment> NewPaidSoFar { get; init; }
        public required bool Completed { get; init; }
    }
}
