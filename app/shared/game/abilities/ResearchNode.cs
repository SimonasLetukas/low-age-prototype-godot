using System.Collections.Generic;
using System.Linq;
using Godot;
using LowAgeCommon;
using LowAgeCommon.Extensions;
using Newtonsoft.Json;
using ResearchAbility = LowAgeData.Research;

public partial class ResearchNode : ActiveAbilityNode<
        ResearchNode.ActivationRequest, 
        ResearchNode.PreProcessingResult, 
        ResearchFocus>,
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
        if (focus is null)
            return string.Empty;

        var cost = Research.GetCost(focus.ResearchId);
        var playerStockpile = Context.Resources.GetCurrentPlayerStockpile(OwnerActor.Player);
        var remainingUpdateCount = Context.Resources.SimulateProductionLength(
            cost,
            playerStockpile,
            focus.NonConsumableResourcesPaidSoFar,
            1f);
        var remainingUpdateText = remainingUpdateCount == int.MaxValue ? "too many" : remainingUpdateCount.ToString();
        
        var actualPlayerIncome = Context.Resources.GetActualPlayerIncome(OwnerActor.Player, 1f, 1);
        var nonConsumableIncome = Context.Resources.GetNonConsumableResources(actualPlayerIncome);
        var nonConsumableCost = Context.Resources.GetNonConsumableResources(cost);
        var filteredIncome = nonConsumableIncome
            .Where(i => nonConsumableCost.Any(c => c.Resource.Equals(i.Resource)))
            .ToList();
        
        var appliedIncomeText = Context.Resources.StringifyResources(filteredIncome);
        var remainingCostText = Context.Resources.StringifyResources(Context.Resources.SubtractResources(
            nonConsumableCost, 
            focus.NonConsumableResourcesPaidSoFar, 
            true));

        var research = Context.Research.GetResearchById(focus.ResearchId);
        
        var text = $"Currently researching {research.DisplayName} which will finish in {remainingUpdateText} " +
                   $"turns (with a combined production of {appliedIncomeText}, which is used to cover the " +
                   $"remaining {remainingCostText} production).\n\n" +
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
        if (item.ResearchNeeded.Any())
        {
            researchNeeded += "\nResearch needed to unlock: ";
            researchNeeded = item.ResearchNeeded.Aggregate(researchNeeded, (current, researchId) 
                => current + $"{Context.Research.GetResearchById(researchId).DisplayName}, ");
            researchNeeded = researchNeeded.Remove(researchNeeded.Length - 2);
        }

        var stockpile = Context.Resources.GetCurrentPlayerStockpile(OwnerActor.Player);
        var turnsNeeded = Context.Resources.SimulateProductionLength(item.Cost, stockpile, [], 1);
        
        var turns = turnsNeeded == int.MaxValue
            ? "too long"
            : $"{turnsNeeded} turn(s) to produce";
        var finish = $"With the current income it will take {turns}.";

        var finalMessage = $"{researchItem.DisplayName} \n" +
                           $"{researchNeeded}" +
                           $"\nCost: {cost}." + 
                           $"\n\n{finish}\n\n" + 
                           $"{researchItem.Description}";
        
        return finalMessage.WrapToLines(Constants.MaxTooltipCharCount);
    }

    public bool IsSelectableItemDisabled(Id selectableItemId)
    {
        var researchEnabled = Config.Instance.ResearchEnabled;
        var item = Selection.First(x => x.Name.Equals(selectableItemId));
        
        var alreadyExists = item.GrayOutIfAlreadyExists 
                            && Context.Research.GetResearchByPlayer(OwnerActor.Player).Contains(item.Name);
        
        return (item.ResearchNeeded.Any() && researchEnabled) || alreadyExists;
    }
    
    protected override void CancelActivation(ActivationRequest request)
    {
        var focus = FocusQueue.FirstOrDefault();
        
        if (Log.VerboseDebugEnabled)
            Log.Info(nameof(ResearchNeeded), nameof(CancelActivation), 
                $"Found focus '{JsonConvert.SerializeObject(focus)}'.");
        
        if (focus is not null)
        {
            if (focus.NonConsumableResourcesPaidSoFar.IsEmpty()) 
                RefundResources(ConsumableCost);
            
            RemoveFocus(focus);
        }
        
        if (FocusQueue.IsEmpty())
            RefundAction();
    }

    protected override ValidationResult ValidateActivation(ActivationRequest request) 
        => Research.ValidateActivation(request.ResearchId, request.IsRequeued, request.UseConsumableResources, 
            CasterConsumesAction);

    protected override IList<Payment> ReserveResources(ActivationRequest request) 
        => Research.ReserveResources(request.ResearchId, request.UseConsumableResources);

    protected override PreProcessingResult CreatePreProcessingResult(ActivationRequest request,
        AbilityReservationResult reservation) => new()
    {
        Reservation = reservation
    };

    protected override ResearchFocus CreateFocus(ActivationRequest activationRequest, 
        PreProcessingResult? preProcessingResult) 
        => Research.CreateFocus(activationRequest.ResearchId, preProcessingResult!.Reservation!);

    protected override bool ExecutePostPaymentAndDetermineIfPaymentCompleted(ResearchFocus focus) 
        => Research.PayAndCheckCompleted(focus);
    
    protected override void ExecuteFocus(ResearchFocus focus) => Research.Execute(focus);
    
    protected override ActivationRequest ToActivationRequest(ResearchFocus focus, bool forRequeue) => new()
    {
        IsRequeued = forRequeue,
        UseConsumableResources = forRequeue is false && focus.Reservation.ReservedConsumableResources.Any(),
        ResearchId = focus.ResearchId
    };

    public class ActivationRequest : IConsumableAbilityActivationRequest
    {
        public bool IsRequeued { get; init; }
        public required bool UseConsumableResources { get; init; }
        public required ResearchId ResearchId { get; init; }
    }

    public class PreProcessingResult : IActiveAbilityActivationPreProcessingResult
    {
        public AbilityReservationResult? Reservation { get; init; } = null!;
    }
}