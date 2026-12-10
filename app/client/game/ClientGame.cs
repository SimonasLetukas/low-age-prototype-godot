using System;
using System.IO;
using Godot;
using System.Linq;
using LowAgeCommon.Extensions;
using Newtonsoft.Json;
using FileAccess = Godot.FileAccess;

public partial class ClientGame : GameNode
{
    public const string ScenePath = @"res://app/client/game/ClientGame.tscn";
    private const string SaveLocation = "user://saves";

    /// <summary>
    /// When false, the game is never written to <see cref="SaveLocation"/>. Disabled by development tools that replay
    /// saves (<see cref="SaveReplayRunner"/>) so they never overwrite or add the user's save files.
    /// </summary>
    public static bool SavingEnabled { get; set; } = true;
    
    private ClientMap _map = null!;
    private Camera _camera = null!;
    private Mouse _mouse = null!;
    private Interface _interface = null!;
    
    public override async void _Ready()
    {
        Log.Info(nameof(ClientGame), nameof(_Ready), "Entering");
        
        base._Ready();
        
        _map = GetNode<ClientMap>($"{nameof(Map)}");
        _camera = GetNode<Camera>($"{nameof(Camera)}");
        _mouse = GetNode<Mouse>($"{nameof(Mouse)}");
        _interface = GetNode<Interface>($"{nameof(Interface)}");
        
        SetPaused(true);
        
        // Wait until the parent scene is fully loaded
        await ToSignal(GetTree().Root.GetChild(GetTree().Root.GetChildCount() - 1), "ready");

        ConnectSignals();

        var save = ContentData.Instance.Save;
        if (save is not null)
            LoadGame(save);
        
        MarkAsLoaded();
    }

    public override void _EnterTree()
    {
        base._EnterTree();
        GameMetrics.Instance.TrackGame(Context);
    }

    public override void _ExitTree()
    {
        DisconnectSignals();
        GameMetrics.Instance.StopTracking(Context);
        base._ExitTree();
    }

    private bool _effectsSubscribed;

    protected override Player GetPerspective() => Players.Instance.Current;

    protected override GameContext CreateContext(Core.Game game)
    {
        var map = GetNode<ClientMap>(nameof(Map));
        return new GameContext
        {
            Session = game,
            TurnFlow = game.Turns,
            Turns = map,
            Map = map,
            Entities = map.GetNode<Entities>(nameof(Entities)),
            Resources = game.Resources,
            Research = game.Research,
            EntityRegistry = game.Entities
        };
    }

    private void ConnectSignals()
    {
        Log.Info(nameof(ClientGame), nameof(ConnectSignals), "Connecting signals.");

        SaveLoadingFinished += OnClientSaveLoadingFinished;
        
        _mouse.Connect(nameof(Mouse.LeftReleasedWithoutDrag), new Callable(_map, nameof(ClientMap.OnMouseLeftReleasedWithoutDrag)));
        _mouse.Connect(nameof(Mouse.RightReleasedWithoutExamine), new Callable(_map, nameof(ClientMap.OnMouseRightReleasedWithoutExamine)));

        _mouse.Connect(nameof(Mouse.MouseDragged), new Callable(_camera, nameof(Camera.OnMouseDragged)));
        _mouse.Connect(nameof(Mouse.TakingControl), new Callable(_camera, nameof(Camera.OnMouseTakingControl)));
        
        _interface.MouseEntered += _mouse.OnInterfaceMouseEntered;
        _interface.MouseExited += _mouse.OnInterfaceMouseExited;
        _interface.SelectedToBuild += _map.OnInterfaceSelectedToBuild;
        _interface.SelectedToResearch += _map.OnInterfaceSelectedToResearch;
        _interface.AttackSelected += _map.OnInterfaceAttackSelected;
        _interface.NextTurnClicked += Turns.OnNextTurnButtonClicked;
        _interface.InitiativePanelActorHovered += _map.OnInitiativePanelActorHovered;
        _interface.InitiativePanelActorSelected += _map.OnInitiativePanelActorSelected;
        _interface.AbilitySelected += _map.OnInterfaceAbilitySelected;
        _interface.AbilityDeselected += _map.OnInterfaceAbilityDeselected;
        _interface.CandidatePlacementCancelled += _map.Entities.OnCandidatePlacementCancelled;
        
        _map.FinishedInitializing += OnMapFinishedInitializing;
        _map.EntityIsBeingPlaced += _interface.OnEntityIsBeingPlaced;
        _map.Entities.EntitySelected += _interface.OnEntitySelected;
        _map.Entities.EntityDeselected += _interface.OnEntityDeselected;

        Game.Turns.PhaseStarted += OnPhaseStarted;
        
        _map.UnitMovementIssued += RegisterNewGameEvent;
        _map.EntityAttacked += RegisterNewGameEvent;
        _map.Entities.EntityPlaced += RegisterNewGameEvent;
        _map.Entities.CandidatePlacementCancelled += RegisterNewGameEvent;
        _map.Entities.AbilityExecutionRequested += RegisterNewGameEvent;
        _map.Entities.AbilityExecutionCompleted += RegisterNewGameEvent;
        
        Turns.PlanningPhaseEnded += RegisterNewGameEvent;
        Turns.PlanningPhaseEndResolved += RegisterNewGameEvent;
        Turns.ActionEnded += RegisterNewGameEvent;
        Turns.ActionEndResolved += RegisterNewGameEvent;
    }

    private void DisconnectSignals()
    {
        _interface.MouseEntered -= _mouse.OnInterfaceMouseEntered;
        _interface.MouseExited -= _mouse.OnInterfaceMouseExited;
        _interface.SelectedToBuild -= _map.OnInterfaceSelectedToBuild;
        _interface.SelectedToResearch -= _map.OnInterfaceSelectedToResearch;
        _interface.AttackSelected -= _map.OnInterfaceAttackSelected;
        _interface.NextTurnClicked -= Turns.OnNextTurnButtonClicked;
        _interface.InitiativePanelActorHovered -= _map.OnInitiativePanelActorHovered;
        _interface.InitiativePanelActorSelected -= _map.OnInitiativePanelActorSelected;
        _interface.AbilitySelected -= _map.OnInterfaceAbilitySelected;
        _interface.AbilityDeselected -= _map.OnInterfaceAbilityDeselected;
        _interface.CandidatePlacementCancelled -= _map.Entities.OnCandidatePlacementCancelled;
        
        _map.FinishedInitializing -= OnMapFinishedInitializing;
        _map.EntityIsBeingPlaced -= _interface.OnEntityIsBeingPlaced;
        _map.Entities.EntitySelected -= _interface.OnEntitySelected;
        _map.Entities.EntityDeselected -= _interface.OnEntityDeselected;
        
        Game.Turns.PhaseStarted -= OnPhaseStarted;
        if (_effectsSubscribed)
            Context.Effects.GameLost -= OnGameLost;
        
        _map.UnitMovementIssued -= RegisterNewGameEvent;
        _map.EntityAttacked -= RegisterNewGameEvent;
        _map.Entities.EntityPlaced -= RegisterNewGameEvent;
        _map.Entities.CandidatePlacementCancelled -= RegisterNewGameEvent;
        _map.Entities.AbilityExecutionRequested -= RegisterNewGameEvent;
        _map.Entities.AbilityExecutionCompleted -= RegisterNewGameEvent;

        Turns.PlanningPhaseEnded -= RegisterNewGameEvent;
        Turns.PlanningPhaseEndResolved -= RegisterNewGameEvent;
        Turns.ActionEnded -= RegisterNewGameEvent;
        Turns.ActionEndResolved -= RegisterNewGameEvent;
    }

    [Rpc(MultiplayerApi.RpcMode.AnyPeer, CallLocal = false)]
    protected override void OnSaveGameLoadedByAllPeers()
    {
        Log.Info(nameof(ClientGame), nameof(OnSaveGameLoadedByAllPeers), string.Empty);
        SetPaused(false);
    }

    [Rpc(MultiplayerApi.RpcMode.AnyPeer, CallLocal = true)]
    protected override void GameEnded()
    {
        Log.Info(nameof(ClientGame), nameof(GameEnded), "Returning to main menu.");
        Client.Instance.ResetNetwork();
        Callable.From(() => GetTree().ChangeSceneToFile(MainMenu.ScenePath)).CallDeferred();
    }
    
    [Rpc(MultiplayerApi.RpcMode.AnyPeer, CallLocal = true)]
    protected override void OnNewGameEventRegistered(string eventBody)
    {
        var player = Players.Instance.Current;
        
        if (Log.VerboseDebugEnabled)
            Log.Info(nameof(ClientGame), nameof(OnNewGameEventRegistered), 
                $"Event '{eventBody.TrimForLogs()}' received for player {player.StableId} '{player.Name}'");

        var gameEvent = StringToEvent(eventBody);
        if (Events.Any(x => x.Id.Equals(gameEvent.Id)))
        {
            Log.Info(nameof(ClientGame), nameof(OnNewGameEventRegistered), 
                $"Event '{gameEvent.Id}' already exists for player {player.StableId} '{player.Name}'");
            return;
        }

        Events.Add(gameEvent);
        EnqueueGameEvent(gameEvent); // Executed in order in _Process, see GameNode.ExecutePendingEvents
    }

    protected override void ExecuteGameEvent(IGameEvent gameEvent)
    {
        Log.Info(nameof(ClientGame), nameof(ExecuteGameEvent), 
            $"Executing event '{EventToString(gameEvent)}'.");
        
        switch (gameEvent)
        {
            case MapCreatedEvent mapCreatedEvent:
                HandleEvent(mapCreatedEvent);
                break;
            case InitializationCompletedEvent initializationCompletedEvent:
                HandleEvent(initializationCompletedEvent);
                break;
            case UnitMovedAlongPathEvent unitMovedAlongPathEvent:
                _map.HandleEvent(unitMovedAlongPathEvent);
                break;
            case AbilityExecutionRequestedEvent abilityExecutionRequestedEvent:
                _map.Entities.HandleEvent(abilityExecutionRequestedEvent);
                break;
            case EntityAttackedEvent entityAttackedEvent:
                _map.Entities.HandleEvent(entityAttackedEvent);
                break;
            case EntityPlacedResponseEvent entityPlacedEvent:
                _map.Entities.HandleEvent(entityPlacedEvent);
                _map.OnEntityPlaced();
                break;
            case PlanningPhaseEndedResponseEvent planningPhaseEndedResponseEvent:
                _map.Entities.HandleCancelledEntities(planningPhaseEndedResponseEvent.CancelledCandidateEntities);
                Turns.HandleEvent(planningPhaseEndedResponseEvent);
                break;
            case ActionPhaseStartedEvent actionPhaseStartedEvent:
                Turns.HandleEvent(actionPhaseStartedEvent);
                break;
            case ActionEndedRequestEvent actionEndedRequestEvent:
                Turns.HandleEvent(actionEndedRequestEvent);
                break;
            case ActionEndedResponseEvent actionEndedResponseEvent:
                Turns.HandleEvent(actionEndedResponseEvent);
                break;
            case GameLostEvent gameLostEvent:
                HandleEvent(gameLostEvent);
                break;
            default:
                if (Log.VerboseDebugEnabled)
                    Log.Info(nameof(ClientGame), nameof(ExecuteGameEvent), 
                        $"Could not execute event '{gameEvent.GetType()}'. Type not implemented or " +
                        $"not relevant for client.");
                return;
        }
        
        Log.Info(nameof(ClientGame), nameof(ExecuteGameEvent), 
            $"Executed event '{gameEvent.GetType()}'.\n");
    }

    private void HandleEvent(MapCreatedEvent mapCreatedEvent)
    {
        MapLocation = mapCreatedEvent.MapLocation;
        MapSize = mapCreatedEvent.MapSize;
        _camera.SetMapSize(mapCreatedEvent.MapSize.ToGodotVector2());
        _interface.SetMapSize(mapCreatedEvent.MapSize.ToGodotVector2());
        _map.Initialize(mapCreatedEvent, Context);
        
        // The effect context needs the map's tiles
        Context.Effects.GameLost += OnGameLost;
        _effectsSubscribed = true;
        Turns.Initialize(_map.Entities.GetActorsSortedByInitiative);
    }

    private void HandleEvent(InitializationCompletedEvent initializationCompletedEvent)
    {
        SharedRandom.Set(initializationCompletedEvent.RandomSeed);
        GameId = initializationCompletedEvent.GameId;
        if (LoadingSavedGame is false)
            _map.SetupFactionStart();
        _interface.Visible = true;
        
        if (LoadingSavedGame is false)
            SetPaused(false); // Otherwise we wait until all peers loaded their saves
        
        Callable.From(() => Turns.OnNextTurnButtonClicked()).CallDeferred();
    }

    private void HandleEvent(GameLostEvent gameLostEvent)
    {
        Players.Instance.HandleEvent(gameLostEvent);
        _map.HandleEvent(gameLostEvent);
        _interface.HandleEvent(gameLostEvent);
    }

    private void SaveGame()
    {
        if (LoadingSavedGame || SavingEnabled is false)
            return;

        if (DirAccess.Open(SaveLocation) is null)
        {
            var dir = DirAccess.Open("user://");
            dir.MakeDirRecursive(SaveLocation);
        }

        var save = new Save
        {
            GameId = GameId,
            MapLocation = MapLocation,
            SavedAtUtc = DateTimeOffset.UtcNow,
            Players = Players.Instance.GetAll().ToDictionary(p => p.StableId, p => new SavePlayer
            {
                FactionId = p.Faction,
                Team = p.Team.Value,
                OriginalName = p.Name
            }),
            Events = Events.Select(EventToString).ToList(),
            GameVersion = Constants.GameVersion,
            DataHash = ContentData.Instance.BlueprintHash
        };

        try
        {
            var json = JsonConvert.SerializeObject(save);
            using var file = FileAccess.Open($"{SaveLocation}/{GameId}.save", FileAccess.ModeFlags.WriteRead);
            file.Resize(0);
            file.StoreString(json);
            file.Close();
        }
        catch (IOException e)
        {
            Log.Error(nameof(ClientGame), nameof(SaveGame), 
                $"Received an exception while saving the game '{e.Message}'.");
        }
    }

    private void SetPaused(bool to)
    {
        _mouse.SetPaused(to);
        _map.SetPaused(to);
        return;
        GetTree().Paused = to; // Doesn't work during loading a saved game because events can't be iterated and executed
    }
    
    private void OnClientSaveLoadingFinished() => MarkAsLoaded();

    private void OnMapFinishedInitializing()
    {
        Log.Info(nameof(ClientGame), nameof(OnMapFinishedInitializing), string.Empty);
        RegisterNewGameEvent(new ClientFinishedInitializingEvent(Players.Instance.Current.StableId));

        Initialized = true;
    }
    
    private void OnPhaseStarted(int turn, TurnPhase phase)
    {
        if (phase.Equals(TurnPhase.Planning))
            SaveGame();
    }
    
    private void OnGameLost(Player player)
    {
        var currentPlayer = Players.Instance.Current;
        if (player.Equals(currentPlayer) is false)
            return;
        
        var gameLostEvent = new GameLostEvent
        {
            PlayerStableId = currentPlayer.StableId,
        };
        
        RegisterNewGameEvent(gameLostEvent);
    }
}
