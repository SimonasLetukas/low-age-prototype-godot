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

    /// <summary>
    /// The high ground below the unit is gone: it is on low ground and takes fall damage (half its maximum vitals,
    /// pure).
    /// </summary>
    public void DropToLowGround()
    {
        IsOnHighGround = false;

        var vitalsAmount = Stats.HasShields
            ? Stats.Shields!.MaxAmount + Stats.Health!.MaxAmount
            : Stats.Health?.MaxAmount ?? 0;
        var (damage, _) = GetDamage(this, vitalsAmount / 2, DamageType.Pure, true, false);
        AbsorbDamage(this, damage, false, false);
    }

    /// <summary>How far the unit can reach (its movement and the search increment).</summary>
    public float Reach => Movement.MaxAmount + MovementRules.SearchIncrement;

    /// <summary>
    /// Melee: high-ground tiles (and from high ground, all tiles) only where the unit can get to within its melee
    /// distance. Ranged: not the tiles of the entities right below it when it stands on high ground.
    /// </summary>
    public override IList<Tile> GetAttackTargetTiles(AttackType attackType, GameMap map)
    {
        var tiles = base.GetAttackTargetTiles(attackType, map);
        if (attackType.Equals(AttackType.Melee))
        {
            var availablePointIds = map.Pathfinding
                .GetAvailablePoints(PrimaryPosition, 
                    Stats.GetAttack(AttackType.Melee)?.MaximumDistance + MovementRules.SearchIncrement ?? 0, 
                    IsOnHighGround, Player.Team, Size.X)
                .Select(point => point.Id)
                .ToHashSet();

            return IsOnHighGround
                ? tiles.Where(tile => availablePointIds.Contains(tile.Point!.Id)).ToList()
                : tiles.Where(tile => tile.Point!.IsLowGround 
                                      || (tile.Point.IsHighGround && availablePointIds.Contains(tile.Point.Id)))
                    .ToList();
        }

        var entitiesBelow = IsOnHighGround ? GetEntitiesBelow(map.Grid) : [];
        var tilesBelow = entitiesBelow
            .SelectMany(entity => entity.OccupyingPositions, (_, position) => map.Grid.GetTile(position, false))
            .OfType<Tile>()
            .ToHashSet();

        return tiles.Except(tilesBelow).ToList();
    }

    /// <summary>The entities on the ground tiles right below the unit (each once).</summary>
    public List<Entity> GetEntitiesBelow(TileGrid grid)
    {
        var entities = new List<Entity>();
        foreach (var position in OccupyingPositions)
        {
            var entity = grid.GetTile(position, false)?.GetFirstOccupantOrNull();
            if (entity is not null && entities.Any(x => x.InstanceId.Equals(entity.InstanceId)) is false)
                entities.Add(entity);
        }

        return entities;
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
