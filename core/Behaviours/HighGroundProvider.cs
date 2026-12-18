using LowAgeCommon;
using LowAgeCommon.Extensions;
using MultipurposePathfinding;

namespace LowAgeCore;

/// <summary>
/// A behaviour that provides high ground on its owner: levels of positions (rotated with the owner) that units can be
/// moved on. A level is named by its index in the blueprint; how high it looks is up to the views.
/// </summary>
public abstract class HighGroundProvider : Behaviour
{
    /// <summary>The areas of the levels (local, before rotation), first the highest.</summary>
    protected abstract IList<Area> Levels { get; }

    /// <summary>Level of each local position (starting at (0, 0)).</summary>
    public Dictionary<Vector2Int, int> LevelByLocalPosition { get; } = new();

    /// <summary>Level of each position on the map.</summary>
    public Dictionary<Vector2Int, int> LevelByPosition => LevelByLocalPosition
        .ToDictionary(pair => pair.Key + Owner.PrimaryPosition, pair => pair.Value);

    /// <summary>Positions on the map of every level, first the highest.</summary>
    public IList<IEnumerable<Vector2Int>> LeveledPositions => _leveledLocalPositions
        .Select(level => level.Select(position => position + Owner.PrimaryPosition))
        .ToList();

    private IList<IList<Vector2Int>> _leveledLocalPositions = [];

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

    public bool CanBeMovedOnAt(Vector2Int position, Team forTeam) => LevelByPosition.ContainsKey(position);

    public abstract bool AllowsConnectionBetweenPoints(Point fromPoint, Point toPoint, Team forTeam);

    private void SetupPositions()
    {
        var startingRotation = IsometricRotation.BottomRight;
        var finalRotation = Owner is Actor actor ? actor.Rotation : startingRotation;
        var rotationCount = startingRotation.CountTo(finalRotation);

        var entityBoundsBeforeRotation = finalRotation is IsometricRotation.BottomLeft or IsometricRotation.TopRight
            ? new Vector2Int(Owner.Size.Y, Owner.Size.X)
            : Owner.Size;

        _leveledLocalPositions = Levels
            .RotateClockwiseInside(entityBoundsBeforeRotation, rotationCount)
            .Select(IList<Vector2Int> (area) => area.ToList())
            .ToList();

        for (var level = 0; level < _leveledLocalPositions.Count; level++)
            foreach (var position in _leveledLocalPositions[level])
                LevelByLocalPosition[position] = level;
    }
}
