using Godot;

public partial class ExtraAttackNode : BehaviourNode
{
    private const string ScenePath = @"res://app/shared/game/behaviours/ExtraAttackNode.tscn";
    public static ExtraAttackNode InstantiateAsChild(Core.ExtraAttack behaviour, Node parentNode, EntityNode parentEntity) 
        => InstantiateAsChild<ExtraAttackNode>(ScenePath, behaviour, parentNode, parentEntity);
}
