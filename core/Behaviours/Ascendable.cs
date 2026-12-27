using LowAgeCommon;
using MultipurposePathfinding;

namespace LowAgeCore;

/// <summary>
/// A path from the low ground up onto its owner's high ground. With closing enabled it has a lock
/// (<see cref="Data.Ascendable.ClosingEnabled"/>): locked (as it starts), only its owner's side enters it from the low
/// ground; open, everyone does. Who stands on its owner decides it (<see cref="Locks"/>); anyone comes onto it from
/// the high ground.
/// </summary>
public class Ascendable : HighGroundProvider, IClassFromBlueprint<Data.Ascendable>
{
    public new Data.Ascendable Blueprint { get; }

    /// <summary>Whether its lock is open (closing paths only; locked as it starts).</summary>
    public bool Opened { get; private set; }

    /// <summary>Its lock opened or locked again (see <see cref="Opened"/>).</summary>
    public event Action<Ascendable> LockChanged = delegate { };

    /// <summary>
    /// Its lock opens or locks again: the map builds its owner's connections again (who may come onto the path from the
    /// low ground changed), and the views hear of it.
    /// </summary>
    /// <returns>Whether it changed.</returns>
    internal bool SetOpened(bool opened)
    {
        if (Opened == opened || Blueprint.ClosingEnabled is false)
            return false;

        Opened = opened;
        Owner.RaisePassRuleChanged();
        LockChanged(this);
        return true;
    }

    protected override IList<Area> Levels => Blueprint.Path;

    public Ascendable(Data.Ascendable blueprint) : base(blueprint)
    {
        Blueprint = blueprint;
    }

    public override bool AllowsConnectionBetweenPoints(Point fromPoint, Point toPoint, Team forTeam)
    {
        var isAllowedToEnter = Blueprint.ClosingEnabled is false || forTeam.IsAllyTo(Owner.Player.Team) || Opened;

        return LevelByPosition.ContainsKey(toPoint.Position)
               && ((isAllowedToEnter && fromPoint.IsLowGround) || fromPoint.IsHighGround);
    }
}
