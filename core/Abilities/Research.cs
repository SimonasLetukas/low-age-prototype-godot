namespace LowAgeCore;

/// <summary>
/// An ability that researches one of its selection for the owner's player: the selected research's consumable cost
/// is paid when activated, its non-consumable cost over the following executions, then the research is gained.
/// </summary>
public class Research : ActiveAbility<ResearchRequest, ResearchFocus>, IClassFromBlueprint<Data.Research>
{
    public new Data.Research Blueprint { get; }

    public IList<Selection<ResearchId>> Selection => Blueprint.Selection;

    /// <summary>
    /// Whether the research can be chosen: not when research is played and it needs other research, nor when it is
    /// greyed out once its player has it.
    /// </summary>
    public bool IsSelectable(ResearchId researchId)
    {
        var item = Selection.First(x => x.Name.Equals(researchId));
        var alreadyExists = item.GrayOutIfAlreadyExists
                            && Services.Research.GetResearchByPlayer(Owner.Player).Contains(item.Name);
        return (item.ResearchNeeded.Any() && Services.Options.ResearchEnabled) is false && alreadyExists is false;
    }

    public Research(Data.Research blueprint, IResourceService resources) : base(blueprint, resources)
    {
        Blueprint = blueprint;
    }

    public override ValidationResult ValidateActivation(ResearchRequest request) => AbilityValidator.With([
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
                IsRequeued = request.IsRequeued
            },
            new AbilityValidator.ActorHasEnoughAction
            {
                ActionEconomy = Owner.ActionEconomy,
                ActionNeeded = CasterConsumesAction,
                IsRequeued = request.IsRequeued
            },
            new AbilityValidator.HasEnoughConsumableResources
            {
                Resources = Services.Resources,
                UseConsumableResources = request.UseConsumableResources,
                ConsumableCost = GetCost(request.ResearchId),
                Player = Owner.Player
            }
        ])
        .Validate();

    /// <summary>
    /// Pays the selected research's consumable cost (when it is to be used).
    /// </summary>
    /// <returns>What was paid.</returns>
    protected override IList<Payment> ReserveResources(ResearchRequest request)
    {
        if (request.UseConsumableResources is false)
            return [];

        var consumableCost = Services.Resources.GetConsumableResources(GetCost(request.ResearchId));
        Services.Resources.RequestPayment(Owner.Player, consumableCost, false);
        return consumableCost;
    }

    public override void CancelActivation(ResearchRequest request)
    {
        var focus = FocusQueue.FirstOrDefault();
        if (focus is not null)
        {
            if (focus.NonConsumableResourcesPaidSoFar.Any() is false)
                RefundResources(ConsumableCost);

            RemoveFocus(focus);
        }

        if (FocusQueue.Any() is false)
            RefundAction();
    }

    protected override ResearchFocus CreateFocus(ResearchRequest request, AbilityReservationResult reservation) 
        => new()
        {
            Requeued = false,
            Reservation = reservation,
            ResearchId = request.ResearchId
        };

    /// <summary>
    /// Pays one step of the selected research's non-consumable cost.
    /// </summary>
    /// <returns>Whether it is paid completely.</returns>
    public override bool ExecutePostPaymentAndDetermineIfPaymentCompleted(ResearchFocus focus)
    {
        var nonConsumableCost = Services.Resources.GetNonConsumableResources(Selection
            .First(x => x.Name.Equals(focus.ResearchId))
            .Cost);

        PayNonConsumableStep(focus, nonConsumableCost);

        return Services.Resources.IsPaymentComplete(nonConsumableCost, focus.NonConsumableResourcesPaidSoFar);
    }

    public override void ExecuteFocus(ResearchFocus focus) 
        => Services.Research.GainResearch(Owner.Player, focus.ResearchId);

    public override ResearchRequest ToActivationRequest(ResearchFocus focus, bool forRequeue) => new()
    {
        IsRequeued = forRequeue,
        UseConsumableResources = forRequeue is false && focus.Reservation.ReservedConsumableResources.Any(),
        ResearchId = focus.ResearchId
    };

    public IList<Payment> GetCost(ResearchId researchId) => Selection
        .FirstOrDefault(s => s.Name.Equals(researchId))?.Cost ?? [];
}
