using MultipurposePathfinding;

namespace LowAgeBalance;

/// <summary>
/// What an actor could do now, as the rules allow it: strikes, moves, moves with a strike after them and every ability
/// it has, on a limited number of targets. Nothing here knows what any ability is good for; whether an order is a good
/// one, or possible at all after its first step, shows when it is tried.
/// </summary>
/// <param name="places">How many tiles to consider for a move, and for each ability aimed at a tile.</param>
public sealed class Options(Random random, int places)
{
    /// <summary>For the actor in action (doing nothing isn't among them).</summary>
    public List<Order> InAction(Peer me, Actor actor)
    {
        var side = new Side(me);
        var orders = new List<Order>();
        foreach (var foe in side.Foes)
        foreach (var type in Side.AttackTypes)
            if (me.LocalPlayer.ValidateAttack(actor, foe, type).IsValid)
                orders.Add(Order.Of(new Order.Attack(foe.InstanceId, type)));

        // Where someone may be by the time it hits
        foreach (var aiming in actor.Abilities.OfType<AttackOverride>().Where(each => each.TargetsTiles && actor.CanAttack(each.AttackType)))
            orders.AddRange(Some(side, aiming.GetTargetPositions()).Select(at => Order.Of(new Order.AttackTile(at, aiming.AttackType))));

        var abilities = Abilities(side, actor).ToList();
        orders.AddRange(abilities);
        if (actor is Unit { ActionEconomy.CanMove: true } unit)
            orders.AddRange(WithAMove(side, unit));
        return Distinct(orders);
    }

    /// <summary>For an actor in the planning phase: its abilities.</summary>
    public List<Order> InPlanning(Peer me, Actor actor) => Distinct(Abilities(new Side(me), actor));

    private static List<Order> Distinct(IEnumerable<Order> orders)
        => orders.DistinctBy(order => string.Join("|", order.Steps)).ToList();

    private IEnumerable<Order> Abilities(Side side, Actor actor)
        => actor.Abilities.Where(ability => ability.Disabled is false && side.Player.CanUse(ability))
            .SelectMany(ability => Uses(side, ability)).Select(use => Order.Of(use));

    private IEnumerable<Order.Use> Uses(Side side, Ability ability)
    {
        var id = ability.Blueprint.Id;
        switch (ability)
        {
            case AttackOverride:
                yield break; // used by attacking
            case Instant or Toggle:
                yield return new Order.Use(id);
                break;
            case Target { HasSecondAim: true } twice:
                foreach (var target in side.Foes.Concat(side.Friends).Where(each => twice.ValidateFirstAim(each).IsValid))
                foreach (var tile in Some(side, twice.GetSecondTargetPositions(target)).Take(Math.Max(2, places / 3)))
                    yield return new Order.Use(id, target.InstanceId, tile);
                break;
            case Target { TargetsTiles: true } onTile:
                foreach (var tile in Some(side, onTile.GetTargetPositions()))
                    yield return new Order.Use(id, Tile: tile);
                break;
            case Target target:
                foreach (var entity in side.Game.Entities.All.Where(each => side.Player.Sees(each)
                                                                            && target.IsWithinTargetArea(null, each)))
                    yield return new Order.Use(id, entity.InstanceId);
                break;
        }
    }

    /// <summary>
    /// Some of the tiles: those with someone on them, those next to the foes, and some from anywhere among them.
    /// </summary>
    private List<Vector2Int> Some(Side side, IEnumerable<Vector2Int> tiles)
    {
        var all = tiles.Distinct().OrderBy(_ => random.Next()).ToList();
        var foes = side.Foes.Select(Side.AreaOf).ToList();
        int FoesNear(Vector2Int at) => foes.Count(foe => Side.Gap(new Area(at, Vector2Int.One), foe) <= 1);

        var taken = all.OrderByDescending(FoesNear).Where(at => FoesNear(at) > 0).Take(places).ToList();
        taken.AddRange(all.Except(taken).OrderBy(at => side.NearestFoe(new Area(at, Vector2Int.One))).Take(places / 3));
        taken.AddRange(all.Except(taken).Take(places / 3));
        return taken;
    }

    private IEnumerable<Order> WithAMove(Side side, Unit unit)
    {
        var points = side.Player.GetMoveTargets(unit).Where(point => point.Position.Equals(unit.PrimaryPosition) is false)
            .OrderBy(_ => random.Next()).ToList();
        if (points.Count == 0)
            yield break;

        // To where it strikes from, for each foe: the least dangerous place, the one next to most others, and any
        if (unit.Stats.MeleeAttack is { } melee && Side.IsWorthwhile(unit, Data.AttackType.Melee))
            foreach (var foe in side.Foes)
            {
                var from = points.Where(each => Near(unit, each, foe) <= melee.MaximumDistance).ToList();
                if (from.Count == 0)
                    continue;

                Point[] chosen =
                [
                    from.MinBy(each => side.Danger(unit, each.Position))!,
                    from.MaxBy(each => side.Foes.Count(other => Near(unit, each, other) <= 1))!, from[0]
                ];
                foreach (var point in chosen.Distinct())
                    yield return Order.Of(To(point), new Order.Attack(foe.InstanceId, Data.AttackType.Melee));
            }

        // A step, then what may follow only a step
        var step = unit.ActionEconomy.Config.MinimumAllowedMovement;
        foreach (var point in points.Where(each => Side.Gap(new Area(each.Position, Vector2Int.One),
                     new Area(unit.PrimaryPosition, Vector2Int.One)) <= step).Take(places / 3))
        {
            if (unit.Stats.RangedAttack is { } ranged)
                foreach (var foe in side.Foes.Where(each => Near(unit, point, each) <= ranged.MaximumDistance)
                             .OrderBy(each => Near(unit, point, each)).Take(2))
                    yield return Order.Of(To(point), new Order.Attack(foe.InstanceId, Data.AttackType.Ranged));

            foreach (var ability in unit.Abilities.Where(each => each.Disabled is false && side.Player.CanUse(each)))
            foreach (var use in AfterAStep(side, ability, unit, point))
                yield return Order.Of(To(point), use);
        }

        // To where most foes are near, next to most friends, and where it is safest next to a foe, then an ability that may follow any move
        var arriving = unit.Abilities.Where(each => each.Blueprint.AllowedAfterMoving && each.Disabled is false
                                                                                      && side.Player.CanUse(each)).ToList();
        if (arriving.Count > 0)
        {
            int FoesNextTo(Point at) => side.Foes.Count(foe => Near(unit, at, foe) <= 1);
            var next = points.Where(each => FoesNextTo(each) > 0).ToList();
            var beside = points.OrderByDescending(at => side.Friends.Count(friend => friend.Equals(unit) is false && Near(unit, at, friend) == 1))
                .ThenBy(at => side.Danger(unit, at.Position)).Take(1);
            foreach (var point in next.OrderByDescending(FoesNextTo).Take(places / 2).Concat(beside)
                         .Concat(next.OrderBy(each => side.Danger(unit, each.Position)).Take(places / 3)).Distinct())
            foreach (var ability in arriving)
            foreach (var use in AfterAStep(side, ability, unit, point))
                yield return Order.Of(To(point), use);
        }

        // Anywhere: places far from each other, and the nearest and farthest from the foes
        var spread = new List<Point> { points.MinBy(each => Nearest(side, unit, each))!, points.MaxBy(each => Nearest(side, unit, each))! };
        while (spread.Count < Math.Min(places, points.Count))
            spread.Add(points.Except(spread).MaxBy(each => spread.Min(taken => Distance(taken.Position, each.Position)))!);
        foreach (var point in spread)
            yield return Order.Of(To(point));
    }

    /// <summary>As the ability's uses from here, moved by the step; whether one is possible from there shows when tried.</summary>
    private IEnumerable<Order.Use> AfterAStep(Side side, Ability ability, Unit unit, Point to)
    {
        if (ability is Instant && ability is not AttackOverride)
            yield return new Order.Use(ability.Blueprint.Id);

        if (ability is not Target { HasSecondAim: false } target || ability is AttackOverride)
            yield break;

        if (target.TargetsTiles is false)
        {
            foreach (var aim in side.Foes.OrderBy(each => Near(unit, to, each)).Take(1)
                         .Concat(side.Friends.Where(each => each.Equals(unit) is false).OrderBy(each => Near(unit, to, each)).Take(1)))
                yield return new Order.Use(target.Blueprint.Id, aim.InstanceId);
            yield break;
        }

        var offset = to.Position - unit.PrimaryPosition;
        foreach (var tile in Some(side, target.GetTargetPositions().Select(at => at + offset)).Take(2))
            yield return new Order.Use(target.Blueprint.Id, Tile: tile);
    }

    private static Order.MoveTo To(Point point) => new(point.Position, point.IsHighGround);

    private static int Near(Unit unit, Point at, Entity foe) => Side.Gap(Side.AreaAt(unit, at.Position), Side.AreaOf(foe));

    private static int Nearest(Side side, Unit unit, Point at) => side.NearestFoe(Side.AreaAt(unit, at.Position));

    private static int Distance(Vector2Int one, Vector2Int other)
        => (one.X - other.X) * (one.X - other.X) + (one.Y - other.Y) * (one.Y - other.Y);
}
