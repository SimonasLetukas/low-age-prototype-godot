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
    /// Whether the research can be chosen: not while research is played and the player lacks other research it needs,
    /// nor when it greys out once its player has it.
    /// </summary>
    public bool IsSelectable(ResearchId researchId)
    {
        var item = Selection.First(x => x.Name.Equals(researchId));
        return MissingResearchFor(item).Any() is false
               && (item.GrayOutIfAlreadyExists is false || PlayerHas(researchId) is false);
    }

    private bool PlayerHas(ResearchId researchId) => Services.Research.GetResearchByPlayer(Owner.Player)
        .Contains(researchId);

    private Selection<ResearchId>? ItemOf(ResearchRequest request)
        => Selection.FirstOrDefault(s => s.Name.Equals(request.ResearchId));

    public Research(Data.Research blueprint, IResourceService resources) : base(blueprint, resources)
    {
        Blueprint = blueprint;
    }

    public override ValidationResult ValidateActivation(ResearchRequest request) => AbilityValidator.With([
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
                ActionNeeded = CasterConsumesAction,
                IsRequeued = request.IsRequeued
            },
            new AbilityValidator.PlayerHasResearch
            {
                Research = Services.Research,
                Player = Owner.Player,
                ResearchNeeded = request.IsRequeued || ItemOf(request) is not { } item ? [] : MissingResearchFor(item)
            },
            new AbilityValidator.SelectionDoesNotExistYet
            {
                GreyedOutIfAlreadyExists = ItemOf(request)?.GrayOutIfAlreadyExists ?? false,
                AlreadyExists = PlayerHas(request.ResearchId),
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
            // What its activation paid: the selected research's consumable cost (not the ability's own), once executed
            // paid for good
            if (IsPaidByEveryPeer(focus) is false && focus.Reservation.ReservedConsumableResources.Any())
                RefundResources(focus.Reservation.ReservedConsumableResources);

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

    /// <summary>
    /// The turns the focused research still needs with the player's current stockpile and income
    /// (<see cref="int.MaxValue"/> when it would never finish).
    /// </summary>
    public int TurnsLeft(ResearchFocus focus) => Services.Resources.SimulateProductionLength(
        GetCost(focus.ResearchId),
        Services.Resources.GetCurrentPlayerStockpile(Owner.Player),
        focus.NonConsumableResourcesPaidSoFar,
        1f);

    public IList<Payment> GetCost(ResearchId researchId) => Selection
        .FirstOrDefault(s => s.Name.Equals(researchId))?.Cost ?? [];
}
