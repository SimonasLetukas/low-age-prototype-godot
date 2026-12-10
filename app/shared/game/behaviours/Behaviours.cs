using System;
using System.Collections.Generic;
using System.Linq;
using Godot;

/// <summary>
/// Views of the behaviours on an entity: creates a node for each behaviour the core puts on the entity.
/// </summary>
public partial class Behaviours : Node2D
{
    private EntityNode Parent { get; set; } = null!;
    private Core.Entity? _entity;
    private readonly Dictionary<Core.Behaviour, BehaviourNode> _nodes = new(ReferenceEqualityComparer.Instance);

    public override void _Ready()
    {
        base._Ready();
        Parent = (EntityNode)GetParent();
    }

    /// <summary>
    /// Starts following the behaviours of the entity's core state.
    /// </summary>
    public void Initialize(Core.Entity entity)
    {
        _entity = entity;
        _entity.BehaviourAttached += OnBehaviourAttached;
        _entity.BehaviourStarted += OnBehaviourStarted;
    }

    public override void _ExitTree()
    {
        if (_entity is not null)
        {
            _entity.BehaviourAttached -= OnBehaviourAttached;
            _entity.BehaviourStarted -= OnBehaviourStarted;
        }
        
        base._ExitTree();
    }

    public IList<BehaviourNode> GetAll() => GetActive<BehaviourNode>();

    public IList<BuildableNode> GetBuildables() => GetActive<BuildableNode>();

    public IList<IPathfindingUpdatable> GetPathfindingUpdatables() => GetActive<IPathfindingUpdatable>();

    /// <summary>
    /// Removed behaviours are freed at the end of the frame (<see cref="Node.QueueFree"/>) and stay children until
    /// then; they must not count as existing anymore, otherwise rules (e.g. "behaviour does not exist" validators)
    /// would depend on whether the next game event executes in the same frame.
    /// </summary>
    private IList<T> GetActive<T>() => IsInstanceValid(this)
        ? GetChildren()
            .Where(child => child.IsQueuedForDeletion() is false)
            .OfType<T>()
            .ToList()
        : [];

    public void AddOnBuildBehaviours(IEnumerable<PassiveNode> passiveAbilities)
    {
        foreach (var passive in passiveAbilities)
        {
            var onBuildBehaviourId = passive.GetOnBuildBehaviourOrDefault();
            
            if (onBuildBehaviourId is null)
                continue;

            AddOnBuildBehaviour(onBuildBehaviourId);
        }
    }

    public void AddOnBuildBehaviour(BehaviourId onBuildBehaviourId)
    {
        var allBehaviours = ContentData.Instance.Blueprint.Behaviours;
        var blueprint = allBehaviours.FirstOrDefault(x => x.Id.Equals(onBuildBehaviourId));
        if (blueprint is not Buildable buildable)
            return;
        
        Parent.Entity.ApplyBehaviour(new Buildable<BuildNode>(buildable, Parent.Context.Resources), null, false);
    }

    public void AddBehaviours(IEnumerable<BehaviourId> behaviourIds, EffectChain history)
    {
        var allBehaviours = ContentData.Instance.Blueprint.Behaviours;
        foreach (var behaviourBlueprint in allBehaviours.Join(behaviourIds.Distinct(), ability => ability.Id, 
                     id => id, (ability, id) => ability))
        {
            AddBehaviour(behaviourBlueprint, history);
        }
    }

    public void AddBehaviour(BehaviourId behaviourId, EffectChain history)
    {
        var allBehaviours = ContentData.Instance.Blueprint.Behaviours;
        var behaviourBlueprint = allBehaviours.FirstOrDefault(x => x.Id.Equals(behaviourId));
        AddBehaviour(behaviourBlueprint, history);
    }

    public void RemoveAll<T>() where T : BehaviourNode
    {
        if (IsInstanceValid(this) is false)
            return;
        
        foreach (var behaviour in GetChildren().OfType<T>())
        {
            Parent.Entity.RemoveBehaviour(behaviour.Behaviour);
            behaviour.QueueFree();
        }
    }

    /// <b>Avoid calling directly</b>, use other overloads instead. Method is public to make automated testing easier.
    public void AddBehaviour(Data.Behaviour behaviourBlueprint, EffectChain history)
    {
        var behaviour = Core.Behaviour.Create(behaviourBlueprint);
        if (behaviour is null)
            return;
        
        Parent.Entity.ApplyBehaviour(behaviour, history, true);
    }

    private void OnBehaviourAttached(Core.Behaviour behaviour)
    {
        BehaviourNode node = behaviour.Blueprint switch
        {
            Data.Ascendable => AscendableNode.InstantiateAsChild((Core.Ascendable)behaviour, this, Parent),
            Data.Buff => BuffNode.InstantiateAsChild((Core.Buff)behaviour, this, Parent),
            Data.Buildable => BuildableNode.InstantiateAsChild((Buildable<BuildNode>)behaviour, this, Parent),
            Data.ExtraAttack => ExtraAttackNode.InstantiateAsChild((Core.ExtraAttack)behaviour, this, Parent),
            Data.HighGround => HighGroundNode.InstantiateAsChild((Core.HighGround)behaviour, this, Parent),
            Data.Income => IncomeNode.InstantiateAsChild((Core.Income)behaviour, this, Parent),
            Data.InterceptDamage => InterceptDamageNode.InstantiateAsChild((Core.InterceptDamage)behaviour, this, 
                Parent),
            _ => throw new ArgumentOutOfRangeException(nameof(behaviour), behaviour.Blueprint.GetType().Name, 
                "No view for this behaviour type.")
        };
        _nodes[behaviour] = node;
        behaviour.Ended += OnBehaviourEnded;
    }

    private void OnBehaviourStarted(Core.Behaviour behaviour) => _nodes[behaviour].OnStarted();

    private void OnBehaviourEnded(Core.Behaviour behaviour)
    {
        behaviour.Ended -= OnBehaviourEnded;
        _nodes.Remove(behaviour);
    }
}
