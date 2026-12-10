using Godot;

/// <summary>
/// View of a core <see cref="Core.InterceptDamage"/> (its interception is part of the core damage pipeline).
/// </summary>
public partial class InterceptDamageNode : BehaviourNode
{
    private const string ScenePath = @"res://app/shared/game/behaviours/InterceptDamageNode.tscn";
    public static InterceptDamageNode InstantiateAsChild(Core.InterceptDamage behaviour, Node parentNode, 
        EntityNode parentEntity) => InstantiateAsChild<InterceptDamageNode>(ScenePath, behaviour, parentNode, parentEntity);
}
