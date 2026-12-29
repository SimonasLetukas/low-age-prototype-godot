using System;
using System.Collections.Generic;
using System.Linq;
using Godot;

public partial class Abilities : Node2D
{
    /// <summary>An ability's view was replaced by the view of the ability that took its place (in its place).</summary>
    public event Action<IAbilityNode, IAbilityNode> Replaced = delegate { };

    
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
        _actor.AbilityReplaced += OnAbilityReplaced;
    }

    public override void _ExitTree()
    {
        if (_actor is not null)
        {
            _actor.AbilityAdded -= OnAbilityAdded;
            _actor.AbilityReplaced -= OnAbilityReplaced;
        }
        
        base._ExitTree();
    }

    private void OnAbilityAdded(Core.Ability ability) => InstantiateView(ability);

    private AbilityNode? InstantiateView(Core.Ability ability) => ability.Blueprint switch
    {
        Data.Build buildBlueprint => BuildNode.InstantiateAsChild(ability, buildBlueprint, this, Parent),
        Data.Instant instantBlueprint => InstantNode.InstantiateAsChild(ability, instantBlueprint, this, Parent),
        Data.Passive passiveBlueprint => PassiveNode.InstantiateAsChild(ability, passiveBlueprint, this, Parent),
        Data.Research researchBlueprint => ResearchNode.InstantiateAsChild(ability, researchBlueprint, this, Parent),
        Data.AttackOverride overrideBlueprint =>
            AttackOverrideNode.InstantiateAsChild(ability, overrideBlueprint, this, Parent),
        Data.Target targetBlueprint => TargetNode.InstantiateAsChild(ability, targetBlueprint, this, Parent),
        Data.Toggle toggleBlueprint => ToggleNode.InstantiateAsChild(ability, toggleBlueprint, this, Parent),
        _ => null
    };

    /// <summary>The view of the ability that took a replaced one's place goes where the replaced one's was.</summary>
    private void OnAbilityReplaced(Core.Ability replaced, Core.Ability by)
    {
        var old = GetChildren().OfType<AbilityNode>().FirstOrDefault(node => node.Ability == replaced);
        var created = InstantiateView(by);
        if (old is null || created is null)
            return;

        MoveChild(created, old.GetIndex());
        RemoveChild(old);
        old.QueueFree();
        Replaced(old, created);
    }

}
