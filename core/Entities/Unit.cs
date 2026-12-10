using MultipurposePathfinding;
using System;
using LowAgeCommon;

namespace LowAgeCore;

/// <summary>
/// Actor that can move; square, sized by its blueprint.
/// </summary>
public class Unit : Actor, IClassFromBlueprint<Data.Unit>
{
    public new Data.Unit Blueprint { get; }

    /// <summary>
    /// Whether the unit stands on high ground (on top of a structure providing it).
    /// </summary>
    public bool IsOnHighGround { get; set; }

    /// <summary>Only allies can pass through a unit.</summary>
    public override bool CanBeMovedThroughAt(Point point, Team forTeam)
        => Player.Team.IsAllyTo(forTeam) && base.CanBeMovedThroughAt(point, forTeam);

    public CombatStat Movement => Stats.Combat.Single(x => x.StatType == StatType.Movement);

    public Unit(Data.Unit blueprint, Player player, Guid instanceId) : base(blueprint, player, instanceId)
    {
        Blueprint = blueprint;
        Size = Vector2Int.One * blueprint.Size;
    }

    /// <summary>
    /// Moves the unit along a path (starting at its current tile): spends the movement it costs, records the move
    /// in the action economy (more moves are possible while at least 1 movement is left) and ends on the last tile,
    /// on high ground if that tile is.
    /// </summary>
    /// <returns>The movement spent.</returns>
    public float Move(IList<Tile> path)
    {
        var resultingTile = path.Last();

        var movementCost = MovementRules.CostOf(path);
        Movement.Apply(Change.SubtractCurrent, movementCost);
        ActionEconomy.Moved(movementCost, Movement.CurrentAmount >= 1);

        IsOnHighGround = resultingTile.Point.IsHighGround;
        PrimaryPosition = resultingTile.Position;

        return movementCost;
    }

    /// <summary>The unit moved (spending the given movement) and occupies its new tiles.</summary>
    public event Action<Unit, float> Moved = delegate { };

    internal void CompleteMove(float movementSpent) => Moved(this, movementSpent);

    /// <summary>Its movement is restored, then its action economy.</summary>
    protected override void OnPhaseStarted(TurnPhase phase)
    {
        RestoreMovement();
        base.OnPhaseStarted(phase);
    }

    /// <summary>
    /// Movement is restored to its maximum (plus the search increment) at the start of each phase.
    /// </summary>
    public void RestoreMovement() 
        => Movement.Apply(Change.SetCurrent, Movement.MaxAmount + MovementRules.SearchIncrement);
}
