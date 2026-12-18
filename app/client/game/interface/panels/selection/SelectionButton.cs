using System;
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
    
    public override void _Ready()
    {
        base._Ready();

        base.Clicked += OnButtonClicked;
    }

    public override void _ExitTree()
    {
        base.Clicked -= OnButtonClicked;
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
        Callable.From(() => SetDisabled(ability.IsSelectableItemDisabled(selectionId))).CallDeferred();
    }
    
    private void OnButtonClicked() => Clicked(Ability, SelectionId);
}
