namespace LowAgeCore;

/// <summary>
/// An ability with two modes, off at first: a request switches it the other way, as its owner's action (validated and
/// paid like an instant: the cost and the cooldown for switching on only). When its focus executes, it runs the
/// effects of that switch on its owner (<see cref="Data.Toggle.OnActivatedEffects"/> or
/// <see cref="Data.Toggle.OnDeactivatedEffects"/>), takes the mode and, switched on, starts its cooldown. A pending
/// switch can be cancelled (refunded); silenced, a switched-on toggle stays on (what it applied stays), its pending
/// switch cancelled and refunded (decided). A planning-phase switch executes when the planning phase ends, as every
/// planning ability does (so the opponent learns of it then), as its owner's planned action (decided).
/// </summary>
public class Toggle : ActiveAbility<ToggleRequest, ToggleFocus>, IClassFromBlueprint<Data.Toggle>
{
    public new Data.Toggle Blueprint { get; }

    public Toggle(Data.Toggle blueprint, IResourceService resources) : base(blueprint, resources)
    {
        Blueprint = blueprint;
    }

    /// <summary>Whether it is switched on (its last executed switch was on).</summary>
    public bool IsOn { get; private set; }

    /// <summary>The way a request now switches it: on when it is off.</summary>
    public bool SwitchesOn => IsOn is false;

    /// <summary>The description of the switch a request now makes.</summary>
    public string NextSwitchDescription => SwitchesOn ? Blueprint.Description : Blueprint.DeactivationDescription;

    /// <summary>Switching off costs nothing.</summary>
    protected override IList<Payment> CostOfUse => SwitchesOn ? ConsumableCost : [];

    public override ValidationResult ValidateActivation(ToggleRequest request)
    {
        List<AbilityValidator.IAbilityValidatorItem> validators =
        [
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
            new AbilityValidator.HasEnoughConsumableResources
            {
                Resources = Services.Resources,
                UseConsumableResources = request.UseConsumableResources && SwitchesOn,
                ConsumableCost = ConsumableCost,
                Player = Owner.Player
            },
            new AbilityValidator.EffectsValidatorsPass
            {
                Effects = GetEffects(SwitchesOn)
            }
        ];

        if (SwitchesOn)
            validators.Add(new AbilityValidator.CooldownCompleted { Cooldown = Cooldown });

        return AbilityValidator.With(validators).Validate();
    }

    /// <summary>
    /// Cancels its pending switch: what only this peer has paid goes back (an executed switch is done, nothing is
    /// refunded).
    /// </summary>
    public override void CancelActivation(ToggleRequest request)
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

    protected override IList<Payment> ReserveResources(ToggleRequest request)
        => request.UseConsumableResources && SwitchesOn ? ReserveConsumableCost() : [];

    protected override ToggleFocus CreateFocus(ToggleRequest request, AbilityReservationResult reservation) => new()
    {
        Requeued = false,
        Reservation = reservation,
        SwitchesOn = SwitchesOn
    };

    public override bool ExecutePostPaymentAndDetermineIfPaymentCompleted(ToggleFocus focus)
        => focus.SwitchesOn is false
           || Services.Resources.IsPaymentComplete(NonConsumableCost, focus.NonConsumableResourcesPaidSoFar);

    /// <summary>
    /// Runs the switch's effects (when they still validate), takes its mode and, switched on, starts the cooldown.
    /// </summary>
    public override void ExecuteFocus(ToggleFocus focus)
    {
        var effects = GetEffects(focus.SwitchesOn).ToList();
        var validationResult = AbilityValidator
            .With([new AbilityValidator.EffectsValidatorsPass { Effects = effects }])
            .Validate();

        if (validationResult.IsValid is false)
        {
            EffectChain.TellRefusals(effects);
            return;
        }

        IsOn = focus.SwitchesOn;
        foreach (var effect in effects)
            effect.ExecuteLast();

        if (focus.SwitchesOn)
            StartCooldown();
    }

    public override ToggleRequest ToActivationRequest(ToggleFocus focus, bool forRequeue) => new()
    {
        IsRequeued = forRequeue,
        UseConsumableResources = PaysConsumableCost(focus, forRequeue)
    };

    private IEnumerable<EffectChain> GetEffects(bool switchingOn)
        => (switchingOn ? Blueprint.OnActivatedEffects : Blueprint.OnDeactivatedEffects)
            .Select(effectId => new EffectChain(Services.Effects(), effectId, [Owner], Owner.Player, Owner)
                { Ability = this });
}
