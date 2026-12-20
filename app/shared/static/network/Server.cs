using System;
using System.Diagnostics;
using System.Linq;
using System.Net;
using System.Net.Sockets;
using Godot;
using MultipurposePathfinding;

public partial class Server : Network
{
    public static Server Instance = null!;
    
    private Process? _serverProcess;
    
    public override void _Ready()
    {
        base._Ready();

        // ReSharper disable once NullCoalescingConditionIsAlwaysNotNullAccordingToAPIContract
        Instance ??= this;

        if (LaunchMode.IsServer && LaunchMode.GetOwnerProcessId() is { } ownerProcessId)
            StopWithOwner(ownerProcessId);
    }

    public override void _ExitTree()
    {
        ShutdownServer();

        base._ExitTree();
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
    /// A player asked for a new AI seat: the server gives it a name, the next team and a faction no human plays (if
    /// there is one). Not with a saved game loaded (its AI seats are the save's, see <see cref="SyncSaveAiSeats"/>) or
    /// once the lobby is full.
    /// </summary>
    [Rpc(MultiplayerApi.RpcMode.AnyPeer)]
    public void OnRequestAddAiSeat()
    {
        if (Multiplayer.IsServer() is false || ContentData.Instance.Save is not null
                                            || Players.Instance.Count >= AiSeats.MaxSeats)
            return;

        var players = Players.Instance.GetAll();
        var name = AiSeats.NextName(players.Select(player => player.Name));
        var factions = ContentData.Instance.Blueprint?.Factions.Select(faction => faction.Id).ToList() ?? [];
        var faction = factions.FirstOrDefault(faction => players.Any(player => player.Faction.Equals(faction)) is false)
                      ?? factions.FirstOrDefault();
        if (faction is null)
            return;

        AddAiSeat(Players.Instance.GetNextAvailableStableId(), name, faction, Players.Instance.GetNextAvailableTeam());
    }

    /// <summary>
    /// With a saved game loaded, the lobby's AI seats are the save's AI players no human took over (by choosing it as
    /// their original player): the server removes the other AI seats and adds the missing ones (each with its saved
    /// stable id, name, faction and team). Called by the server whenever the save, an original player or the players
    /// change.
    /// </summary>
    public void SyncSaveAiSeats()
    {
        if (Multiplayer.IsServer() is false || ContentData.Instance.Save is not { } save)
            return;

        var humans = Players.Instance.GetHumans();
        var seats = save.Players
            .Where(pair => pair.Value.IsAi && humans.All(human => human.StableId != pair.Key))
            .ToDictionary(pair => pair.Key, pair => pair.Value);

        foreach (var seat in Players.Instance.GetAll().Where(player => player.IsAi).ToList())
        {
            if (seats.TryGetValue(seat.StableId, out var saved) && seat.Name == saved.OriginalName)
                continue;

            GD.Print($"{nameof(Server)}.{nameof(SyncSaveAiSeats)}: removing AI seat {seat.Name} ({seat.Id}).");
            Client.Instance.Rpc(nameof(Client.OnAiSeatRemoved), seat.Id);
        }

        foreach (var (stableId, saved) in seats)
        {
            if (Players.Instance.GetAll().Any(player => player.IsAi && player.StableId == stableId) is false)
                AddAiSeat(stableId, saved.OriginalName, saved.FactionId, new Team(saved.Team));
        }
    }

    /// <summary>
    /// Registers an AI seat with the server and every client: an id no network peer has, always ready.
    /// </summary>
    private void AddAiSeat(int stableId, string name, FactionId faction, Team team)
    {
        var id = AiSeats.NextId(Players.Instance.GetAll().Select(player => player.Id));
        GD.Print($"{nameof(Server)}.{nameof(AddAiSeat)}: adding {name} ({id}, stable id {stableId}) as {faction}, " +
                 $"team {team}.");
        Client.Instance.OnRegisterPlayer(id, stableId, name, true, faction.ToString(), team.Value, true);
        foreach (var human in Players.Instance.GetHumans())
            Client.Instance.RegisterPlayer(human.Id, id, stableId, name, true, faction, team, true);
    }

    /// <summary>Asks the server to remove an AI seat from the lobby (any player may).</summary>
    public void RequestRemoveAiSeat(int playerId) => RpcId(Constants.ENet.ServerId, nameof(OnRequestRemoveAiSeat), 
        playerId);

    /// <remarks>Not a saved game's AI seat: a human can take it over instead (see <see cref="SyncSaveAiSeats"/>).</remarks>
    [Rpc(MultiplayerApi.RpcMode.AnyPeer)]
    public void OnRequestRemoveAiSeat(int playerId)
    {
        if (Multiplayer.IsServer() is false || Players.Instance.TryGetById(playerId) is not { IsAi: true }
                                            || ContentData.Instance.Save is not null)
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

            _serverProcess = new Process { StartInfo = GetLocalServerStartInfo() };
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
    
    /// <summary>
    /// A server started by a game for itself has no window to close, and a game stopped from the editor (or crashed)
    /// can't stop it: it stops on its own once that game is gone.
    /// </summary>
    private void StopWithOwner(int ownerProcessId)
    {
        Process? owner = null;
        try
        {
            owner = Process.GetProcessById(ownerProcessId);
        }
        catch (ArgumentException)
        {
            // It is gone already
        }

        var timer = new Timer { WaitTime = 1, Autostart = true };
        timer.Timeout += () =>
        {
            if (owner is { HasExited: false })
                return;

            GD.Print($"{nameof(Server)}.{nameof(StopWithOwner)}: the game which started this server is gone, " +
                     $"shutting down.");
            GetTree().Quit();
        };
        AddChild(timer);
    }

    private static ProcessStartInfo GetLocalServerStartInfo()
    {
        // An app bundle has no place for a second executable next to the game's
        if (OS.GetName() == "macOS")
            return LaunchMode.CreateServerStartInfo();

        var basePath = LaunchMode.IsFromProject
            ? ProjectSettings.GlobalizePath("res://").TrimSuffix("/")
            : OS.GetExecutablePath().GetBaseDir();
        var fileName = LaunchMode.IsFromProject || OS.GetName() == "Windows" ? "server.exe" : "server";

        return new ProcessStartInfo
        {
            FileName = $"{basePath}/{fileName}",
            UseShellExecute = false,
            CreateNoWindow = true
        };
    }

    private void OnPlayerConnected(long playerId)
    {
        GD.Print($"Player connected: {playerId}");
    }
}