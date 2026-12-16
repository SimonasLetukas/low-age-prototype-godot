using System;
using Godot;
using System.Collections.Generic;
using System.Linq;
using LowAgeCommon.Extensions;

public partial class ServerGame : GameNode
{
    public const string ScenePath = @"res://app/server/game/ServerGame.tscn";

    private readonly List<int> _notLoadedPlayers = [];

    /// <summary>The session's rules (map creation, initialization, turns); this node relays what it raises.</summary>
    private SessionCoordinator _session = null!;
    
    private Creator _creator = null!;
    
    public override async void _Ready()
    {
        GD.Print($"{nameof(ServerGame)}: entering");
        
        base._Ready();
        
        _creator = GetNode<Creator>($"{nameof(Creator)}");
        
        _session = new SessionCoordinator(() => Players.Instance.GetAllStableIds(), () => LoadingSavedGame)
        {
            Options = Client.Instance.SessionOptions
        };
        _session.EventRaised += OnRegisterServerEvent;
        Server.Instance.PlayerRemoved += OnPlayerRemoved;
        SaveLoadingFinished += OnServerSaveLoadingFinished;

        // Wait until the parent scene is fully loaded
        await ToSignal(GetTree().Root.GetChild(GetTree().Root.GetChildCount() - 1), "ready");
        
        foreach (var player in Players.Instance.GetHumans()) // AI seats load with the host's client
            _notLoadedPlayers.Add(player.Id);

        var save = ContentData.Instance.Save;
        if (save is not null)
            LoadGame(save);

        Initialized = true;
    }
    
    public override void _ExitTree()
    {
        _session.EventRaised -= OnRegisterServerEvent;
        Server.Instance.PlayerRemoved -= OnPlayerRemoved;
        base._ExitTree();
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
            
        if (_creator.Read() is { } map)
            _session.CreateMap(map);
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
        if (Game.Events.Record(gameEvent) is false)
        {
            GD.Print($"{nameof(ServerGame)}.{nameof(OnRegisterNewGameEvent)}: event '{gameEvent.Id}' " +
                     "already exists for server");
            return;
        }

        Rpc(nameof(OnNewGameEventRegistered), eventBody);
        
        ExecuteGameEvent(gameEvent);
    }

    /// <remarks>The session raises nothing while a save loads.</remarks>
    private void OnRegisterServerEvent(IGameEvent gameEvent)
    {
        GD.Print($"{nameof(ServerGame)}.{nameof(OnRegisterServerEvent)}: called with {gameEvent.GetType()}");
        OnRegisterNewGameEvent(EventToString(gameEvent));
    }
    
    protected override void ExecuteGameEvent(IGameEvent gameEvent)
    {
        if (_session.HandleEvent(gameEvent))
            return;

        GD.Print($"{nameof(ServerGame)}.{nameof(ExecuteGameEvent)}: could not execute event " +
                 $"'{EventToString(gameEvent).TrimForLogs(50)}...'. Type not implemented or not relevant " +
                 $"for server.");
    }

    private void OnPlayerRemoved(long playerId)
    {
        if (AiSeats.GameEndsWhenPlayerLeft((int)playerId, Client.Instance.HostId, Players.Instance.GetAll().ToList()))
        {
            GD.Print($"{nameof(ServerGame)}.{nameof(OnPlayerRemoved)}: the game can't go on without player " +
                     $"{playerId}, returning to lobby");
            
            // Tell everyone that the game has ended
            Rpc(nameof(GameEnded));
            
            Server.Instance.ResetNetwork();
            
            Callable.From(() => GetTree().ChangeSceneToFile(ServerLobby.ScenePath)).CallDeferred();
        }
        
        GD.Print($"{nameof(ServerGame)}.{nameof(OnPlayerRemoved)}: '{Players.Instance.Count}' players remaining");
    }
    
    private void OnServerSaveLoadingFinished() => UnpausePlayersAfterLoadingSave();
}
