using System.Collections.Generic;
using System.Linq;
using Godot;
using LowAgeCommon;
using LowAgeCommon.Extensions;
using MultipurposePathfinding;

public partial class HighGroundNode : BehaviourNode, IPathfindingUpdatable
{
    private const string ScenePath = @"res://app/shared/game/behaviours/HighGroundNode.tscn";
    public static HighGroundNode InstantiateAsChild(Core.Behaviour behaviour, Node parentNode, EntityNode parentEntity) 
        => InstantiateAsChild<HighGroundNode>(ScenePath, behaviour, parentNode, parentEntity);
    
    public IList<(IEnumerable<Vector2Int>, int)> LeveledPositions => LeveledLocalPositions
        .Select(x => (x.Item1.Select(y => y + Parent.EntityPrimaryPosition), x.Item2))
        .ToList();
    public IList<IEnumerable<Vector2Int>> LeveledPositionsWithoutSpriteOffset => LeveledLocalPositions
        .Select(x => x.Item1.Select(y => y + Parent.EntityPrimaryPosition))
        .ToList();
    public IList<(IEnumerable<Vector2Int>, int)> LeveledLocalPositions { get; private set; } = new List<(IEnumerable<Vector2Int>, int)>();
    public Dictionary<Vector2Int, int> FlattenedPositions => FlattenedLocalPositions
        .ToDictionary(pair => pair.Key + Parent.EntityPrimaryPosition, pair => pair.Value);
    public IEnumerable<Vector2Int> FlattenedPositionsWithoutSpriteOffset => FlattenedLocalPositions
        .Select(x => x.Key + Parent.EntityPrimaryPosition);
    public Dictionary<Vector2Int, int> FlattenedLocalPositions { get; set; } = new();

    private HighGround Blueprint => (HighGround)Behaviour.Blueprint;

    public override void OnStarted()
    {
        
        SetupPositions();
        
        EventBus.Instance.RaisePathfindingUpdating(this, true);
    }

    public override void _ExitTree()
    {
        base._ExitTree();
        EventBus.Instance.RaisePathfindingUpdating(this, false);
    }

    public bool CanBeMovedOnAt(Vector2Int position, Team forTeam) => FlattenedPositions.ContainsKey(position);

    public bool AllowsConnectionBetweenPoints(Point fromPoint, Point toPoint, Team forTeam) => true;
    
    private void SetupPositions()
    {
        var startingRotation = IsometricRotation.BottomRight;
        var finalRotation = Parent is ActorNode actor ? actor.ActorRotation : startingRotation;
        var rotationCount = startingRotation.CountTo(finalRotation);

        var leveledRectsBlueprint = Blueprint.HighGroundAreas.Select(step => 
            (step.Area, step.SpriteOffset.Y)).ToList();
        
        var entityBoundsBeforeRotation = finalRotation is IsometricRotation.BottomLeft or IsometricRotation.TopRight 
            ? new Vector2Int(Parent.EntitySize.Y, Parent.EntitySize.X) 
            : Parent.EntitySize;
        
        var rotatedRectsBlueprint = leveledRectsBlueprint.Select(entry => entry.Item1).ToList();
        rotatedRectsBlueprint = rotatedRectsBlueprint.RotateClockwiseInside(entityBoundsBeforeRotation, rotationCount)
            .ToList();
        
        var leveledPositions = new List<(IEnumerable<Vector2Int>, int)>();
        for (var i = 0; i < leveledRectsBlueprint.Count; i++)
        {
            var rect2 = rotatedRectsBlueprint[i];
            var positions = rect2.ToList();
            var height = leveledRectsBlueprint[i].Item2;
            leveledPositions.Add((positions, height));
            foreach (var position in positions)
            {
                FlattenedLocalPositions[position] = height;
            }
        }

        LeveledLocalPositions = leveledPositions;
    }
}