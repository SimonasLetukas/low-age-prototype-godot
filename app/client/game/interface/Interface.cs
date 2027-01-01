using System;
using System.Linq;
using Godot;

public partial class Interface : CanvasLayer
{
    public event Action MouseEntered = delegate { };
    public event Action MouseExited = delegate { };
    public event Action<BuildNode, EntityId> SelectedToBuild = delegate { };
    public event Action<ResearchNode, ResearchId> SelectedToResearch = delegate { };
    public event Action<bool, AttackType?> AttackSelected = delegate { };
    public event Action NextTurnClicked = delegate { };
    public event Action NextTurnKeyPressed = delegate { };
    public event Action Resigned = delegate { };
    public event Action<bool> MenuToggled = delegate { };
    public event Action<ActorNode?> InitiativePanelActorHovered = delegate { };
    public event Action<ActorNode?> InitiativePanelActorSelected = delegate { };
    public event Action<ActorNode> InitiativePanelActorDoubleClicked = delegate { };
    public event Action<IAbilityNode> AbilitySelected = delegate { };
    public event Action AbilityDeselected = delegate { };
    public event Action<EntityNode> CandidatePlacementCancelled = delegate { };
    
    private EntityPanel _entityPanel = null!;
    private SelectionPanel _selectionPanel = null!;
    private InformationalText _informationalText = null!;
    private HoveringPanel _hoveringPanel = null!;
    private TurnPanel _turnPanel = null!;
    private InitiativePanel _initiativePanel = null!;
    private GameMenu _gameMenu = null!;

    private bool _paused = true;
    
    public override void _Ready()
    {
        base._Ready();
        
        _entityPanel = GetNode<EntityPanel>($"{nameof(EntityPanel)}");
        _selectionPanel = GetNode<SelectionPanel>($"{nameof(SelectionPanel)}");
        _informationalText = GetNode<InformationalText>($"{nameof(InformationalText)}");
        _hoveringPanel = GetNode<HoveringPanel>($"{nameof(HoveringPanel)}");
        _turnPanel = GetNode<TurnPanel>($"{nameof(TurnPanel)}");
        _initiativePanel = GetNode<InitiativePanel>($"{nameof(InitiativePanel)}");
        _gameMenu = GetNode<GameMenu>($"{nameof(GameMenu)}");

        foreach (var firstLevel in GetChildren().OfType<Control>())
        {
            foreach (var control in firstLevel.GetChildren().OfType<Control>())
            {
                if (Log.DebugEnabled) 
                    Log.Info(nameof(Interface), nameof(_Ready), control.Name);
                control.MouseEntered += () => OnControlMouseEntered(control);
                control.MouseExited += () => OnControlMouseExited(control);
            }
        }

        _entityPanel.AbilityViewOpened += _selectionPanel.OnSelectableAbilityPressed;
        _entityPanel.AbilityViewClosed += _selectionPanel.OnGoBackPressed;
        _entityPanel.AbilityViewOpened += OnAbilityViewOpened;
        _entityPanel.AbilityViewClosed += OnAbilityViewClosed;
        _entityPanel.AttackSelected += OnEntityPanelAttackSelected;
        _entityPanel.CandidatePlacementCancelled += OnCandidatePlacementCancelled;
        _selectionPanel.SelectedToBuild += OnSelectionPanelSelectedToBuild;
        _selectionPanel.SelectedToResearch += OnSelectionPanelSelectedToResearch;
        _turnPanel.NextTurnClicked += OnTurnPanelNextTurnClicked;
        _initiativePanel.ActorHovered += OnInitiativePanelActorHovered;
        _initiativePanel.ActorSelected += OnInitiativePanelActorSelected;
        _initiativePanel.ActorDoubleClicked += OnInitiativePanelActorDoubleClicked;
        _gameMenu.Toggled += OnGameMenuToggled;
        _gameMenu.Resigned += OnGameMenuResigned;
    }
    
    public override void _ExitTree()
    {
        _entityPanel.AbilityViewOpened -= _selectionPanel.OnSelectableAbilityPressed;
        _entityPanel.AbilityViewClosed -= _selectionPanel.OnGoBackPressed;
        _entityPanel.AbilityViewOpened -= OnAbilityViewOpened;
        _entityPanel.AbilityViewClosed -= OnAbilityViewClosed;
        _entityPanel.AttackSelected -= OnEntityPanelAttackSelected;
        _entityPanel.CandidatePlacementCancelled -= OnCandidatePlacementCancelled;
        _selectionPanel.SelectedToBuild -= OnSelectionPanelSelectedToBuild;
        _selectionPanel.SelectedToResearch -= OnSelectionPanelSelectedToResearch;
        _turnPanel.NextTurnClicked -= OnTurnPanelNextTurnClicked;
        _initiativePanel.ActorHovered -= OnInitiativePanelActorHovered;
        _initiativePanel.ActorSelected -= OnInitiativePanelActorSelected;
        _initiativePanel.ActorDoubleClicked -= OnInitiativePanelActorDoubleClicked;
        _gameMenu.Toggled -= OnGameMenuToggled;
        _gameMenu.Resigned -= OnGameMenuResigned;
        
        base._ExitTree();
    }

    public void SetMapSize(Vector2 mapSize)
    {
        _hoveringPanel.SetMapSize(mapSize);
    }

    public override void _UnhandledInput(InputEvent inputEvent)
    {
        base._UnhandledInput(inputEvent);

        if (_paused || _gameMenu.Visible || inputEvent.IsActionPressed(Constants.Input.NextTurn) is false)
            return;

        GetViewport().SetInputAsHandled();
        NextTurnKeyPressed();
    }

    /// <summary>While the game is loading, its menu can't be opened, nor a turn ended with the key.</summary>
    public void SetPaused(bool to)
    {
        _paused = to;
        _gameMenu.SetPaused(to);
    }

    /// <summary>As a click on the "Next Turn" button (see <see cref="TurnPanel.PressNextTurn"/>).</summary>
    public void PressNextTurn() => _turnPanel.PressNextTurn();

    public void OnEntityIsBeingPlaced(EntityNode entity)
    {
        _selectionPanel.OnEntityIsBeingPlaced(entity);
        _informationalText.SwitchTo(entity is StructureNode
            ? InformationalText.InfoTextType.PlacingRotatable 
            : InformationalText.InfoTextType.Placing);
    }

    public void HandleEvent(GameLostEvent gameLostEvent)
    {
        var game = this.GetGameContext().Game;
        var currentPlayerDefeated = game.Defeat.IsDefeated(game.Perspective!);
        if (game.Defeat.IsGameOver is false && currentPlayerDefeated is false)
            return;

        _turnPanel.SetGameEnd(currentPlayerDefeated);
        _gameMenu.OnGameLost();
    }
    
    private void OnControlMouseEntered(Control which)
    {
        if (Log.VerboseDebugEnabled)
            Log.Info(nameof(Interface), nameof(OnControlMouseEntered), 
                $"Control '{which.Name}' was entered by mouse.");
        
        MouseEntered();
    }

    private void OnControlMouseExited(Control which)
    { 
        if (Log.VerboseDebugEnabled)
            Log.Info(nameof(Interface), nameof(OnControlMouseExited), 
                $"Control '{which.Name}' was exited by mouse.");
        
        MouseExited();
    }

    internal void OnEntitySelected(EntityNode entity)
    {
        _entityPanel.OnEntitySelected(entity);

        var infoTextType = entity is StructureNode
            ? InformationalText.InfoTextType.Selected
            : ClientState.Instance.MovementToggled 
                ? InformationalText.InfoTextType.SelectedMovement
                : InformationalText.InfoTextType.SelectedAttack;
        _informationalText.SwitchTo(infoTextType, entity);

        _initiativePanel.OnEntitySelected(entity);
    }

    internal void OnEntityDeselected(EntityNode entity)
    {
        _entityPanel.OnEntityDeselected();
        _informationalText.SwitchToDefault();
        _initiativePanel.OnEntityDeselected(entity);
    }

    private void OnSelectionPanelSelectedToBuild(BuildNode buildAbility, EntityId entityId) 
        => SelectedToBuild(buildAbility, entityId);
    
    private void OnSelectionPanelSelectedToResearch(ResearchNode buildAbility, ResearchId entityId) 
        => SelectedToResearch(buildAbility, entityId);

    private void OnAbilityViewOpened(AbilityButton button)
    {
        var ability = button.Ability;

        if (ability is IAbilityHasTargetArea)
        {
            _informationalText.SwitchTo(InformationalText.InfoTextType.SelectedTarget, ability.OwnerActor);
        }
        
        AbilitySelected(ability);
    }

    private void OnAbilityViewClosed() => AbilityDeselected();

    private void OnEntityPanelAttackSelected(bool started, AttackType? attackType) => AttackSelected(started, attackType);

    private void OnCandidatePlacementCancelled(EntityNode entity) => CandidatePlacementCancelled(entity);
    
    private void OnTurnPanelNextTurnClicked() => NextTurnClicked();

    private void OnGameMenuToggled(bool open)
    {
        _informationalText.SetHintsHidden(open);
        MenuToggled(open);
    }

    private void OnGameMenuResigned() => Resigned();

    private void OnInitiativePanelActorHovered(ActorNode? actor) => InitiativePanelActorHovered(actor);
    
    private void OnInitiativePanelActorSelected(ActorNode? actor) => InitiativePanelActorSelected(actor);

    private void OnInitiativePanelActorDoubleClicked(ActorNode actor) => InitiativePanelActorDoubleClicked(actor);
}
