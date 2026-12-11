using Godot;

/// <summary>
/// View of a core <see cref="Core.Buff"/> (its flags, modifications and effects are core rules).
/// </summary>
public partial class BuffNode : BehaviourNode
{
    private const string ScenePath = @"res://app/shared/game/behaviours/BuffNode.tscn";
    public static BuffNode InstantiateAsChild(Core.Buff behaviour, Node parentNode, EntityNode parentEntity) 
        => InstantiateAsChild<BuffNode>(ScenePath, behaviour, parentNode, parentEntity);
}
