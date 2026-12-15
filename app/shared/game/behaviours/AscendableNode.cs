using Godot;

/// <summary>
/// View of a core <see cref="Core.Ascendable"/> (which adds its high ground to the core map while it lasts).
/// </summary>
public partial class AscendableNode : BehaviourNode
{
    private const string ScenePath = @"res://app/shared/game/behaviours/AscendableNode.tscn";
    public static AscendableNode InstantiateAsChild(Core.Ascendable behaviour, Node parentNode, EntityNode parentEntity) 
        => InstantiateAsChild<AscendableNode>(ScenePath, behaviour, parentNode, parentEntity);
}
