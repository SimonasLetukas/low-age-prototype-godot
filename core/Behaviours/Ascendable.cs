using LowAgeCommon;
using MultipurposePathfinding;

namespace LowAgeCore;

/// <summary>
/// A path from the low ground up onto its owner's high ground; when closing is enabled, only allies may enter it
/// from the low ground (unless it is opened).
/// </summary>
public class Ascendable : HighGroundProvider, IClassFromBlueprint<Data.Ascendable>
{
    public new Data.Ascendable Blueprint { get; }

    // TODO connect with logic that tracks when allies or enemies end movement on any of the ascendable positions
    public bool Opened { get; private set; } = false;

    protected override IList<(Area Area, int Height)> Levels => Blueprint.Path
        .Select(step => (step.Area, step.SpriteOffset.Y))
        .ToList();

    public Ascendable(Data.Ascendable blueprint) : base(blueprint)
    {
        Blueprint = blueprint;
    }

    public override bool AllowsConnectionBetweenPoints(Point fromPoint, Point toPoint, Team forTeam)
    {
        var isAllowedToEnter = Blueprint.ClosingEnabled is false || forTeam.IsAllyTo(Owner.Player.Team) || Opened;

        return FlattenedPositions.ContainsKey(toPoint.Position)
               && ((isAllowedToEnter && fromPoint.IsLowGround) || fromPoint.IsHighGround);
    }
}
