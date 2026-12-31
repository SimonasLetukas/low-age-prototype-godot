using System;
using System.Collections.Generic;
using Godot;
using LowAgeCommon;

public partial class SelectionButton : BaseButton
{
    public const string ScenePath = @"res://app/client/game/interface/panels/selection/SelectionButton.tscn";
    public static SelectionButton Instance() => CachedResources.Instantiate<SelectionButton>(ScenePath);
    public static SelectionButton InstantiateAsChild(IAbilityHasSelection abilityNode, Id selectionId, Node parentNode)
    {
        var selectionButton = Instance();
        selectionButton.SetupSelectionButton(abilityNode, selectionId);
        parentNode.AddChild(selectionButton);
        return selectionButton;
    }
    
    public new event Action<IAbilityHasSelection, Id> Clicked = delegate { };
    
    public IAbilityHasSelection Ability { get; private set; }
    public Id SelectionId { get; private set; }

    private TurnFlow<Core.Actor> _turnFlow = null!;
    private Core.IResourceService _resources = null!;
    
    public override void _Ready()
    {
        base._Ready();

        base.Clicked += OnButtonClicked;
        var context = this.GetGameContext();
        _resources = context.Resources;
        _resources.PlayerResourcesUpdated += OnPlayerResourcesUpdated;
        _turnFlow = context.TurnFlow;
        _turnFlow.PlanningPhaseEndRequested += OnPlanningPhaseEndRequested;
        _turnFlow.AfterPhaseStarted += OnAfterPhaseStarted;
    }

    public override void _ExitTree()
    {
        base.Clicked -= OnButtonClicked;
        _resources.PlayerResourcesUpdated -= OnPlayerResourcesUpdated;
        _turnFlow.PlanningPhaseEndRequested -= OnPlanningPhaseEndRequested;
        _turnFlow.AfterPhaseStarted -= OnAfterPhaseStarted;
        base._ExitTree();
    }

    public void SetupSelectionButton(IAbilityHasSelection ability, Id selectionId)
    {
        Ability = ability;
        SelectionId = selectionId;
        
        TooltipText = ability.GetSelectableItemText(selectionId);

        var look = selectionId is EntityId entityId
            ? VisualData.Instance.Of(entityId).Look
            : VisualData.Instance.Of((ResearchId)selectionId)?.Look;
        if (look is not null)
            SetIcon(CachedResources.Load<Texture2D>(look.Image));
        
        // Need to call this after the new node had time to become _Ready
        Callable.From(UpdateDisabled).CallDeferred();
        Callable.From(UpdateAffordable).CallDeferred();
    }

    // A payment comes before what it is for is started, so what is affordable is known only once that is done
    private void OnPlayerResourcesUpdated(Player player, IList<Payment> stockpile)
        => Callable.From(UpdateAffordable).CallDeferred();

    /// <summary>Red while the local player can't pay for it (their own actor's only).</summary>
    private void UpdateAffordable()
    {
        var owner = ((IActiveAbilityNode)Ability).OwnerActor;
        SetUnaffordable(owner.Context.Game.LocalPlayer!.Owns(owner.Entity)
                        && Ability.IsSelectableItemAffordable(SelectionId) is false);
    }

    private void OnPlanningPhaseEndRequested(PlanningPhaseEndedRequestEvent @event) => UpdateDisabled();

    /// <summary>Research may have finished, or the turns it takes changed.</summary>
    private void OnAfterPhaseStarted(int turn, TurnPhase phase)
    {
        TooltipText = Ability.GetSelectableItemText(SelectionId);
        UpdateDisabled();
    }

    /// <summary>Disabled while it can't be selected, or once the player ended the planning phase.</summary>
    private void UpdateDisabled()
    {
        var ability = (IActiveAbilityNode)Ability;
        SetDisabled(Ability.IsSelectableItemDisabled(SelectionId)
                    || ability.OwnerActor.Context.Game.LocalPlayer!.IsTooLateToPlan(ability.Ability));
    }
    
    private void OnButtonClicked() => Clicked(Ability, SelectionId);
}
