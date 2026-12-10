using System.Collections.Generic;
using Godot;

namespace LowAge.app.shared.game.abilities;

public partial class ToggleNode : ActiveAbilityNode<
        ToggleNode.ActivationRequest, 
        ToggleNode.PreProcessingResult, 
        ToggleFocus>,
    INodeFromBlueprint<Toggle>
{
    private const string ScenePath = @"res://app/shared/game/abilities/ToggleNode.tscn"; // TODO
    private static ToggleNode Instance() => CachedResources.Instantiate<ToggleNode>(ScenePath);
    public static ToggleNode InstantiateAsChild(Core.Ability core, Toggle blueprint, Node parentNode, ActorNode owner)
    {
        var ability = Instance();
        ability.Ability = core;
        ability.OwnerActor = owner;
        parentNode.AddChild(ability);
        ability.SetBlueprint(blueprint);
        return ability;
    }
    
    private Toggle Blueprint { get; set; } = null!;
    
    public void SetBlueprint(Toggle blueprint)
    {
        base.SetBlueprint(blueprint);
        Blueprint = blueprint;
    }

    protected override ValidationResult ValidateActivation(ActivationRequest request)
    {
        throw new System.NotImplementedException();
    }
    
    protected override void CancelActivation(ActivationRequest request)
    {
        throw new System.NotImplementedException();
    }

    protected override ToggleFocus CreateFocus(ActivationRequest activationRequest, PreProcessingResult? preProcessingResult)
    {
        throw new System.NotImplementedException();
    }
    
    protected override IList<Payment> ReserveResources(ActivationRequest request)
    {
        throw new System.NotImplementedException();
    }

    protected override PreProcessingResult CreatePreProcessingResult(ActivationRequest request, AbilityReservationResult reservation)
    {
        throw new System.NotImplementedException();
    }

    protected override bool ExecutePostPaymentAndDetermineIfPaymentCompleted(ToggleFocus focus)
    {
        throw new System.NotImplementedException();
    }
    
    protected override void ExecuteFocus(ToggleFocus focus)
    {
        throw new System.NotImplementedException();
    }
    
    protected override ActivationRequest ToActivationRequest(ToggleFocus focus, bool forRequeue) 
        => throw new System.NotImplementedException();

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