namespace LowAgeCore;

/// <summary>
/// An ability that executes its effects on its owner when activated (once paid, if it has a non-consumable cost).
/// </summary>
public class Instant : ActiveAbility<InstantRequest, InstantFocus>, IClassFromBlueprint<Data.Instant>
{
    public new Data.Instant Blueprint { get; }

    public Instant(Data.Instant blueprint, IResourceService resources) : base(blueprint, resources)
    {
        Blueprint = blueprint;
    }

    public override ValidationResult ValidateActivation(InstantRequest request) => AbilityValidator.With([
            new AbilityValidator.ActorIsCompleted
            {
                Actor = Owner
            },
            new AbilityValidator.PlayerHasResearch
            {
                Research = Services.Research,
                Player = Owner.Player,
                ResearchNeeded = MissingResearch(),
            },
            new AbilityValidator.CorrectTurnPhase
            {
                CurrentTurnPhase = Services.CurrentPhase(),
                RequiredTurnPhase = Blueprint.TurnPhase,
                IsRequeued = request.IsRequeued
            },
            new AbilityValidator.ActorHasEnoughAction
            {
                ActionEconomy = Owner.ActionEconomy,
                AllowedAfterMoving = Blueprint.AllowedAfterMoving,
                ActionNeeded = CasterConsumesAction,
                IsRequeued = request.IsRequeued
            },
            new AbilityValidator.CooldownCompleted
            {
                Cooldown = Cooldown
            },
            new AbilityValidator.HasEnoughConsumableResources
            {
                Resources = Services.Resources,
                UseConsumableResources = request.UseConsumableResources,
                ConsumableCost = ConsumableCost,
                Player = Owner.Player
            },
            new AbilityValidator.EffectsValidatorsPass
            {
                Effects = GetEffects()
            }
        ])
        .Validate();

    /// <summary>
    /// Cancels its focus: what only this peer has paid goes back (an executed focus, cleaned up when the action phase
    /// ends or its ability disabled, is done: nothing is refunded).
    /// </summary>
    public override void CancelActivation(InstantRequest request)
    {
        var focus = FocusQueue.FirstOrDefault();
        if (focus is not null)
        {
            if (IsPaidByEveryPeer(focus) is false && focus.Reservation.ReservedConsumableResources.Any())
                RefundResources(focus.Reservation.ReservedConsumableResources);

            RemoveFocus(focus);
        }

        if (FocusQueue.Any() is false)
            RefundAction();
    }

    /// <summary>Pays the consumable cost when it is to be used: with the activation, not again while the rest is paid.</summary>
    protected override IList<Payment> ReserveResources(InstantRequest request)
        => request.UseConsumableResources ? ReserveConsumableCost() : [];

    protected override InstantFocus CreateFocus(InstantRequest request, AbilityReservationResult reservation) => new()
    {
        Requeued = false,
        Reservation = reservation
    };

    public override bool ExecutePostPaymentAndDetermineIfPaymentCompleted(InstantFocus focus)
        => Services.Resources.IsPaymentComplete(NonConsumableCost, focus.NonConsumableResourcesPaidSoFar);

    /// <summary>
    /// Executes the effects (when they still validate) and starts the cooldown.
    /// </summary>
    public override void ExecuteFocus(InstantFocus focus)
    {
        var effects = GetEffects().ToList();
        var validationResult = AbilityValidator
            .With([new AbilityValidator.EffectsValidatorsPass { Effects = effects }])
            .Validate();

        if (validationResult.IsValid is false)
        {
            EffectChain.TellRefusals(effects);
            return;
        }

        foreach (var effect in effects)
            effect.ExecuteLast();

        StartCooldown();
    }

    public override InstantRequest ToActivationRequest(InstantFocus focus, bool forRequeue) => new()
    {
        IsRequeued = forRequeue,
        UseConsumableResources = PaysConsumableCost(focus, forRequeue)
    };

    /// <inheritdoc/>
    public override IEnumerable<ResearchId> ResearchInProgress => Progress is null
        ? []
        : GetEffects().Select(chain => chain.Last).OfType<ModifyResearch>()
            .SelectMany(effect => effect.Blueprint.ResearchToAdd);

    private IEnumerable<EffectChain> GetEffects() => Blueprint.Effects
        .Select(effectId => new EffectChain(Services.Effects(), effectId, [Owner], Owner.Player, Owner)
            { Ability = this });
}
