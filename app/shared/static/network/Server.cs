using System;
using System.Diagnostics;
using System.Linq;
using System.Net;
using System.Net.Sockets;
using Godot;

public partial class Server : Network
{
    public static Server Instance = null!;
    
    private Process? _serverProcess;
    
    public override void _Ready()
    {
        base._Ready();

        // ReSharper disable once NullCoalescingConditionIsAlwaysNotNullAccordingToAPIContract
        Instance ??= this;
    }
    
    public override void _Notification(int what)
    {
        if (what == NotificationWMCloseRequest)
        {
            ShutdownServer();
        }
    }

    /// <summary>
    /// Called by clients when they connect
    /// </summary>
    public void RegisterSelf(int playerId, string playerName, bool playerReady, FactionId playerFaction)
    {
        RpcId(Constants.ENet.ServerId, nameof(OnRegisterSelf), playerId, playerName, playerReady, 
            playerFaction.ToString());
    }

    [Rpc(MultiplayerApi.RpcMode.AnyPeer)]
    public void OnRegisterSelf(int playerId, string playerName, bool playerReady, string playerFactionId)
    {
        // Server has the authority to determine the next available team
        var playerTeam = Players.Instance.GetNextAvailableTeam();
        
        // Server has the authority to set the initial stable ID
        var playerStableId = Players.Instance.GetNextAvailableStableId();
        
        // Register this client with the server
        Client.Instance.OnRegisterPlayer(playerId, playerStableId, playerName, playerReady, playerFactionId, 
            playerTeam.Value, false);

        // Register the new player with all existing clients (network peers: never an AI seat)
        foreach (var human in Players.Instance.GetHumans())
        {
            Client.Instance.RegisterPlayer(human.Id, playerId, playerStableId, playerName, playerReady, 
                new FactionId(playerFactionId), playerTeam, false);
        }

        // Catch the new player up with who is already here (AI seats too)
        foreach (var currentPlayer in Players.Instance.GetAll())
        {
            if (currentPlayer.Id != playerId)
            {
                Client.Instance.RegisterPlayer(playerId, currentPlayer.Id, currentPlayer.StableId, currentPlayer.Name, 
                    currentPlayer.Ready, currentPlayer.Faction, currentPlayer.Team, currentPlayer.IsAi);
            }
        }
        
        // Catch the new player up with the added save game
        if (ContentData.Instance.Save is not null)
        {
            Client.Instance.SyncSaveGame(playerId);
        }
    }

    /// <summary>Asks the server for a new AI seat in the lobby (any player may).</summary>
    public void RequestAddAiSeat() => RpcId(Constants.ENet.ServerId, nameof(OnRequestAddAiSeat));

    /// <summary>
    /// A player asked for a new AI seat: the server gives it an id no network peer has, a name, the next team and a
    /// faction no human plays (if there is one), and registers it with itself and every client, always ready. Not
    /// with a saved game loaded (its players are the save's) or once the lobby is full.
    /// </summary>
    [Rpc(MultiplayerApi.RpcMode.AnyPeer)]
    public void OnRequestAddAiSeat()
    {
        if (Multiplayer.IsServer() is false || ContentData.Instance.Save is not null
                                            || Players.Instance.Count >= AiSeats.MaxSeats)
            return;

        var players = Players.Instance.GetAll();
        var id = AiSeats.NextId(players.Select(player => player.Id));
        var stableId = Players.Instance.GetNextAvailableStableId();
        var name = AiSeats.NextName(players.Select(player => player.Name));
        var team = Players.Instance.GetNextAvailableTeam();
        var factions = ContentData.Instance.Blueprint?.Factions.Select(faction => faction.Id).ToList() ?? [];
        var faction = factions.FirstOrDefault(faction => players.Any(player => player.Faction.Equals(faction)) is false)
                      ?? factions.FirstOrDefault();
        if (faction is null)
            return;

        GD.Print($"{nameof(Server)}.{nameof(OnRequestAddAiSeat)}: adding {name} ({id}) as {faction}, team {team}.");
        Client.Instance.OnRegisterPlayer(id, stableId, name, true, faction.ToString(), team.Value, true);
        foreach (var human in Players.Instance.GetHumans())
            Client.Instance.RegisterPlayer(human.Id, id, stableId, name, true, faction, team, true);
    }

    /// <summary>Asks the server to remove an AI seat from the lobby (any player may).</summary>
    public void RequestRemoveAiSeat(int playerId) => RpcId(Constants.ENet.ServerId, nameof(OnRequestRemoveAiSeat), 
        playerId);

    [Rpc(MultiplayerApi.RpcMode.AnyPeer)]
    public void OnRequestRemoveAiSeat(int playerId)
    {
        if (Multiplayer.IsServer() is false || Players.Instance.TryGetById(playerId) is not { IsAi: true })
            return;

        GD.Print($"{nameof(Server)}.{nameof(OnRequestRemoveAiSeat)}: removing AI seat {playerId}.");
        Client.Instance.Rpc(nameof(Client.OnAiSeatRemoved), playerId);
    }

    public void RunLocalServerInstance()
    {
        try
        {
            if (_serverProcess is { HasExited: false })
            {
                GD.Print("Server already running.");
                return;
            }

            var executablePath = GetLocalServerExecutablePath();

            _serverProcess = new Process();
            _serverProcess.StartInfo.FileName = executablePath;
            _serverProcess.StartInfo.UseShellExecute = false;
            _serverProcess.StartInfo.CreateNoWindow = true;

            _serverProcess.Start();
        }
        catch (Exception e)
        {
            GD.Print(e);
        }
    }

    public bool IsHosting()
    {
        var networkPeer = Multiplayer.MultiplayerPeer;
        if (networkPeer is null) 
            return false;

        var connectionStatus = networkPeer.GetConnectionStatus();
        if (connectionStatus is MultiplayerPeer.ConnectionStatus.Disconnected) 
            return false;

        return true;
    }

    public bool HostGame() 
    {
        ResetNetwork();

        var peer = new ENetMultiplayerPeer();
        var result = peer.CreateServer(Constants.ENet.ServerPort, Constants.ENet.MaxPlayers);
        if (result != Error.Ok)
        {
            GD.Print($"Failed to host game: {result}");
            return false;
        }

        Multiplayer.MultiplayerPeer = peer;
        
        var onPlayerConnected = new Callable(this, MethodName.OnPlayerConnected);
        if (Multiplayer.IsConnected(MultiplayerApi.SignalName.PeerConnected, onPlayerConnected) is false)
        {
            // Check is needed so that server restarts do not crash when trying to connect already connected signal.
            Multiplayer.Connect(MultiplayerApi.SignalName.PeerConnected, onPlayerConnected);
        }
        
        GD.Print("Server started.");
        return true;
    }
    
    private void ShutdownServer()
    {
        try
        {
            if (_serverProcess is not { HasExited: false }) 
                return;
        
            _serverProcess.Kill(true);
            _serverProcess.Dispose();
            GD.Print("Server stopped.");
        }
        catch (Exception e)
        {
            // ignored
        }
    }
    
    private static string GetLocalServerExecutablePath()
    {
        if (OS.HasFeature(nameof(Client).ToLower()) is false)
        {
            // Running from editor (Rider / Godot editor), otherwise there would be "client" feature at this point.
            return ProjectSettings.GlobalizePath("res://server.exe");
        }
        
        var basePath = OS.GetExecutablePath().GetBaseDir();

        if (OS.GetName() == "Windows")
            return basePath + "/server.exe";
        if (OS.GetName() == "macOS")
            return basePath + "/server";
        
        // Linux
        return basePath + "/server";
    }

    private void OnPlayerConnected(long playerId)
    {
        GD.Print($"Player connected: {playerId}");
    }
}