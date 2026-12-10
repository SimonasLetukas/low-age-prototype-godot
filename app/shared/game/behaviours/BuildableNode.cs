using System;
using System.Collections.Generic;
using System.Linq;
using Godot;
using LowAgeCommon.Extensions;
using Newtonsoft.Json;

public partial class BuildableNode : BehaviourNode
{
    private const string ScenePath = @"res://app/shared/game/behaviours/BuildableNode.tscn";
    public static BuildableNode InstantiateAsChild(Buildable<Core.Ability> behaviour, Node parentNode, EntityNode parentEntity) 
        => InstantiateAsChild<BuildableNode>(ScenePath, behaviour, parentNode, parentEntity);

    public event Action<(int DeltaGainedHealth, int DeltaGainedShields)> Updated = delegate { };
    public event Action Completed = delegate { };
    
    public Dictionary<Core.Ability, float> Helpers => Progress.Helpers;
    public List<Payment> TotalCost => Progress.TotalCost;
    public IReadOnlyList<Payment> PaidSoFar => Progress.PaidSoFar;

    public Buildable<Core.Ability> Progress => (Buildable<Core.Ability>)Behaviour;
    private Buildable Blueprint => Progress.Blueprint;

    public void SetTotalCost(IList<Payment> cost) => Progress.SetTotalCost(cost);

    /// <inheritdoc cref="Buildable{THelper}.CanAddNewHelper"/>
    public bool CanAddNewHelper() => Progress.CanAddNewHelper();
    
    public int GetRemainingProductionLength(IList<Payment> nonConsumableStockpile, HashSet<Core.Ability> skippedHelpers)
        => Progress.GetRemainingProductionLength(nonConsumableStockpile, skippedHelpers);

    public void UpdateDescription(IList<Payment> nonConsumableStockpile)
    {
        var helperText = Helpers.Count == 1 ? "1 helper is" : $"{Helpers.Count} helpers are";
        var remainingUpdateCount = GetRemainingProductionLength(nonConsumableStockpile, []);
        var remainingUpdateText = remainingUpdateCount == int.MaxValue ? "too many" : remainingUpdateCount.ToString();
        var appliedIncomeText = Context.Resources.StringifyResources(Progress.GetAppliedIncome(Parent.Player));
        var remainingCostText = Context.Resources.StringifyResources(Progress.GetRemainingCost());
        
        var allyText = $"{helperText} currently working to finish this in " +
                       $"{remainingUpdateText} turns (with a combined production of " +
                       $"{appliedIncomeText}, which is used to cover " + 
                       $"the remaining {remainingCostText} production).\n\n" + Blueprint.Description;
        var enemyText = $"{helperText} currently working to finish this by covering " + 
                        $"the remaining {remainingCostText} production.\n\n" + Blueprint.Description;
        Description = Players.Instance.IsCurrentPlayerAllyTo(Parent.Player) ? allyText : enemyText;
    }
    
    /// <inheritdoc cref="Buildable{THelper}.CalculateEfficiencyFactor"/>
    public float CalculateEfficiencyFactor(HashSet<Core.Ability> skippedHelpers) 
        => Progress.CalculateEfficiencyFactor(skippedHelpers);
    
    /// <summary>
    /// Shows the progress: the actor grows its vitals and completes (still node-side) and the description updates.
    /// </summary>
    public override void OnStarted()
    {
        Progress.ProgressUpdated += OnProgressUpdated;
        Progress.Completed += OnProgressCompleted;
        Progress.HelpersChanged += OnHelpersChanged;
    }

    public override void _ExitTree()
    {
        Progress.ProgressUpdated -= OnProgressUpdated;
        Progress.Completed -= OnProgressCompleted;
        Progress.HelpersChanged -= OnHelpersChanged;
        
        base._ExitTree();
    }

    private IList<Payment> NonConsumableStockpile => Context.Resources.GetNonConsumableResources(
        Context.Resources.GetCurrentPlayerStockpile(Parent.Player));

    private void OnProgressUpdated(int deltaGainedHealth, int deltaGainedShields)
    {
        Updated((deltaGainedHealth, deltaGainedShields));
        UpdateDescription(NonConsumableStockpile);
    }

    private void OnProgressCompleted()
    {
        UpdateDescription(NonConsumableStockpile);
        Completed();
    }

    private void OnHelpersChanged() => UpdateDescription(NonConsumableStockpile);
}
