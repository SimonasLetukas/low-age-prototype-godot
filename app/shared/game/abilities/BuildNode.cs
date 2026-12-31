using System;
using System.Collections.Generic;
using System.Linq;
using Godot;
using LowAgeCommon;
using LowAgeCommon.Extensions;
using Newtonsoft.Json;

public partial class BuildNode : ActiveAbilityNode<BuildRequest, BuildFocus>, 
    INodeFromBlueprint<Data.Build>, IAbilityHasSelection, IAbilityHasTargetArea
{
    private const string ScenePath = @"res://app/shared/game/abilities/BuildNode.tscn";
    private static BuildNode Instance() => CachedResources.Instantiate<BuildNode>(ScenePath);
    public static BuildNode InstantiateAsChild(Core.Ability core, Data.Build blueprint, Node parentNode, ActorNode owner)
    {
        var ability = Instance();
        ability.Ability = core;
        ability.OwnerActor = owner;
        parentNode.AddChild(ability);
        ability.SetBlueprint(blueprint);
        return ability;
    }

    public IList<Selection<EntityId>> Selection { get; private set; } = null!;
    
    private Core.Build Build => (Core.Build)Ability;

    public void SetBlueprint(Data.Build blueprint)
    {
        base.SetBlueprint(blueprint);
        Selection = Build.Selection;
    }

    public bool WholeMapIsTargeted() => Build.WholeMapIsTargeted;

    public IEnumerable<Vector2Int> GetTargetPositions(EntityNode caster) => Build.GetTargetPositions();

    public IEnumerable<Core.Tile>? GetTargetTiles(EntityNode caster) => Build.GetTargetTiles();

    public IEnumerable<Vector2> GetGlobalPositionsOfFocusedTargets()
    {
        var globalPositions = new List<Vector2>();
        foreach (var focus in FocusQueue)
        {
            var entityToBuild = Context.Entities.GetEntityById(focus.EntityToBuildId);
            if (entityToBuild is null)
                continue;
            
            globalPositions.Add(entityToBuild.GlobalPosition);
        }
        
        return globalPositions;
    }

    public IList<Payment> GetSelectableItemCost(Id selectableItemId)
    {
        var item = Selection.First(x => x.Name.Equals(selectableItemId));
        return item.Cost;
    }

    public string GetSelectableItemText(Id selectableItemId)
    {
        var item = Selection.First(x => x.Name.Equals(selectableItemId));
        var entity = ContentData.Instance.GetEntityBlueprintById(item.Name);

        var cost = item.Cost.Aggregate(string.Empty, (current, payment) 
            => current + $"{payment.Amount} " +
               $"{ContentData.Instance.Blueprint.Resources.First(x => x.Id.Equals(payment.Resource)).DisplayName}, ");
        cost = cost.Remove(cost.Length - 2);

        var research = string.Empty;
        var missingResearch = Build.MissingResearchFor(item);
        if (missingResearch.Any())
        {
            research += "\nResearch needed: ";
            research = missingResearch.Aggregate(research, (current, researchId)
                => current + $"{Context.Research.GetResearchById(researchId).DisplayName}, ");
            research = research.Remove(research.Length - 2);
        }

        var stockpile = Context.Resources.GetCurrentPlayerStockpile(OwnerActor.Player);
        var turnsNeeded = Context.Resources.SimulateProductionLength(item.Cost, stockpile, [], 1);
        
        var turns = turnsNeeded == int.MaxValue
            ? "too long"
            : $"{turnsNeeded} turn(s) to produce";
        var finish = $"With the current income it will take {turns}.";

        var finalMessage = $"{entity.DisplayName} \n" +
                           $"{research}" +
                           $"\nCost: {cost}." + 
                           $"\n\n{finish}\n\n" + 
                           $"{entity.Description}";
        
        return finalMessage.WrapToLines(Constants.MaxTooltipCharCount);
    }

    /// <inheritdoc cref="Core.Build.IsSelectable"/>
    public bool IsSelectableItemDisabled(Id selectableItemId) => Build.IsSelectable((EntityId)selectableItemId) is false;

    /// <inheritdoc cref="Core.Build.CanAfford"/>
    public bool IsSelectableItemAffordable(Id selectableItemId) => Build.CanAfford((EntityId)selectableItemId);
}
