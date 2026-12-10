using Godot;

/// <summary>
/// View of a core <see cref="Core.HighGround"/>: adds its high ground to the core map when it starts and removes it when
/// the view is freed.
/// </summary>
public partial class HighGroundNode : BehaviourNode
{
    private const string ScenePath = @"res://app/shared/game/behaviours/HighGroundNode.tscn";
    public static HighGroundNode InstantiateAsChild(Core.HighGround behaviour, Node parentNode, EntityNode parentEntity) 
        => InstantiateAsChild<HighGroundNode>(ScenePath, behaviour, parentNode, parentEntity);

    private Core.HighGround Provider => (Core.HighGround)Behaviour;

    public override void OnStarted() => Context.Map.GameMap.AddHighGround(Provider);

    public override void _ExitTree()
    {
        base._ExitTree();
        
        // Removed when the view is freed (end of the frame), after the owner's destruction dropped the units on it;
        // moves into the core's destruction processing, see docs/claude/core-entity-model.md "Follow-ups".
        Context.Map.GameMap.RemoveHighGround(Provider);
    }
}
