using System;
using System.Collections.Generic;
using System.Linq;
using Godot;
using LowAgeCommon;
using LowAgeCommon.Extensions;
using MultipurposePathfinding;
using Newtonsoft.Json;

public partial class PassiveNode : AbilityNode, 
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
        Passive.ExecutionRequested += OnCoreExecutionRequested;
    }

    public override void _ExitTree()
    {
        Context.EntityRegistry.EntityDestroyed -= OnCoreEntityDestroyed;
        Context.EntityRegistry.UnitMoved -= OnCoreUnitMoved;
        _turnFlow.ActionEnded -= OnCoreActionEnded;
        _turnFlow.PhaseStarted -= OnPhaseStarted;
        _turnFlow.PhaseEnded -= OnPhaseEnded;
        Passive.ExecutionRequested -= OnCoreExecutionRequested;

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

    public override ValidationResult Activate(IAbilityActivationRequest request) => request switch
    {
        ActivationRequest r => Passive.Activate(r.Targets, r.EffectToExecute).Result,
        _ => throw new ArgumentException($"Unexpected request '{request.GetType().Name}'.", nameof(request))
    };

    public override void OnExecutionRequested(IAbilityFocus focus)
    {
        if (focus is not PassiveFocus passiveFocus)
        {
            Log.Error(nameof(PassiveNode), nameof(OnExecutionRequested), 
                $"Invalid {nameof(IAbilityFocus)} type. Expected '{nameof(PassiveFocus)}', but got " +
                $"'{focus.GetType().Name}'");
            return;
        }

        Passive.OnExecutionRequested(passiveFocus);
    }

    public void OnAttackExecuted(AttackType attackType, EntityNode targetEntity) 
        => Passive.OnAttackExecuted(attackType, targetEntity.Entity);

    public void OnActorBirth(EntityNode actor) => Passive.OnActorBirth(actor.Entity);
    
    private void OnCoreEntityDestroyed(Core.Entity entity, Core.Entity? source, bool triggersOnDeathBehaviours) 
        => Passive.OnEntityDestroyed(entity);
    
    private void OnCoreUnitMoved(Core.Unit unit, float movementSpent) => Passive.OnUnitMoved(unit);

    private void OnCoreActionEnded(Core.Actor actor) => Passive.OnActionEnded(actor);

    private void OnPhaseStarted(int turn, TurnPhase phase) => Passive.OnPhaseStarted(phase);

    private void OnPhaseEnded(int turn, TurnPhase phase) => Passive.OnPhaseEnded(phase);

    private void OnCoreExecutionRequested(PassiveFocus focus) => RaiseExecutionRequested(focus);

    public class ActivationRequest : IAbilityActivationRequest
    {
        public required IList<ITarget> Targets { get; init; }
        public required EffectId EffectToExecute { get; init; }
    }

}
