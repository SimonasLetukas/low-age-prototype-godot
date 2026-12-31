using LowAgeAI;

namespace LowAgeBalance;

/// <summary>
/// Buys what a <see cref="Plan"/> wants: finds out from the player's own abilities who makes it, what it takes and where
/// it can stand, sends workers there and helps them build. Money goes to the first thing missing; what that waits for is
/// kept, the rest may be spent on what comes after it.
/// </summary>
/// <param name="values">How a unit does against another for the same price, -1 to 1 (<see cref="Matchups"/>).</param>
public sealed class Economy(Plan plan, Knowledge knowledge, GiveCommand give, IReadOnlyDictionary<(string Unit, string Foe), double> values)
{
    /// <summary>How much worse than the best a unit may do and still be trained, when the best can't be paid.</summary>
    private const double GoodEnough = 0.3;

    /// <summary>How far from what stands already, in tiles, a place for something that can stand anywhere is looked for.</summary>
    private const int Around = 5;

    /// <summary>How much Movement farther something may be built for each tile that another could need it leaves free.</summary>
    private const float Spoilt = 3;

    /// <summary>How near, in tiles, the enemy is a danger to who is trained.</summary>
    private const int Danger = 12;

    /// <summary>How many build one thing together: each further one adds less.</summary>
    private const int Hands = 2;

    private enum Result { Made, NotNow, TooDear }

    private sealed record Job(Data.EntityId Item, Vector2Int At);

    private readonly Dictionary<Guid, Job> _jobs = [];

    /// <summary>Whom each worker with nothing better to do goes to, to use an ability of theirs there.</summary>
    private readonly Dictionary<Guid, Area> _ofUseAt = [];
    private readonly Dictionary<Data.EntityId, IReadOnlySet<Data.TileId>> _tilesNeeded = [];
    private readonly Dictionary<Data.EntityId, Entity> _probes = [];
    private readonly Dictionary<Data.EntityId, List<Vector2Int>> _places = [];
    private Dictionary<Data.ResourceId, int> _kept = [];
    private Walk _walk = null!;

    private Game Game => knowledge.Game;
    private LocalPlayer Player => knowledge.Player;

    /// <summary>What it is about, for whoever looks into a game.</summary>
    public string Told => string.Join(", ", _jobs
            .Select(job => $"{job.Value.Item} at {job.Value.At} by one at {Game.Entities.GetById(job.Key)?.PrimaryPosition}"))
        + "; missing: " + string.Join(", ", plan.Steps.Where(step => IsMet(Read(step)) is false).Take(6))
        + "; stock: " + string.Join(", ", Stock.Where(each => each.Amount != 0).Select(each => $"{each.Amount} {each.Resource}"))
        + "; kept: " + string.Join(", ", _kept.Select(each => $"{each.Value} {each.Key}"));

    /// <summary>Where a worker is on its way to, if anywhere: to build something there, or to be of use.</summary>
    public Area? WayOf(Actor worker) => _jobs.TryGetValue(worker.InstanceId, out var job) ? new Area(job.At, Vector2Int.One)
        : _ofUseAt.TryGetValue(worker.InstanceId, out var at) ? at : null;

    public IEnumerable<AiStep> Run(Walk walk)
    {
        _walk = walk;
        _kept = [];
        _places.Clear();
        _ofUseAt.Clear();
        foreach (var step in GoOnWithJobs())
            yield return step;

        foreach (var step in plan.Steps.Select(Read))
        {
            // More than one of it can be started at a time
            for (var i = 0; i < 10 && IsMet(step) is false; i++)
            {
                var result = Make(step, out var isGiven);
                if (isGiven)
                    yield return AiStep.Wait;
                if (result is not Result.Made)
                    break;
            }
        }

        foreach (var step in Help())
            yield return step;
    }

    #region Steps

    private static (string Id, int Count) Read(string step) => step.Split(' ') is [var id, var count] ? (id, int.Parse(count)) : (step, 1);

    private const string Army = "army";

    private bool IsMet((string Id, int Count) step)
    {
        if (step.Id == Army)
            return knowledge.Own.Where(knowledge.IsFighter).Sum(unit => knowledge.PriceOf(unit.Blueprint.Id) ?? 0) >= step.Count;
        if (AbilityOf(step.Id) is { } ability)
            return ability.Owner.WorkingOn.Any(work => work.Ability.Equals(ability));
        if (step.Id.StartsWith("ability"))
            return true; // used up, or nobody has it yet: whoever will is wanted by another step
        if (Game.Content.Researches.FirstOrDefault(each => each.Id.ToString() == step.Id) is { } research)
            return Game.Research.GetResearchByPlayer(Player.Player).Contains(research.Id)
                   || knowledge.Own.SelectMany(actor => actor.Abilities.OfType<Research>())
                       .Any(each => each.Selection.Any(item => item.Name.Equals(research.Id)) && each.IsStarted(research.Id));
        return knowledge.Own.Count(actor => actor.Blueprint.Id.ToString() == step.Id)
            + _jobs.Values.Count(job => job.Item.ToString() == step.Id) >= step.Count;
    }

    private Instant? AbilityOf(string id) => knowledge.OwnCompleted.SelectMany(actor => actor.Abilities.OfType<Instant>())
        .FirstOrDefault(ability => ability.Blueprint.Id.ToString() == id);

    private Result Make((string Id, int Count) step, out bool isGiven)
    {
        isGiven = false;
        if (step.Id == Army)
            return Train(out isGiven);

        if (AbilityOf(step.Id) is { } ability)
        {
            if (Player.CanUse(ability) is false || CanPay(ability.Blueprint.Cost) is false)
                return Keep(ability.Blueprint.Cost);
            isGiven = give(new AiCommand("instant") { Actor = ability.Owner, Ability = ability }, () => Player.UseInstant(ability));
            return isGiven ? Result.Made : Result.NotNow;
        }

        if (Game.Content.Researches.FirstOrDefault(each => each.Id.ToString() == step.Id) is { } research)
        {
            var at = knowledge.OwnCompleted.Where(IsFree).SelectMany(actor => actor.Abilities.OfType<Research>())
                .FirstOrDefault(each => Player.CanUse(each) && each.Selection.Any(item => item.Name.Equals(research.Id))
                                                            && each.IsSelectable(research.Id));
            if (at is null)
                return Result.NotNow;
            if (CanPay(at.GetCost(research.Id)) is false)
                return Keep(at.GetCost(research.Id));
            isGiven = give(new AiCommand("research") { Actor = at.Owner, Ability = at, Research = research.Id },
                () => Player.Research(at, research.Id));
            return isGiven ? Result.Made : Result.NotNow;
        }

        return Produce(step.Id, out isGiven);
    }

    /// <summary>The unit that does best against what the enemy was seen with, or one nearly as good that can be paid.</summary>
    private Result Train(out bool isGiven)
    {
        isGiven = false;
        var foes = knowledge.Foes.Where(foe => knowledge.IsFighter(foe.Actor)).Select(foe => NameOf(foe.Actor.Blueprint.Id)).ToList();
        // Without anything known about the enemy, the plan's order decides
        var ranked = plan.Army.Select((id, i) => (Id: id, Score: foes.Count == 0
                ? -i * GoodEnough / 2
                : foes.Average(foe => values.GetValueOrDefault((id.Split('-', 2)[1], foe)))))
            .Where(each => MakersOf(each.Id).Any()).OrderByDescending(each => each.Score).ToList();
        var hasNoRoom = false;
        foreach (var (id, score) in ranked)
        {
            // Whoever would do well can be paid but doesn't fit out of the door: then anybody who does
            if (score < ranked[0].Score - GoodEnough && hasNoRoom is false)
                break;
            if (CanPay(CostOf(id)) is false)
                continue;
            var result = Produce(id, out isGiven);
            if (result is Result.Made)
                return result;
            hasNoRoom = true;
        }

        return ranked.Count == 0 || hasNoRoom ? Result.NotNow : Keep(CostOf(ranked[0].Id));
    }

    private static string NameOf(Data.EntityId id) => id.ToString().Split('-', 2)[1];

    #endregion

    #region Making something

    /// <summary>Who could make it now, but for its price: complete, free and not kept from it by missing research.</summary>
    private IEnumerable<(Actor Maker, Build Build, Data.EntityId Item)> MakersOf(string id) => knowledge.OwnCompleted
        .SelectMany(actor => actor.Abilities.OfType<Build>().Select(build => (actor, build)))
        .Where(each => Player.CanUse(each.build) && (each.build.CasterConsumesAction is false || IsFree(each.actor)))
        .SelectMany(each => each.build.Selection.Where(item => item.Name.ToString() == id && each.build.IsSelectable(item.Name))
            .Select(item => (each.actor, each.build, item.Name)));

    private bool IsFree(Actor actor) => actor.WorkingOn.All(IsPastime) && _jobs.ContainsKey(actor.InstanceId) is false;

    /// <summary>Something that costs nothing and goes on by itself until there is something better to do.</summary>
    private static bool IsPastime(WorkingOnAbility work) => work.Ability is Target { Blueprint: { Loops: true, Cost.Count: 0 } };

    /// <summary>It stops what goes on by itself.</summary>
    private void Release(Actor worker)
    {
        foreach (var work in worker.WorkingOn.Where(IsPastime).ToList())
            give(new AiCommand("stop") { Actor = worker, Ability = work.Ability }, () => Player.CancelActivations(work.Ability));
    }

    private IList<Data.Payment> CostOf(string id) => MakersOf(id).Select(each => CostOf(each.Build, each.Item)).FirstOrDefault() ?? [];

    private static IList<Data.Payment> CostOf(Build build, Data.EntityId item) => build.Selection.First(each => each.Name.Equals(item)).Cost;

    private Result Produce(string id, out bool isGiven)
    {
        isGiven = false;
        var makers = MakersOf(id).ToList();
        if (makers.Count == 0)
            return Result.NotNow;

        var (_, build, item) = makers[0];
        if (Probe(item) is Unit worker && knowledge.IsWorker(worker) && IsUnderAttack(makers[0].Maker))
            return Result.NotNow;

        var cost = CostOf(build, item);
        if (makers[0].Maker is Structure)
        {
            if (CanPay(cost) is false)
                return Keep(cost);
            foreach (var each in makers)
                if (Place(each.Maker, each.Build, item,
                        each.Build.WholeMapIsTargeted ? PlacesFor(item, each.Maker, _walk) : PlacesInArea(each.Build, item)))
                {
                    isGiven = true;
                    return Result.Made;
                }

            return Result.NotNow;
        }

        // The worker who is nearest to a place for it goes there
        var way = makers.Select(each => (each.Maker, each.Build, At: PlacesFor(item, each.Maker, _walk).Cast<Vector2Int?>().FirstOrDefault()))
            .Where(each => each.At is not null).Select(each => (each.Maker, each.Build, At: each.At!.Value))
            .OrderBy(each => WayTo(each.Maker, each.At)).Cast<(Actor Maker, Build Build, Vector2Int At)?>().FirstOrDefault();
        if (way is not { } goes)
            return Result.NotNow;
        // Nobody goes to wait there for the money
        if (CanPay(cost, turns: (int)(WayTo(goes.Maker, goes.At) / Math.Max(1, ((Unit)goes.Maker).Movement.MaxAmount))) is false)
            return Keep(cost);

        Release(goes.Maker);
        _jobs[goes.Maker.InstanceId] = new Job(item, goes.At);
        _places.Clear();
        isGiven = BuildWhereSent(goes.Maker);
        if (_jobs.ContainsKey(goes.Maker.InstanceId))
            Reserve(cost);
        return Result.Made;
    }

    /// <summary>More of the enemy's are near than own ones: who comes out there without fighting is lost.</summary>
    private bool IsUnderAttack(Actor maker)
    {
        bool IsNear(Area at) => Side.Gap(at, Side.AreaOf(maker)) <= Danger;
        return knowledge.Foes.Where(foe => IsNear(foe.At)).Sum(foe => knowledge.WorthOf(foe.Actor))
               > knowledge.OwnCompleted.Where(own => IsNear(Side.AreaOf(own))).Sum(knowledge.WorthOf);
    }

    private IEnumerable<AiStep> GoOnWithJobs()
    {
        foreach (var id in _jobs.Keys.ToList())
        {
            if (Game.Entities.GetById(id) is not Actor { Lifecycle.IsBeingDestroyed: false } worker || worker.WorkingOn.Count > 0)
            {
                _jobs.Remove(id);
                continue;
            }

            var job = _jobs[id];
            var build = worker.Abilities.OfType<Build>().First(each => each.Selection.Any(item => item.Name.Equals(job.Item)));
            if (CanStand(job.Item, job.At) is false)
                _jobs.Remove(id);
            else if (BuildWhereSent(worker))
                yield return AiStep.Wait;
            else
                Reserve(CostOf(build, job.Item));
        }
    }

    /// <summary>The worker builds what it was sent for, if it is near enough and that can be paid.</summary>
    private bool BuildWhereSent(Actor worker)
    {
        var job = _jobs[worker.InstanceId];
        var build = worker.Abilities.OfType<Build>().First(each => each.Selection.Any(item => item.Name.Equals(job.Item)));
        if (CanPay(CostOf(build, job.Item)) is false || Place(worker, build, job.Item, [job.At]) is false)
            return false;
        _jobs.Remove(worker.InstanceId);
        return true;
    }

    private bool Place(Actor maker, Build build, Data.EntityId item, IEnumerable<Vector2Int> places)
    {
        var preview = Player.BeginPlacement(build, item);
        if (places.Any(preview.MoveTo) && give(new AiCommand("build") { Actor = maker, Ability = build, Target = preview.Entity },
                () => Player.ConfirmPlacement(preview)))
        {
            _places.Clear();
            return true;
        }

        if (preview.Entity.Lifecycle.State is EntityLifecycleState.InPlacement)
            Player.CancelPlacement(preview);
        return false;
    }

    /// <summary>
    /// Whoever has nothing to do uses an ability of theirs that costs nothing on something of their own, goes where they
    /// can, or helps with what is being built within their reach.
    /// </summary>
    private IEnumerable<AiStep> Help()
    {
        foreach (var worker in knowledge.OwnCompleted.Where(actor => knowledge.IsWorker(actor) && actor.WorkingOn.Count == 0
                                                                     && _jobs.ContainsKey(actor.InstanceId) is false))
            if (IsOfUse(worker) || HelpsToBuild(worker))
                yield return AiStep.Wait;
            else if (_ofUseAt.ContainsKey(worker.InstanceId) is false)
                GoesToHelp(worker);
    }

    private bool HelpsToBuild(Actor worker) => worker.Abilities.OfType<Build>().Where(build => build.Blueprint.CanHelp && Player.CanUse(build))
        .Any(build => NearestFirst(worker, knowledge.Own.Where(entity => entity.Lifecycle.IsCompleted is false
                && (entity.CreationProgress?.Helpers.Count ?? 0) < Hands && build.Selection.Any(item => item.Name.Equals(entity.Blueprint.Id))))
            .Any(entity => give(new AiCommand("help") { Actor = worker, Ability = build, Target = entity }, () => Player.HelpBuild(build, entity))));

    private bool IsOfUse(Actor worker)
    {
        var uses = (from ability in worker.Abilities.OfType<Target>()
            where Player.CanUse(ability) && ability.Blueprint.Cost.Count == 0 && ability is { HasSecondAim: false, TargetsTiles: false }
            from structure in knowledge.OwnCompleted.OfType<Structure>()
            let at = Side.AreaOf(structure)
            where _ofUseAt.ContainsValue(at) is false && ability.ValidateEffectsOn(structure).IsValid
            select (ability, structure, at, way: _walk.Distance(worker.PrimaryPosition, at))).OrderBy(use => use.way).ToList();
        // Not from where it stands in the way: it goes there first
        foreach (var (ability, structure, _, _) in uses.Where(use => IsKeptFree(Side.AreaOf(worker)) is false
                                                                     && Side.Gap(Side.AreaOf(worker), use.at) <= Around))
            if (ability.ValidateActivation(new TargetRequest { Entity = structure, Tile = null }).IsValid
                && give(new AiCommand("ability") { Actor = worker, Ability = ability, Target = structure }, () => Player.UseTarget(ability, null, structure)))
                return true;

        if (uses.Count > 0 && float.IsFinite(uses[0].way))
            _ofUseAt[worker.InstanceId] = uses[0].at;
        return false;
    }

    /// <summary>To the nearest thing being built, or to be built, that hasn't got as many hands as pay off.</summary>
    private void GoesToHelp(Actor worker)
    {
        var item = worker.Abilities.OfType<Build>().Where(build => build.Blueprint.CanHelp).SelectMany(build => build.Selection)
            .Select(each => each.Name).ToHashSet();
        var sites = knowledge.Own.Where(entity => entity.Lifecycle.IsCompleted is false && item.Contains(entity.Blueprint.Id))
            .Select(entity => (At: Side.AreaOf(entity), Hands: entity.CreationProgress?.Helpers.Count ?? 0))
            .Concat(_jobs.Values.Where(job => item.Contains(job.Item)).Select(job => (At: new Area(job.At, Probe(job.Item).Size), Hands: 1)))
            .Where(site => site.Hands + _ofUseAt.Values.Count(at => at.Equals(site.At)) < Hands)
            .Select(site => (site.At, Way: _walk.Distance(worker.PrimaryPosition, site.At))).Where(site => float.IsFinite(site.Way))
            .OrderBy(site => site.Way).ToList();
        if (sites.Count > 0)
            _ofUseAt[worker.InstanceId] = sites[0].At;
    }

    /// <summary>Only what is near enough to try.</summary>
    private static IEnumerable<Actor> NearestFirst(Actor worker, IEnumerable<Actor> actors) => actors
        .Select(actor => (Actor: actor, Gap: Side.Gap(Side.AreaOf(worker), Side.AreaOf(actor)))).Where(each => each.Gap <= Around)
        .OrderBy(each => each.Gap).Select(each => each.Actor);

    #endregion

    #region Money

    private IList<Data.Payment> Stock => Game.Resources.GetCurrentPlayerStockpile(Player.Player);

    private bool CanPay(IList<Data.Payment> cost) => Lacking(cost).Any() is false;

    /// <summary>Whether it can be paid in so many turns, with what is gained until then.</summary>
    private bool CanPay(IList<Data.Payment> cost, int turns)
    {
        var gained = Game.Resources.GetActualPlayerIncome(Player.Player, 1, 1);
        return Game.Resources.GetConsumableResources(cost).All(payment => Amount(Stock, payment) - _kept.GetValueOrDefault(payment.Resource)
            + turns * Amount(gained, payment) >= payment.Amount);

        static int Amount(IList<Data.Payment> from, Data.Payment of) => from.Where(each => each.Resource.Equals(of.Resource)).Sum(each => each.Amount);
    }

    private IEnumerable<Data.Payment> Lacking(IList<Data.Payment> cost) => Game.Resources.GetConsumableResources(cost)
        .Where(payment => Stock.Where(each => each.Resource.Equals(payment.Resource)).Sum(each => each.Amount)
            - _kept.GetValueOrDefault(payment.Resource) < payment.Amount);

    /// <summary>What something waits for isn't spent on anything less important.</summary>
    private Result Keep(IList<Data.Payment> cost)
    {
        SetAside(Lacking(cost).ToList());
        return Result.TooDear;
    }

    /// <summary>The whole price of something decided is set aside until it can be started.</summary>
    private void Reserve(IList<Data.Payment> cost) => SetAside(Game.Resources.GetConsumableResources(cost));

    private void SetAside(IEnumerable<Data.Payment> payments)
    {
        foreach (var payment in payments)
            _kept[payment.Resource] = _kept.GetValueOrDefault(payment.Resource) + payment.Amount;
    }

    #endregion

    #region Places

    /// <summary>The tiles a structure has to stand on, such as a resource it collects (none: any will do).</summary>
    private IReadOnlySet<Data.TileId> TilesNeededBy(Data.EntityId item)
    {
        if (_tilesNeeded.TryGetValue(item, out var known))
            return known;
        var probe = Probe(item);
        return _tilesNeeded[item] = probe.Behaviours.Select(behaviour => behaviour.Blueprint).OfType<Data.Buildable>()
            .SelectMany(buildable => buildable.PlacementValidators).SelectMany(validator => validator.Conditions)
            .OfType<Data.TileCondition>().Where(condition => condition.ConditionFlag.Equals(Data.ConditionFlag.Exists))
            .Select(condition => condition.ConditionedTile).ToHashSet();
    }

    /// <summary>One of it to try places with; it never enters the game.</summary>
    private Entity Probe(Data.EntityId item)
    {
        if (_probes.TryGetValue(item, out var known))
            return known;
        var blueprint = Game.Content.Entities.Units.Cast<Data.Entity>().Concat(Game.Content.Entities.Structures)
            .Single(each => each.Id.Equals(item));
        var probe = _probes[item] = Game.CreateEntity(blueprint, Player.Player, Game.NewEntityId(), []);
        // It isn't there for anybody, and mustn't see anything either
        Game.Entities.Remove(probe);
        return probe;
    }

    private bool CanStand(Data.EntityId item, Vector2Int at) => CanStand(Probe(item), at);

    private bool CanStand(Entity probe, Vector2Int at)
    {
        probe.PrimaryPosition = at;
        var grid = Game.Map!.Grid;
        return probe.DeterminePlacementValidity(grid.GetHighestTiles(probe.OccupyingPositions), null, false, Game.Resources, Game.Research,
            Game.Content, grid.EntitiesOn, Game.Map.CanStandWhereItIs);
    }

    /// <summary>Tiles something of the plan has to stand on, for anything else to leave free.</summary>
    private bool IsPrecious(Vector2Int at) => Game.Map!.Grid.GetTile(at, false) is { } tile && Precious.Contains(tile.Blueprint.Id);

    private HashSet<Data.TileId> Precious => field ??= plan.Steps.Select(step => Read(step).Id).Where(id => id.StartsWith("structure"))
        .SelectMany(id => TilesNeededBy(Game.Content.Entities.Structures.Single(each => each.Id.ToString() == id).Id)).ToHashSet();

    /// <summary>Whether something is still to be built there, or trained.</summary>
    public bool IsKeptFree(Area area) => area.ToList().Any(at => IsPrecious(at) || Trainers.Contains(at));

    /// <summary>Where units come out of the structures that make them, with room for the largest one.</summary>
    private HashSet<Vector2Int> Trainers => knowledge.Own.OfType<Structure>().SelectMany(structure => structure.Abilities.OfType<Build>())
        .Where(build => build.WholeMapIsTargeted is false).SelectMany(build => build.GetTargetPositions()
            .SelectMany(at => new Area(at - Vector2Int.One * (LargestIn(build) - 1), Vector2Int.One * (2 * LargestIn(build) - 1)).ToList())).ToHashSet();

    private int LargestIn(Build build) => build.Selection.Where(item => plan.Army.Contains(item.Name.ToString()))
        .Select(item => Probe(item.Name).Size.X).DefaultIfEmpty(1).Max();

    /// <summary>
    /// Where the plan's structures could stand on tiles they need, one place for each group of them, whether seen or not:
    /// where to look, so that something can be built there.
    /// </summary>
    public IReadOnlyList<Area> FreeSites()
    {
        var map = Game.Map!;
        var sites = new List<Area>();
        foreach (var id in plan.Steps.Select(step => Read(step).Id).Where(id => id.StartsWith("structure")).Distinct())
        {
            var item = Game.Content.Entities.Structures.Single(each => each.Id.ToString() == id).Id;
            if (TilesNeededBy(item).Count == 0)
                continue;
            var probe = Probe(item);
            var places = from x in Enumerable.Range(0, map.Size.X) from y in Enumerable.Range(0, map.Size.Y)
                let place = new Area(new Vector2Int(x, y), probe.Size)
                let precious = PreciousIn(place)
                where precious > 0 && CanStand(probe, place.Start)
                orderby precious
                select place;
            foreach (var place in places)
                if (sites.All(site => Side.Gap(site, place) > 0))
                    sites.Add(place);
        }

        return sites;
    }

    /// <summary>
    /// Where the thing can stand, the best places first: near whoever makes it and near home, and nowhere the enemy was
    /// seen in strength. Something that can stand anywhere keeps off the tiles others need and leaves a way around it.
    /// </summary>
    private List<Vector2Int> PlacesFor(Data.EntityId item, Actor maker, Walk walk)
    {
        if (_places.TryGetValue(item, out var places) is false)
        {
            var (map, probe) = (Game.Map!, Probe(item));
            var structures = knowledge.Own.OfType<Structure>().Select(Side.AreaOf).ToList();
            var needed = TilesNeededBy(item);
            var all = from x in Enumerable.Range(0, map.Size.X) from y in Enumerable.Range(0, map.Size.Y) select new Vector2Int(x, y);
            _places[item] = places = (needed.Count > 0
                ? all.Where(at => new Area(at, probe.Size).ToList()
                    .Any(on => map.Grid.GetTile(on, false) is { } tile && needed.Contains(tile.Blueprint.Id)))
                : all.Where(at => structures.Any(own => Side.Gap(new Area(at, probe.Size), own) <= Around) && HasRoom(new Area(at, probe.Size))))
                .Where(at => CanStand(probe, at) && _jobs.Values.All(job => Side.Gap(new Area(at, probe.Size), new Area(job.At, probe.Size)) > 0)
                             && IsGuarded(at) is false).ToList();
        }

        var size = Probe(item).Size;
        return places.Select(at => (At: at, Way: WayTo(maker, at) + walk.Distance(at, knowledge.Home) / 2 + Spoilt * PreciousIn(new Area(at, size))))
            .Where(each => each.Way < float.PositiveInfinity).OrderBy(each => each.Way).Select(each => each.At).ToList();
    }

    /// <summary>How many tiles something needs are under it: the fewer it takes, the more is left for the next one.</summary>
    private int PreciousIn(Area area) => area.ToList().Count(IsPrecious);

    private float WayTo(Actor maker, Vector2Int at) => maker is Unit
        ? _walk.Distance(maker.PrimaryPosition, new Area(at, Vector2Int.One), maker.Size.X)
        : _walk.Distance(at, Side.AreaOf(maker));

    private bool HasRoom(Area area)
    {
        var around = new Area(area.Start - Vector2Int.One, area.Size + new Vector2Int(2, 2)).ToList();
        return area.ToList().Any(IsPrecious) is false && around.All(at => Game.Map!.Grid.GetTile(at, false) is not { } tile
                                                                         || tile.IsOccupiedBy<Structure>() is false)
               && Trainers.Overlaps(around) is false;
    }

    private bool IsGuarded(Vector2Int at) => knowledge.Foes.Any(foe => knowledge.IsFighter(foe.Actor)
        && Side.Gap(foe.At, new Area(at, Vector2Int.One)) <= Side.ReachOf(foe.Actor) + 1);

    /// <summary>
    /// Everywhere the thing would touch the ability's area, those first that take the least of it: the more of a door stays
    /// free, the more come out of it in a turn.
    /// </summary>
    private IEnumerable<Vector2Int> PlacesInArea(Build build, Data.EntityId item)
    {
        var size = Probe(item).Size;
        var area = build.GetTargetPositions().ToHashSet();
        return area.SelectMany(at => from x in Enumerable.Range(0, size.X) from y in Enumerable.Range(0, size.Y)
            select at - new Vector2Int(x, y)).Distinct().OrderBy(at => new Area(at, size).ToList().Count(area.Contains));
    }

    #endregion
}
