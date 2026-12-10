using System.Collections.Generic;
using System.Linq;
using Godot;
using LowAgeCommon.Extensions;
using Newtonsoft.Json;

public partial class InstantNode : ActiveAbilityNode<
        InstantNode.ActivationRequest, 
        InstantNode.PreProcessingResult, 
        InstantFocus>,
    INodeFromBlueprint<Data.Instant>
{
    private const string ScenePath = @"res://app/shared/game/abilities/InstantNode.tscn";
    private static InstantNode Instance() => CachedResources.Instantiate<InstantNode>(ScenePath);
    public static InstantNode InstantiateAsChild(Core.Ability core, Data.Instant blueprint, Node parentNode, ActorNode owner)
    {
        var ability = Instance();
        ability.Ability = core;
        ability.OwnerActor = owner;
        parentNode.AddChild(ability);
        ability.SetBlueprint(blueprint);
        return ability;
    }
    
    private Core.Instant Instant => (Core.Instant)Ability;
    
    public void SetBlueprint(Data.Instant blueprint) => base.SetBlueprint(blueprint);
    
    protected override void CancelActivation(ActivationRequest request)
    {
        var focus = FocusQueue.FirstOrDefault();
        
        if (Log.VerboseDebugEnabled)
            Log.Info(nameof(InstantNode), nameof(CancelActivation), 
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
        => Instant.ValidateActivation(request.IsRequeued, request.UseConsumableResources, CasterConsumesAction);

    protected override IList<Payment> ReserveResources(ActivationRequest request) => ReserveResources();

    protected override PreProcessingResult CreatePreProcessingResult(ActivationRequest request,
        AbilityReservationResult reservation) => new()
    {
        Reservation = reservation
    };
    
    protected override InstantFocus CreateFocus(ActivationRequest activationRequest, 
        PreProcessingResult preProcessingResult) => Instant.CreateFocus(preProcessingResult.Reservation);

    protected override bool ExecutePostPaymentAndDetermineIfPaymentCompleted(InstantFocus focus) 
        => Instant.IsPaymentComplete(focus);

    protected override void ExecuteFocus(InstantFocus focus) => Instant.Execute(focus);

    protected override ActivationRequest ToActivationRequest(InstantFocus focus, bool forRequeue) => new()
    {
        IsRequeued = forRequeue,
        UseConsumableResources = true,
    };

    public class ActivationRequest : IConsumableAbilityActivationRequest
    {
        public bool IsRequeued { get; init; }
        public required bool UseConsumableResources { get; init; }
    }

    public class PreProcessingResult : IActiveAbilityActivationPreProcessingResult
    {
        public AbilityReservationResult? Reservation { get; init; }
    }
}
