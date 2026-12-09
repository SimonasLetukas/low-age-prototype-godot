using System;
using System.Collections.Generic;
using System.Linq;
using Godot;
using LowAgeData.Domain.Behaviours;
using LowAgeData.Domain.Common;

public partial class Behaviours : Node2D
{
    private EntityNode Parent { get; set; } = null!;

    public override void _Ready()
    {
        base._Ready();
        Parent = (EntityNode)GetParent();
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
        var allBehaviours = Data.Instance.Blueprint.Behaviours;
        var blueprint = allBehaviours.FirstOrDefault(x => x.Id.Equals(onBuildBehaviourId));
        if (blueprint is not Buildable buildable)
            return;
        
        BuildableNode.InstantiateAsChild(buildable, this, Parent);
    }

    public void AddBehaviours(IEnumerable<BehaviourId> behaviourIds, Effects history)
    {
        var allBehaviours = Data.Instance.Blueprint.Behaviours;
        foreach (var behaviourBlueprint in allBehaviours.Join(behaviourIds.Distinct(), ability => ability.Id, 
                     id => id, (ability, id) => ability))
        {
            AddBehaviour(behaviourBlueprint, history);
        }
    }

    public void AddBehaviour(BehaviourId behaviourId, Effects history)
    {
        var allBehaviours = Data.Instance.Blueprint.Behaviours;
        var behaviourBlueprint = allBehaviours.FirstOrDefault(x => x.Id.Equals(behaviourId));
        AddBehaviour(behaviourBlueprint, history);
    }

    public void RemoveAll<T>() where T : BehaviourNode
    {
        if (IsInstanceValid(this) is false)
            return;
        
        foreach (var behaviour in GetChildren().OfType<T>()) 
            behaviour.QueueFree();
    }

    /// <b>Avoid calling directly</b>, use other overloads instead. Method is public to make automated testing easier.
    public void AddBehaviour(LowAgeData.Domain.Behaviours.Behaviour behaviourBlueprint, Effects history)
    {
        var addedBehaviour = behaviourBlueprint switch
        {
            LowAgeData.Domain.Behaviours.Ascendable ascendable 
                => AscendableNode.InstantiateAsChild(ascendable, this, history, Parent),
            
            LowAgeData.Domain.Behaviours.Buff buff 
                => BuffNode.InstantiateAsChild(buff, this, history, Parent),
            
            LowAgeData.Domain.Behaviours.ExtraAttack extraAttack 
                => ExtraAttackNode.InstantiateAsChild(extraAttack, this, history, Parent),
            
            LowAgeData.Domain.Behaviours.HighGround highGround 
                => HighGroundNode.InstantiateAsChild(highGround, this, history, Parent),
            
            LowAgeData.Domain.Behaviours.Income income 
                => IncomeNode.InstantiateAsChild(income, this, history, Parent),
            
            LowAgeData.Domain.Behaviours.InterceptDamage interceptDamage 
                => InterceptDamageNode.InstantiateAsChild(interceptDamage, this, history, Parent),
            
            _ => (BehaviourNode)null
            // TODO once all types are implemented switch to (and change constructor access to protected):
            // throw new NotImplementedException($"{nameof(Behaviours)}.{nameof(AddBehaviour)}: Could not find " +
            //                                   $"{nameof(Behaviour)} of type '{behaviourBlueprint?.GetType()}'");
        };

        if (addedBehaviour is null)
            return;

        foreach (var otherBehaviour in GetAll())
        {
            otherBehaviour.OnBehaviourAdded(addedBehaviour);
        }
    }

    public (int Amount, DamageType Type) InterceptDamage(int damage, DamageType type, ActorNode from, bool isSimulation)
    {
        var interceptDamageBehaviours = GetChildren().OfType<InterceptDamageNode>()
            .OrderBy(i => i.HasMultiplication())
            .ToList();

        if (interceptDamageBehaviours.Count == 0)
            return (damage, type);

        var currentDamage = damage;
        var currentType = type;
        foreach (var interceptDamage in interceptDamageBehaviours)
        {
            var (resolvedDamage, resolvedType) = Parent.ResolveDamageType(currentDamage, currentType, 
                from, isSimulation);
            (currentDamage, currentType) = interceptDamage.Resolve(resolvedDamage, resolvedType, from);
        }

        return (currentDamage, currentType);
    }
}
