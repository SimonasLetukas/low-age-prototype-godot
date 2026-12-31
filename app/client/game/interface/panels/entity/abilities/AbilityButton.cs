using System;
using System.Collections.Generic;
using System.Linq;
using Godot;

public partial class AbilityButton : BaseButton
{
    private const string ScenePath = @"res://app/client/game/interface/panels/entity/abilities/AbilityButton.tscn";
    private static AbilityButton Instance() => CachedResources.Instantiate<AbilityButton>(ScenePath);
    public static AbilityButton InstantiateAsChild(Node parentNode)
    {
        var abilityButton = Instance();
        parentNode.AddChild(abilityButton);
        return abilityButton;
    }
    
    [Export] public Texture2D TexturePassiveNormal { get; set; }
    [Export] public Texture2D TexturePassiveClicked { get; set; }

    public new event Action<bool, AbilityButton> Hovering = delegate { };
    public new event Action<AbilityButton> Clicked = delegate { };

    public IAbilityNode Ability { get; private set; } = null!;

    private Text _cooldown = null!;
    private Core.ActionEconomy? _actionEconomy;

    private TurnFlow<Core.Actor> _turnFlow = null!;
    private Core.IResourceService _resources = null!;

    public override void _Ready()
    {
        base._Ready();
        
        _cooldown = GetNode<Text>(nameof(Text));

        base.Hovering += OnButtonHovering;
        base.Clicked += OnButtonClicked;
        var context = this.GetGameContext();
        _resources = context.Resources;
        _resources.PlayerResourcesUpdated += OnPlayerResourcesUpdated;
        _turnFlow = context.TurnFlow;
        _turnFlow.WhenPhaseStarted += OnWhenPhaseStarted;
        _turnFlow.PlanningPhaseEndRequested += OnPlanningPhaseEndRequested;
    }

    public override void _ExitTree()
    {
        if (Ability is not null)
            Ability.RemainingCooldown.Updated -= OnRemainingCooldownUpdated;
        if (_actionEconomy is not null)
            _actionEconomy.Updated -= OnActionEconomyUpdated;
        
        base.Hovering -= OnButtonHovering;
        base.Clicked -= OnButtonClicked;
        _resources.PlayerResourcesUpdated -= OnPlayerResourcesUpdated;
        _turnFlow.WhenPhaseStarted -= OnWhenPhaseStarted;
        _turnFlow.PlanningPhaseEndRequested -= OnPlanningPhaseEndRequested;

        base._ExitTree();
    }

    private void OnWhenPhaseStarted(int turn, TurnPhase phase) => DisableVisually(IsUnusable());

    /// <summary>The unit may have moved too far to use it.</summary>
    private void OnActionEconomyUpdated() => DisableVisually(IsUnusable());

    // An activation pays before it is queued, so what is affordable is known only once it is done
    private void OnPlayerResourcesUpdated(Player player, IList<Payment> stockpile)
        => Callable.From(UpdateAffordable).CallDeferred();

    /// <summary>Red while the local player can't pay for their own actor's ability.</summary>
    private void UpdateAffordable() => SetUnaffordable(
        Ability.OwnerActor.Context.Game.LocalPlayer!.Owns(Ability.OwnerActor.Entity)
        && Ability.Ability.IsAffordable is false);

    private bool IsUnusable() => Ability.Ability.MissingResearch().Count > 0
                                 || (Ability.TurnPhase.Equals(TurnPhase.Passive) is false
                                     && Ability.OwnerActor.Context.Turns.CurrentPhase.Equals(Ability.TurnPhase) is false)
                                 || Ability.Ability.Disabled
                                 || Ability.OwnerActor.Context.Game.LocalPlayer!.IsTooLateToPlan(Ability.Ability)
                                 || (Ability.Ability.IsAllowedAfterMoving is false
                                     && Ability.OwnerActor.ActionEconomy.MovedMoreThanAStep);

    public void SetAbility(IAbilityNode ability)
    {
        if (Ability is not null)
            Ability.RemainingCooldown.Updated -= OnRemainingCooldownUpdated;
        
        Ability = ability;
        if (Ability.IsUsedFromItsButton is false)
        {
            Texture = TextureNormal = TexturePassiveNormal;
            TextureClicked = TexturePassiveClicked;
        }
        
        if (Ability.SpriteLocation != null)
            SetIcon(CachedResources.Load<Texture2D>(Ability.SpriteLocation));
        
        _cooldown.Text = "[b]" + Ability.RemainingCooldown.GetCounterOrEmpty();

        Ability.RemainingCooldown.Updated += OnRemainingCooldownUpdated;

        if (_actionEconomy is not null)
            _actionEconomy.Updated -= OnActionEconomyUpdated;
        _actionEconomy = Ability.OwnerActor.ActionEconomy;
        _actionEconomy.Updated += OnActionEconomyUpdated;

        DisableVisually(IsUnusable());
        GetNode<TextureRect>("AllowedAfterMoving").Visible = Ability.Ability.IsAllowedAfterMoving is true;
        
        SetTint(Ability.OwnerActor.WorkingOn.Any(w => w.Ability.Equals(Ability.Ability)));
        UpdateAffordable();
    }

    /// <summary>The player ended the planning phase: it looks unusable until the next one.</summary>
    private void OnPlanningPhaseEndRequested(PlanningPhaseEndedRequestEvent @event) => DisableVisually(IsUnusable());

    private void OnRemainingCooldownUpdated(EndsAtNode cooldown)
    {
        _cooldown.Text = "[b]" + cooldown.GetCounterOrEmpty();
    }

    private void OnButtonHovering(bool flag) => Hovering(flag, this);

    private void OnButtonClicked() => Clicked(this);
}
