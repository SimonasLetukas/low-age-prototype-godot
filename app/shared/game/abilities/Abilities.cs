using System;
using System.Collections.Generic;
using System.Linq;
using Godot;

public partial class Abilities : Node2D
{
    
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
                BuildNode.InstantiateAsChild(ability, buildBlueprint, this, Parent);
                break;
            case Data.Instant instantBlueprint:
                InstantNode.InstantiateAsChild(ability, instantBlueprint, this, Parent);
                break;
            case Data.Passive passiveBlueprint:
                PassiveNode.InstantiateAsChild(ability, passiveBlueprint, this, Parent);
                break;
            case Data.Research researchBlueprint:
                ResearchNode.InstantiateAsChild(ability, researchBlueprint, this, Parent);
                break;
            case Data.Target targetBlueprint:
                TargetNode.InstantiateAsChild(ability, targetBlueprint, this, Parent);
                break;
        }
    }

    public void OnAttackExecuted(AttackType attackType, EntityNode targetEntity)
    {
        foreach (var passive in GetPassives()) 
            passive.OnAttackExecuted(attackType, targetEntity);
    }

}
