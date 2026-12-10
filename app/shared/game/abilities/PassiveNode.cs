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
    
    public void SetBlueprint(Data.Passive blueprint) => base.SetBlueprint(blueprint);

    public override void _ExitTree()
    {
        // Runs when the view is freed (end of the frame) on purpose (stops listening and tracking); moves into the
        // core's destruction processing, see docs/claude/core-entity-model.md "Follow-ups".
        Passive.Detach();
        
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

    public void OnAttackExecuted(AttackType attackType, EntityNode targetEntity) 
        => Passive.OnAttackExecuted(attackType, targetEntity.Entity);


    public class ActivationRequest : IAbilityActivationRequest
    {
        public required IList<ITarget> Targets { get; init; }
        public required EffectId EffectToExecute { get; init; }
    }

}
