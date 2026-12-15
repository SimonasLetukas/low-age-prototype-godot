using LowAgeCommon;
using LowAgeCommon.Extensions;
using MultipurposePathfinding;

namespace LowAgeCore;

/// <summary>
/// A behaviour that provides high ground on its owner: levels of positions (rotated with the owner), each with its
/// height, that units can be moved on.
/// </summary>
public abstract class HighGroundProvider : Behaviour
{
    /// <summary>The levels (local, before rotation) and their heights (Y sprite offsets).</summary>
    protected abstract IList<(Area Area, int Height)> Levels { get; }

    /// <summary>Levels of local positions (starting at (0, 0)), first the highest, with their heights.</summary>
    public IList<(IEnumerable<Vector2Int>, int)> LeveledLocalPositions { get; private set; } = [];

    /// <summary>Height of each local position.</summary>
    public Dictionary<Vector2Int, int> FlattenedLocalPositions { get; } = new();

    public IList<(IEnumerable<Vector2Int>, int)> LeveledPositions => LeveledLocalPositions
        .Select(x => (x.Item1.Select(y => y + Owner.PrimaryPosition), x.Item2))
        .ToList();

    public IList<IEnumerable<Vector2Int>> LeveledPositionsWithoutSpriteOffset => LeveledLocalPositions
        .Select(x => x.Item1.Select(y => y + Owner.PrimaryPosition))
        .ToList();

    public Dictionary<Vector2Int, int> FlattenedPositions => FlattenedLocalPositions
        .ToDictionary(pair => pair.Key + Owner.PrimaryPosition, pair => pair.Value);

    public IEnumerable<Vector2Int> FlattenedPositionsWithoutSpriteOffset => FlattenedLocalPositions
        .Select(x => x.Key + Owner.PrimaryPosition);

    protected HighGroundProvider(Data.Behaviour blueprint) : base(blueprint)
    {
    }

    /// <summary>
    /// Sets up the positions for the owner's rotation and size.
    /// </summary>
    public override void Start() => SetupPositions();

    /// <summary>Its high ground is added to the game's map (and pathfinding).</summary>
    public override void StartInGame(GameNotifications notifications) => notifications.Map().AddHighGround(this);

    /// <summary>It stops listening, then its high ground leaves the map (after units on it were dropped).</summary>
    protected override void LeaveGame(GameNotifications notifications)
    {
        base.LeaveGame(notifications);
        notifications.Map().RemoveHighGround(this);
    }

    public bool CanBeMovedOnAt(Vector2Int position, Team forTeam) => FlattenedPositions.ContainsKey(position);

    public abstract bool AllowsConnectionBetweenPoints(Point fromPoint, Point toPoint, Team forTeam);

    private void SetupPositions()
    {
        var startingRotation = IsometricRotation.BottomRight;
        var finalRotation = Owner is Actor actor ? actor.Rotation : startingRotation;
        var rotationCount = startingRotation.CountTo(finalRotation);

        var levels = Levels;

        var entityBoundsBeforeRotation = finalRotation is IsometricRotation.BottomLeft or IsometricRotation.TopRight
            ? new Vector2Int(Owner.Size.Y, Owner.Size.X)
            : Owner.Size;

        var rotatedAreas = levels.Select(level => level.Area).ToList()
            .RotateClockwiseInside(entityBoundsBeforeRotation, rotationCount)
            .ToList();

        var leveledPositions = new List<(IEnumerable<Vector2Int>, int)>();
        for (var i = 0; i < levels.Count; i++)
        {
            var positions = rotatedAreas[i].ToList();
            var height = levels[i].Height;
            leveledPositions.Add((positions, height));
            foreach (var position in positions)
                FlattenedLocalPositions[position] = height;
        }

        LeveledLocalPositions = leveledPositions;
    }
}
