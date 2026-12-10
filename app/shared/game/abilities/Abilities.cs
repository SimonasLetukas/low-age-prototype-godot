using System;
using System.Collections.Generic;
using System.Linq;
using Godot;

public partial class Abilities : Node2D
{
    public event Action<ActorNode, IAbilityNode, IAbilityFocus> ExecutionRequested = delegate { };
    
    private ActorNode Parent { get; set; } = null!;
    private Core.Actor? _actor;
    
    public override void _Ready()
    {
        base._Ready();
        Parent = (ActorNode)GetParent();
    }

    public IAbilityNode? GetById(AbilityId id) => GetChildren()
        .OfType<IAbilityNode>()
        .FirstOrDefault(a => a.Id.Equals(id));
    
    public IList<IAbilityNode> GetAll() => GetChildren()
        .OfType<IAbilityNode>()
        .ToList();

    public IList<IAbilityNode> GetForPlanningPhase() => GetChildren()
        .OfType<IAbilityNode>()
        .Where(a => a.TurnPhase.Equals(TurnPhase.Planning))
        .ToList();

    public IList<IAbilityNode> GetForActionPhase() => GetChildren()
        .OfType<IAbilityNode>()
        .Where(a => a.TurnPhase.Equals(TurnPhase.Action))
        .ToList();
    
    public IList<PassiveNode> GetPassives() => GetChildren().OfType<PassiveNode>().ToList();
    
    /// <summary>
    /// Starts creating a view for each ability the core actor gets.
    /// </summary>
    public void Initialize(Core.Actor actor)
    {
        _actor = actor;
        _actor.AbilityAdded += OnAbilityAdded;
    }

    public override void _ExitTree()
    {
        if (_actor is not null)
            _actor.AbilityAdded -= OnAbilityAdded;
        
        base._ExitTree();
    }

    private void OnAbilityAdded(Core.Ability ability)
    {
        switch (ability.Blueprint)
        {
            case Data.Build buildBlueprint:
                var build = BuildNode.InstantiateAsChild(ability, buildBlueprint, this, Parent);
                build.ExecutionRequested += OnExecutionRequested;
                break;
            case Data.Instant instantBlueprint:
                var instant = InstantNode.InstantiateAsChild(ability, instantBlueprint, this, Parent);
                instant.ExecutionRequested += OnExecutionRequested;
                break;
            case Data.Passive passiveBlueprint:
                var passive = PassiveNode.InstantiateAsChild(ability, passiveBlueprint, this, Parent);
                passive.ExecutionRequested += OnExecutionRequested;
                break;
            case Data.Research researchBlueprint:
                var research = ResearchNode.InstantiateAsChild(ability, researchBlueprint, this, Parent);
                research.ExecutionRequested += OnExecutionRequested;
                break;
            case Data.Target targetBlueprint:
                var target = TargetNode.InstantiateAsChild(ability, targetBlueprint, this, Parent);
                target.ExecutionRequested += OnExecutionRequested;
                break;
        }
    }

    public void OnAttackExecuted(AttackType attackType, EntityNode targetEntity)
    {
        foreach (var passive in GetPassives()) 
            passive.OnAttackExecuted(attackType, targetEntity);
    }

    public void OnActorBirth()
    {
        foreach (var passive in GetPassives()) 
            passive.OnActorBirth(Parent);
    }
    
    private void OnExecutionRequested<TActivationRequest, TPreProcessingResult, TFocus>(
        AbilityNode<TActivationRequest, TPreProcessingResult, TFocus> abilityNode, TFocus focus) 
        where TActivationRequest : IAbilityActivationRequest 
        where TPreProcessingResult : IAbilityActivationPreProcessingResult 
        where TFocus : IAbilityFocus
    {
        ExecutionRequested(Parent, abilityNode, focus);
    }
}
