using System;
using System.Collections.Generic;
using Godot;
using LowAgeData.Domain.Common;
using LowAgeCommon;
using MultipurposePathfinding;

/// <summary>
/// Used to pass around events globally when wiring them directly is not an option
/// </summary>
public partial class EventBus : Node
{
    #region Singleton

    public static EventBus Instance = null!;
    
    public override void _Ready()
    {
        base._Ready();
        
        // ReSharper disable once ConditionIsAlwaysTrueOrFalseAccordingToNullableAPIContract
        if (Instance is null)
        {
            Instance = this;
        }
    }

    #endregion Singleton

    #region Events

    
    public event Action<int, TurnPhase> PhaseStarted = delegate { };
    public void RaisePhaseStarted(int turn, TurnPhase phase) => PhaseStarted(turn, phase);
    
    public event Action<int, TurnPhase> PhaseEnded = delegate { };
    public void RaisePhaseEnded(int turn, TurnPhase phase) => PhaseEnded(turn, phase);

    public event Action<ActorNode> ActionStarted = delegate { };
    public void RaiseActionStarted(ActorNode actor) => ActionStarted(actor);
    
    public event Action<ActorNode> ActionEnded = delegate { };
    public void RaiseActionEnded(ActorNode actor) => ActionEnded(actor);

    public event Action<IList<ActorNode>> InitiativeQueueUpdated = delegate { };
    public void RaiseInitiativeQueueUpdated(IList<ActorNode> actors) => InitiativeQueueUpdated(actors);

    
    public event Action<EntityNode> EntityPlaced = delegate { };
    public void RaiseEntityPlaced(EntityNode entity) => EntityPlaced(entity);

    public event Action<EntityNode, bool> EntityRevealedUpdated = delegate { };
    public void RaiseEntityRevealedUpdated(EntityNode entity, bool isRevealed) => EntityRevealedUpdated(entity, isRevealed);
    

    public event Action<UnitNode, float> UnitMoved = delegate { };
    public void RaiseUnitMoved(UnitNode unit, float movementSpent) => UnitMoved(unit, movementSpent);

    public event Action<EntityNode, EntityNode, int, DamageType> RawDamageDone = delegate { };
    public void RaiseRawDamageDone(EntityNode to, EntityNode from, int amount, DamageType type) 
        => RawDamageDone(to, from, amount, type);
    
    public event Action<EntityNode, EntityNode, int, DamageType> FinalDamageDone = delegate { };
    public void RaiseFinalDamageDone(EntityNode to, EntityNode from, int amount, DamageType type) 
        => FinalDamageDone(to, from, amount, type);

    public event Action<ActorNode, int> ActorHealed = delegate { };
    public void RaiseActorHealed(ActorNode actor, int amount) => ActorHealed(actor, amount);
    
    public event Action<EntityNode, EntityNode?, bool> EntityDestroyed = delegate { };
    public void RaiseEntityDestroyed(EntityNode entity, EntityNode? source, bool triggersOnDeathBehaviours) 
        => EntityDestroyed(entity, source, triggersOnDeathBehaviours);
    
    public event Action<IPathfindingUpdatable, bool> PathfindingUpdating = delegate { };
    public void RaisePathfindingUpdating(IPathfindingUpdatable data, bool isAdded) => PathfindingUpdating(data, isAdded);

    public event Action<Point> HighGroundPointCreated = delegate { };
    public void RaiseHighGroundPointCreated(Point point) 
        => HighGroundPointCreated(point);
    
    public event Action<Point> HighGroundPointRemoved = delegate { };
    public void RaiseHighGroundPointRemoved(Point point) => HighGroundPointRemoved(point);

    public event Action<Player, IList<Payment>> PlayerResourcesUpdated = delegate { };
    public void RaisePlayerResourcesUpdated(Player player, IList<Payment> currentStockpile) 
        => PlayerResourcesUpdated(player, currentStockpile);

    public event Action<Player, IList<Payment>> ResourcesGained = delegate { };
    public void RaiseResourcesGained(Player player, IList<Payment> resourcesGained) 
        => ResourcesGained(player, resourcesGained);

    

    public event Action<Player, IList<Payment>, bool> ResourcesSpent = delegate { };
    public void RaiseResourcesSpent(Player player, IList<Payment> resourcesSpent, bool isRefund) 
        => ResourcesSpent(player, resourcesSpent, isRefund);
    
    
    
    public event Action<IncomeProvider, IList<Payment>> IncomeProviderPaymentUpdated = delegate { };
    public void RaiseIncomeProviderPaymentUpdated(IncomeProvider provider, IList<Payment> updatedPayment) => IncomeProviderPaymentUpdated(provider, updatedPayment);

    
    
    
    
    public event Action<Player> GameLost = delegate { };
    public void RaiseGameLost(Player player) => GameLost(player);

    #endregion Events
}