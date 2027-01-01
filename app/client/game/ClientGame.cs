using System;
using System.IO;
using Godot;
using System.Linq;
using LowAgeAI;
using LowAgeCommon.Extensions;
using FileAccess = Godot.FileAccess;

public partial class ClientGame : GameNode, IGameHost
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
    private LoadingScreen _loadingScreen = null!;
    /// <summary>Whether it listens to the effects' refusals (once the map exists).</summary>
    private bool _listensToRefusals;

    /// <summary>The AI seats this client plays, as the game's host (none: not the host, or no AI seat).</summary>
    private AiSeatHost? _aiSeats;
    
    public override async void _Ready()
    {
        Log.Info(nameof(ClientGame), nameof(_Ready), "Entering");
        
        base._Ready();
        
        _map = GetNode<ClientMap>($"{nameof(Map)}");
        _camera = GetNode<Camera>($"{nameof(Camera)}");
        _mouse = GetNode<Mouse>($"{nameof(Mouse)}");
        _interface = GetNode<Interface>($"{nameof(Interface)}");
        _loadingScreen = GetNode<LoadingScreen>($"{nameof(LoadingScreen)}");
        
        SetPaused(true);
        
        // Wait until the parent scene is fully loaded
        await ToSignal(GetTree().Root.GetChild(GetTree().Root.GetChildCount() - 1), "ready");

        ConnectSignals();

        var save = ContentData.Instance.Save;
        if (save is not null)
            LoadGame(save);

        HostAiSeats(save);
        MarkAsLoaded();
    }

    public override void _Process(double delta)
    {
        base._Process(delta);
        if (LoadingSavedGame && Events.Count > 0)
            _loadingScreen.ShowLoadingSave(1 - (float)PendingEventCount / Events.Count);

        if (_aiSeats is null)
            return;

        _aiSeats.ActionStepDelay = Config.Instance.AiActionStepDelay;
        _aiSeats.Tick(TimeSpan.FromSeconds(delta));
    }

    public override void _EnterTree()
    {
        base._EnterTree();
        GameMetrics.Instance.TrackGame(Context.Game);
    }

    public override void _ExitTree()
    {
        if (_aiSeats is not null)
        {
            _aiSeats.EventRequested -= RegisterNewGameEvent;
            _aiSeats.Dispose();
        }

        DisconnectSignals();
        GameMetrics.Instance.StopTracking(Context.Game);
        base._ExitTree();
    }


    protected override Player GetPerspective() => Players.Instance.Current;

    protected override GameContext CreateContext(Core.Game game)
    {
        game.StartEventLog();
        var map = GetNode<ClientMap>(nameof(Map));
        return new GameContext
        {
            Session = game,
            Game = game,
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
        _interface.MouseEntered += _camera.OnInterfaceMouseEntered;
        _interface.MouseExited += _camera.OnInterfaceMouseExited;
        _interface.SelectedToBuild += _map.OnInterfaceSelectedToBuild;
        _interface.SelectedToResearch += _map.OnInterfaceSelectedToResearch;
        _interface.AttackSelected += _map.OnInterfaceAttackSelected;
        _interface.NextTurnClicked += OnNextTurnClicked;
        _interface.NextTurnKeyPressed += OnNextTurnKeyPressed;
        _interface.Resigned += OnResigned;
        _interface.MenuToggled += SetInputPaused;
        _interface.InitiativePanelActorHovered += _map.OnInitiativePanelActorHovered;
        _interface.InitiativePanelActorSelected += _map.OnInitiativePanelActorSelected;
        _interface.InitiativePanelActorDoubleClicked += OnInitiativePanelActorDoubleClicked;
        _interface.AbilitySelected += _map.OnInterfaceAbilitySelected;
        _interface.AbilityDeselected += _map.OnInterfaceAbilityDeselected;
        _interface.CandidatePlacementCancelled += _map.Entities.OnCandidatePlacementCancelled;
        
        _map.FinishedInitializing += OnMapFinishedInitializing;
        _map.EntityIsBeingPlaced += _interface.OnEntityIsBeingPlaced;
        _map.Entities.EntitySelected += _interface.OnEntitySelected;
        _map.Entities.EntityDeselected += _interface.OnEntityDeselected;

        Game.SaveDue += SaveGame;
        
        Game.EventRequested += RegisterNewGameEvent;
        
    }

    /// <summary>The camera goes to an actor double-clicked in the initiative panel, unless the player can't see it.</summary>
    private void OnInitiativePanelActorDoubleClicked(ActorNode actor)
    {
        if (actor.IsRevealed())
            _camera.FocusOn(actor);
    }

    private void DisconnectSignals()
    {
        _interface.MouseEntered -= _mouse.OnInterfaceMouseEntered;
        _interface.MouseExited -= _mouse.OnInterfaceMouseExited;
        _interface.MouseEntered -= _camera.OnInterfaceMouseEntered;
        _interface.MouseExited -= _camera.OnInterfaceMouseExited;
        _interface.SelectedToBuild -= _map.OnInterfaceSelectedToBuild;
        _interface.SelectedToResearch -= _map.OnInterfaceSelectedToResearch;
        _interface.AttackSelected -= _map.OnInterfaceAttackSelected;
        _interface.NextTurnClicked -= OnNextTurnClicked;
        _interface.NextTurnKeyPressed -= OnNextTurnKeyPressed;
        _interface.Resigned -= OnResigned;
        _interface.MenuToggled -= SetInputPaused;
        _interface.InitiativePanelActorHovered -= _map.OnInitiativePanelActorHovered;
        _interface.InitiativePanelActorSelected -= _map.OnInitiativePanelActorSelected;
        _interface.InitiativePanelActorDoubleClicked -= OnInitiativePanelActorDoubleClicked;
        _interface.AbilitySelected -= _map.OnInterfaceAbilitySelected;
        _interface.AbilityDeselected -= _map.OnInterfaceAbilityDeselected;
        _interface.CandidatePlacementCancelled -= _map.Entities.OnCandidatePlacementCancelled;
        
        _map.FinishedInitializing -= OnMapFinishedInitializing;
        _map.EntityIsBeingPlaced -= _interface.OnEntityIsBeingPlaced;
        _map.Entities.EntitySelected -= _interface.OnEntitySelected;
        _map.Entities.EntityDeselected -= _interface.OnEntityDeselected;
        
        Game.SaveDue -= SaveGame;
        
        Game.EventRequested -= RegisterNewGameEvent;
        if (_listensToRefusals)
            Game.Effects.RefusalTold -= OnRefusalTold;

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
        if (Game.Events.Receive(gameEvent) is false) // Executed in order in _Process, see GameNode.ExecutePendingEvents
        {
            Log.Info(nameof(ClientGame), nameof(OnNewGameEventRegistered), 
                $"Event '{gameEvent.Id}' already exists for player {player.StableId} '{player.Name}'");
            return;
        }

        _aiSeats?.Receive(eventBody);
    }

    protected override void ExecuteGameEvent(IGameEvent gameEvent)
    {
        Log.Info(nameof(ClientGame), nameof(ExecuteGameEvent), 
            $"Executing event '{EventToString(gameEvent)}'.");
        
        if (Game.Apply(gameEvent, this) is false)
        {
            if (Log.VerboseDebugEnabled)
                Log.Info(nameof(ClientGame), nameof(ExecuteGameEvent), 
                    $"Could not execute event '{gameEvent.GetType()}'. Type not implemented or " +
                    $"not relevant for client.");
            return;
        }
        
        Log.Info(nameof(ClientGame), nameof(ExecuteGameEvent), 
            $"Executed event '{gameEvent.GetType()}'.\n");
    }

    #region IGameHost

    IMapView IGameHost.MapView => _map;

    void IGameHost.OnMapCreated(MapCreatedEvent mapCreatedEvent)
    {
        MapSize = mapCreatedEvent.MapSize;
        _camera.SetMapSize(mapCreatedEvent.MapSize.ToGodotVector2());
        _interface.SetMapSize(mapCreatedEvent.MapSize.ToGodotVector2());
        _map.Initialize(mapCreatedEvent, Context);
    }

    /// <remarks>The core game then starts the game for the local player (starting entities, ending turn 0).</remarks>
    void IGameHost.OnInitializationCompleted(InitializationCompletedEvent initializationCompletedEvent)
    {
        _interface.Visible = true;
        
        if (LoadingSavedGame is false)
            SetPaused(false); // Otherwise we wait until all peers loaded their saves
    }

    void IGameHost.OnUnitMoving(Core.Unit unit) => _map.OnUnitMoving(unit);

    void IGameHost.OnEntityPlaced(Core.Entity entity, bool shown)
    {
        _map.Entities.ShowPlaced(entity, shown);
        _map.OnEntityPlaced();
    }

    void IGameHost.OnGameLost(GameLostEvent gameLostEvent)
    {
        _map.HandleEvent(gameLostEvent);
        _interface.HandleEvent(gameLostEvent);
    }

    #endregion IGameHost

    /// <summary>Writes the game's save (when the core game says it is due) to <see cref="SaveLocation"/>.</summary>
    private void SaveGame()
    {
        if (SavingEnabled is false)
            return;

        if (DirAccess.Open(SaveLocation) is null)
        {
            var dir = DirAccess.Open("user://");
            dir.MakeDirRecursive(SaveLocation);
        }

        var save = Save.Of(Game, EventToString, ContentData.Instance.BlueprintHash, DateTimeOffset.UtcNow);

        try
        {
            var json = save.ToJson();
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
        _loadingScreen.Visible = to;
        _interface.SetPaused(to);
        SetInputPaused(to);
        return;
        GetTree().Paused = to; // Doesn't work during loading a saved game because events can't be iterated and executed
    }
    
    /// <summary>The map and the camera take no input meanwhile; the game itself goes on.</summary>
    private void SetInputPaused(bool to)
    {
        _mouse.SetPaused(to);
        _camera.SetPaused(to);
        _map.SetPaused(to);
    }
    
    private void OnClientSaveLoadingFinished()
    {
        _map.Entities.FinishMoves();
        _loadingScreen.ShowWaitingForOthers();
        MarkAsLoaded();
    }

    /// <summary>
    /// As the game's host (<see cref="Client.HostId"/>), this client plays the AI seats: each one gets every event this
    /// client receives, and its requests go to the server like this player's. Continuing a saved game, they load its
    /// events first, like this client's own game.
    /// </summary>
    private void HostAiSeats(Save? save)
    {
        if (Client.Instance.IsHost is false || Players.Instance.HasAiSeats is false)
            return;

        _aiSeats = new AiSeatHost(ContentData.Instance.Blueprint, Players.Instance.GetAll().ToList(),
            Client.Instance.SessionOptions ?? Config.Instance.ToGameOptions(), StringToEvent);
        _aiSeats.EventRequested += RegisterNewGameEvent;
        if (save is not null)
            _aiSeats.Load(save.Events.ToList());
        Log.Info(nameof(ClientGame), nameof(HostAiSeats),
            $"Hosting {_aiSeats.Seats.Count} AI seats: {string.Join(", ", _aiSeats.Seats.Select(seat => seat.Player.Name))}.");
    }

    private void OnNextTurnClicked()
    {
        var result = Game.LocalPlayer!.EndTurn();
        if (result.IsValid is false)
            ClientState.Instance.RaiseValidationError(result.Message);
    }

    /// <summary>
    /// In the planning phase, on to the next actor that could still start something (<see cref="Core.LocalPlayer.GoOnToNextActor"/>),
    /// shown and selected; with nobody left, and in the action phase, as the "Next Turn" button.
    /// </summary>
    private void OnNextTurnKeyPressed()
    {
        var player = Game.LocalPlayer!;
        if (player.ActorsWithPlanningAbilities().Count == 0)
        {
            _interface.PressNextTurn();
            return;
        }

        var next = player.GoOnToNextActor(_map.Entities.SelectedEntity?.Entity as Core.Actor)?.ToNode() as ActorNode;
        _map.GoOnTo(next);
        if (next is not null)
            _camera.FocusOn(next);
    }

    private void OnResigned()
    {
        var result = Game.LocalPlayer!.Resign();
        if (result.IsValid is false)
            ClientState.Instance.RaiseValidationError(result.Message);
    }

    private void OnMapFinishedInitializing()
    {
        Log.Info(nameof(ClientGame), nameof(OnMapFinishedInitializing), string.Empty);
        Game.ConfirmMapReady();
        Game.Effects.RefusalTold += OnRefusalTold;
        _listensToRefusals = true;

        Initialized = true;
    }

    /// <summary>
    /// An effect of this player's couldn't happen as it was to execute (e.g. a creation whose tile was taken): the
    /// player sees why, as a validation error (not while a save loads: its refusals are old news).
    /// </summary>
    private void OnRefusalTold(Player player, string message)
    {
        if (player.Equals(Game.Perspective) && LoadingSavedGame is false)
            ClientState.Instance.RaiseValidationError(message);
    }
    
}
