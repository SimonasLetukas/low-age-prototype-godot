using System;
using Godot;
using System.Linq;

public partial class EntityPanel : Control
{
    public event Action<EntityNode> CandidatePlacementCancelled = delegate { };
    public event Action<AbilityButton> AbilityViewOpened = delegate { };
    public event Action AbilityViewClosed = delegate { };
    public event Action<bool, AttackType?> AttackSelected = delegate { };

    private AvailableActionsDisplay _availableActions = null!;
    private GridContainer _behaviours = null!;
    private EntityName _entityName = null!;
    private CancelButton _cancelButton = null!;
    private SleepButton _sleepButton = null!;
    private AbilityButtons _abilityButtons = null!;
    private InfoDisplay _display = null!;
    private bool _isShowingAbility;
    private IAbilityNode? _selectedAbility;
    private bool _isSwitchingBetweenAbilities;
    private EntityNode? _selectedEntity;
    private Abilities? _selectedAbilities;
    private TurnFlow<Core.Actor> _turnFlow = null!;
    private Core.LocalPlayer _localPlayer = null!;
    private int _biggestPreviousDisplayHeight = 0;
    // With the panel this tall less the height of its info display's content, the content ends just above the bottom
    // of the screen
    private const int YSizeForAbility = 868;
    private const int YSizeForUnit = 738;
    private const int YSizeForStructure = 796;
    private const int YSizeForHiding = 1500;

    // The panel rises no higher than where its background still reaches the bottom of the screen; a longer ability
    // text scrolls
    private const int YSizeForLongestAbility = 629;
    private const float PanelMoveDuration = 0.1f;

    public override void _Ready()
    {
        _availableActions = GetNode<AvailableActionsDisplay>($"{nameof(AvailableActionsDisplay)}");
        _behaviours = GetNode<GridContainer>($"Behaviours");
        _entityName = GetNode<EntityName>($"{nameof(EntityName)}");
        _cancelButton = GetNode<CancelButton>($"{nameof(CancelButton)}");
        _sleepButton = GetNode<SleepButton>($"{nameof(EntityName)}/{nameof(HBoxContainer)}/{nameof(SleepButton)}");
        _abilityButtons = GetNode<AbilityButtons>($"{nameof(Panel)}/{nameof(AbilityButtons)}");
        _display = GetNode<InfoDisplay>($"{nameof(Panel)}/{nameof(InfoDisplay)}");

        _cancelButton.Clicked += OnCancelButtonClicked;
        _sleepButton.Clicked += OnSleepButtonClicked;
        _abilityButtons.AbilitiesPopulated += OnAbilityButtonsPopulated;
        _display.AbilitiesClosed += OnInfoDisplayAbilitiesClosed;
        _display.AbilityTextResized += OnInfoDisplayTextResized;
        _display.AttackSelected += OnInfoDisplayAttackSelected;
        _display.AbilityCancelled += OnInfoDisplayAbilityCancelled;
        _display.AbilityActivated += OnInfoDisplayAbilityActivated;
        _turnFlow = this.GetGameContext().TurnFlow;
        _localPlayer = this.GetGameContext().Game.LocalPlayer!;
        _localPlayer.SleepChanged += OnSleepChanged;
        _turnFlow.PlanningPhaseEndRequested += OnPlanningPhaseEndRequested;
        _turnFlow.AfterPhaseStarted += OnAfterPhaseStarted;
        
        HidePanel();
    }

    public override void _ExitTree()
    {
        StopFollowingAbilities();
        _cancelButton.Clicked -= OnCancelButtonClicked;
        _sleepButton.Clicked -= OnSleepButtonClicked;
        _abilityButtons.AbilitiesPopulated -= OnAbilityButtonsPopulated;
        _display.AbilitiesClosed -= OnInfoDisplayAbilitiesClosed;
        _display.AbilityTextResized -= OnInfoDisplayTextResized;
        _display.AttackSelected -= OnInfoDisplayAttackSelected;
        _display.AbilityCancelled -= OnInfoDisplayAbilityCancelled;
        _display.AbilityActivated -= OnInfoDisplayAbilityActivated;
        _localPlayer.SleepChanged -= OnSleepChanged;
        _turnFlow.PlanningPhaseEndRequested -= OnPlanningPhaseEndRequested;
        _turnFlow.AfterPhaseStarted -= OnAfterPhaseStarted;
        
        base._ExitTree();
    }

    public void OnEntitySelected(EntityNode selectedEntity)
    {
        UnregisterAbility();
        StopFollowingAbilities();
        if (selectedEntity is ActorNode actor)
        {
            _selectedAbilities = actor.Abilities;
            _selectedAbilities.Replaced += OnSelectedAbilityReplaced;
        }

        _isSwitchingBetweenAbilities = false;
        _selectedEntity = selectedEntity;
        
        RemoveAllBehaviours();
        AddBehaviours(_selectedEntity);

        DisconnectAbilityButtons();
        _abilityButtons.Reset();
        if (selectedEntity is ActorNode selectedActor)
            _abilityButtons.Populate(selectedActor.Abilities); 
        ShowWhatCanBeOrdered();
        
        _entityName.SetValue(selectedEntity.DisplayName);
        ChangeDisplay();
        MovePanel();
    }

    public void OnEntityDeselected()
    {
        StopFollowingAbilities();
        _selectedEntity = null;
        UnregisterAbility();
        HidePanel();
        AbilityViewClosed();
    }

    private void OnPlanningPhaseEndRequested(PlanningPhaseEndedRequestEvent @event) => OnOrdersChanged();

    private void OnAfterPhaseStarted(int turn, TurnPhase phase) => OnOrdersChanged();

    /// <summary>The player ended the planning phase, or a phase started: what can be ordered changed.</summary>
    private void OnOrdersChanged()
    {
        if (_selectedEntity is null)
            return;

        ShowWhatCanBeOrdered();
        if (_isShowingAbility)
            ChangeDisplay();
    }

    /// <summary>
    /// The selected entity's cancel button (a candidate's), available actions and sleep: nothing to do with them once
    /// the player ended the planning phase.
    /// </summary>
    private void ShowWhatCanBeOrdered()
    {
        var planningEnded = _turnFlow.CurrentPhase.Equals(TurnPhase.Planning) && _turnFlow.TakesOrders is false;
        _cancelButton.Visible = _selectedEntity!.IsCandidate() && planningEnded is false;
        _availableActions.Reset();
        if (_selectedEntity is ActorNode actor && planningEnded is false)
            _availableActions.Populate(actor.ActionEconomy);
        ShowSleep();
    }

    /// <summary>Only for an actor of the local player's that can sleep; changed only while they plan.</summary>
    private void ShowSleep()
    {
        var actor = (_selectedEntity as ActorNode)?.Actor;
        _sleepButton.Visible = actor is not null && _localPlayer.CanSleep(actor);
        if (actor is null)
            return;

        _sleepButton.SetSleep(_localPlayer.SleepOf(actor));
        _sleepButton.SetDisabled(_turnFlow.CurrentPhase.Equals(TurnPhase.Planning) is false || _turnFlow.TakesOrders is false);
    }

    private void OnSleepChanged(Core.Actor actor)
    {
        if (actor.Equals(_selectedEntity?.Entity))
            ShowSleep();
    }

    private void ChangeDisplay()
    {
        if (_selectedEntity is null)
        {
            HidePanel();
            return;
        }
        
        if (_isShowingAbility && _selectedAbility != null)
        {
            var toggle = _selectedAbility as ToggleNode;
            var name = toggle is null ? _selectedAbility.DisplayName
                : $"{_selectedAbility.DisplayName} ({(toggle.IsOn ? "on" : "off")})";
            var turnPhase = _selectedAbility.TurnPhase;
            var text = toggle?.NextSwitchDescription ?? _selectedAbility.Description;
            if (_selectedAbility.Ability.CannotBeDisabled)
                text = $"{text.TrimEnd()} Cannot be disabled.";
            if (_selectedAbility.GetCostText() is { Length: > 0 } costText)
                text += $"\n\n{costText}";
            var abilityIsDisabled = _selectedAbility.Disabled;
            var context = _selectedAbility.OwnerActor.Context;
            var research = _selectedAbility.Ability.MissingResearch();
            var cooldown = _selectedAbility.RemainingCooldown;
            var isActivated = _selectedAbility is IActiveAbilityNode { IsActivated: true };
            var isTooLate = context.Game.LocalPlayer!.IsTooLateToPlan(_selectedAbility.Ability);
            var hasAbilityToCancel = isActivated && isTooLate is false && _selectedAbility.IsUsedFromItsButton;
            var hasAbilityToActivate = _selectedAbility is InstantNode or ToggleNode
                                       && _selectedAbility.TurnPhase.Equals(context.Turns.CurrentPhase)
                                       && isTooLate is false
                                       && hasAbilityToCancel is false;
            
            _display.SetAbilityStats(name, turnPhase, text, abilityIsDisabled, cooldown, research, 
                hasAbilityToCancel, hasAbilityToActivate);
            _display.ShowView(View.Ability);
            return;
        }
        
        _biggestPreviousDisplayHeight = 0;
        
        if (_selectedEntity is DoodadNode { CanBeHurt: false } selectedDoodad)
        {
            _display.SetDescription(selectedDoodad.Description);
            _display.ShowView(View.Description);
            return;
        }

        // TODO this should show current values and update whenever values change dynamically while the display is open
        _display.SetEntityStats(_selectedEntity);

        if (_selectedEntity.Entity.CountsAsUnit)
        {
            _display.ResetAttacks();
            foreach (var attack in (_selectedEntity as UnitNode)?.Attacks ?? [])
            {
                if (attack.IsMelee) 
                    _display.SetMeleeAttackStats(true, attack.DisplayName, attack.MaximumDistance,
                        attack.Damage, attack.BonusDamage, attack.BonusTo);
                
                if (attack.IsRanged) 
                    _display.SetRangedAttackStats(true, attack.DisplayName, attack.MaximumDistance, 
                        attack.Damage, attack.BonusDamage, attack.BonusTo);
            }
            
            _display.ShowView(View.UnitStats);
            return;
        }

        if (_selectedEntity.Entity.CountsAsStructure)
        {
            _display.ShowView(View.StructureStats);
            return;
        }
    }

    private void MovePanel()
    {
        Vector2 newSize;
        if (_isShowingAbility || _selectedEntity is DoodadNode { CanBeHurt: false })
        {
            var displayHeight = CalculateBiggestPreviousSize(
                _display.FitAbilityText(YSizeForAbility - YSizeForLongestAbility));
            
            var newY = YSizeForAbility - displayHeight;
            if (newY > YSizeForUnit) // TODO change check here if structure is selected
                newY = YSizeForUnit;

            newSize = new Vector2(Size.X, newY);
        }
        else // TODO change for structures and other selectables
        {
            newSize = new Vector2(Size.X, YSizeForUnit);
        }
        
        var tween = CreateTween();
        tween.TweenProperty(this, "size", newSize, PanelMoveDuration)
            .FromCurrent()
            .SetTrans(Tween.TransitionType.Quad);
    }
    
    private void HidePanel()
    {
        var tween = CreateTween();
        tween.TweenProperty(this, "size", new Vector2(Size.X, YSizeForHiding), PanelMoveDuration)
            .FromCurrent()
            .SetTrans(Tween.TransitionType.Quad);
    }

    private int CalculateBiggestPreviousSize(int currentSizeY = 0)
    {
        if (_isSwitchingBetweenAbilities)
        {
            if (currentSizeY <= _biggestPreviousDisplayHeight) 
                return _biggestPreviousDisplayHeight;
            
            _biggestPreviousDisplayHeight = currentSizeY;
            return _biggestPreviousDisplayHeight;
        }

        _biggestPreviousDisplayHeight = currentSizeY;
        return currentSizeY;
    }
    
    private void ConnectAbilityButtons()
    {
        foreach (var abilityButton in _abilityButtons.GetChildren().OfType<AbilityButton>())
        {
            abilityButton.Clicked += OnAbilityButtonClicked;
            //abilityButton.Hovering += OnAbilityButtonHovering; TODO find out the best UX for handling all types of abilities 
        }
    }

    private void DisconnectAbilityButtons()
    {
        foreach (var abilityButton in _abilityButtons.GetChildren().OfType<AbilityButton>())
        {
            abilityButton.Clicked -= OnAbilityButtonClicked;
            //abilityButton.Hovering -= OnAbilityButtonHovering; TODO find out the best UX for handling all types of abilities 
        }
    }

    private void RemoveAllBehaviours()
    {
        foreach (var behaviour in _behaviours.GetChildren())
        {
            behaviour.QueueFree();
        }
    }

    private void AddBehaviours(EntityNode entity)
    {
        foreach (var behaviours in entity.Behaviours
                     .GetAll()
                     .GroupBy(b => b.BlueprintId))
        {
            var behaviour = behaviours.OrderBy(b => b.CurrentDuration).First();
            BehaviourBox.InstantiateAsChild(behaviour, _behaviours);
        }
    }

    private void RegisterAbility(IAbilityNode ability)
    {
        _isShowingAbility = true;
        _selectedAbility = ability;
        
        if (_selectedAbility is IActiveAbilityNode activeAbility)
            activeAbility.FocusRemoved += OnAbilityFocusRemoved;
    }

    private void StopFollowingAbilities()
    {
        if (_selectedAbilities is not null && IsInstanceValid(_selectedAbilities))
            _selectedAbilities.Replaced -= OnSelectedAbilityReplaced;
        _selectedAbilities = null;
    }

    /// <summary>The selected actor's ability was replaced: its buttons are shown anew.</summary>
    private void OnSelectedAbilityReplaced(IAbilityNode replaced, IAbilityNode by)
    {
        if (_selectedEntity is null)
            return;

        if (_isShowingAbility && _selectedAbility == replaced)
            AbilityViewClosed();

        OnEntitySelected(_selectedEntity);
    }

    private void UnregisterAbility()
    {
        if (_selectedAbility is IActiveAbilityNode activeAbility)
            activeAbility.FocusRemoved -= OnAbilityFocusRemoved;
        
        _isShowingAbility = false;
        _selectedAbility = null;
    }

    private static bool AbilityActivationAllowed(IActiveAbilityNode activeAbility) 
        => activeAbility.OwnerActor.Context.Game.LocalPlayer!.CanUse(activeAbility.Ability);

    private void OnAbilityFocusRemoved(IActiveAbilityFocus focus) => ChangeDisplay();

    private void OnCancelButtonClicked()
    {
        if (_selectedEntity is null || _selectedEntity.IsCandidate() is false)
            return;

        CandidatePlacementCancelled(_selectedEntity);
    }

    private void OnSleepButtonClicked()
    {
        if (_selectedEntity is not ActorNode actor)
            return;

        if (_isShowingAbility)
            OnInfoDisplayAbilitiesClosed();

        var result = _localPlayer.ChangeSleep(actor.Actor);
        if (result.IsValid is false)
            ClientState.Instance.RaiseValidationError(result.Message);
    }

    private void OnAbilityButtonClicked(AbilityButton abilityButton)
    {
        _isSwitchingBetweenAbilities = false;

        if (abilityButton.IsSelected)
        {
            abilityButton.SetSelected(false);
            UnregisterAbility();
            ChangeDisplay();
            MovePanel();
            AbilityViewClosed();
            return;
        }

        if (_abilityButtons.IsAnySelected()) 
            _isSwitchingBetweenAbilities = true;
        
        _abilityButtons.DeselectAll();
        abilityButton.SetSelected(true);
        RegisterAbility(abilityButton.Ability);
        ChangeDisplay();
        MovePanel();
        AbilityViewOpened(abilityButton);
    }

    private void OnAbilityButtonsPopulated()
    {
        ConnectAbilityButtons();
    }

    private void OnInfoDisplayAbilitiesClosed()
    {
        _isSwitchingBetweenAbilities = false;
        
        _abilityButtons.DeselectAll();
        UnregisterAbility();
        ChangeDisplay();
        MovePanel();

        AbilityViewClosed();
    }

    private void OnInfoDisplayTextResized()
    {
        MovePanel();
    }

    private void OnInfoDisplayAttackSelected(bool started, AttackType? attackType) => AttackSelected(started, attackType);
    
    private void OnInfoDisplayAbilityCancelled()
    {
        if (_selectedAbility is not IActiveAbilityNode activeAbility)
            return;

        var result = activeAbility.OwnerActor.Context.Game.LocalPlayer!.CancelActivations(activeAbility.Ability);
        if (result.IsValid is false)
            ClientState.Instance.RaiseValidationError(result.Message);
    }
    
    private void OnInfoDisplayAbilityActivated()
    {
        ValidationResult? result = _selectedAbility switch
        {
            InstantNode instant => instant.OwnerActor.Context.Game.LocalPlayer!.UseInstant(
                (LowAgeCore.Instant)instant.Ability),
            ToggleNode toggle => toggle.OwnerActor.Context.Game.LocalPlayer!.UseToggle(
                (LowAgeCore.Toggle)toggle.Ability),
            _ => null
        };
        if (result is not { } validation)
            return;

        if (validation.IsValid is false)
        {
            ClientState.Instance.RaiseValidationError(validation.Message);
            return;
        }

        ChangeDisplay();
    }
}
