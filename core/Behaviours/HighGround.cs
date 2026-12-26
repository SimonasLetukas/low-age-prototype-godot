using LowAgeCommon;
using MultipurposePathfinding;

namespace LowAgeCore;

/// <summary>
/// High ground on top of its owner, reachable from adjacent high ground. Its bonus comes from its collision searches
/// (<see cref="Data.HighGround.OnCollisionSearchEffects"/>), not from the attack and vision rules (decided: a rule
/// there would hard-code the default and ignore a high ground's own searches, as the Watchtower's).
/// </summary>
public class HighGround : HighGroundProvider, IClassFromBlueprint<Data.HighGround>
{
    public new Data.HighGround Blueprint { get; }

    protected override IList<Area> Levels => Blueprint.HighGroundAreas;

    public HighGround(Data.HighGround blueprint) : base(blueprint)
    {
        Blueprint = blueprint;
    }

    public override bool AllowsConnectionBetweenPoints(Point fromPoint, Point toPoint, Team forTeam) => true;
}
