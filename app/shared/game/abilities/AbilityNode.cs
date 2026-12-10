using Godot;
using System;
using System.Collections.Generic;
using System.Diagnostics.CodeAnalysis;
using Ability = LowAgeCore.Ability;

/// <summary>
/// View of a core <see cref="Core.Ability"/>: shows it (name, description, button, cooldown) and passes requests and
/// execution requests between the UI, the game events and the core ability.
/// Note: since visualisation in-game is not needed, this abstract class has no node/scene. 
/// </summary>
public abstract partial class AbilityNode : Node2D, INodeFromBlueprint<Data.Ability>, IAbilityNode
{
    /// <summary>A focus should be executed by every peer (sent as a game event).</summary>
    public event Action<IAbilityNode, IAbilityFocus> ExecutionRequested = delegate { };
    
    public Guid InstanceId { get; set; } = Guid.NewGuid();
    public AbilityId Id { get; private set; } = null!;
    public string DisplayName { get; private set; } = null!;
    public string Description { get; private set; } = null!;
    public string? SpriteLocation { get; private set; }
    public TurnPhase TurnPhase { get; private set; } = null!;
    public IList<ResearchId> ResearchNeeded { get; private set; } = [];
    public ActorNode OwnerActor { get; protected set; } = null!;
    public EndsAtNode RemainingCooldown { get; private set; } = null!;
    public bool HasButton { get; private set; }
    public bool Disabled => Ability.Disabled;
    public Ability Ability { get; protected set; } = null!;

    protected IList<Payment> ConsumableCost => Ability.ConsumableCost;
    protected IList<Payment> NonConsumableCost => Ability.NonConsumableCost;
    protected GameContext Context => OwnerActor.Context;
    
    private Data.Ability Blueprint { get; set; } = null!;

    public void SetBlueprint(Data.Ability blueprint)
    {
        Blueprint = blueprint;
        Id = Blueprint.Id;
        DisplayName = Blueprint.DisplayName;
        Description = Blueprint.Description;
        SpriteLocation = Blueprint.Sprite;
        TurnPhase = Blueprint.TurnPhase;
        ResearchNeeded = Blueprint.ResearchNeeded;
        CoreViews.Register(Ability, this);
        RemainingCooldown = EndsAtNode.InstantiateAsChild(Ability.Cooldown, this, OwnerActor);
        HasButton = Blueprint.HasButton;
    }

    public virtual void SetDisabled(bool disabled) => Ability.SetDisabled(disabled);

    /// <summary>Activates the ability with a request from the UI.</summary>
    public abstract ValidationResult Activate(IAbilityActivationRequest request);

    /// <summary>A focus arrived (as a game event) to be executed on this peer.</summary>
    public abstract void OnExecutionRequested(IAbilityFocus focus);

    protected void RaiseExecutionRequested(IAbilityFocus focus) => ExecutionRequested(this, focus);

    public override bool Equals(object? obj)
    {
        if (obj is null) return false;
        if (ReferenceEquals(this, obj)) return true;
        if (obj is not IAbilityNode other) return false;
        
        return Id.Equals(other.Id) 
               && OwnerActor.InstanceId.Equals(other.OwnerActor.InstanceId);
    }
    
    [SuppressMessage("ReSharper", "NonReadonlyMemberInGetHashCode")]
    public override int GetHashCode() => HashCode.Combine(Id, OwnerActor.InstanceId);

    public override string ToString() => $"{Blueprint.DisplayName} ability of {OwnerActor}";
}

/// <summary>
/// A request from the UI to activate an ability (its view turns it into the core ability's request).
/// </summary>
public interface IAbilityActivationRequest;
