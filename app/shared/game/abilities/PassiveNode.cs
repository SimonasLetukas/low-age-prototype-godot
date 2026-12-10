using System;
using System.Collections.Generic;
using System.Linq;
using Godot;
using LowAgeCommon;
using LowAgeCommon.Extensions;
using MultipurposePathfinding;
using Newtonsoft.Json;

public partial class PassiveNode : AbilityNode<
        PassiveNode.ActivationRequest, 
        PassiveNode.PreProcessingResult, 
        PassiveFocus>, 
    INodeFromBlueprint<Data.Passive>, IAbilityHasTargetArea
{
    private const string ScenePath = @"res://app/shared/game/abilities/PassiveNode.tscn";
    private static PassiveNode Instance() => CachedResources.Instantiate<PassiveNode>(ScenePath);
    public static PassiveNode InstantiateAsChild(Core.Ability core, Data.Passive blueprint, Node parentNode, ActorNode owner)
    {
        var ability = Instance();
        ability.Ability = core;
        ability.OwnerActor = owner;
        parentNode.AddChild(ability);
        ability.SetBlueprint(blueprint);
        return ability;
    }
    
    private Core.Passive Passive => (Core.Passive)Ability;
    
    private TurnFlow<Core.Actor> _turnFlow = null!;
    
    public void SetBlueprint(Data.Passive blueprint)
    {
        base.SetBlueprint(blueprint);
        Passive.RegisterTracking();

        Context.EntityRegistry.EntityDestroyed += OnCoreEntityDestroyed;
        Context.EntityRegistry.UnitMoved += OnCoreUnitMoved;
        _turnFlow = Context.TurnFlow;
        _turnFlow.ActionEnded += OnCoreActionEnded;
        _turnFlow.PhaseStarted += OnPhaseStarted;
        _turnFlow.PhaseEnded += OnPhaseEnded;
    }

    public override void _ExitTree()
    {
        Context.EntityRegistry.EntityDestroyed -= OnCoreEntityDestroyed;
        Context.EntityRegistry.UnitMoved -= OnCoreUnitMoved;
        _turnFlow.ActionEnded -= OnCoreActionEnded;
        _turnFlow.PhaseStarted -= OnPhaseStarted;
        _turnFlow.PhaseEnded -= OnPhaseEnded;

        // Runs when the view is freed (end of the frame) on purpose; moves into the core's destruction processing, see
        // docs/claude/core-entity-model.md "Follow-ups".
        Passive.UnregisterTracking();
        
        base._ExitTree();
    }

    public bool WholeMapIsTargeted() => Passive.TargetArea is Data.Map;
    
    public IEnumerable<Vector2Int> GetTargetPositions(EntityNode caster) => Passive.GetTargetPositions();

    public IEnumerable<Vector2> GetGlobalPositionsOfFocusedTargets() 
        => Passive.TrackedEntities.Select(entity => entity.ToNode().GlobalPosition);

    public BehaviourId? GetOnBuildBehaviourOrDefault() => Passive.OnBuildBehaviour;

    public override void SetDisabled(bool disabled)
    {
        var previousState = Disabled;
        
        base.SetDisabled(disabled);

        if (previousState == Disabled)
            return;

        if (Disabled)
        {
            Passive.ResetPeriodicEffect();
            return;
        }

        ActivatePeriodic(1);
    }

    protected override ValidationResult ValidateActivation(ActivationRequest request) 
        => Passive.ValidateActivation(request.Targets, request.EffectToExecute);

    protected override PassiveFocus CreateFocus(ActivationRequest activationRequest, 
        PreProcessingResult? preProcessingResult) 
        => Passive.CreateFocus(activationRequest.Targets, activationRequest.EffectToExecute);

    protected override void OnExecutionRequested(PassiveFocus focus)
    {
        ExecuteFocus(focus);
        FocusQueue.Remove(focus);
    }

    protected override void ExecuteFocus(PassiveFocus focus) => Passive.Execute(focus);

    public void OnAttackExecuted(AttackType attackType, EntityNode targetEntity) 
        => ActivateAll(Passive.OnAttackExecuted(attackType, targetEntity.Entity));

    public void OnActorBirth(EntityNode actor) => ActivateAll(Passive.OnActorBirth(actor.Entity));

    /// <summary>
    /// Activates the passive and (when valid) asks every peer to execute it.
    /// </summary>
    private void ActivateAll(IEnumerable<(IList<ITarget> Targets, EffectId Effect)> activations)
    {
        foreach (var (targets, effect) in activations)
        {
            var (activationResult, focus) = Activate(new ActivationRequest
            {
                Targets = targets,
                EffectToExecute = effect
            });
            
            if (activationResult.IsValid && focus is not null) 
                RequestExecution(focus);
        }
    }

    private void ActivatePeriodic(int times)
    {
        for (var i = 0; i < times; i++)
        {
            if (Passive.PeriodicActivation is { } activation)
                ActivateAll([activation]);
        }
    }
    
    private void OnCoreEntityDestroyed(Core.Entity entity, Core.Entity? source, bool triggersOnDeathBehaviours)
    {
        if (entity.Equals(OwnerActor.Entity) is false)
            return;
        
        Passive.ResetPeriodicEffect();
    }
    
    private void OnCoreUnitMoved(Core.Unit unit, float movementSpent) => ActivatePeriodic(Passive.OnUnitMoved(unit));

    private void OnCoreActionEnded(Core.Actor actor) => ActivatePeriodic(Passive.OnActionEnded(actor));

    private void OnPhaseStarted(int turn, TurnPhase phase) => ActivatePeriodic(Passive.OnPhaseStarted(phase));

    private void OnPhaseEnded(int turn, TurnPhase phase) => ActivatePeriodic(Passive.OnPhaseEnded(phase));

    public class ActivationRequest : IAbilityActivationRequest
    {
        public required IList<ITarget> Targets { get; init; }
        public required EffectId EffectToExecute { get; init; }
    }

    public class PreProcessingResult : IAbilityActivationPreProcessingResult;
}
