using Godot;
using System;
using System.Collections.Generic;
using System.Diagnostics.CodeAnalysis;
using System.Linq;
using LowAgeData.Domain.Abilities;
using LowAgeData.Domain.Common;
using LowAgeData.Domain.Researches;
using Ability = LowAgeCore.Abilities.Ability;

/// <summary>
/// Note: since visualisation in-game is not needed, this abstract class has no node/scene. 
/// </summary>
public abstract partial class AbilityNode<
    TActivationRequest, 
    TPreProcessingResult, 
    TFocus> 
    : Node2D, INodeFromBlueprint<LowAgeData.Domain.Abilities.Ability>, IAbilityNode
    where TActivationRequest : IAbilityActivationRequest 
    where TPreProcessingResult : IAbilityActivationPreProcessingResult 
    where TFocus : IAbilityFocus
{
    public event Action<AbilityNode<TActivationRequest, TPreProcessingResult, TFocus>> Activated = delegate { };
    public event Action<AbilityNode<TActivationRequest, TPreProcessingResult, TFocus>, TFocus> ExecutionRequested = delegate { };
    public event Action<AbilityNode<TActivationRequest, TPreProcessingResult, TFocus>> CooldownEnded = delegate { };
    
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
    public Ability Ability { get; private set; } = null!;

    protected bool Loops { get; private set; }
    protected IList<Payment> ConsumableCost => Ability.ConsumableCost;
    protected IList<Payment> NonConsumableCost => Ability.NonConsumableCost;
    protected IList<TFocus> FocusQueue { get; } = new List<TFocus>();
    protected GameContext Context => OwnerActor.Context;
    
    private LowAgeData.Domain.Abilities.Ability Blueprint { get; set; } = null!;

    public void SetBlueprint(LowAgeData.Domain.Abilities.Ability blueprint)
    {
        Blueprint = blueprint;
        Id = Blueprint.Id;
        DisplayName = Blueprint.DisplayName;
        Description = Blueprint.Description;
        SpriteLocation = Blueprint.Sprite;
        TurnPhase = Blueprint.TurnPhase;
        ResearchNeeded = Blueprint.ResearchNeeded;
        Ability = new Ability(blueprint, Context.Resources);
        RemainingCooldown = EndsAtNode.InstantiateAsChild(Ability.Cooldown, this, OwnerActor);
        RemainingCooldown.Completed += OnCooldownEnded;
        HasButton = Blueprint.HasButton;
        Loops = Blueprint.Loops;
    }
    
    public override void _ExitTree()
    {
        RemainingCooldown.Completed -= OnCooldownEnded;
        base._ExitTree();
    }

    public virtual void SetDisabled(bool disabled) => Ability.SetDisabled(disabled);

    public ValidationResult Activate(IAbilityActivationRequest request)
    {
        if (request is not TActivationRequest typedRequest)
        {
            Log.Error(nameof(AbilityNode<,,>), nameof(Activate), 
                $"Invalid {nameof(IAbilityActivationRequest)} type. Expected " +
                $"'{typeof(TActivationRequest).Name}', but got '{request.GetType().Name}'");
            return ValidationResult.Invalid("Error in ability activation!");
        }

        return Activate(typedRequest).ActivationResult;
    }
    
    protected (ValidationResult ActivationResult, TFocus? Focus) Activate(TActivationRequest request)
    {
        if (Disabled)
            return (ValidationResult.Invalid("Ability is disabled."), default);
        
        var validationResult = ValidateActivation(request);
        if (validationResult.IsValid is false)
            return (validationResult, default);

        var preProcessingResult = PreProcessActivation(request);

        var focus = CreateFocus(request, preProcessingResult);
        FocusQueue.Add(focus);
        
        RaiseActivated();
        return (ValidationResult.Valid, focus);
    }
    
    protected abstract ValidationResult ValidateActivation(TActivationRequest request);

    protected virtual TPreProcessingResult PreProcessActivation(TActivationRequest request) => default!;

    protected abstract TFocus CreateFocus(TActivationRequest activationRequest, 
        TPreProcessingResult preProcessingResult);

    protected virtual void RequestExecution()
    {
        foreach (var focus in FocusQueue)
        {
            RequestExecution(focus);
        }
    }
    
    protected virtual void RequestExecution(TFocus focus)
    {
        ExecutionRequested(this, focus);
    }

    public void OnExecutionRequested(IAbilityFocus focus)
    {
        if (focus is not TFocus typedFocus)
        {
            Log.Error(nameof(AbilityNode<,,>), nameof(OnExecutionRequested), 
                $"Invalid {nameof(IAbilityFocus)} type. Expected '{typeof(TFocus).Name}', but got " +
                $"'{focus.GetType().Name}'");
            return;
        }
        
        if (FocusQueue.Contains(typedFocus))
            typedFocus = FocusQueue.First(f => f.Equals(focus));
        else
            FocusQueue.Add(typedFocus);

        OnExecutionRequested(typedFocus);
    }

    protected virtual void OnExecutionRequested(TFocus focus) => ExecuteFocus(focus);

    protected abstract void ExecuteFocus(TFocus focus);
    
    protected void RaiseActivated() => Activated(this);

    protected virtual void StartCooldown()
    {
        Ability.StartCooldown();
    }
    
    protected virtual void OnCooldownEnded(EndsAtNode cooldown)
    {
        CooldownEnded(this);
    }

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

public interface IAbilityActivationRequest
{
    
}

public interface IAbilityActivationPreProcessingResult
{
    
}
