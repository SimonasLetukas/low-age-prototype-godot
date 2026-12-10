using System;
using System.Collections.Generic;
using System.Linq;
using Godot;
using LowAgeCommon;
using LowAgeCommon.Extensions;
using Newtonsoft.Json;

public partial class BuildNode : ActiveAbilityNode<
        BuildNode.ActivationRequest, 
        BuildNode.PreProcessingResult, 
        BuildFocus>, 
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

    public override void _Ready()
    {
        base._Ready();

        Context.EntityRegistry.EntityDestroyed += OnCoreEntityDestroyed;
    }

    public override void _ExitTree()
    {
        Context.EntityRegistry.EntityDestroyed -= OnCoreEntityDestroyed;
        
        base._ExitTree();
    }

    public void SetBlueprint(Data.Build blueprint)
    {
        base.SetBlueprint(blueprint);
        Selection = Build.Selection;
        CasterConsumesAction = blueprint.CasterConsumesAction;
    }

    public bool WholeMapIsTargeted() => Build.WholeMapIsTargeted;

    public IEnumerable<Vector2Int> GetTargetPositions(EntityNode caster) => Build.GetTargetPositions();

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
        if (item.ResearchNeeded.Any())
        {
            research += "\nResearch needed: ";
            research = item.ResearchNeeded.Aggregate(research, (current, researchId) 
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

    public bool IsSelectableItemDisabled(Id selectableItemId)
    {
        var researchEnabled = Config.Instance.ResearchEnabled;
        var item = Selection.First(x => x.Name.Equals(selectableItemId));
        return (item.ResearchNeeded.Any() && researchEnabled) || item.GrayOutIfAlreadyExists;
    }

    protected override void CancelActivation(ActivationRequest request)
    {
        var buildableEntity = request.EntityToBuild;
        
        if (buildableEntity is null)
            return;

        var costOfDestroyedEntity = Build.Leave(buildableEntity.Entity);
        
        var focus = FocusQueue.FirstOrDefault(f => f.EntityToBuildId.Equals(buildableEntity.InstanceId));

        if (focus is not null)
        {
            if (costOfDestroyedEntity.Count != 0) 
                RefundResources(costOfDestroyedEntity);
            
            RemoveFocus(focus);
        }
        
        if (FocusQueue.IsEmpty())
            RefundAction();
    }
    
    protected override ValidationResult ValidateActivation(ActivationRequest request) 
        => Build.ValidateActivation(request.EntityToBuild?.Entity, request.EntityAlreadyPlaced, request.IsRequeued,
            request.UseConsumableResources, CasterConsumesAction);

    protected override AbilityReservationResult HandleReservation(ActivationRequest request)
    {
        Build.JoinAsHelper(request.EntityToBuild?.Entity);
        
        return base.HandleReservation(request);
    }

    protected override IList<Payment> ReserveResources(ActivationRequest request) 
        => Build.ReserveResources(request.EntityToBuild?.Entity, request.UseConsumableResources);

    protected override PreProcessingResult CreatePreProcessingResult(ActivationRequest request,
        AbilityReservationResult reservation) => new()
    {
        Reservation = reservation
    };

    protected override BuildFocus CreateFocus(ActivationRequest activationRequest, 
        PreProcessingResult preProcessingResult) 
        => Build.CreateFocus(activationRequest.EntityToBuild!.Entity, preProcessingResult.Reservation);

    protected override void RequestExecution(BuildFocus focus)
    {
        Build.PrepareExecution(focus);
        
        base.RequestExecution(focus);
    }

    protected override bool ExecutePostPaymentAndDetermineIfPaymentCompleted(BuildFocus focus) 
        => Build.AdvanceAndCheckCompleted(focus);

    protected override bool WasAlreadyCompleted(BuildFocus focus) => Build.WasAlreadyCompleted(focus);

    /// <summary>
    /// The real work happened while advancing; this only cleans up.
    /// </summary>
    protected override void ExecuteFocus(BuildFocus focus)
    {
        if (Build.Finish(focus) is false)
            RemoveFocus(focus); // The entity is gone, best to move on
    }

    private void OnCoreEntityDestroyed(Core.Entity entity, Core.Entity? source, bool triggersOnDeathBehaviours) 
        => OnEntityDestroyed(entity.ToNode(), source?.ToNode(), triggersOnDeathBehaviours);

    private void OnEntityDestroyed(EntityNode entity, EntityNode? source, bool triggersOnDeathBehaviours)
    {
        foreach (var focus in FocusQueue.ToList())
        {
            if (focus.EntityToBuildId.Equals(entity.InstanceId) is false)
                continue;

            var request = ToActivationRequest(focus, false);
            CancelActivation(request);
        }
    }
    
    protected override ActivationRequest ToActivationRequest(BuildFocus focus, bool forRequeue) => new()
    {
        IsRequeued = forRequeue,
        UseConsumableResources = forRequeue is false && focus.Reservation.ReservedConsumableResources.Any(),
        EntityAlreadyPlaced = true,
        EntityToBuild = Context.Entities.GetEntityById(focus.EntityToBuildId)
    };

    public class ActivationRequest : IConsumableAbilityActivationRequest
    {
        public bool IsRequeued { get; init; }
        public required bool UseConsumableResources { get; init; }
        public required bool EntityAlreadyPlaced { get; init; }
        public required EntityNode? EntityToBuild { get; init; }
    }

    public class PreProcessingResult : IActiveAbilityActivationPreProcessingResult
    {
        public AbilityReservationResult Reservation { get; init; } = null!;
    }
}
