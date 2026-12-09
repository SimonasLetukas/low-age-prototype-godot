using System;
using System.Collections.Generic;
using System.Linq;
using Godot;
using LowAgeCommon.Extensions;
using LowAgeData.Domain.Behaviours;
using LowAgeData.Domain.Common;
using Newtonsoft.Json;
using Behaviour = LowAgeCore.Behaviours.Behaviour;

public partial class BuildableNode : BehaviourNode, INodeFromBlueprint<Buildable>
{
    private const string ScenePath = @"res://app/shared/game/behaviours/BuildableNode.tscn";
    private static BuildableNode Instance() => CachedResources.Instantiate<BuildableNode>(ScenePath);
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
    
    public Dictionary<BuildNode, float> Helpers => Progress.Helpers;
    public List<Payment> TotalCost => Progress.TotalCost;
    public IReadOnlyList<Payment> PaidSoFar => Progress.PaidSoFar;

    private Buildable<BuildNode> Progress => (Buildable<BuildNode>)Behaviour;
    private Buildable Blueprint { get; set; } = null!;
    
    public void SetBlueprint(Buildable blueprint)
    {
        Blueprint = blueprint;
        base.SetBlueprint(blueprint);
    }

    protected override Behaviour CreateBehaviour() => new Buildable<BuildNode>(Blueprint, Context.Resources);

    public void SetTotalCost(IList<Payment> cost) => Progress.SetTotalCost(cost);

    public ValidationResult IsPlacementValid(IList<Tiles.TileInstance?> tiles) => ValidationHandler
        .Validate(Blueprint.PlacementValidators, Context)
        .With(tiles.WhereNotNull())
        .Handle();

    /// <inheritdoc cref="Buildable{THelper}.CanAddNewHelper"/>
    public bool CanAddNewHelper() => Progress.CanAddNewHelper();
    
    public int GetRemainingProductionLength(IList<Payment> nonConsumableStockpile, HashSet<BuildNode> skippedHelpers)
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
    public float CalculateEfficiencyFactor(HashSet<BuildNode> skippedHelpers) 
        => Progress.CalculateEfficiencyFactor(skippedHelpers);
    
    public void UpdateProgress(IList<Payment> nonConsumableStockpile, float? efficiencyFactor)
    {
        var maxHealth = 0;
        var maxShields = 0;
        if (Parent is ActorNode actor)
        {
            maxHealth = actor.HasHealth ? actor.Health!.MaxAmount : 0;
            maxShields = actor.HasShields ? actor.Shields!.MaxAmount : 0;
        }
        
        var step = Progress.Advance(nonConsumableStockpile, efficiencyFactor, maxHealth, maxShields);
        
        if (Log.DebugEnabled)
            Log.Info(nameof(BuildableNode), nameof(UpdateProgress), 
                $"Building progress on {this}: stockpile '{JsonConvert.SerializeObject(nonConsumableStockpile)}', " +
                $"paid cost '{JsonConvert.SerializeObject(PaidSoFar)}', total cost " +
                $"'{JsonConvert.SerializeObject(TotalCost)}', helpers {Helpers.Count}, step " +
                $"'{JsonConvert.SerializeObject(step)}'.");
        
        if (step.WasAlreadyComplete)
        {
            UpdateDescription(nonConsumableStockpile);
            Completed();
            return;
        }

        Updated((step.DeltaGainedHealth, step.DeltaGainedShields));
        UpdateDescription(nonConsumableStockpile);
        
        if (step.Completed)
            Completed();
    }
}
