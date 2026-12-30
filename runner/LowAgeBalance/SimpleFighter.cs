using MultipurposePathfinding;

namespace LowAgeBalance;

/// <summary>How a <see cref="SimpleFighter"/> fights.</summary>
public enum Manner
{
    /// <summary>It closes in and takes the best strike there is.</summary>
    Charging,

    /// <summary>
    /// It strikes only for more than what may come back, and otherwise stays out of reach: a shooter so far that the next
    /// enemy to come into its range can't strike yet (hit and run), anyone else just outside.
    /// </summary>
    Careful,

    /// <summary>
    /// Hit and run: it strikes only from where nothing can come back before it acts again, and otherwise stays out of
    /// reach as a careful one does.
    /// </summary>
    Evasive
}

/// <summary>
/// A plain fighter: it moves and strikes, looking no further than its own action and what may come back, and knows no
/// ability but those it can read from the rules (one that deals damage at once, and one that gives ammunition back). It
/// plays both sides on while a <see cref="TryingFighter"/> tries something out, so it is fast before it is clever.
/// </summary>
public sealed class SimpleFighter(Random random, Manner manner) : IFighter
{
    private const float Nothing = 0.0001f;

    public void Plan(Session session, Peer me)
    {
    }

    public void Act(Session session, Peer me, Actor actor)
    {
        // A move and what it was for: two orders, the second chosen from where the first led
        for (var i = 0; i < 2 && Fighting.IsInAction(me, actor.InstanceId); i++)
        {
            var order = Decide(me, actor);
            if (order.Steps.Count == 0 || order.Give(session, me, actor.InstanceId) is false)
                return;
        }
    }

    /// <summary>What it would do now.</summary>
    public Order Decide(Peer me, Actor actor)
    {
        var side = new Side(me);
        if (side.Foes.Count == 0)
            return Order.Nothing;

        if (LocalPlayer.MustAttack(actor) && me.LocalPlayer.LegalAttacks(actor) is { Count: > 0 } forced)
        {
            var (target, type) = forced.MaxBy(attack => side.WorthOfAttack(actor, attack.Target, attack.AttackType));
            return Order.Of(new Order.Attack(target.InstanceId, type));
        }

        var unit = actor as Unit;
        var points = unit is { ActionEconomy.CanMove: true }
            ? me.LocalPlayer.GetMoveTargets(unit).Where(point => point.Position.Equals(unit.PrimaryPosition) is false).ToList()
            : [];
        var options = StrikesFromHere(side, actor).Concat(Abilities(side, actor))
            .Select(option => option with { At = actor.PrimaryPosition }).ToList();
        if (unit is not null)
            options.AddRange(StrikesAfterMoving(side, unit, points));

        // What may come back where it ends counts: a careful one wants more than that, an evasive one nothing of it
        float Net(Option option)
        {
            if (manner is Manner.Charging || unit is null)
                return option.Worth;
            var danger = side.Danger(unit, option.At);
            return manner is Manner.Evasive && danger > Nothing ? -danger : option.Worth - danger;
        }

        var best = options.Where(option => option.Worth > Nothing).OrderByDescending(Net).FirstOrDefault();
        if (best is not null && Net(best) > Nothing)
            return best.Order;

        if (unit is null || points.Count == 0)
            return best?.Order ?? Order.Nothing;

        return manner is Manner.Charging ? Approach(side, unit, points) : StayOutOfReach(side, unit, points, best);
    }

    private sealed record Option(float Worth, Order Order, Vector2Int At = default);

    private static IEnumerable<Option> StrikesFromHere(Side side, Actor actor)
        => from foe in side.Foes
            from type in Side.AttackTypes
            where side.Player.ValidateAttack(actor, foe, type).IsValid
            select new Option(side.WorthOfAttack(actor, foe, type), Order.Of(new Order.Attack(foe.InstanceId, type)));

    private static IEnumerable<Option> Abilities(Side side, Actor actor)
    {
        foreach (var ability in actor.Abilities.Where(each => each.Disabled is false && side.Player.CanUse(each)))
        {
            if (ability is Instant instant && actor.ActionEconomy.AttackTypesOutOfAmmunition.Count > 0)
                yield return new Option(Nothing * 2, Order.Of(new Order.Use(instant.Blueprint.Id)));

            if (ability is not Target { HasSecondAim: false } target)
                continue;

            if (target.TargetsTiles)
                foreach (var tile in target.GetTargetPositions().Select(at => side.Game.Map!.Grid.GetHighestTile(at))
                             .OfType<Tile>())
                    yield return new Option(WorthOf(side, target.PreviewDamage(tile, null)),
                        Order.Of(new Order.Use(target.Blueprint.Id, Tile: tile.Position)));
            else
                foreach (var foe in side.Foes.Where(side.Player.Sees))
                    yield return new Option(WorthOf(side, target.PreviewDamage(null, foe)),
                        Order.Of(new Order.Use(target.Blueprint.Id, foe.InstanceId)));
        }
    }

    private static float WorthOf(Side side, IReadOnlyDictionary<Entity, (int Damage, bool IsLethal)> damage)
        => side.WorthOf(damage.Select(hit => (hit.Key, hit.Value.Damage, hit.Value.IsLethal)));

    /// <summary>For each foe, the least dangerous place to strike or shoot it from after a move that allows it.</summary>
    private IEnumerable<Option> StrikesAfterMoving(Side side, Unit unit, List<Point> points)
    {
        var rules = unit.ActionEconomy.Config;
        foreach (var type in Side.AttackTypes)
        {
            if (Side.IsWorthwhile(unit, type) is false || unit.CanAttack(type) is false)
                continue;

            var isMelee = type.Equals(Data.AttackType.Melee);
            var afterAnyMove = isMelee
                ? rules.MeleeAttackActionAllowedAfterMinimumMovement
                : rules.RangedAttackActionAllowedAfterMinimumMovement;
            var from = afterAnyMove
                ? points
                : points.Where(point => Steps(point.Position, unit.PrimaryPosition) <= rules.MinimumAllowedMovement).ToList();
            var attack = unit.Stats.GetAttack(type)!;
            foreach (var foe in side.Foes)
            {
                var places = from.Where(point => Side.Gap(Side.AreaAt(unit, point.Position), Side.AreaOf(foe)) is var gap
                                                 && gap <= attack.MaximumDistance && gap >= attack.MinimumDistance
                                                 && (isMelee || side.Player.Sees(foe)
                                                             || gap <= (unit.Stats.Vision?.MaxAmount ?? 0))).ToList();
                if (places.Count == 0)
                    continue;

                var place = places.Select(point => (Point: point, Danger: manner is not Manner.Charging || places.Count < 12
                        ? side.Danger(unit, point.Position)
                        : 0))
                    .OrderBy(each => each.Danger).ThenBy(_ => random.Next()).First().Point;
                yield return new Option(side.WorthOfAttack(unit, foe, type), Move(place), place.Position);
            }
        }
    }

    private Order Approach(Side side, Unit unit, List<Point> points)
    {
        var wanted = WantedDistance(unit);
        float Off(Vector2Int at) => Math.Abs(side.NearestFoe(Side.AreaAt(unit, at)) - wanted);

        var to = points.OrderBy(point => Off(point.Position)).ThenBy(_ => random.Next()).First();
        return Off(to.Position) < Off(unit.PrimaryPosition) ? Move(to) : Order.Nothing;
    }

    private Order StayOutOfReach(Side side, Unit unit, List<Point> points, Option? strike)
    {
        // A foe coming after a shooter should end within the shooter's range, but not reach it yet
        var isShooter = Side.IsWorthwhile(unit, Data.AttackType.Ranged);
        var follows = isShooter
            ? (int)side.Foes.OfType<Unit>().Select(foe => foe.Movement.MaxAmount).DefaultIfEmpty(0).Min()
            : 0;
        var wanted = WantedDistance(unit) + follows;
        var places = points.Select(point => point.Position).Append(unit.PrimaryPosition)
            .Select(at => (At: at, Danger: side.Danger(unit, at), Near: side.NearestFoe(Side.AreaAt(unit, at)))).ToList();
        var here = places[^1];
        var safest = places.OrderBy(place => place.Danger).ThenBy(place => Math.Abs(place.Near - wanted))
            .ThenBy(_ => random.Next()).First();

        // Nowhere better to go: then the strike is all that is left
        if (strike is not null && safest.Danger >= here.Danger - Nothing)
            return strike.Order;

        return safest.At.Equals(unit.PrimaryPosition) || (safest.Danger, Math.Abs(safest.Near - wanted))
            .CompareTo((here.Danger, Math.Abs(here.Near - wanted))) >= 0
            ? Order.Nothing
            : Move(points.First(point => point.Position.Equals(safest.At)));
    }

    /// <summary>As far from the nearest foe as the unit's better attack reaches.</summary>
    private static int WantedDistance(Unit unit) => Side.IsWorthwhile(unit, Data.AttackType.Ranged)
        ? unit.Stats.RangedAttack!.MaximumDistance
        : unit.Stats.MeleeAttack?.MaximumDistance ?? 1;

    private static int Steps(Vector2Int from, Vector2Int to)
        => Math.Max(Math.Abs(from.X - to.X), Math.Abs(from.Y - to.Y));

    private static Order Move(Point to) => Order.Of(new Order.MoveTo(to.Position, to.IsHighGround));
}
