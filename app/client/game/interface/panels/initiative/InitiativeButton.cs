using System;
using Godot;

public partial class InitiativeButton : BaseButton
{
    private const string ScenePath = @"res://app/client/game/interface/panels/initiative/InitiativeButton.tscn";
    private static InitiativeButton Instance() => CachedResources.Instantiate<InitiativeButton>(ScenePath);
    public static InitiativeButton InstantiateAsChild(ActorNode actor, Node parentNode)
    {
        var initiativeButton = Instance();
        initiativeButton.SetupInitiativeButton(actor);
        parentNode.AddChild(initiativeButton);
        return initiativeButton;
    }
    
    public new event Action<ActorNode> Clicked = delegate { };
    public new event Action<bool, ActorNode> Hovering = delegate { };
    public event Action<ActorNode> DoubleClicked = delegate { };

    public ActorNode Actor { get; private set; } = null!;

    private GridContainer _possibleActions = null!;

    private const string UnknownIconPath = @"res://assets/icons/icon_x_simplified.png";

    private bool _doubleClicked;
    
    public override void _Ready()
    {
        base._Ready();
        
        _possibleActions = GetNode<GridContainer>(nameof(GridContainer));
        
        base.Clicked += OnButtonClicked;
        base.Hovering += OnButtonHovering;
        Actor.ActionEconomy.Updated += OnActorActionEconomyUpdated;
    }

    public override void _ExitTree()
    {
        base.Clicked -= OnButtonClicked;
        base.Hovering -= OnButtonHovering;
        Actor.ActionEconomy.Updated -= OnActorActionEconomyUpdated;
        
        base._ExitTree();
    }

    /// <summary>
    /// A double click raises <see cref="DoubleClicked"/> instead of a second click, so the actor its first click
    /// selected stays selected.
    /// </summary>
    public override void _GuiInput(InputEvent inputEvent)
    {
        if (IsDisabled is false
            && inputEvent is InputEventMouseButton { ButtonIndex: MouseButton.Left, Pressed: true, DoubleClick: true })
        {
            _doubleClicked = true;
            SetClicked(true);
            DoubleClicked(Actor);
            AcceptEvent();
            return;
        }

        if (_doubleClicked && inputEvent.IsActionReleased(Constants.Input.MouseLeft))
        {
            _doubleClicked = false;
            SetClicked(false);
            AcceptEvent();
            return;
        }

        base._GuiInput(inputEvent);
    }

    public void UpdateDisplay() => SetDynamicProperties(Actor);

    private void SetupInitiativeButton(ActorNode actor)
    {
        Actor = actor;
        
        Callable.From(() => SetDynamicProperties(actor)).CallDeferred();
    }

    private void SetDynamicProperties(ActorNode actor)
    {
        var spriteLocation = actor.IsRevealed() ? actor.SpriteLocation : UnknownIconPath;
        if (spriteLocation != null)
            SetIcon(CachedResources.Load<Texture2D>(spriteLocation));
        
        var actorTypeText = actor is UnitNode ? "Unit" : "Structure";
        var numberOfActions = actor.ActionEconomy.NumberOfPossibleActions;
        
        var initiativeValue = this.GetGameContext().Game.Options.DeterministicInitiative switch
        {
            false => actor.IsRevealed() 
                ? $"{actor.Initiative?.CurrentAmount.ToDisplayFormat()}/{actor.Initiative?.MaxAmount}" 
                : $"{actor.Initiative?.CurrentAmount.ToDisplayFormat()}",
            _ => actor.IsRevealed() 
                ? actor.Initiative?.MaxAmount.ToString() 
                : "Unknown"
        };

        TooltipText = actor.IsRevealed()
            ? $"{actorTypeText}: {actor.DisplayName}\n" +
              $"Position: {actor.EntityPrimaryPosition}\n" +
              $"Initiative: {initiativeValue}\n" +
              $"Player: {AiSeats.DisplayName(actor.Player)}\n" +
              $"Available Actions: {numberOfActions}"
            : $"Unrevealed\n" +
              $"Initiative: {initiativeValue}\n" +
              $"Player: {AiSeats.DisplayName(actor.Player)}\n";

        SetPossibleActions(actor.IsRevealed() ? numberOfActions : 0);
    }

    private void SetPossibleActions(int number)
    {
        ResetPossibleActions();

        for (var i = 0; i < number; i++)
            InitiativePossibleActionItem.InstantiateAsChild(_possibleActions);
    }

    private void ResetPossibleActions()
    {
        foreach (var child in _possibleActions.GetChildren())
        {
            child.QueueFree();
        }
    }
    
    private void OnButtonClicked() => Clicked(Actor);

    private void OnButtonHovering(bool flag) => Hovering(flag, Actor);

    private void OnActorActionEconomyUpdated() => SetDynamicProperties(Actor);
}
