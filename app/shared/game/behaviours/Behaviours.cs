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
        _entity.BehaviourDetached += OnBehaviourDetached;
    }

    public override void _ExitTree()
    {
        if (_entity is not null)
        {
            _entity.BehaviourAttached -= OnBehaviourAttached;
            _entity.BehaviourStarted -= OnBehaviourStarted;
            _entity.BehaviourDetached -= OnBehaviourDetached;
        }
        
        base._ExitTree();
    }

    public IList<BehaviourNode> GetAll() => GetActive<BehaviourNode>();

    public IList<BuildableNode> GetBuildables() => GetActive<BuildableNode>();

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

    /// <summary>The view of a core behaviour on the entity (none once it ended).</summary>
    public BehaviourNode? ViewOf(Core.Behaviour behaviour) => _nodes.GetValueOrDefault(behaviour);

    private void OnBehaviourAttached(Core.Behaviour behaviour)
    {
        BehaviourNode node = behaviour.Blueprint switch
        {
            Data.Buildable => BuildableNode.InstantiateAsChild((Buildable<Core.Ability>)behaviour, this, Parent),
            Data.Income => IncomeNode.InstantiateAsChild((Core.Income)behaviour, this, Parent),
            Data.Ammunition => AmmunitionNode.InstantiateAsChild((Core.Ammunition)behaviour, this, Parent),
            Data.Counter => CounterNode.InstantiateAsChild((Core.Counter)behaviour, this, Parent),
            Data.Tether => TetherNode.InstantiateAsChild((Core.Tether)behaviour, this, Parent),
            _ => BehaviourNode.InstantiateAsChild(behaviour, this, Parent)
        };
        _nodes[behaviour] = node;
        behaviour.Ended += OnBehaviourEnded;
        behaviour.CountChanged += OnBehaviourCountChanged;
        if (behaviour is Core.Ascendable ascendable)
            ascendable.LockChanged += OnLockChanged;
        ShowLatest();
    }

    /// <summary>
    /// The behaviour started: its view does its work, unless it already ended as it started (an instant buff applied by
    /// an effect).
    /// </summary>
    private void OnBehaviourStarted(Core.Behaviour behaviour)
    {
        if (_nodes.TryGetValue(behaviour, out var node))
            node.OnStarted();
    }

    private void OnBehaviourEnded(Core.Behaviour behaviour)
    {
        Unsubscribe(behaviour);
        _nodes.Remove(behaviour);
        ShowLatest();
    }

    private void OnBehaviourCountChanged(Core.Behaviour behaviour) => ShowLatest();

    private void OnLockChanged(Core.Ascendable ascendable) => ShowLatest();

    private void Unsubscribe(Core.Behaviour behaviour)
    {
        behaviour.Ended -= OnBehaviourEnded;
        behaviour.CountChanged -= OnBehaviourCountChanged;
        if (behaviour is Core.Ascendable ascendable)
            ascendable.LockChanged -= OnLockChanged;
    }

    /// <summary>The behaviour was taken off without ending: its view goes.</summary>
    private void OnBehaviourDetached(Core.Behaviour behaviour)
    {
        Unsubscribe(behaviour);
        if (_nodes.Remove(behaviour, out var node))
            node.QueueFree();
        ShowLatest();
    }

    /// <summary>
    /// The entity shows the mark of the latest of its behaviours that has one (see <see cref="LowAgeVisualData.Mark"/>)
    /// and takes the look given by the latest that gives it one, the one for its count and, for a closing path, its lock
    /// (see <see cref="LowAgeVisualData.BehaviourVisual.EntityLookAt"/>).
    /// </summary>
    private void ShowLatest()
    {
        var shown = GetAll()
            .Select(node => (Node: node, Visual: VisualData.Instance.Of(node.BlueprintId)))
            .ToList();
        Parent.ShowMark(shown.Select(each => each.Visual?.Mark).LastOrDefault(mark => mark is not null));
        var look = shown.LastOrDefault(each => each.Visual?.GivesEntityLook() is true);
        Parent.ShowBehaviourLook(look.Visual?.EntityLookAt(look.Node.Behaviour.Count,
            look.Node?.Behaviour is Core.Ascendable { Opened: true }));
    }
}
