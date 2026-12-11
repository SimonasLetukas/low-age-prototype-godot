using Godot;

/// <summary>
/// View of a core <see cref="Core.HighGround"/> (which adds its high ground to the core map while it lasts).
/// </summary>
public partial class HighGroundNode : BehaviourNode
{
    private const string ScenePath = @"res://app/shared/game/behaviours/HighGroundNode.tscn";
    public static HighGroundNode InstantiateAsChild(Core.HighGround behaviour, Node parentNode, EntityNode parentEntity) 
        => InstantiateAsChild<HighGroundNode>(ScenePath, behaviour, parentNode, parentEntity);
}
