namespace LowAgeCore;

/// <summary>
/// An ability that researches one of its selection for the owner's player: the selected research's consumable cost
/// is paid when activated, its non-consumable cost over the following executions, then the research is gained.
/// </summary>
public class Research : Ability, IClassFromBlueprint<Data.Research>
{
    public new Data.Research Blueprint { get; }

    public IList<Selection<ResearchId>> Selection => Blueprint.Selection;

    public Research(Data.Research blueprint, IResourceService resources) : base(blueprint, resources)
    {
        Blueprint = blueprint;
    }

    /// <param name="casterConsumesAction">Whether activating it takes the owner's ability action.</param>
    public ValidationResult ValidateActivation(ResearchId researchId, bool isRequeued, bool useConsumableResources,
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
            new AbilityValidator.HasEnoughConsumableResources
            {
                Resources = Services.Resources,
                UseConsumableResources = useConsumableResources,
                ConsumableCost = GetCost(researchId),
                Player = Owner.Player
            }
        ])
        .Validate();

    /// <summary>
    /// Pays the selected research's consumable cost (when it is to be used).
    /// </summary>
    /// <returns>What was paid.</returns>
    public IList<Payment> ReserveResources(ResearchId researchId, bool useConsumableResources)
    {
        if (useConsumableResources is false)
            return [];

        var consumableCost = Services.Resources.GetConsumableResources(GetCost(researchId));
        Services.Resources.RequestPayment(Owner.Player, consumableCost, false);
        return consumableCost;
    }

    public ResearchFocus CreateFocus(ResearchId researchId, AbilityReservationResult reservation) => new()
    {
        Requeued = false,
        Reservation = reservation,
        ResearchId = researchId
    };

    /// <summary>
    /// Pays one step of the selected research's non-consumable cost.
    /// </summary>
    /// <returns>Whether it is paid completely.</returns>
    public bool PayAndCheckCompleted(ResearchFocus focus)
    {
        var nonConsumableCost = Services.Resources.GetNonConsumableResources(Selection
            .First(x => x.Name.Equals(focus.ResearchId))
            .Cost);

        PayNonConsumableStep(focus, nonConsumableCost);

        return Services.Resources.IsPaymentComplete(nonConsumableCost, focus.NonConsumableResourcesPaidSoFar);
    }

    public void Execute(ResearchFocus focus) => Services.Research.GainResearch(Owner.Player, focus.ResearchId);

    public IList<Payment> GetCost(ResearchId researchId) => Selection
        .FirstOrDefault(s => s.Name.Equals(researchId))?.Cost ?? [];
}
