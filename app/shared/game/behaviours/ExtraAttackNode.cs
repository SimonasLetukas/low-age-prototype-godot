using Godot;
using LowAgeData.Domain.Behaviours;
using LowAgeData.Domain.Common;
using Behaviour = LowAgeCore.Behaviours.Behaviour;
using ExtraAttack = LowAgeCore.Behaviours.ExtraAttack;

public partial class ExtraAttackNode : BehaviourNode, INodeFromBlueprint<LowAgeData.Domain.Behaviours.ExtraAttack>
{
    private const string ScenePath = @"res://app/shared/game/behaviours/ExtraAttackNode.tscn";
    private static ExtraAttackNode Instance() => CachedResources.Instantiate<ExtraAttackNode>(ScenePath);
    public static ExtraAttackNode InstantiateAsChild(LowAgeData.Domain.Behaviours.ExtraAttack blueprint, Node parentNode, Effects history, 
        EntityNode parentEntity)
    {
        var behaviour = Instance();
        parentNode.AddChild(behaviour);
        behaviour.History = history;
        behaviour.Parent = parentEntity;
        behaviour.SetBlueprint(blueprint);
        return behaviour;
    }
    
    private LowAgeData.Domain.Behaviours.ExtraAttack Blueprint { get; set; } = null!;
    
    public void SetBlueprint(LowAgeData.Domain.Behaviours.ExtraAttack blueprint)
    {
        Blueprint = blueprint;
        base.SetBlueprint(blueprint);

        if (Parent is ActorNode actor)
            ExtraAttack.GrantTo(actor.ActionEconomy);
    }

    public override void _ExitTree()
    {
        if (IsInstanceValid(Parent) && Parent is ActorNode actor)
            ExtraAttack.RevokeFrom(actor.ActionEconomy);
        
        base._ExitTree();
    }

    protected override Behaviour CreateBehaviour() => new ExtraAttack(Blueprint);

    private ExtraAttack ExtraAttack => (ExtraAttack)Behaviour;
}