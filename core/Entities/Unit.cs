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
    /// The unit's extra costs for climbing straight up to or down from high ground (where no ascendable connects
    /// them), from the climbing modifications of its buffs: the pathfinding graphs its movement, standing and reach
    /// are searched in.
    /// </summary>
    public LowHighGroundConnector Climbing => MovementRules.Climbing(Behaviours
        .OfType<Buff>()
        .SelectMany(buff => buff.Blueprint.InitialModifications.OfType<ClimbingModification>()));

    /// <summary>
    /// The unit's pass rule: only allies can pass through a unit; nobody while it has
    /// <see cref="EntityModificationFlag.BlocksEveryone"/>, everybody while it has
    /// <see cref="EntityModificationFlag.BlocksNobody"/> (the first wins).
    /// </summary>
    public override bool CanBeMovedThroughAt(Point point, Team forTeam)
        => HasModificationFlag(EntityModificationFlag.BlocksEveryone) is false
           && (HasModificationFlag(EntityModificationFlag.BlocksNobody) || Player.Team.IsAllyTo(forTeam))
           && base.CanBeMovedThroughAt(point, forTeam);

    private (bool BlocksEveryone, bool BlocksNobody) _passRule;

    /// <summary>The pass rule's flags changed: the entity's occupation is decided again.</summary>
    protected override void OnModificationFlagsChanged()
    {
        base.OnModificationFlagsChanged();
        var passRule = (HasModificationFlag(EntityModificationFlag.BlocksEveryone),
            HasModificationFlag(EntityModificationFlag.BlocksNobody));
        if (passRule.Equals(_passRule))
            return;

        _passRule = passRule;
        RaisePassRuleChanged();
    }

    /// <summary>A unit passing units passes it, whatever its team.</summary>
    public override bool CanBeMovedThroughAt(Point point, Team forTeam, Passage passage)
        => passage.ThroughUnits || CanBeMovedThroughAt(point, forTeam);

    /// <summary>
    /// What the unit passes beyond what lets its team through: units (whatever their team, see
    /// <see cref="Entity.CanBeMovedThroughAt(Point, Team, Passage)"/>) while it has
    /// <see cref="EntityModificationFlag.MovesThroughEnemyUnits"/>. It moves, reaches and attacks in melee with it.
    /// Decided: it passes every unit of every team, occupying doodads unless they stand for a structure and reservations
    /// held for a unit, never stopping on any of them; structures and closing gates judge it by its team; passing costs
    /// only the terrain's movement, and what it drags lands only where it can stand.
    /// </summary>
    public Passage Passage => HasModificationFlag(EntityModificationFlag.MovesThroughEnemyUnits)
        ? Passage.Units
        : Passage.None;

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
    /// <param name="path">The tiles along the path.</param>
    /// <param name="stepWeights">The weight of each step, see <see cref="MovementRules.CostOf"/>.</param>
    /// <returns>The movement spent.</returns>
    public float Move(IList<Tile> path, IList<float>? stepWeights = null)
    {
        var resultingTile = path.Last();

        var movementCost = MovementRules.CostOf(path, stepWeights);
        Movement.Apply(Change.SubtractCurrent, movementCost);
        ActionEconomy.Moved(movementCost, Movement.CurrentAmount >= 1);

        IsPointOnHighGround = resultingTile.Point.IsHighGround;
        PrimaryPosition = resultingTile.Position;

        return movementCost;
    }

    /// <summary>Puts a new unit on the tile (its primary tile, on its level), as created by the effect chain.</summary>
    public void CreateAt(Tile tile, EffectChain createdBy)
    {
        TeleportTo(tile);
        CreatedBy = createdBy;
    }

    /// <summary>The unit is put on the tile at once (on high ground if the tile is), spending nothing.</summary>
    public void TeleportTo(Tile tile)
    {
        IsPointOnHighGround = tile.Point.IsHighGround;
        PrimaryPosition = tile.Position;
    }

    /// <summary>
    /// The unit moved (spending the given movement) and occupies its new tiles. The tiles are those it covered along
    /// the way, at every step of its path (the first and last included; after a teleport only where it landed).
    /// </summary>
    public event Action<Unit, float, IReadOnlyList<Tile>> Moved = delegate { };

    /// <summary>
    /// What the unit carried along on the move being reported (<see cref="Moved"/>: the other members of its body, what
    /// the body dragged), each with the tiles it was carried over (one for each step, the first where it started); none
    /// outside that report, when it carried nothing or when what it drags stayed.
    /// </summary>
    public IReadOnlyList<(Entity Entity, IReadOnlyList<Tile> Tiles)> Dragging { get; private set; } = [];

    internal void CompleteMove(float movementSpent, IReadOnlyList<Tile> passed,
        IReadOnlyList<(Entity Entity, IReadOnlyList<Tile> Tiles)>? dragging = null)
    {
        Dragging = dragging ?? [];
        try
        {
            Moved(this, movementSpent, passed);
        }
        finally
        {
            Dragging = [];
        }
    }

    /// <summary>
    /// The high ground below the unit's point is gone: its point is on the low ground (whether it fell, with its fall
    /// damage, or stays on high ground by its other tiles: see <see cref="Destruction"/>).
    /// </summary>
    public void DropToLowGround() => IsPointOnHighGround = false;

    /// <summary>
    /// Melee: the tiles its footprint reaches within its melee distance (see
    /// <see cref="MultipurposePathfinding.IPathfinding.GetPointsInReach"/>): connected to its tiles, e.g. both levels
    /// from an ascendable step, and, further than next to it, only through tiles it can pass (see <see cref="Passage"/>). Ranged: any tile
    /// within its distance, except the tiles of the entities right below it when it stands on high ground.
    /// </summary>
    public override IList<Tile> GetAttackTargetTiles(AttackType attackType, GameMap map)
    {
        var tiles = base.GetAttackTargetTiles(attackType, map);
        if (attackType.Equals(AttackType.Melee))
        {
            if (map.Grid.GetTile(PrimaryPosition, IsPointOnHighGround)?.Point is not { } point)
                return [];

            var inReach = map.Pathfinding
                .GetPointsInReach(point, Climbing, Player.Team, Size.X, 
                    Stats.GetAttack(AttackType.Melee)?.MaximumDistance ?? 0, Passage)
                .Select(reached => (reached.Position, reached.IsHighGround))
                .ToHashSet();

            return tiles.Where(tile => inReach.Contains((tile.Position, tile.Point!.IsHighGround))).ToList();
        }

        var entitiesBelow = IsOnHighGround ? GetEntitiesBelow(map.Grid) : [];
        var tilesBelow = entitiesBelow
            .SelectMany(entity => entity.OccupyingPositions, (_, position) => map.Grid.GetTile(position, false))
            .OfType<Tile>()
            .ToHashSet();

        return tiles.Except(tilesBelow).ToList();
    }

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
