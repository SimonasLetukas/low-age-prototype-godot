using System.Collections.Generic;
using System.Linq;
using Godot;
using LowAgeCommon.Extensions;
using Newtonsoft.Json;

public partial class InstantNode : ActiveAbilityNode<
        InstantNode.ActivationRequest, 
        InstantNode.PreProcessingResult, 
        InstantFocus>,
    INodeFromBlueprint<Instant>
{
    private const string ScenePath = @"res://app/shared/game/abilities/InstantNode.tscn";
    private static InstantNode Instance() => CachedResources.Instantiate<InstantNode>(ScenePath);
    public static InstantNode InstantiateAsChild(Core.Ability core, Instant blueprint, Node parentNode, ActorNode owner)
    {
        var ability = Instance();
        ability.Ability = core;
        ability.OwnerActor = owner;
        parentNode.AddChild(ability);
        ability.SetBlueprint(blueprint);
        return ability;
    }
    
    private Instant Blueprint { get; set; } = null!;
    private IList<EffectId> Effects { get; set; } = null!;
    
    public void SetBlueprint(Instant blueprint)
    {
        base.SetBlueprint(blueprint);
        Blueprint = blueprint;
        Effects = Blueprint.Effects;
    }
    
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

    protected override ValidationResult ValidateActivation(ActivationRequest request) => AbilityValidator.With([
            new AbilityValidator.PlayerHasResearch
            {
                Research = Context.Research,
                Player = OwnerActor.Player,
                ResearchNeeded = Blueprint.ResearchNeeded,
            },
            new AbilityValidator.CorrectTurnPhase
            {
                CurrentTurnPhase = Context.Turns.CurrentPhase,
                RequiredTurnPhase = Blueprint.TurnPhase,
                IsRequeued = request.IsRequeued
            },
            new AbilityValidator.ActorHasEnoughAction
            {
                ActionEconomy = OwnerActor.ActionEconomy,
                ActionNeeded = CasterConsumesAction,
                IsRequeued = request.IsRequeued
            },
            new AbilityValidator.CooldownCompleted
            {
                Cooldown = RemainingCooldown.EndsAt
            },
            new AbilityValidator.HasEnoughConsumableResources
            {
                Resources = Context.Resources,
                UseConsumableResources = request.UseConsumableResources,
                ConsumableCost = ConsumableCost,
                Player = OwnerActor.Player
            },
            new AbilityValidatorNode.EffectsValidatorsPass
            {
                Effects = GetEffects()
            }
        ])
        .Validate();

    protected override IList<Payment> ReserveResources(ActivationRequest request) => ReserveResources();

    protected override PreProcessingResult CreatePreProcessingResult(ActivationRequest request,
        AbilityReservationResult reservation) => new()
    {
        Reservation = reservation
    };
    
    protected override InstantFocus CreateFocus(ActivationRequest activationRequest, PreProcessingResult preProcessingResult)
        => new()
        {
            Requeued = false,
            Reservation = preProcessingResult.Reservation
        };

    protected override bool ExecutePostPaymentAndDetermineIfPaymentCompleted(InstantFocus focus) 
        => Context.Resources.IsPaymentComplete(NonConsumableCost, focus.NonConsumableResourcesPaidSoFar);

    protected override void ExecuteFocus(InstantFocus focus)
    {
        var effects = GetEffects().ToList();
        var validationResult = AbilityValidator
            .With([new AbilityValidatorNode.EffectsValidatorsPass { Effects = effects }])
            .Validate();
        
        if (Log.DebugEnabled)
            Log.Info(nameof(InstantNode), nameof(ExecuteFocus), 
                $"{this} executing focus '{JsonConvert.SerializeObject(focus)}' effects with validation " +
                $"result '{JsonConvert.SerializeObject(validationResult)}'");
        
        if (validationResult.IsValid)
        {
            foreach (var effect in effects)
            {
                effect.ExecuteLast();
            }
            
            RemainingCooldown.ResetDuration();
        }
    }
    
    private IEnumerable<EffectChain> GetEffects() => Effects
        .Select(effectId => new EffectChain(Context.Effects, effectId, [OwnerActor.Entity], OwnerActor.Player, 
            OwnerActor.Entity));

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
