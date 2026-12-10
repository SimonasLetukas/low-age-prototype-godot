using Godot;
using ExtraAttack = LowAgeCore.ExtraAttack;

public partial class ExtraAttackNode : BehaviourNode
{
    private const string ScenePath = @"res://app/shared/game/behaviours/ExtraAttackNode.tscn";
    public static ExtraAttackNode InstantiateAsChild(Core.ExtraAttack behaviour, Node parentNode, EntityNode parentEntity) 
        => InstantiateAsChild<ExtraAttackNode>(ScenePath, behaviour, parentNode, parentEntity);

    public override void OnStarted()
    {
        if (Parent is ActorNode actor)
            ExtraAttack.GrantTo(actor.ActionEconomy);
    }

    public override void _ExitTree()
    {
        // Runs when the view is freed (end of the frame) on purpose; moves into the core's destruction processing, see
        // docs/claude/core-entity-model.md "Follow-ups".
        if (IsInstanceValid(Parent) && Parent is ActorNode actor)
            ExtraAttack.RevokeFrom(actor.ActionEconomy);
        
        base._ExitTree();
    }

    private ExtraAttack ExtraAttack => (ExtraAttack)Behaviour;
}