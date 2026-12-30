using LowAgeCommon.Extensions;
using System;
using System.Collections.Generic;
using System.Linq;

namespace LowAgeCore;

/// <summary>
/// Runtime state of a <see cref="Data.Behaviour"/> on an entity: its duration and its stack. A stackable behaviour
/// stacks with all behaviours of its kind on the same entity; a non-stackable one stays alone, and a
/// behaviour of its kind added later has to end right away. Either way, adding one may reset durations
/// (<see cref="Data.Behaviour.CanResetDuration"/>). Its kind is its blueprint and, when that allows an owner
/// (<see cref="Data.Behaviour.OwnerAllowed"/>), whose it is (<see cref="BelongsTo"/>): each owner's are kept apart, with
/// their own stacks and durations. With the same instance for all owners
/// (<see cref="Data.Behaviour.HasSameInstanceForAllOwners"/>) they aren't: a non-stackable one added by another owner
/// takes the place of the one there, for as long as that one had left unless adding resets it.
/// </summary>
public class Behaviour : IClassFromBlueprint<Data.Behaviour>
{
    /// <summary>Raised when the behaviour is destroyed, before it leaves its owner (used by the stacks).</summary>
    public event Action<Behaviour> Destroyed = delegate { };

    /// <summary>The behaviour ended and left its owner.</summary>
    public event Action<Behaviour> Ended = delegate { };

    /// <summary>Its <see cref="Count"/> changed.</summary>
    public event Action<Behaviour> CountChanged = delegate { };

    /// <summary>How much of it there is: its stacks (see <see cref="Stack"/>; types holding an amount say so).</summary>
    public virtual int Count => _stack.Count;

    public Data.Behaviour Blueprint { get; }
    public EndsAt Duration { get; }
    public IReadOnlyCollection<Behaviour> Stack => _stack;
    public bool IsBeingDestroyed { get; private set; }

    /// <summary>
    /// The behaviour is ending (running its effects of ending): like a destroyed one, it no longer counts as there for a
    /// behaviour of its kind added meanwhile (e.g. one its final effects apply again, renewing it).
    /// </summary>
    public bool IsEnding { get; protected set; }

    /// <summary>
    /// Effect chain that applied the behaviour (none for behaviours added on build).
    /// </summary>
    public EffectChain? History { get; set; }

    /// <summary>
    /// The chain that applied the behaviour as the behaviour sees it: its source is who applied it, its origin who
    /// started the chain (none for behaviours added on build).
    /// </summary>
    public AppliedEffectChain? Applied => History is null ? null : new AppliedEffectChain(History);

    /// <summary>The entity the behaviour is on; set when it is applied.</summary>
    public Entity Owner { get; private set; } = null!;

    /// <summary>
    /// Whose behaviour it is, for one that allows an owner (<see cref="Data.Behaviour.OwnerAllowed"/>), as given by what
    /// applied it: e.g. the attacker aiming at the entity it is on. None otherwise.
    /// </summary>
    public Entity? BelongsTo { get; private set; }

    private HashSet<Behaviour> _stack = [];

    public Behaviour(Data.Behaviour blueprint)
    {
        Blueprint = blueprint;
        Duration = new EndsAt(blueprint.EndsAt);
    }

    /// <summary>
    /// The core behaviour for a blueprint (buildables are created by their owner); null for behaviour types that
    /// are not implemented yet.
    /// </summary>
    public static Behaviour? Create(Data.Behaviour blueprint) => blueprint switch
    {
        Data.Ascendable ascendable => new Ascendable(ascendable),
        Data.HighGround highGround => new HighGround(highGround),
        Data.Buff buff => new Buff(buff),
        Data.ExtraAttack extraAttack => new ExtraAttack(extraAttack),
        Data.Income income => new Income(income),
        Data.InterceptDamage interceptDamage => new InterceptDamage(interceptDamage),
        Data.Wait wait => new Wait(wait),
        Data.Tether tether => new Tether(tether),
        Data.Ammunition ammunition => new Ammunition(ammunition),
        Data.Counter counter => new Counter(counter),
        Data.MaskProvider maskProvider => new MaskProvider(maskProvider),
        _ => null
    };

    /// <summary>The validators a behaviour judges by: its triggers' and, for a buildable, its placement's.</summary>
    internal static IEnumerable<Validator> ValidatorsOf(Data.Behaviour behaviour) => behaviour.Triggers
        .SelectMany(trigger => trigger.Validators)
        .Concat(behaviour is Data.Buildable buildable ? buildable.PlacementValidators : []);

    /// <summary>The effects a behaviour of the blueprint runs on its owner as it starts.</summary>
    internal static IEnumerable<EffectId> EffectsOnStart(Data.Behaviour behaviour)
        => behaviour is Data.Buff buff ? buff.InitialEffects : [];

    /// <summary>
    /// Puts the behaviour on its owner, as applied by an effect chain (or none).
    /// </summary>
    /// <param name="belongsTo">Whose it is, kept only by a behaviour that allows it (see <see cref="BelongsTo"/>).</param>
    public void Attach(Entity owner, EffectChain? history, Entity? belongsTo = null)
    {
        Owner = owner;
        History = history;
        BelongsTo = Blueprint.OwnerAllowed ? belongsTo : null;
    }

    private bool IsOfSameKindAs(Behaviour other) => other.Blueprint.Id.Equals(Blueprint.Id)
                                                    && (Blueprint.HasSameInstanceForAllOwners
                                                        || Equals(other.BelongsTo, BelongsTo));

    /// <summary>
    /// The behaviour starts working, once attached, stacked and with its duration reset.
    /// </summary>
    public virtual void Start() { }

    private GameNotifications? _notifications;
    private readonly List<TriggerHandler> _triggerHandlers = [];

    /// <summary>
    /// Listens to the game once put on its owner: its duration counts down, its triggers listen (validated on the
    /// owner's highest tiles, wherever it stands at each validation), and it ends when its duration does or with its
    /// owner.
    /// </summary>
    public void Listen(GameNotifications notifications)
    {
        _notifications = notifications;
        Duration.Attach(notifications, Owner);
        ListenToTriggers(notifications);
        Duration.Completed += OnDurationCompleted;
        notifications.Entities.EntityDestroyed += OnEntityDestroyed;
    }

    /// <summary>Stops listening to the game.</summary>
    public void StopListening()
    {
        if (_notifications is null)
            return;

        Duration.Completed -= OnDurationCompleted;
        _notifications.Entities.EntityDestroyed -= OnEntityDestroyed;
        foreach (var triggerHandler in _triggerHandlers)
        {
            triggerHandler.Triggered -= OnTriggered;
            triggerHandler.StopListening();
        }
        _triggerHandlers.Clear();
        Duration.Detach();
        _notifications = null;
    }

    /// <summary>
    /// The game-side work once the behaviour started on an entity of the game (e.g. registering income, adding high
    /// ground to the map).
    /// </summary>
    public virtual void StartInGame(GameNotifications notifications) { }

    /// <summary>
    /// Once started in the game, it catches up on what ends it that happened before it started: a trigger listening for
    /// the destruction of an entity already destroyed fires (e.g. a behaviour applied by a chain whose origin died on the
    /// way). Types ending with something else say so.
    /// </summary>
    public virtual void CatchUp()
    {
        foreach (var triggerHandler in _triggerHandlers.ToList())
        {
            if (IsBeingDestroyed)
                return;

            triggerHandler.OnStarted();
        }
    }

    /// <summary>
    /// The behaviour ended or was taken off: it stops listening to the game and undoes its game-side work.
    /// </summary>
    public void LeaveGame()
    {
        if (_notifications is not { } notifications)
            return;

        LeaveGame(notifications);
    }

    /// <summary>Stops listening; types with game-side work undo it (before or after, as they need).</summary>
    protected virtual void LeaveGame(GameNotifications notifications) => StopListening();

    private void ListenToTriggers(GameNotifications notifications)
    {
        if (Blueprint.Triggers.Count == 0)
            return;

        var effects = notifications.Effects();
        IList<ITarget> HighestTiles() => effects.Tiles
            .GetHighestTiles(Owner.OccupyingPositions.ToList())
            .WhereNotNull()
            .Cast<ITarget>()
            .ToList();

        foreach (var trigger in Blueprint.Triggers)
        {
            var triggerHandler = TriggerHandler.Setup(trigger, ValidationHandler.Validate(trigger.Validators,
                effects.Resources, effects.Research, effects.Content).WithInitiator(Owner)
                .WithAttackedTiles(effects.Host.GetAttackTargetTiles)
                .WithMasksOf(effects.Tiles));
            triggerHandler.Listen(notifications, Owner);
            triggerHandler
                .With(Owner.Player)
                .With(HighestTiles)
                .With(Applied!, validator => History!.SearchResult(validator, HighestTiles(), Owner, Owner.Player));

            triggerHandler.Triggered += OnTriggered;
            _triggerHandlers.Add(triggerHandler);
        }
    }

    /// <summary>
    /// Its duration ran out; one lasting until its owner's death ends with the death itself (<see cref="OnEntityDestroyed"/>),
    /// so a destruction blocking on-death behaviours keeps its final effects from running.
    /// </summary>
    private void OnDurationCompleted(EndsAt duration)
    {
        if (Owner.Lifecycle.IsBeingDestroyed)
            return;

        OnDurationEnded();
    }

    private void OnEntityDestroyed(Entity entity, Entity? source, bool triggersOnDeathBehaviours)
    {
        if (entity.Equals(Owner) is false)
            return;

        OnOwnerDestroyed(triggersOnDeathBehaviours);
    }

    /// <summary>
    /// Ends the behaviour (subclasses add their effects of ending, e.g. final modifications).
    /// </summary>
    public virtual void End(bool triggersOnDeathBehaviours) => Destroy();

    /// <summary>
    /// Takes back what the behaviour changed on its owner while it lasted, however it stops (ended, or removed by its
    /// trigger); nothing by default. Called once.
    /// </summary>
    protected virtual void Withdraw()
    {
    }

    public void Remove() => End(true);

    /// <summary>
    /// Takes the behaviour off without its effects of ending (as its trigger does): what it changed is given back
    /// (<see cref="Withdraw"/>), its final modifications and effects don't happen.
    /// </summary>
    public void TakeOff()
    {
        if (IsBeingDestroyed)
            return;

        Destroy();
    }

    public void OnDurationEnded()
    {
        if (IsBeingDestroyed)
            return;

        End(true);
    }

    public void OnOwnerDestroyed(bool triggersOnDeathBehaviours)
    {
        if (IsBeingDestroyed)
            return;

        End(triggersOnDeathBehaviours);
    }

    /// <summary>
    /// A trigger of the behaviour fired (at a tile, for an event happening at one): runs its conditional effects there
    /// and, if configured, removes it (without its effects of ending).
    /// </summary>
    public void OnTriggered(Tile? at = null)
    {
        if (IsBeingDestroyed)
            return;

        HandleEffects(Blueprint.ConditionalEffects, at);

        if (Blueprint.RemoveOnConditionsMet)
            TakeOff();
    }

    /// <summary>Its triggers hear that a game event is over (<see cref="GameEventTriggers"/>).</summary>
    public void OnGameEventApplied()
    {
        foreach (var triggerHandler in _triggerHandlers.ToList())
        {
            if (IsBeingDestroyed)
                return;

            triggerHandler.OnGameEventApplied();
        }
    }

    /// <summary>Whether a trigger of it would fire on a game event being over, as the game is now.</summary>
    public bool WouldTriggerOnGameEventApplied
        => IsBeingDestroyed is false && _triggerHandlers.Any(handler => handler.WouldFireOnGameEventApplied);

    /// <summary>
    /// The damage its reaction to its owner being attacked by the attacker would deal to the actor hurt (for attack
    /// previews): when a trigger of it would fire on that attack, what its conditional effects would deal that actor in
    /// a dry run (<see cref="DryRun"/>), through any chain of effects.
    /// </summary>
    /// <param name="preview">The attack's preview, given what those taking a share of that damage would take.</param>
    public int SimulateAttackedDamage(Actor attacker, Entity hurt, DryRun preview)
    {
        if (IsBeingDestroyed || _triggerHandlers.Any(handler => handler.WouldFireOnAttackBy(attacker)) is false)
            return 0;

        var dryRun = new DryRun();
        try
        {
            foreach (var effectId in Blueprint.ConditionalEffects)
            {
                var chain = new EffectChain(History!, effectId, [Owner], Owner.Player, Owner) { DryRun = dryRun };
                if (chain.ValidateLast().IsValid)
                    chain.ExecuteLast();
            }
        }
        finally
        {
            dryRun.Restore();
        }

        foreach (var (to, damage) in dryRun.SharesOf(hurt))
            preview.Shared(hurt, to, damage);
        return dryRun.Damage.TryGetValue(hurt, out var dealt) ? dealt.Damage : 0;
    }

    /// <summary>
    /// A non-stackable behaviour is its own stack; a stackable one collects all behaviours of its kind on
    /// the entity (including itself) and keeps track of their removal.
    /// </summary>
    public void InitializeStack(IEnumerable<Behaviour> behavioursOnEntity)
    {
        if (Blueprint.CanStack is false)
        {
            _stack = [this];
            return;
        }

        foreach (var behaviour in behavioursOnEntity)
        {
            if (IsOfSameKindAs(behaviour) is false)
                continue;

            _stack.Add(behaviour);

            if (ReferenceEquals(behaviour, this))
                continue;

            behaviour.Destroyed += OnStackedBehaviourDestroyed;
        }
    }

    /// <summary>
    /// Called on every behaviour of the entity when another one was added to it. When the outcome is not
    /// <see cref="AddedOutcome.Ignored"/>, the caller ends the added behaviour if needed
    /// (<see cref="AddedOutcome.AddedMustEnd"/>) and then calls <see cref="ResetDurationsAfterAdded"/>; or this one is
    /// taken off, the added one having taken its place (<see cref="AddedOutcome.Replaced"/>).
    /// </summary>
    public AddedOutcome OnBehaviourAdded(Behaviour added)
    {
        if (IsBeingDestroyed || IsEnding)
            return AddedOutcome.Ignored;

        if (ReferenceEquals(added, this) || IsOfSameKindAs(added) is false)
            return AddedOutcome.Ignored;

        if (Blueprint.CanStack is false)
            return Equals(added.BelongsTo, BelongsTo) ? AddedOutcome.AddedMustEnd : AddedOutcome.Replaced;

        _stack.Add(added);
        added.Destroyed += OnStackedBehaviourDestroyed;
        RaiseCountChanged();
        return AddedOutcome.Stacked;
    }

    /// <summary>
    /// When the blueprint allows it, adding a behaviour of its kind resets the duration: of every stacked
    /// behaviour that is not fully reset, or of this one when it does not stack.
    /// </summary>
    public void ResetDurationsAfterAdded()
    {
        if (Blueprint.CanResetDuration is false)
            return;

        if (Blueprint.CanStack)
        {
            foreach (var behaviour in _stack
                         .Where(behaviour => behaviour.Duration.DurationIsFullyReset() is false))
            {
                behaviour.Duration.ResetDuration();
            }
        }
        else
        {
            Duration.ResetDuration();
        }
    }

    /// <summary>
    /// Stops tracking the stack and notifies the other stacked behaviours, which drop this one from their stacks.
    /// </summary>
    public void MarkDestroyed()
    {
        foreach (var stackedBehaviour in _stack)
        {
            stackedBehaviour.Destroyed -= OnStackedBehaviourDestroyed;
        }

        IsBeingDestroyed = true;
        Destroyed(this);
    }

    /// <summary>
    /// Runs effects continuing the behaviour's chain, initiated by its owner on itself (and on the tile given, where
    /// effects aimed at a point land).
    /// </summary>
    protected void HandleEffects(IList<EffectId> effects, Tile? at = null)
    {
        foreach (var effectId in effects)
        {
            var chain = new EffectChain(History!, effectId, at is null ? [Owner] : [at, Owner], Owner.Player, Owner);
            var validation = chain.ValidateLast();
            if (validation.IsValid is false)
            {
                chain.TellRefusal(validation);
                continue;
            }

            chain.ExecuteLast();
        }
    }

    /// <summary>
    /// Stops the behaviour: takes back what it changed on its owner while it lasted (<see cref="Withdraw"/>), then
    /// drops it from the stacks and from its owner.
    /// </summary>
    protected void Destroy()
    {
        Withdraw();
        MarkDestroyed();
        Owner.RemoveBehaviour(this);
        Ended(this);
        LeaveGame();
    }

    private void OnStackedBehaviourDestroyed(Behaviour stackedBehaviour)
    {
        _stack.Remove(stackedBehaviour);
        stackedBehaviour.Destroyed -= OnStackedBehaviourDestroyed;
        RaiseCountChanged();
    }

    /// <summary>Tells that its <see cref="Count"/> changed.</summary>
    protected void RaiseCountChanged() => CountChanged(this);

    public enum AddedOutcome
    {
        Ignored,
        Stacked,
        AddedMustEnd,
        Replaced,
    }
}
