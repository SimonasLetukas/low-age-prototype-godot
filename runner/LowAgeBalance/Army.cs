using LowAgeAI;

namespace LowAgeBalance;

/// <summary>
/// Leads a <see cref="Plan"/>'s units in the action phase: whether the army defends, gathers or attacks and what, who
/// scouts, when to fall back. What a unit does within reach of the enemy is left to a <see cref="SimpleFighter"/>.
/// </summary>
public sealed class Army(Plan plan, Knowledge knowledge, Economy economy, GiveCommand give, Random random)
{
    /// <summary>How near, in tiles, somebody has to be to count in the same fight.</summary>
    private const int Near = 10;

    /// <summary>How many times stronger an army has to be to stop minding what comes back.</summary>
    private const float Overwhelming = 1.5f;

    /// <summary>Whoever marches together waits while less than this part of the army is up with them ...</summary>
    private const float MostOfThem = 0.6f;

    /// <summary>... or so much Movement behind at most.</summary>
    private const float UpWith = 6;

    private Walk _walk = null!;
    private bool _isAttacking;
    private HashSet<Guid> _scouts = [];
    private readonly Dictionary<Guid, Area> _scouted = [];

    private LocalPlayer Player => knowledge.Player;

    private List<Actor> Fighters => knowledge.OwnCompleted.Where(actor => knowledge.IsFighter(actor) && IsKeptHome(actor) is false).ToList();

    private bool IsKeptHome(Actor actor) => plan.KeepsHome.Contains(actor.Blueprint.Id.ToString());

    /// <summary>What the army does this turn.</summary>
    public void Plan(Walk walk)
    {
        _walk = walk;
        var (own, foes) = (Fighters.Sum(knowledge.WorthOf), knowledge.Foes.Sum(foe => knowledge.WorthOf(foe.Actor)));
        // An attack goes on until it is clearly lost
        var ahead = plan.AttacksWhenAhead * (_isAttacking ? 0.6 : 1);
        var with = plan.AttacksWith * (_isAttacking ? 0.4 : 1);
        _isAttacking = own > 0 && (knowledge.Turn >= plan.AttacksFrom || own >= with && own >= ahead * foes);
        _scouts = _isAttacking ? [] : Fighters.OfType<Unit>().OrderByDescending(unit => unit.Movement.MaxAmount).ThenBy(unit => unit.CreationToken)
            .Take(plan.Scouts).Select(unit => unit.InstanceId).ToHashSet();
        SendScouts();
    }

    /// <summary>
    /// Each scout goes to the nearest place to build that no structure sees, another one than the others', and stays until
    /// something stands there.
    /// </summary>
    private void SendScouts()
    {
        _scouted.Clear();
        if (_scouts.Count == 0)
            return;

        var structures = knowledge.OwnCompleted.OfType<Structure>().ToList();
        var sites = economy.FreeSites().Where(site => structures.All(own => Side.Gap(Side.AreaOf(own), site) > (own.Stats.Vision?.MaxAmount ?? 0)))
            .OrderBy(site => _walk.Distance(site.Start, knowledge.Home)).ToList();
        foreach (var scout in Fighters.OfType<Unit>().Where(unit => _scouts.Contains(unit.InstanceId)))
        {
            // As near to home as to them: what is far from it takes long to pay off
            var next = sites.Where(site => _scouted.ContainsValue(site) is false)
                .Select(site => (Site: site, Way: _walk.Distance(scout.PrimaryPosition, site, scout.Size.X) + _walk.Distance(site.Start, knowledge.Home)))
                .Where(site => float.IsFinite(site.Way)).OrderBy(site => site.Way).ToList();
            if (next.Count > 0)
                _scouted[scout.InstanceId] = next[0].Site;
        }
    }

    public IEnumerable<AiStep> Act(Actor actor)
    {
        var (theirs, ours) = (StrengthAround(actor, knowledge.Foes.Select(foe => (foe.Actor, foe.At))),
            StrengthAround(actor, knowledge.OwnCompleted.Select(own => (own, Side.AreaOf(own)))));
        if (actor is not Unit unit)
        {
            foreach (var step in Fight(actor, Manner.Charging))
                yield return step;
            yield break;
        }

        var needed = knowledge.IsWorker(unit) || _scouts.Contains(unit.InstanceId) ? float.PositiveInfinity
            : IsKeptHome(unit) ? theirs * Overwhelming : theirs * 0.7f;
        if (theirs > 0 && ours < needed)
        {
            // Out of reach, or fighting on where there is no way out
            foreach (var step in Fight(unit, knowledge.IsWorker(unit) ? null : Manner.Evasive, orFlee: true))
                yield return step;
            yield break;
        }

        if (knowledge.IsWorker(unit))
        {
            if (economy.WayOf(unit) is { } site)
                foreach (var step in Go(unit, site))
                    yield return step;
            yield break;
        }

        var reach = Side.ReachOf(unit) + 2;
        if (knowledge.Foes.Any(foe => foe.Actor.Vitals is not null && Side.Gap(foe.At, Side.AreaOf(unit)) <= reach
                                      && (Player.Sees(foe.Actor) || foe.Actor is Structure)))
        {
            var before = unit.PrimaryPosition;
            foreach (var step in Fight(unit, theirs == 0 || ours >= theirs * Overwhelming ? Manner.Charging : plan.Manner))
                yield return step;
            if (Exists(unit) is false || unit.PrimaryPosition.Equals(before) is false || unit.ActionEconomy.CanMove is false)
                yield break;
        }

        if (GoalOf(unit) is { } goal)
            foreach (var step in Go(unit, goal))
                yield return step;
    }

    private float StrengthAround(Actor actor, IEnumerable<(Actor Actor, Area At)> actors)
        => actors.Where(each => Side.Gap(each.At, Side.AreaOf(actor)) <= Near).Sum(each => knowledge.WorthOf(each.Actor));

    #region Where to

    private Area? GoalOf(Unit unit)
    {
        var from = unit.PrimaryPosition;
        float Way(Area to) => _walk.Distance(from, to, unit.Size.X);

        // Whoever comes near what is ours, when the army can take them
        var structures = knowledge.Own.OfType<Structure>().Select(Side.AreaOf).ToList();
        var intruders = knowledge.Foes.Where(foe => knowledge.WorthOf(foe.Actor) > 0
                                                    && structures.Any(own => Side.Gap(own, foe.At) <= Near)).ToList();
        if (intruders.Count > 0 && Fighters.Sum(knowledge.WorthOf) >= intruders.Sum(foe => knowledge.WorthOf(foe.Actor)) && IsKeptHome(unit) is false)
            return intruders.MinBy(foe => Way(foe.At))!.At;

        if (_scouts.Contains(unit.InstanceId))
            return _scouted.TryGetValue(unit.InstanceId, out var site) ? site : knowledge.Home;

        if (_isAttacking is false || IsKeptHome(unit))
            return knowledge.Home;

        bool IsHunted(Actor foe) => plan.Hunts.Contains(foe.Blueprint.Id.ToString());
        var prey = knowledge.Foes.Where(foe => foe.Actor.Vitals is not null && (foe.Actor is Structure || IsHunted(foe.Actor)))
            .Select(foe => (foe.At, Way: Way(foe.At), IsHunted: IsHunted(foe.Actor),
                Guard: knowledge.Foes.Where(other => Side.Gap(other.At, foe.At) <= Near).Sum(other => knowledge.WorthOf(other.Actor))))
            .Where(foe => float.IsFinite(foe.Way)).ToList();
        if (prey.Count == 0)
            return knowledge.EnemyStart;

        if (plan.Together is false)
            return prey.OrderByDescending(foe => foe.IsHunted).ThenBy(foe => foe.Way + foe.Guard).First().At;

        var goal = prey.OrderByDescending(foe => foe.IsHunted).ThenBy(foe => _walk.Distance(knowledge.Home.Start - Vector2Int.One, foe.At))
            .First().At;
        var own = Way(goal);
        var fighters = Fighters.OfType<Unit>().ToList();
        var upWithIt = fighters.Where(other => _walk.Distance(other.PrimaryPosition, goal, other.Size.X) <= own + UpWith).Sum(knowledge.WorthOf);
        return upWithIt < fighters.Sum(knowledge.WorthOf) * MostOfThem ? null : goal;
    }

    #endregion

    #region Commands

    /// <summary>A move and what it was for, as its fighter decides; without one it only gets away.</summary>
    private IEnumerable<AiStep> Fight(Actor actor, Manner? manner, bool orFlee = false)
    {
        for (var i = 0; i < 2 && manner is { } how && Exists(actor); i++)
        {
            var order = new SimpleFighter(random, how).Decide(knowledge.Peer, actor);
            if (order.Steps.Count == 0)
                break;
            foreach (var each in order.Steps)
            {
                if (give(new AiCommand(each is Order.MoveTo ? "move" : each is Order.Use ? "ability" : "attack") { Actor = actor },
                        () => Order.Give(each, knowledge.Peer, actor)) is false)
                    yield break;
                yield return AiStep.Wait;
            }

            orFlee = false;
        }

        if (orFlee is false || actor is not Unit { ActionEconomy.CanMove: true } unit)
            yield break;

        var foes = knowledge.Foes.Where(foe => knowledge.WorthOf(foe.Actor) > 0 && Side.Gap(foe.At, Side.AreaOf(unit)) <= Near * 2).ToList();
        float Safety(Vector2Int at) => foes.Min(foe => Side.Gap(foe.At, Side.AreaAt(unit, at)) - Side.ReachOf(foe.Actor))
                                       - _walk.Distance(at, knowledge.Home, unit.Size.X) / 20;
        if (foes.Count == 0 || Player.GetMoveTargets(unit).Where(point => float.IsFinite(Safety(point.Position)))
                                .MaxBy(point => Safety(point.Position)) is not { } to
                            || Safety(to.Position) <= Safety(unit.PrimaryPosition))
            yield break;
        if (give(new AiCommand("flee") { Actor = unit, Destination = to }, () => Player.RequestMove(unit, to)))
            yield return AiStep.Wait;
    }

    /// <summary>As near to the goal as it gets, off the places something is still to be built on or trained at.</summary>
    private IEnumerable<AiStep> Go(Unit unit, Area goal)
    {
        if (unit.ActionEconomy.CanMove is false)
            yield break;

        float Way(Vector2Int at) => _walk.Distance(at, goal, unit.Size.X);
        var to = Player.GetMoveTargets(unit).Where(point => float.IsFinite(Way(point.Position))
                                                             && economy.IsKeptFree(Side.AreaAt(unit, point.Position)) is false)
            .MinBy(point => Way(point.Position));
        if (to is null || Way(to.Position) >= Way(unit.PrimaryPosition) && economy.IsKeptFree(Side.AreaOf(unit)) is false)
            yield break;
        if (give(new AiCommand("move") { Actor = unit, Destination = to }, () => Player.RequestMove(unit, to)))
            yield return AiStep.Wait;
    }

    private bool Exists(Actor actor) => Fighting.IsInAction(knowledge.Peer, actor.InstanceId)
                                        && knowledge.Game.Entities.GetById(actor.InstanceId) is not null;

    #endregion
}
