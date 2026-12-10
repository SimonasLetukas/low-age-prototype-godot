using LowAgeCommon;
using MultipurposePathfinding;

namespace LowAgeCore;

/// <summary>
/// High ground on top of its owner, reachable from adjacent high ground.
/// </summary>
public class HighGround : HighGroundProvider, IClassFromBlueprint<Data.HighGround>
{
    public new Data.HighGround Blueprint { get; }

    protected override IList<(Area Area, int Height)> Levels => Blueprint.HighGroundAreas
        .Select(step => (step.Area, step.SpriteOffset.Y))
        .ToList();

    public HighGround(Data.HighGround blueprint) : base(blueprint)
    {
        Blueprint = blueprint;
    }

    public override bool AllowsConnectionBetweenPoints(Point fromPoint, Point toPoint, Team forTeam) => true;
}
