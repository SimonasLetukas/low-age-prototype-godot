using System.Collections.Generic;
using Godot;
using LowAgeData.Domain.Abilities;
using LowAgeData.Domain.Common;

namespace LowAge.app.shared.game.abilities;

public partial class ToggleNode : ActiveAbilityNode<
        ToggleNode.ActivationRequest, 
        ToggleNode.PreProcessingResult, 
        ToggleNode.Focus>,
    INodeFromBlueprint<Toggle>
{
    private const string ScenePath = @"res://app/shared/game/abilities/ToggleNode.tscn"; // TODO
    private static ToggleNode Instance() => (ToggleNode) GD.Load<PackedScene>(ScenePath).Instantiate();
    public static ToggleNode InstantiateAsChild(Toggle blueprint, Node parentNode, ActorNode owner)
    {
        var ability = Instance();
        parentNode.AddChild(ability);
        ability.OwnerActor = owner;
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

    protected override Focus CreateFocus(ActivationRequest activationRequest, PreProcessingResult? preProcessingResult)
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

    protected override bool ExecutePostPaymentAndDetermineIfPaymentCompleted(Focus focus)
    {
        throw new System.NotImplementedException();
    }
    
    protected override void ExecuteFocus(Focus focus)
    {
        throw new System.NotImplementedException();
    }
    
    public class ActivationRequest : IConsumableAbilityActivationRequest
    {
        public bool IsRequeued { get; init; }
        public required bool UseConsumableResources { get; init; }
    }

    public class PreProcessingResult : IActiveAbilityActivationPreProcessingResult
    {
        public AbilityReservationResult? Reservation { get; init; }
    }

    public class Focus : IActiveAbilityFocus
    {
        public bool Requeued { get; set; }
        public required AbilityReservationResult Reservation { get; set; }
        public IList<Payment> NonConsumableResourcesPaidSoFar { get; set; } = [];
        
        public IConsumableAbilityActivationRequest ToActivationRequest(GameContext context)
        {
            throw new System.NotImplementedException();
        }

        public IConsumableAbilityActivationRequest ToActivationRequestForRequeue(GameContext context)
        {
            throw new System.NotImplementedException();
        }

        private bool Equals(Focus other) => throw new System.NotImplementedException();

        public bool Equals(IActiveAbilityFocus? other) => Equals((object?)other);

        public override bool Equals(object? obj)
        {
            if (obj is null) return false;
            if (ReferenceEquals(this, obj)) return true;
            if (obj.GetType() != GetType()) return false;
            return Equals((Focus)obj);
        }

        public override int GetHashCode() => throw new System.NotImplementedException();
    }
}