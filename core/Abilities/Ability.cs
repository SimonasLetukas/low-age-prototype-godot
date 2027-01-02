using System.Collections.Generic;

namespace LowAgeCore;

/// <summary>
/// Runtime state of an actor's <see cref="Data.Ability"/>: its cooldown, whether it is disabled (e.g. silenced) and
/// its cost split into consumable resources (paid upfront) and non-consumable ones (paid over time).
/// </summary>
public class Ability : IClassFromBlueprint<Data.Ability>
{
    public Data.Ability Blueprint { get; }
    public EndsAt Cooldown { get; }
    public bool Disabled { get; private set; }
    public IList<Payment> ConsumableCost { get; }
    public IList<Payment> NonConsumableCost { get; }

    /// <summary>The actor the ability belongs to; set when it is added.</summary>
    public Actor Owner { get; internal set; } = null!;

    /// <summary>The game's services the ability uses; set when it is added.</summary>
    public AbilityServices Services { get; internal set; } = null!;

    /// <summary>Whether using it takes its owner's action (an ability without an action of its own: no).</summary>
    public virtual bool CasterConsumesAction => false;

    /// <summary>
    /// Whether it may be used however far its owner moved in the same action (otherwise after a step at most); null when
    /// moving doesn't matter to it, as it isn't used in its owner's action or takes none.
    /// </summary>
    public virtual bool? IsAllowedAfterMoving => CasterConsumesAction && Blueprint.TurnPhase.Equals(TurnPhase.Action)
        ? Blueprint.AllowedAfterMoving
        : null;

    /// <summary>
    /// Whether executing it is its owner's action of the turn: a planning-phase ability that takes the owner's action,
    /// executed between the planning and the action phase (decided alike on every peer, from its blueprint). Decided:
    /// its owner sits out that turn's action phase; the action starts right before its first such execution of the turn
    /// (in the order the server relays them), so "at the start of its action" effects happen then and an owner dying of
    /// them doesn't execute it; all planned actions end together before the action phase starts, as any action ends
    /// (durations counted in actions, passives, doodads), so a debuff counted in actions doesn't stick to an actor that
    /// plans every turn.
    /// </summary>
    public bool IsPlannedAction => CasterConsumesAction && Blueprint.TurnPhase.Equals(TurnPhase.Planning);

    /// <summary>Whether the ability has a focus queued (an ability without focuses: never).</summary>
    public virtual bool IsActivated => false;

    /// <summary>
    /// How far it got with paying its non-consumable cost, while it is activated and not executed yet.
    /// </summary>
    public virtual AbilityProgress? Progress => null;

    /// <summary>The research its owner's player gains at once when its activation (<see cref="Progress"/>) executes.</summary>
    public virtual IEnumerable<ResearchId> ResearchInProgress => [];

    /// <summary>
    /// The turns its non-consumable cost takes with its player's current income (<see cref="int.MaxValue"/> when it would
    /// never be paid); none without such a cost.
    /// </summary>
    public int? TurnsNeeded => NonConsumableCost.Any() ? TurnsToPay(Blueprint.Cost, []) : null;

    /// <summary>
    /// Whether its owner's player can pay what a use takes from the stockpile at once; an activated one has been paid.
    /// </summary>
    public bool IsAffordable => IsActivated || CanPay(CostOfUse);

    /// <summary>The consumable cost its next use takes: the ability's own by default.</summary>
    protected virtual IList<Payment> CostOfUse => ConsumableCost;

    /// <summary>Whether the owner's player has the cost's consumable resources (the others are paid over time).</summary>
    protected bool CanPay(IList<Payment> cost) => Services.Resources
        .CanSubtractResources(Services.Resources.GetCurrentPlayerStockpile(Owner.Player), cost);

    protected int TurnsToPay(IList<Payment> cost, IList<Payment> paidSoFar) => Services.Resources
        .SimulateProductionLength(cost, Services.Resources.GetCurrentPlayerStockpile(Owner.Player), paidSoFar, 1f);

    /// <summary>
    /// Whether nothing of the ability itself keeps it from being used: it is not disabled, its cooldown is over and
    /// its owner's player has the research it needs.
    /// </summary>
    public bool IsReady => Disabled is false && Cooldown.HasCompleted() && MissingResearch().Count == 0;

    /// <summary>
    /// The core ability for a blueprint (types whose rules are not core yet get the base ability).
    /// </summary>
    public static Ability Create(Data.Ability blueprint, IResourceService resources) => blueprint switch
    {
        Data.Instant instant => new Instant(instant, resources),
        Data.AttackOverride attackOverride => new AttackOverride(attackOverride, resources),
        Data.Target target => new Target(target, resources),
        Data.Research research => new Research(research, resources),
        Data.Build build => new Build(build, resources),
        Data.Passive passive => new Passive(passive, resources),
        Data.Toggle toggle => new Toggle(toggle, resources),
        _ => new Ability(blueprint, resources)
    };

    public Ability(Data.Ability blueprint, IResourceService resources)
    {
        Blueprint = blueprint;
        Cooldown = new EndsAt(blueprint.Cooldown);
        ConsumableCost = resources.GetConsumableResources(blueprint.Cost);
        NonConsumableCost = resources.GetNonConsumableResources(blueprint.Cost);
    }

    /// <summary>Whether it works on whatever its owner's flags disable (see <see cref="Actor.Disables"/>).</summary>
    public virtual bool CannotBeDisabled => false;

    public virtual void SetDisabled(bool disabled) => Disabled = disabled;

    /// <summary>
    /// Its owner is being replaced by an actor with the same ability, which goes on with its activations
    /// (<see cref="Actor.TakeOverWork"/>): they aren't cancelled as its owner goes.
    /// </summary>
    internal bool WorkIsTakenOver { get; set; }

    /// <summary>Goes on with the activations of the same ability of a replaced actor (none by default).</summary>
    internal virtual void TakeOverWork(Ability from)
    {
    }

    /// <summary>
    /// The research the ability needs that its owner's player does not have yet, while research is played (without
    /// research every ability is available).
    /// </summary>
    public IList<ResearchId> MissingResearch()
    {
        if (Services.Options.ResearchEnabled is false)
            return [];

        var acquired = Services.Research.GetResearchByPlayer(Owner.Player);
        return Blueprint.ResearchNeeded.Where(research => acquired.Contains(research) is false).ToList();
    }

    /// <summary>
    /// The research a selection item needs that the owner's player does not have yet, while research is played
    /// (without research every item is available).
    /// </summary>
    public IList<ResearchId> MissingResearchFor<T>(Selection<T> item) where T : LowAgeCommon.Id
    {
        if (Services.Options.ResearchEnabled is false)
            return [];

        var acquired = Services.Research.GetResearchByPlayer(Owner.Player);
        return item.ResearchNeeded.Where(research => acquired.Contains(research) is false).ToList();
    }

    /// <summary>
    /// Whether it holds focuses every peer knows of: executions that arrived (as game events) and are not done yet,
    /// such as a planned action's, held until the action phase ends. A planned activation its player's peer hasn't sent
    /// yet isn't one: the other peers don't know of it.
    /// </summary>
    public virtual bool HoldsSharedFoci => false;

    /// <summary>
    /// It takes a replaced ability's place on its owner (see <see cref="Actor.ReplaceAbility"/>): it starts listening,
    /// as at its owner's creation.
    /// </summary>
    public virtual void JoinOwner() => Attach();

    /// <summary>
    /// It is taken off its owner (replaced, see <see cref="Actor.ReplaceAbility"/>): it stops listening.
    /// </summary>
    public virtual void LeaveOwner() => Detach();

    /// <summary>Cancels every activation (abilities that are not activated have none).</summary>
    public virtual void CancelActivations()
    {
    }

    /// <summary>
    /// Starts listening to the game (its turn flow and entities) and requesting executions through it; ability types
    /// that are not implemented do not listen.
    /// </summary>
    public virtual void Attach()
    {
    }

    /// <summary>Stops listening to the game.</summary>
    public virtual void Detach()
    {
    }

    /// <summary>
    /// The tiles an area that is its owner's attack reach covers (<see cref="Data.AttackReach"/>): where that attack
    /// reaches from where the owner stands now, at their levels (none for an owner without that attack, or before the
    /// map exists); null for any other area, which covers positions.
    /// </summary>
    protected IList<Tile>? ReachedTiles(IShape area) => area is Data.AttackReach reach
        ? Owner is Actor actor && Services.Map() is { } map ? actor.GetAttackTargetTiles(reach.AttackType, map) : []
        : null;

    /// <summary>The game's notifications (only once attached).</summary>
    protected GameNotifications Notifications => Services.Notifications
        ?? throw new InvalidOperationException($"{Blueprint.Id} has no game notifications to attach to.");

    /// <summary>Requests that every peer executes the focus (sent as a game event).</summary>
    protected void RequestExecutionByAll(IAbilityFocus focus) => Notifications.Request(new AbilityExecutionRequestedEvent
    {
        SourceActorId = Owner.InstanceId,
        AbilityId = Blueprint.Id,
        Focus = focus
    });

    /// <summary>
    /// A focus of the ability arrived (as a game event) to be executed on this peer; ability types that are not
    /// implemented ignore it.
    /// </summary>
    public virtual void Execute(IAbilityFocus focus)
    {
    }

    /// <summary>
    /// Whether an execution that arrives is still to be executed, decided alike on every peer: not once what cancels an
    /// activation (and refunds it on its player's peer, the only one that has paid it by then) happened on its way, e.g.
    /// in an execution just before: the ability disabled, what it was aimed at or builds destroyed.
    /// </summary>
    public virtual bool StillStands(IAbilityFocus focus) => Disabled is false;

    public void StartCooldown() => Cooldown.ResetDuration();

    /// <summary>
    /// Pays one step of a non-consumable cost (the ability's, unless given) for the focus from the owner's stockpile.
    /// </summary>
    public void PayNonConsumableStep(IActiveAbilityFocus focus, IList<Payment>? nonConsumableCost = null)
    {
        nonConsumableCost ??= NonConsumableCost;
        if (nonConsumableCost.Any() is false)
            return;

        var currentPlayerStockpile = Services.Resources.GetCurrentPlayerStockpile(Owner.Player);
        var nonConsumableStockpile = Services.Resources.GetNonConsumableResources(currentPlayerStockpile);
        var (_, updatedPaidSoFar) = Services.Resources.SimulatePayment(nonConsumableCost,
            nonConsumableStockpile, focus.NonConsumableResourcesPaidSoFar, 1f);

        focus.NonConsumableResourcesPaidSoFar = updatedPaidSoFar;
    }
}
