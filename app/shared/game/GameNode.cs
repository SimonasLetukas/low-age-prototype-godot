using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using Godot;
using LowAgeCommon;
using LowAgeCommon.Extensions;
using Newtonsoft.Json;

/// <summary>
/// Used for changing and synchronizing game state through <see cref="IGameEvent"/>s.
/// </summary>
public partial class GameNode : Node2D
{
    protected event Action SaveLoadingFinished = delegate { };
    
    /// <summary>Every event of this game so far, in order (see <see cref="GameEventQueue"/>).</summary>
    protected IReadOnlyList<IGameEvent> Events => Game.Events.Events;
    /// <summary>
    /// Core state of this game, from this peer's perspective; exists from <see cref="_EnterTree"/> to
    /// <see cref="_ExitTree"/>.
    /// </summary>
    public Core.Game Game { get; private set; } = null!;
    public Guid GameId { get => Game.GameId; protected set => Game.GameId = value; }
    public Vector2Int MapSize { get => Game.MapSize; protected set => Game.MapSize = value; }
    public bool LoadingSavedGame => Game.LoadingSavedGame;
    protected string MapLocation { get; set; } = "";

    /// <summary>
    /// Services and shared state of this game; exists from <see cref="_EnterTree"/> to <see cref="_ExitTree"/>.
    /// </summary>
    public GameContext Context { get; private set; } = null!;

    protected Turns Turns { get; private set; } = null!;

    /// <summary>
    /// False until the game is ready to execute events that depend on the map (client: map, pathfinding and entities
    /// finished initializing; server: immediately). Event execution pauses after <see cref="MapCreatedEvent"/> until
    /// this is true.
    /// </summary>
    protected bool Initialized { get; set; } = false;

    private string CurrentPlayerStableId => Multiplayer.IsServer()
        ? "S"
        : Players.Instance.Current.StableId.ToString();

    public int PendingEventCount => Game.Events.PendingCount;
    private readonly Stopwatch _stopwatch = new();

    public override void _EnterTree()
    {
        base._EnterTree();
        
        // Composition root of the game's state and services. Created before any child's _Ready (children are readied
        // first), so they can already use the context.
        var players = Players.Instance.GetAll().ToList();
        Game = new Core.Game(ContentData.Instance.Blueprint, players, GetPerspective(), Config.Instance);
        Game.Events.SaveLoadingFinished += OnSaveLoadingFinished;
        
        GetNode<Turns>(nameof(Turns)).SetGame(Game);
        GetNode<Map>(nameof(Map)).SetGame(Game);
        Context = CreateContext(Game);
    }

    public override void _Ready()
    {
        Turns = GetNode<Turns>(nameof(Turns));
    }

    /// <summary>
    /// The player this peer plays as; none for the server, which only relays and coordinates.
    /// </summary>
    protected virtual Player? GetPerspective() => null;

    /// <summary>
    /// Services available in every game (client and server); <see cref="ClientGame"/> adds the client-only ones.
    /// </summary>
    protected virtual GameContext CreateContext(Core.Game game) => new()
    {
        Session = game,
        Game = game,
        TurnFlow = game.Turns,
        Turns = GetNode<Map>(nameof(Map)),
        Resources = game.Resources,
        Research = game.Research,
        EntityRegistry = game.Entities
    };

    public override void _ExitTree()
    {
        Game.Events.SaveLoadingFinished -= OnSaveLoadingFinished;
        base._ExitTree();
    }

    public override void _Process(double delta)
    {
        base._Process(delta);

        ExecutePendingEvents();
    }

    protected virtual void ExecuteGameEvent(IGameEvent gameEvent) { }

    protected void LoadGame(Save save) => Game.Events.Load(save.Events.Select(StringToEvent));

    /// <summary>
    /// Executes pending events in order (see <see cref="GameEventQueue"/>) within a per-frame time budget, once the
    /// map's views are ready (<see cref="Initialized"/>).
    /// </summary>
    private void ExecutePendingEvents()
    {
        _stopwatch.Reset();
        _stopwatch.Start();
        Game.Events.ExecutePending(ExecuteGameEvent, () => Initialized,
            () => Iterate.Allowed(_stopwatch.ElapsedMilliseconds));
    }

    private void OnSaveLoadingFinished() => SaveLoadingFinished();

    #region Calls to the server

    /// <summary>
    /// Report that this client has done loading
    /// </summary>
    protected void MarkAsLoaded()
    {
        Log.Info(nameof(GameNode), nameof(MarkAsLoaded), string.Empty);
        
        if (Multiplayer.IsServer()) 
            return;

        if (LoadingSavedGame)
            return;
        
        Log.Info(nameof(GameNode), nameof(MarkAsLoaded), $"Calling {nameof(OnClientLoaded)} as Rpc.");
        RpcId(Constants.ENet.ServerId, nameof(OnClientLoaded), Multiplayer.GetUniqueId());
    }

    /// <summary>
    /// Request server to add a new <see cref="IGameEvent"/> for all clients.
    /// </summary>
    /// <param name="gameEvent"></param>
    /// <remarks>The core game sends no requests while a save loads (see <see cref="Core.Game.EventRequested"/>).</remarks>
    protected void RegisterNewGameEvent(IGameEvent gameEvent)
    {
        if (Multiplayer.IsServer())
            return;
        
        if (Log.DebugEnabled)
            Log.Info(nameof(GameNode), nameof(RegisterNewGameEvent), 
                $"Called with {gameEvent.GetType()} and properties " +
                $"'{JsonConvert.SerializeObject(gameEvent).TrimForLogs()}'.");
        
        RpcId(Constants.ENet.ServerId, nameof(OnRegisterNewGameEvent), EventToString(gameEvent));
    }
    
    [Rpc(MultiplayerApi.RpcMode.AnyPeer)]
    protected virtual void OnClientLoaded(int playerId)
    {
        Log.Info(nameof(GameNode), nameof(OnClientLoaded), $"'{playerId}' client loaded.");
    }
    
    [Rpc(MultiplayerApi.RpcMode.AnyPeer)]
    protected virtual void OnRegisterNewGameEvent(string eventBody)
    {
        if (Log.DebugEnabled)
            Log.Info(nameof(GameNode), nameof(OnRegisterNewGameEvent), 
                $"Registering new game event '{eventBody.TrimForLogs()}'");
    }

    #endregion

    #region Callbacks from the server

    protected void SaveGameLoadedByAllPeers()
    {
        Log.Info(nameof(GameNode), nameof(SaveGameLoadedByAllPeers), string.Empty);
        Rpc(nameof(OnSaveGameLoadedByAllPeers));
    }

    [Rpc(MultiplayerApi.RpcMode.AnyPeer, CallLocal = false)]
    protected virtual void OnSaveGameLoadedByAllPeers()
    {
        Log.Info(nameof(GameNode), nameof(OnSaveGameLoadedByAllPeers), string.Empty);
    }
    
    [Rpc(MultiplayerApi.RpcMode.AnyPeer, CallLocal = true)]
    protected virtual void GameEnded()
    {
        Log.Info(nameof(GameNode), nameof(GameEnded), string.Empty);
    }
    
    [Rpc(MultiplayerApi.RpcMode.AnyPeer, CallLocal = true)]
    protected virtual void OnNewGameEventRegistered(string eventBody)
    {
        Log.Info(nameof(GameNode), nameof(OnNewGameEventRegistered), string.Empty);
    }

    #endregion

    /// <summary>
    /// Event (de)serialization for the network and saves. Only game event / ability focus types from the core and this
    /// assembly are allowed (events come from other peers), written by stable name (see
    /// <see cref="GameEventTypeBinder"/>).
    /// </summary>
    public static GameEventSerializer EventSerializer { get; } = new([typeof(IGameEvent).Assembly, typeof(GameNode).Assembly]);

    protected static string EventToString(IGameEvent gameEvent) => EventSerializer.Serialize(gameEvent);
    
    protected static IGameEvent StringToEvent(string gameEvent) => EventSerializer.Deserialize(gameEvent);
}
