using System;
using System.Collections.Generic;
using System.Linq;
using Godot;
using LowAgeCommon;
using LowAgeCommon.Extensions;
using Newtonsoft.Json;
using ResearchAbility = LowAgeData.Research;

public partial class ResearchNode : ActiveAbilityNode<ResearchRequest, ResearchFocus>,
    INodeFromBlueprint<ResearchAbility>, IAbilityHasSelection
{
    private const string ScenePath = @"res://app/shared/game/abilities/ResearchNode.tscn";
    private static ResearchNode Instance() => CachedResources.Instantiate<ResearchNode>(ScenePath);
    public static ResearchNode InstantiateAsChild(Core.Ability core, ResearchAbility blueprint, Node parentNode, ActorNode owner)
    {
        var ability = Instance();
        ability.Ability = core;
        ability.OwnerActor = owner;
        parentNode.AddChild(ability);
        ability.SetBlueprint(blueprint);
        return ability;
    }
    
    public IList<Selection<ResearchId>> Selection { get; private set; } = null!;
    
    private Core.Research Research => (Core.Research)Ability;
    
    public void SetBlueprint(ResearchAbility blueprint)
    {
        base.SetBlueprint(blueprint);
        Selection = Research.Selection;
    }

    public string GetResearchProgressText()
    {
        if (IsActivated is false)
            return string.Empty;

        var focus = FocusQueue.FirstOrDefault();
        if (focus is null || Research.Progress is not { } progress)
            return string.Empty;

        var research = Context.Research.GetResearchById(focus.ResearchId);
        
        var text = $"Currently researching {research.DisplayName} which will finish in " +
                   $"{GetProductionText(progress)}.\n\n" +
                   $"Research effect: {research.Description}";

        return text;
    }
    
    public IList<Payment> GetSelectableItemCost(Id selectableItemId)
    {
        var item = Selection.First(x => x.Name.Equals(selectableItemId));
        return item.Cost;
    }

    public string GetSelectableItemText(Id selectableItemId)
    {
        var item = Selection.First(x => x.Name.Equals(selectableItemId));
        var researchItem = Context.Research.GetResearchById(item.Name);

        if (Context.Research.GetResearchByPlayer(OwnerActor.Player).Contains(researchItem.Id))
        {
            var message = $"Already researched: {researchItem.DisplayName} \n\n" +
                          $"{researchItem.Description}";
        
            return message.WrapToLines(Constants.MaxTooltipCharCount);
        }

        var cost = item.Cost.Aggregate(string.Empty, (current, payment) 
            => current + $"{payment.Amount} " +
               $"{ContentData.Instance.Blueprint.Resources.First(x => x.Id.Equals(payment.Resource)).DisplayName}, ");
        cost = cost.Remove(cost.Length - 2);

        var researchNeeded = string.Empty;
        var missingResearch = Research.MissingResearchFor(item);
        if (missingResearch.Any())
        {
            researchNeeded += "\nResearch needed to unlock: ";
            researchNeeded = missingResearch.Aggregate(researchNeeded, (current, researchId)
                => current + $"{Context.Research.GetResearchById(researchId).DisplayName}, ");
            researchNeeded = researchNeeded.Remove(researchNeeded.Length - 2);
        }

        var turnsNeeded = Research.TurnsLeft(researchItem.Id);
        var turns = turnsNeeded == int.MaxValue
            ? "too long"
            : $"{turnsNeeded} turn(s) to produce";
        var finish = $"With the current income it will take {turns}.";
        if (Research.IsResearchedElsewhere(researchItem.Id))
            finish = "Already being researched elsewhere.";
        else if (Research.IsStarted(researchItem.Id))
            finish = $"Started before: it goes on from there, with nothing to pay at once. {finish}";

        var finalMessage = $"{researchItem.DisplayName} \n" +
                           $"{researchNeeded}" +
                           $"\nCost: {cost}." + 
                           $"\n\n{finish}\n\n" + 
                           $"{researchItem.Description}";
        
        return finalMessage.WrapToLines(Constants.MaxTooltipCharCount);
    }

    /// <inheritdoc cref="Core.Research.IsSelectable"/>
    public bool IsSelectableItemDisabled(Id selectableItemId) 
        => Research.IsSelectable((ResearchId)selectableItemId) is false;

    /// <inheritdoc cref="Core.Research.CanAfford"/>
    public bool IsSelectableItemAffordable(Id selectableItemId) => Research.CanAfford((ResearchId)selectableItemId);
}