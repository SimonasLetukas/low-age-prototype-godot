using System;
using Godot;
using System.Collections.Generic;
using System.Linq;
using LowAgeCommon.Extensions;

public partial class ServerGame : GameNode
{
    public const string ScenePath = @"res://app/server/game/ServerGame.tscn";

    private readonly List<int> _notLoadedPlayers = [];
    private readonly List<int> _notInitializedPlayers = [];
    private readonly TurnCoordinator _turnCoordinator = new(() => Players.Instance.GetAllStableIds());

    /// <summary>The session's random source: it shuffles the starting areas and its seed is sent to every peer.</summary>
    private readonly SharedRandom _random = SharedRandom.WithNewSeed();
    
    private Creator _creator = null!;
    
    public override async void _Ready()
    {
        GD.Print($"{nameof(ServerGame)}: entering");
        
        base._Ready();
        
        _creator = GetNode<Creator>($"{nameof(Creator)}");
        
        _creator.MapCreated += OnRegisterServerEvent;
        _turnCoordinator.EventRaised += OnRegisterServerEvent;
        Server.Instance.PlayerRemoved += OnPlayerRemoved;
        SaveLoadingFinished += OnServerSaveLoadingFinished;

        // Wait until the parent scene is fully loaded
        await ToSignal(GetTree().Root.GetChild(GetTree().Root.GetChildCount() - 1), "ready");
        
        foreach (var player in Players.Instance.GetAll())
        {
            _notLoadedPlayers.Add(player.Id);
            _notInitializedPlayers.Add(player.StableId);
        }

        var save = ContentData.Instance.Save;
        if (save is not null)
            LoadGame(save);

        Initialized = true;
    }
    
    public override void _ExitTree()
    {
        _creator.MapCreated -= OnRegisterServerEvent;
        _turnCoordinator.EventRaised -= OnRegisterServerEvent;
        Server.Instance.PlayerRemoved -= OnPlayerRemoved;
    }

    [Rpc(MultiplayerApi.RpcMode.AnyPeer)]
    protected override void OnClientLoaded(int playerId)
    {
        GD.Print($"{nameof(ServerGame)}.{nameof(OnClientLoaded)}: '{playerId}' client loaded");
        _notLoadedPlayers.Remove(playerId);
        
        if (_notLoadedPlayers.IsEmpty())
        {
            if (ContentData.Instance.Save is null)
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
            
        var mapFileLocation = _creator.Generate(_random);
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
                _turnCoordinator.HandleEvent(entityPlacedRequestEvent);
                break;
            case EntityCandidatePlacementCancelledEvent candidatePlacementCancelledEvent:
                _turnCoordinator.HandleEvent(candidatePlacementCancelledEvent);
                break;
            case PlanningPhaseEndedRequestEvent planningPhaseEndedRequestEvent:
                _turnCoordinator.HandleEvent(planningPhaseEndedRequestEvent);
                break;
            case ActionEndedRequestEvent actionEndedRequestEvent:
                _turnCoordinator.HandleEvent(actionEndedRequestEvent);
                break;
            case AbilityExecutionRequestedEvent abilityExecutionRequestedEvent:
                _turnCoordinator.HandleEvent(abilityExecutionRequestedEvent);
                break;
            case AbilityExecutionCompletedEvent abilityExecutionCompletedEvent:
                _turnCoordinator.HandleEvent(abilityExecutionCompletedEvent);
                break;
            case PlanningPhaseEndResolvedEvent planningPhaseEndResolvedEvent:
                _turnCoordinator.HandleEvent(planningPhaseEndResolvedEvent);
                break;
            case ActionEndResolvedEvent actionEndResolvedEvent:
                _turnCoordinator.HandleEvent(actionEndResolvedEvent);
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
                RandomSeed = _random.Seed,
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
