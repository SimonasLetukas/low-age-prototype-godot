namespace LowAgeCore;

/// <summary>
/// An ability that researches one of its selection for the owner's player: the selected research's consumable cost is
/// paid when activated, its non-consumable cost over the following executions, then the research is gained. Once
/// started, a research is its player's (decided): whatever interrupts it, the next activation of the same research, at
/// any of the player's abilities offering it, goes on from what was paid. Only one of them works on a research at a
/// time.
/// </summary>
public class Research : ActiveAbility<ResearchRequest, ResearchFocus>, IClassFromBlueprint<Data.Research>
{
    public new Data.Research Blueprint { get; }

    public IList<Selection<ResearchId>> Selection => Blueprint.Selection;

    /// <summary>
    /// Whether the research can be chosen: not while research is played and the player lacks other research it needs,
    /// nor when it greys out once its player has it, nor while another of the player's abilities works on it.
    /// </summary>
    public bool IsSelectable(ResearchId researchId)
    {
        var item = Selection.First(x => x.Name.Equals(researchId));
        return MissingResearchFor(item).Any() is false
               && (item.GrayOutIfAlreadyExists is false || PlayerHas(researchId) is false)
               && IsResearchedElsewhere(researchId) is false;
    }

    /// <summary>
    /// Whether the owner's player can pay what choosing the research takes at once: nothing once it is started.
    /// </summary>
    public bool CanAfford(ResearchId researchId)
        => PlayerHas(researchId) || IsStarted(researchId) || CanPay(GetCost(researchId));

    /// <summary>Whether the owner's player started it before: its consumable cost is paid, and it goes on.</summary>
    public bool IsStarted(ResearchId researchId)
        => Services.Research.GetPaidSoFar(Owner.Player, researchId) is not null;

    /// <summary>Whether another research ability of the owner's player works on it.</summary>
    public bool IsResearchedElsewhere(ResearchId researchId) => Services.Effects().Entities.All
        .OfType<Actor>()
        .Where(actor => actor.Player.Equals(Owner.Player))
        .SelectMany(actor => actor.Abilities.OfType<Research>())
        .Any(ability => ReferenceEquals(ability, this) is false
                        && ability.FocusQueue.Any(focus => focus.ResearchId.Equals(researchId)));

    private bool PlayerHas(ResearchId researchId) => Services.Research.GetResearchByPlayer(Owner.Player)
        .Contains(researchId);

    private Selection<ResearchId>? ItemOf(ResearchRequest request)
        => Selection.FirstOrDefault(s => s.Name.Equals(request.ResearchId));

    public Research(Data.Research blueprint, IResourceService resources) : base(blueprint, resources)
    {
        Blueprint = blueprint;
    }

    public override ValidationResult ValidateActivation(ResearchRequest request) => AbilityValidator.With([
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
            new AbilityValidator.NotWorkedOnElsewhere
            {
                IsWorkedOnElsewhere = request.IsRequeued is false && IsResearchedElsewhere(request.ResearchId)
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
            NonConsumableResourcesPaidSoFar = PaidSoFar(request.ResearchId),
            ResearchId = request.ResearchId
        };

    /// <summary>
    /// Pays one step of the selected research's non-consumable cost, kept as how far its player's research got.
    /// </summary>
    /// <returns>Whether it is paid completely.</returns>
    public override bool ExecutePostPaymentAndDetermineIfPaymentCompleted(ResearchFocus focus)
    {
        var nonConsumableCost = Services.Resources.GetNonConsumableResources(Selection
            .First(x => x.Name.Equals(focus.ResearchId))
            .Cost);

        PayNonConsumableStep(focus, nonConsumableCost);
        Services.Research.KeepPaidSoFar(Owner.Player, focus.ResearchId, focus.NonConsumableResourcesPaidSoFar);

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
    /// The turns the research still needs with the player's current stockpile and income, were it worked on here from
    /// where it stands (<see cref="int.MaxValue"/> when it would never finish).
    /// </summary>
    public int TurnsLeft(ResearchId researchId) => TurnsToPay(GetCost(researchId), PaidSoFar(researchId));

    protected override IList<Payment> CostOf(ResearchFocus focus) => GetCost(focus.ResearchId);

    /// <inheritdoc/>
    public override IEnumerable<ResearchId> ResearchInProgress => FocusQueue.Take(1).Select(focus => focus.ResearchId);

    private IList<Payment> PaidSoFar(ResearchId researchId)
        => Services.Research.GetPaidSoFar(Owner.Player, researchId) ?? [];

    public IList<Payment> GetCost(ResearchId researchId) => Selection
        .FirstOrDefault(s => s.Name.Equals(researchId))?.Cost ?? [];
}
