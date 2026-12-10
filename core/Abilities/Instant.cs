namespace LowAgeCore;

/// <summary>
/// An ability that executes its effects on its owner when activated (once paid, if it has a non-consumable cost).
/// </summary>
public class Instant : Ability, IClassFromBlueprint<Data.Instant>
{
    public new Data.Instant Blueprint { get; }

    public Instant(Data.Instant blueprint, IResourceService resources) : base(blueprint, resources)
    {
        Blueprint = blueprint;
    }

    /// <param name="casterConsumesAction">Whether activating it takes the owner's ability action.</param>
    public ValidationResult ValidateActivation(bool isRequeued, bool useConsumableResources,
        bool casterConsumesAction) => AbilityValidator.With([
            new AbilityValidator.PlayerHasResearch
            {
                Research = Services.Research,
                Player = Owner.Player,
                ResearchNeeded = Blueprint.ResearchNeeded,
            },
            new AbilityValidator.CorrectTurnPhase
            {
                CurrentTurnPhase = Services.CurrentPhase(),
                RequiredTurnPhase = Blueprint.TurnPhase,
                IsRequeued = isRequeued
            },
            new AbilityValidator.ActorHasEnoughAction
            {
                ActionEconomy = Owner.ActionEconomy,
                ActionNeeded = casterConsumesAction,
                IsRequeued = isRequeued
            },
            new AbilityValidator.CooldownCompleted
            {
                Cooldown = Cooldown
            },
            new AbilityValidator.HasEnoughConsumableResources
            {
                Resources = Services.Resources,
                UseConsumableResources = useConsumableResources,
                ConsumableCost = ConsumableCost,
                Player = Owner.Player
            },
            new AbilityValidator.EffectsValidatorsPass
            {
                Effects = GetEffects()
            }
        ])
        .Validate();

    public InstantFocus CreateFocus(AbilityReservationResult reservation) => new()
    {
        Requeued = false,
        Reservation = reservation
    };

    public bool IsPaymentComplete(InstantFocus focus)
        => Services.Resources.IsPaymentComplete(NonConsumableCost, focus.NonConsumableResourcesPaidSoFar);

    /// <summary>
    /// Executes the effects (when they still validate) and starts the cooldown.
    /// </summary>
    public void Execute(InstantFocus focus)
    {
        var effects = GetEffects().ToList();
        var validationResult = AbilityValidator
            .With([new AbilityValidator.EffectsValidatorsPass { Effects = effects }])
            .Validate();

        if (validationResult.IsValid is false)
            return;

        foreach (var effect in effects)
            effect.ExecuteLast();

        StartCooldown();
    }

    private IEnumerable<EffectChain> GetEffects() => Blueprint.Effects
        .Select(effectId => new EffectChain(Services.Effects(), effectId, [Owner], Owner.Player, Owner));
}
