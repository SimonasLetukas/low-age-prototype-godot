using Godot;

public partial class WaitNode : BehaviourNode
{
    private const string ScenePath = @"res://app/shared/game/behaviours/WaitNode.tscn";
    public static WaitNode InstantiateAsChild(Core.Wait behaviour, Node parentNode, EntityNode parentEntity) 
        => InstantiateAsChild<WaitNode>(ScenePath, behaviour, parentNode, parentEntity);
}
