using System;
using Godot;
using MultipurposePathfinding;
using Newtonsoft.Json;

public partial class Client : Network
{
    public static Client Instance = null!;

    public event Action<int> PlayerAdded = delegate { };
    public event Action GameStarted = delegate { };
    
    public string LocalPlayerName { get; private set; } = null!;
    public FactionId LocalPlayerFaction { get; private set; } = null!;
    public bool LocalPlayerReady { get; private set; } = false;
    public bool QuickStartEnabled { get; set; } = false;

    /// <summary>The gameplay options of the started game: those of the player who started it.</summary>
    public GameOptions? SessionOptions { get; private set; }

    /// <summary>
    /// The peer id of the player who started the game: the host, whose client plays the AI seats (see
    /// <see cref="AiSeats"/>).
    /// </summary>
    public int HostId { get; private set; }

    /// <summary>Whether this client is the started game's host.</summary>
    public bool IsHost => HostId != 0 && HostId == Multiplayer.GetUniqueId();

    public override void _Ready()
    {
        base._Ready();

        // ReSharper disable once NullCoalescingConditionIsAlwaysNotNullAccordingToAPIContract
        Instance ??= this;
    }
    
    public bool JoinGame(string playerName, FactionId playerFaction)
    {
        LocalPlayerName = playerName;
        LocalPlayerFaction = playerFaction;
        LocalPlayerReady = false;

        ContentData.Instance.Reset();
        
        Multiplayer.ConnectedToServer += OnConnectedToServer;
        var peer = new ENetMultiplayerPeer();
        var result = peer.CreateClient(Constants.ENet.ServerIp, Constants.ENet.ServerPort);

        if (result != Error.Ok)
        {
            return false;
        }
        
        Multiplayer.MultiplayerPeer = peer;
        GD.Print("Connecting to server...");
        return true;
    }

    private void OnConnectedToServer()
    {
        GD.Print("Connected to server.");
        
        ContentData.Instance.ReadBlueprint();
    }

    /// <param name="recipientId">A network peer (never an AI seat).</param>
    public void RegisterPlayer(int recipientId, int playerId, int playerStableId, string playerName, bool playerReady, 
        FactionId playerFaction, Team playerTeam, bool isAi)
    {
        RpcId(recipientId, nameof(OnRegisterPlayer), playerId, playerStableId, playerName, playerReady, 
            playerFaction.ToString(), playerTeam.Value, isAi);
    }

    [Rpc(MultiplayerApi.RpcMode.AnyPeer)]
    public void OnRegisterPlayer(int playerId, int playerStableId, string playerName, bool playerReady, 
        string playerFactionId, int playerTeam, bool isAi)
    {
        GD.Print($"{nameof(OnRegisterPlayer)}: {playerId}, {playerStableId}, {playerName}, {playerReady}, " +
                 $"{playerFactionId}, AI: {isAi}");
        Players.Instance.Add(playerId, playerStableId, playerName, playerReady, new FactionId(playerFactionId), 
            new Team(playerTeam), isAi);
        
        PlayerAdded(playerId);
        GD.Print($"Total players: {Players.Instance.Count}");
    }

    /// <summary>
    /// The server removed an AI seat: every peer (the server too) drops it from its players and lobby. Only the server
    /// sends it.
    /// </summary>
    [Rpc(MultiplayerApi.RpcMode.AnyPeer, CallLocal = true)]
    public void OnAiSeatRemoved(int playerId)
    {
        if (Multiplayer.GetRemoteSenderId() is not (0 or Constants.ENet.ServerId)
            || Players.Instance.TryGetById(playerId) is not { IsAi: true })
            return;

        GD.Print($"{nameof(OnAiSeatRemoved)}: {playerId}");
        Players.Instance.Remove(playerId);
        RaisePlayerRemoved(playerId);
    }

    public void SyncSaveGame(int recipientId)
    {
        var savePayload = JsonConvert.SerializeObject(ContentData.Instance.Save);
        RpcId(recipientId, nameof(OnSyncSaveGame), savePayload, ContentData.Instance.SaveName ?? "");
    }

    [Rpc(MultiplayerApi.RpcMode.AnyPeer)]
    public void OnSyncSaveGame(string savePayload, string name)
    {
        GD.Print($"{nameof(OnSyncSaveGame)} received.");
        
        var save = JsonConvert.DeserializeObject<Save>(savePayload);
        if (save is null)
        {
            GD.PrintErr($"{nameof(OnSyncSaveGame)} could not deserialize received save game.");
            return;
        }
        
        ContentData.Instance.SetSave(save, name.Length > 0 ? name : null);
    }

    public void StartGame()
    {
        GD.Print($"{nameof(Client)}: {nameof(StartGame)} called for {LocalPlayerName}.");
        Rpc(nameof(OnStartGame), JsonConvert.SerializeObject(Config.Instance.ToGameOptions()),
            Multiplayer.GetUniqueId());
    }

    /// <param name="gameOptions">The starting player's gameplay options, the session's rules.</param>
    /// <param name="hostId">The starting player's peer id (see <see cref="HostId"/>).</param>
    [Rpc(MultiplayerApi.RpcMode.AnyPeer, CallLocal = true)]
    public void OnStartGame(string gameOptions, int hostId)
    {
        GD.Print($"{nameof(Client)}: {nameof(OnStartGame)} called for {LocalPlayerName} with options {gameOptions}, " +
                 $"host {hostId}.");
        SessionOptions = JsonConvert.DeserializeObject<GameOptions>(gameOptions);
        HostId = hostId;
        GameStarted();
    }
}