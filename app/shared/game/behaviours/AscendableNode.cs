using System.Collections.Generic;
using Godot;
using LowAgeCommon;
using MultipurposePathfinding;

/// <summary>
/// View of a core <see cref="Core.Ascendable"/>: notifies pathfinding when it starts and ends.
/// </summary>
public partial class AscendableNode : BehaviourNode, IPathfindingUpdatable
{
    private const string ScenePath = @"res://app/shared/game/behaviours/AscendableNode.tscn";
    public static AscendableNode InstantiateAsChild(Core.Ascendable behaviour, Node parentNode, EntityNode parentEntity) 
        => InstantiateAsChild<AscendableNode>(ScenePath, behaviour, parentNode, parentEntity);

    public bool Opened => Provider.Opened;

    public IList<(IEnumerable<Vector2Int>, int)> LeveledPositions => Provider.LeveledPositions;
    public IList<IEnumerable<Vector2Int>> LeveledPositionsWithoutSpriteOffset => Provider.LeveledPositionsWithoutSpriteOffset;
    public IList<(IEnumerable<Vector2Int>, int)> LeveledLocalPositions => Provider.LeveledLocalPositions;
    public Dictionary<Vector2Int, int> FlattenedPositions => Provider.FlattenedPositions;
    public IEnumerable<Vector2Int> FlattenedPositionsWithoutSpriteOffset => Provider.FlattenedPositionsWithoutSpriteOffset;
    public Dictionary<Vector2Int, int> FlattenedLocalPositions => Provider.FlattenedLocalPositions;

    private Core.Ascendable Provider => (Core.Ascendable)Behaviour;

    public override void OnStarted() => EventBus.Instance.RaisePathfindingUpdating(this, true);

    public override void _ExitTree()
    {
        base._ExitTree();
        EventBus.Instance.RaisePathfindingUpdating(this, false);
    }

    public bool CanBeMovedOnAt(Vector2Int position, Team forTeam) => Provider.CanBeMovedOnAt(position, forTeam);

    public bool AllowsConnectionBetweenPoints(Point fromPoint, Point toPoint, Team forTeam) 
        => Provider.AllowsConnectionBetweenPoints(fromPoint, toPoint, forTeam);
}
