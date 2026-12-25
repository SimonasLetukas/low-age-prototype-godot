using System;
using System.Collections.Generic;

namespace LowAgeCore;

/// <summary>
/// Raises <see cref="Triggered"/> when its <see cref="Event"/> happens (and, for some events, its validators pass): the
/// start of an action or planning phase or of the listening entity's action, a tile the listening entity left on a move
/// (with that tile), the destruction of the chain's origin or source entity, the interruption of the chain's origin (an
/// ability of it disabled: <see cref="Actor.Interrupted"/>), a behaviour of the listening entity ending, or an update
/// of the listened player's stockpile. The caller forwards those notifications.
/// </summary>
public sealed class TriggerHandler
{
    /// <summary>The event happened, at the tile given for events that happen at one (none for the others).</summary>
    public event Action<Tile?> Triggered = delegate { };

    public static TriggerHandler Setup(Trigger trigger, ValidationHandler validationHandler)
        => new(trigger, validationHandler);

    private readonly Event _event;
    private readonly ValidationHandler _validationHandler;
    private Player? _playerListener;
    private IEffectHistory? _effectHistoryListener;

    private TriggerHandler(Trigger trigger, ValidationHandler validationHandler)
    {
        _event = trigger.Event;
        _validationHandler = validationHandler;
    }

    public TriggerHandler With(Player playerSource)
    {
        _playerListener = playerSource;
        _validationHandler.With(playerSource);
        return this;
    }

    public TriggerHandler With(IEnumerable<ITarget> targetSource)
    {
        _validationHandler.With(targetSource);
        return this;
    }

    public TriggerHandler With(IEffectHistory effectHistorySource, Func<ResultValidator, IList<ITarget>?> resultSearch)
    {
        _validationHandler.With(effectHistorySource, resultSearch);
        _effectHistoryListener = effectHistorySource;
        ListenToOrigin();
        return this;
    }

    private GameNotifications? _notifications;

    private Entity? _entity;

    private Actor? _origin;

    /// <summary>
    /// Listens to phase starts, the entity's action starts, destroyed entities and resource updates of the game, to the
    /// tiles the entity leaves and its behaviours ending, and to the chain's origin being interrupted.
    /// </summary>
    public void Listen(GameNotifications notifications, Entity entity)
    {
        _notifications = notifications;
        _entity = entity;
        notifications.Turns.WhenActionStarted += OnWhenActionStarted;
        notifications.Turns.WhenPhaseStarted += OnTurnWhenPhaseStarted;
        notifications.Entities.EntityDestroyed += OnRegistryEntityDestroyed;
        notifications.Resources.PlayerResourcesUpdated += OnPlayerResourcesUpdated;
        entity.LeftTile += OnEntityLeftTile;
        entity.BehaviourEnded += OnEntityBehaviourEnded;
        ListenToOrigin();
    }

    public void StopListening()
    {
        if (_notifications is null)
            return;

        _notifications.Turns.WhenActionStarted -= OnWhenActionStarted;
        _notifications.Turns.WhenPhaseStarted -= OnTurnWhenPhaseStarted;
        _notifications.Entities.EntityDestroyed -= OnRegistryEntityDestroyed;
        _notifications.Resources.PlayerResourcesUpdated -= OnPlayerResourcesUpdated;
        if (_entity is not null)
        {
            _entity.LeftTile -= OnEntityLeftTile;
            _entity.BehaviourEnded -= OnEntityBehaviourEnded;
        }

        if (_origin is not null)
            _origin.Interrupted -= OnOriginInterrupted;
        _origin = null;
        _notifications = null;
    }

    private void ListenToOrigin()
    {
        if (_notifications is null || _origin is not null || _event.Equals(Event.OriginIsInterrupted) is false
            || _effectHistoryListener?.OriginEntityOrNull is not Actor origin)
            return;

        _origin = origin;
        _origin.Interrupted += OnOriginInterrupted;
    }

    private void OnTurnWhenPhaseStarted(int turn, TurnPhase phase) => OnPhaseStarted(phase);

    private void OnRegistryEntityDestroyed(Entity entity, Entity? source, bool triggersOnDeathBehaviours)
        => OnEntityDestroyed(entity);

    private void OnPlayerResourcesUpdated(Player player, IList<Payment> currentStockpile)
        => OnPlayerResourcesUpdated(player);

    public void OnPhaseStarted(TurnPhase phase)
    {
        if (_event.Equals(Event.EntityStartedActionPhase) && phase.Equals(TurnPhase.Action))
            Triggered(null);

        if (_event.Equals(Event.EntityStartedPlanningPhase) && phase.Equals(TurnPhase.Planning))
            Triggered(null);
    }

    public void OnWhenActionStarted(Actor actor)
    {
        if (_event.Equals(Event.EntityStartedAction) is false || actor.Equals(_entity) is false)
            return;

        if (_validationHandler.Handle().IsValid is false)
            return;

        Triggered(null);
    }

    public void OnEntityLeftTile(Entity entity, Tile tile)
    {
        if (_event.Equals(Event.EntityLeftTile) is false || entity.Equals(_entity) is false)
            return;

        if (_validationHandler.Handle().IsValid is false)
            return;

        Triggered(tile);
    }

    public void OnEntityDestroyed(Entity entity)
    {
        var gotOriginEntity = _event.Equals(Event.OriginIsDestroyed)
                              && entity.Equals(_effectHistoryListener?.OriginEntityOrNull);
        var gotSourceEntity = _event.Equals(Event.SourceIsDestroyed)
                              && entity.Equals(_effectHistoryListener?.SourceEntityOrNull);

        if ((gotOriginEntity || gotSourceEntity) is false)
            return;

        if (_validationHandler.Handle().IsValid is false)
            return;

        Triggered(null);
    }

    /// <summary>A behaviour of the listening entity ended or was taken off.</summary>
    public void OnEntityBehaviourEnded(Behaviour behaviour)
    {
        if (_event.Equals(Event.EntityBehaviourEnded) is false)
            return;

        if (_validationHandler.Handle().IsValid is false)
            return;

        Triggered(null);
    }

    /// <summary>The chain's origin was interrupted (see <see cref="Actor.Interrupted"/>).</summary>
    public void OnOriginInterrupted(Actor origin)
    {
        if (_event.Equals(Event.OriginIsInterrupted) is false)
            return;

        if (_validationHandler.Handle().IsValid is false)
            return;

        Triggered(null);
    }

    public void OnPlayerResourcesUpdated(Player player)
    {
        if (_event.Equals(Event.PlayerResourcesStockpileUpdated) is false)
            return;

        if (player.Equals(_playerListener) is false)
            return;

        if (_validationHandler.Handle().IsValid is false)
            return;

        Triggered(null);
    }
}
