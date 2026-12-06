using System;
using Godot;
using System.Collections.Generic;
using System.Linq;
using LowAgeCommon.Extensions;

public partial class ServerGame : Game
{
    public const string ScenePath = @"res://app/server/game/ServerGame.tscn";

    private readonly List<int> _notLoadedPlayers = [];
    private readonly List<int> _notInitializedPlayers = [];
    private readonly List<EntityPlacedRequestEvent> _pendingEntityPlacedRequests = [];
    private readonly List<PlanningPhaseEndedRequestEvent> _planningPhaseEndedEventsByTurn = [];
    private int _entityCreationTokenCounter;
    private readonly Dictionary<Guid, List<int>> _pendingPlayersByAbilityExecutions = [];
    private List<int> _playersPendingPlanningPhaseEndResolution = [];
    private List<int> _playersPendingActionEndResolution = [];
    private bool _planningPhaseResolved = true;
    private int _turn;
    private Guid? _actorInAction = null;
    
    private Creator _creator = null!;
    
    public override async void _Ready()
    {
        GD.Print($"{nameof(ServerGame)}: entering");
        
        base._Ready();
        
        _creator = GetNode<Creator>($"{nameof(Creator)}");
        
        _creator.MapCreated += OnRegisterServerEvent;
        Server.Instance.PlayerRemoved += OnPlayerRemoved;
        SaveLoadingFinished += OnServerSaveLoadingFinished;

        // Wait until the parent scene is fully loaded
        await ToSignal(GetTree().Root.GetChild(GetTree().Root.GetChildCount() - 1), "ready");
        
        foreach (var player in Players.Instance.GetAll())
        {
            _notLoadedPlayers.Add(player.Id);
            _notInitializedPlayers.Add(player.StableId);
        }

        var save = Data.Instance.Save;
        if (save is not null)
            LoadGame(save);

        Initialized = true;
    }
    
    public override void _ExitTree()
    {
        _creator.MapCreated -= OnRegisterServerEvent;
        Server.Instance.PlayerRemoved -= OnPlayerRemoved;
    }

    [Rpc(MultiplayerApi.RpcMode.AnyPeer)]
    protected override void OnClientLoaded(int playerId)
    {
        GD.Print($"{nameof(ServerGame)}.{nameof(OnClientLoaded)}: '{playerId}' client loaded");
        _notLoadedPlayers.Remove(playerId);
        
        if (_notLoadedPlayers.IsEmpty())
        {
            if (Data.Instance.Save is null)
            {
                UnpausePlayersAfterMapGeneration();
                return;
            }
            
            UnpausePlayersAfterLoadingSave();
            return;
        }
        
        GD.Print($"{nameof(ServerGame)}.{nameof(OnClientLoaded)}: still waiting for " +
                 $"{_notLoadedPlayers.Count} players to load");
    }

    private void UnpausePlayersAfterMapGeneration()
    {
        GD.Print($"{nameof(ServerGame)}.{nameof(UnpausePlayersAfterMapGeneration)}: all clients have loaded " +
                 $"without a saved game, starting map generation");
            
        var mapFileLocation = _creator.Generate();
        MapLocation = mapFileLocation;
    }

    private void UnpausePlayersAfterLoadingSave()
    {
        if (LoadingSavedGame || _notLoadedPlayers.Count > 0)
        {
            GD.Print($"{nameof(ServerGame)}.{nameof(UnpausePlayersAfterLoadingSave)}: cannot unpause. " +
                     $"{nameof(LoadingSavedGame)} '{LoadingSavedGame}', {nameof(_notLoadedPlayers)}.Count " +
                     $"'{_notLoadedPlayers.Count}'");
            return;
        }
        
        GD.Print($"{nameof(ServerGame)}.{nameof(UnpausePlayersAfterLoadingSave)}: all clients (and server) " +
                 $"have loaded a saved game, unpausing the game for all players");

        SaveGameLoadedByAllPeers();
    }
    
    [Rpc(MultiplayerApi.RpcMode.AnyPeer)]
    protected override void OnRegisterNewGameEvent(string eventBody)
    {
        GD.Print($"{nameof(ServerGame)}.{nameof(OnRegisterNewGameEvent)}: registering new game event " +
                 $"'{eventBody.TrimForLogs()}'");

        var gameEvent = StringToEvent(eventBody);
        if (Events.Any(x => x.Id.Equals(gameEvent.Id)))
        {
            GD.Print($"{nameof(ServerGame)}.{nameof(OnRegisterNewGameEvent)}: event '{gameEvent.Id}' " +
                     "already exists for server");
            return;
        }
        
        Events.Add(gameEvent);

        Rpc(nameof(OnNewGameEventRegistered), eventBody);
        
        ExecuteGameEvent(gameEvent);
    }

    private void OnRegisterServerEvent(IGameEvent gameEvent)
    {
        if (LoadingSavedGame)
            return;
        
        GD.Print($"{nameof(ServerGame)}.{nameof(OnRegisterServerEvent)}: called with {gameEvent.GetType()}");
        OnRegisterNewGameEvent(EventToString(gameEvent));
    }
    
    protected override void ExecuteGameEvent(IGameEvent gameEvent)
    {
        switch (gameEvent)
        {
            case ClientFinishedInitializingEvent clientFinishedInitializingEvent:
                HandleEvent(clientFinishedInitializingEvent);
                break;
            case MapCreatedEvent mapCreatedEvent:
                HandleEvent(mapCreatedEvent);
                break;
            case InitializationCompletedEvent initializationCompletedEvent:
                HandleEvent(initializationCompletedEvent);
                break;
            case EntityPlacedRequestEvent entityPlacedRequestEvent:
                HandleEvent(entityPlacedRequestEvent);
                break;
            case EntityCandidatePlacementCancelledEvent candidatePlacementCancelledEvent:
                HandleEvent(candidatePlacementCancelledEvent);
                break;
            case PlanningPhaseEndedRequestEvent planningPhaseEndedRequestEvent:
                HandleEvent(planningPhaseEndedRequestEvent);
                break;
            case ActionEndedRequestEvent actionEndedRequestEvent:
                HandleEvent(actionEndedRequestEvent);
                break;
            case AbilityExecutionRequestedEvent abilityExecutionRequestedEvent:
                HandleEvent(abilityExecutionRequestedEvent);
                break;
            case AbilityExecutionCompletedEvent abilityExecutionCompletedEvent:
                HandleEvent(abilityExecutionCompletedEvent);
                break;
            case PlanningPhaseEndResolvedEvent planningPhaseEndResolvedEvent:
                HandleEvent(planningPhaseEndResolvedEvent);
                break;
            case ActionEndResolvedEvent actionEndResolvedEvent:
                HandleEvent(actionEndResolvedEvent);
                break;
            default:
                GD.Print($"{nameof(ServerGame)}.{nameof(ExecuteGameEvent)}: could not execute event " +
                         $"'{EventToString(gameEvent).TrimForLogs(50)}...'. Type not implemented or not relevant " +
                         $"for server.");
                break;
        }
    }

    private void HandleEvent(ClientFinishedInitializingEvent clientFinishedInitializingEvent)
    {
        var playerStableId = clientFinishedInitializingEvent.PlayerStableId;
        GD.Print($"{nameof(ServerGame)}.{nameof(ClientFinishedInitializingEvent)}: '{playerStableId}' client initialized");
        _notInitializedPlayers.Remove(playerStableId);
        
        if (_notInitializedPlayers.IsEmpty())
        {
            GD.Print($"{nameof(ServerGame)}.{nameof(ClientFinishedInitializingEvent)}: all clients have loaded, " +
                     "notifying all players");
            
            var @event = new InitializationCompletedEvent
            {
                RandomSeed = SharedRandom.Seed,
                GameId = Guid.NewGuid()
            };
            OnRegisterServerEvent(@event);
            
            return;
        }
        
        GD.Print($"{nameof(ServerGame)}.{nameof(ClientFinishedInitializingEvent)}: still waiting for " +
                 $"{_notInitializedPlayers.Count} players to initialize");
    }

    private void HandleEvent(MapCreatedEvent mapCreatedEvent)
    {
        MapLocation = mapCreatedEvent.MapLocation;
    }

    private void HandleEvent(InitializationCompletedEvent initializationCompletedEvent)
    {
        GameId = initializationCompletedEvent.GameId;
    }

    private void HandleEvent(EntityPlacedRequestEvent entityPlacedRequestEvent)
    {
        _pendingEntityPlacedRequests.Add(entityPlacedRequestEvent);
    }

    private void HandleEvent(EntityCandidatePlacementCancelledEvent @event)
    {
        var placedRequest = _pendingEntityPlacedRequests.FirstOrDefault(r =>
            r.InstanceId.Equals(@event.InstanceId) && r.PlayerStableId.Equals(@event.PlayerStableId));

        if (placedRequest is null)
            return;

        _pendingEntityPlacedRequests.Remove(placedRequest);
    }

    private void HandleEvent(PlanningPhaseEndedRequestEvent @event)
    {
        var existingRequestFromThisPlayer = _planningPhaseEndedEventsByTurn.FirstOrDefault(x => 
            x.PlayerStableId.Equals(@event.PlayerStableId));
        if (existingRequestFromThisPlayer != null)
            _planningPhaseEndedEventsByTurn.Remove(existingRequestFromThisPlayer);
        
        _planningPhaseEndedEventsByTurn.Add(@event);
        
        if (_planningPhaseEndedEventsByTurn.Count != Players.Instance.Count)
            return;

        var cancelledCandidates = GetCancelledCandidates(_planningPhaseEndedEventsByTurn).ToHashSet();

        foreach (var entityPlacedResponse in _pendingEntityPlacedRequests
                     .Where(request => cancelledCandidates.Contains(request.InstanceId) is false)
                     .Select(request => EntityPlacedResponseEvent.From(request, ++_entityCreationTokenCounter)))
        {
            OnRegisterServerEvent(entityPlacedResponse);
        }

        _pendingEntityPlacedRequests.Clear();
        _planningPhaseEndedEventsByTurn.Clear();

        _pendingPlayersByAbilityExecutions.Clear();
        _playersPendingPlanningPhaseEndResolution = Players.Instance.GetAllStableIds().ToList();
        _planningPhaseResolved = false;
        
        _turn = @event.Turn;
        
        var planningPhaseEndedResponse = new PlanningPhaseEndedResponseEvent
        {
            CancelledCandidateEntities = cancelledCandidates.ToList()
        };
        OnRegisterServerEvent(planningPhaseEndedResponse);
    }

    private void HandleEvent(ActionEndedRequestEvent @event)
    {
        _pendingPlayersByAbilityExecutions.Clear();
        _playersPendingActionEndResolution = Players.Instance.GetAllStableIds().ToList();
        
        _actorInAction = @event.ActorInAction;
    }

    private void HandleEvent(AbilityExecutionRequestedEvent @event)
    {
        _pendingPlayersByAbilityExecutions[@event.Id] = Players.Instance.GetAllStableIds().ToList();
    }
    
    private void HandleEvent(AbilityExecutionCompletedEvent @event)
    {
        _pendingPlayersByAbilityExecutions
            .GetValueOrDefault(@event.AbilityExecutionRequestedEventId)? // In niche cases could already be cleared
            .Remove(@event.PlayerStableId);
        
        if (_planningPhaseResolved)
        {
            StartNextAction();
            return;
        }
        
        StartActionPhase();
    }
    
    private void HandleEvent(PlanningPhaseEndResolvedEvent @event)
    {
        if (_planningPhaseResolved)
            return;
        
        _playersPendingPlanningPhaseEndResolution.Remove(@event.PlayerStableId);

        StartActionPhase();
    }
    
    private void HandleEvent(ActionEndResolvedEvent @event)
    {
        if (_planningPhaseResolved is false)
            return;

        _playersPendingActionEndResolution.Remove(@event.PlayerStableId);
        
        StartNextAction();
    }

    private void StartActionPhase()
    {
        if (_playersPendingPlanningPhaseEndResolution.Count > 0
            || AllPlayersCompletedAbilityExecution() is false)
            return;
        
        var actionPhaseStartedEvent = new ActionPhaseStartedEvent
        {
            Turn = _turn
        };
        
        _planningPhaseResolved = true;
        OnRegisterServerEvent(actionPhaseStartedEvent);
    }
    
    private void StartNextAction()
    {
        if (_playersPendingActionEndResolution.Count > 0 
            || AllPlayersCompletedAbilityExecution() is false 
            || _actorInAction is null)
            return;

        var actionEndedResponseEvent = new ActionEndedResponseEvent
        {
            ActorInAction = _actorInAction.Value,
        };

        _actorInAction = null;
        OnRegisterServerEvent(actionEndedResponseEvent);
    }

    private bool AllPlayersCompletedAbilityExecution() => _pendingPlayersByAbilityExecutions.Values
        .All(pendingPlayers => pendingPlayers.Count == 0);

    private static IEnumerable<Guid> GetCancelledCandidates(
        IList<PlanningPhaseEndedRequestEvent> planningPhaseEndedEvents)
    {
        var checkedEventPairs = new HashSet<(Guid, Guid)>();
        
        foreach (var planningPhaseEndedA in planningPhaseEndedEvents)
        {
            foreach (var planningPhaseEndedB in planningPhaseEndedEvents)
            {
                if (planningPhaseEndedA.Id.Equals(planningPhaseEndedB.Id))
                    continue;
                
                var pair = planningPhaseEndedA.Id.CompareTo(planningPhaseEndedB.Id) < 0 
                    ? (planningPhaseEndedA.Id, planningPhaseEndedB.Id) 
                    : (planningPhaseEndedB.Id, planningPhaseEndedA.Id);
                if (checkedEventPairs.Contains(pair))
                    continue;

                foreach (var candidateEntityA in planningPhaseEndedA.CandidateEntities)
                {
                    foreach (var candidateEntityB in planningPhaseEndedB.CandidateEntities)
                    {
                        if (candidateEntityA.OccupyingPositions.Any(candidateEntityB.OccupyingPositions.Contains))
                        {
                            yield return candidateEntityA.EntityId;
                            yield return candidateEntityB.EntityId;
                        }
                    }
                }
                
                checkedEventPairs.Add(pair);
            }
        }
    }
    
    private void OnPlayerRemoved(long playerId)
    {
        if (Players.Instance.Count < 2)
        {
            GD.Print($"{nameof(ServerGame)}.{nameof(OnPlayerRemoved)}: not enough players to run the " +
                     "game, returning to lobby");
            
            // Tell everyone that the game has ended
            Rpc(nameof(GameEnded));
            
            Server.Instance.ResetNetwork();
            
            Callable.From(() => GetTree().ChangeSceneToFile(ServerLobby.ScenePath)).CallDeferred();
        }
        
        GD.Print($"{nameof(ServerGame)}.{nameof(OnPlayerRemoved)}: '{Players.Instance.Count}' players remaining");
    }
    
    private void OnServerSaveLoadingFinished() => UnpausePlayersAfterLoadingSave();
}
