using Godot;
using Behaviour = LowAgeCore.Behaviour;
using ExtraAttack = LowAgeCore.ExtraAttack;

public partial class ExtraAttackNode : BehaviourNode, INodeFromBlueprint<Data.ExtraAttack>
{
    private const string ScenePath = @"res://app/shared/game/behaviours/ExtraAttackNode.tscn";
    private static ExtraAttackNode Instance() => CachedResources.Instantiate<ExtraAttackNode>(ScenePath);
    public static ExtraAttackNode InstantiateAsChild(Data.ExtraAttack blueprint, Node parentNode, EffectChain history, 
        EntityNode parentEntity)
    {
        var behaviour = Instance();
        parentNode.AddChild(behaviour);
        behaviour.History = history;
        behaviour.Parent = parentEntity;
        behaviour.SetBlueprint(blueprint);
        return behaviour;
    }
    
    private Data.ExtraAttack Blueprint { get; set; } = null!;
    
    public void SetBlueprint(Data.ExtraAttack blueprint)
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