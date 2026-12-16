using System;
using Godot;
using MultipurposePathfinding;

public partial class PlayerInLobby : HBoxContainer
{
    public const string ScenePath = @"res://app/shared/lobby/players/PlayerInLobby.tscn";

    public event Action<PlayerInLobby, int> PlayerSelectedOriginalPlayer = delegate { };
    public event Action<PlayerInLobby, FactionId> PlayerSelectedFaction = delegate { };
    public event Action<PlayerInLobby, Team> PlayerSelectedTeam = delegate { };
    public event Action<PlayerInLobby, bool> PlayerChangedReadyStatus = delegate { };

    /// <summary>A player asked to remove this AI seat.</summary>
    public event Action<PlayerInLobby> AiSeatRemoveRequested = delegate { };

    public static PlayerInLobby Instance() => CachedResources.Instantiate<PlayerInLobby>(ScenePath);
    
    public Player Player { get; private set; } = null!;

    private OriginalPlayer _originalPlayer = null!;
    private FactionSelection _factionSelection = null!;
    private TeamSelection _teamSelection = null!;
    private CheckBox _readyStatus = null!;
    private Label _nameLabel = null!;
    private Button _remove = null!;

    public override void _Ready()
    {
        _originalPlayer = GetNode<OriginalPlayer>("OriginalPlayer");
        _originalPlayer.OriginalPlayerSelected += OnOriginalPlayerSelected;
        _originalPlayer.Visible = false;
        
        _factionSelection = GetNode<FactionSelection>("Faction");
        _factionSelection.FactionSelected += OnFactionSelectionSelected;
        
        _teamSelection = GetNode<TeamSelection>("Team");
        _teamSelection.TeamSelected += OnTeamSelectionSelected;

        _nameLabel = GetNode<Label>("Name");

        _readyStatus = GetNode<CheckBox>("Ready");
        _readyStatus.Connect("toggled", new Callable(this, nameof(OnReadyStatusToggled)));

        _remove = GetNode<Button>("Remove");
        _remove.Visible = false;
        _remove.Pressed += OnRemovePressed;

        ContentData.Instance.SaveUpdated += OnSaveUpdated;
    }

    public override void _ExitTree()
    {
        _originalPlayer.OriginalPlayerSelected -= OnOriginalPlayerSelected;
        _factionSelection.FactionSelected -= OnFactionSelectionSelected;
        _teamSelection.TeamSelected -= OnTeamSelectionSelected;
        _remove.Pressed -= OnRemovePressed;
        ContentData.Instance.SaveUpdated -= OnSaveUpdated;

        base._ExitTree();
    }

    /// <summary>
    /// Shows the player: its own player edits a human's row; an AI seat's faction and team any player edits, and any
    /// player can remove it (it is always ready). With a saved game, an AI seat is one of the save's AI players: its
    /// original player is fixed, and it can't be removed (a human takes it over by choosing it as their original player).
    /// </summary>
    public void SetupPlayer(int playerId)
    {
        Player = Players.Instance.GetById(playerId);
        SetMultiplayerAuthority(Player.IsAi ? Constants.ENet.ServerId : playerId); // no peer has an AI seat's id
        if (Player.IsAi)
        {
            _originalPlayer.Disabled = true;
            _readyStatus.Disabled = true;
            _remove.Visible = true;
        }
        else if (Multiplayer.GetUniqueId() != playerId)
        {
            _originalPlayer.Disabled = true;
            _factionSelection.Disabled = true;
            _teamSelection.Disabled = true;
            _readyStatus.Disabled = true;
        }
        Name = $"{playerId}";

        if (ContentData.Instance.Save is not null)
            PrepareInputsForSavedGame();

        _nameLabel.Text = AiSeats.DisplayName(Player);
        
        var originalPlayer = _originalPlayer.SetSelectedOriginalPlayer(Player.StableId);
        if (originalPlayer is not null)
        {
            Player.Faction = originalPlayer.FactionId;
            Player.Team = originalPlayer.Team;
        }
        
        _factionSelection.SetSelectedFaction(Player.Faction);
        _teamSelection.SetSelectedTeam(Player.Team);
        SetReadyStatus(Player.Ready); 
    }

    public void SetOriginalPlayer(int originalPlayerStableId)
    {
        var originalPlayer = _originalPlayer.SetSelectedOriginalPlayer(originalPlayerStableId);
        if (originalPlayer is null)
            return;
        
        Player.StableId = originalPlayerStableId;
        PlayerSelectedFaction(this, originalPlayer.FactionId);
        PlayerSelectedTeam(this, originalPlayer.Team);
    }

    public void SetSelectedFaction(FactionId to)
    {
        _factionSelection.SetSelectedFaction(to);
        Player.Faction = to;
    }

    public void SetSelectedTeam(Team to)
    {
        _teamSelection.SetSelectedTeam(to);
        Player.Team = to;
    }

    public void AdjustMaxSelectedTeam()
    {
        var maxAvailableTeam = Players.Instance.GetMaxAvailableTeam();
        if (Player.Team > maxAvailableTeam)
            SetSelectedTeam(maxAvailableTeam);
    }

    public void SetReadyStatus(bool to)
    {
        _readyStatus.ButtonPressed = to;
        Player.Ready = to;
    }

    private void PrepareInputsForSavedGame()
    {
        _originalPlayer.Visible = true;
        
        _factionSelection.Disabled = true;
        _teamSelection.Disabled = true;
        _remove.Visible = false;
    }

    private void OnOriginalPlayerSelected(int originalPlayerStableId)
        => PlayerSelectedOriginalPlayer(this, originalPlayerStableId);

    private void OnFactionSelectionSelected(FactionId factionId) => PlayerSelectedFaction(this, factionId);

    private void OnTeamSelectionSelected(Team team) => PlayerSelectedTeam(this, team);

    private void OnReadyStatusToggled(bool to) => PlayerChangedReadyStatus(this, to);

    private void OnRemovePressed() => AiSeatRemoveRequested(this);

    private void OnSaveUpdated(Save save)
    {
        PrepareInputsForSavedGame();
        SetOriginalPlayer(Player.StableId);
    }
}
