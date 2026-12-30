namespace LowAgeBalance;

/// <summary>How thoroughly a <see cref="TryingFighter"/> tries things out.</summary>
public sealed record Thoroughness
{
    /// <summary>How many turns are played on after an order.</summary>
    public int Turns { get; init => field = AtLeastOne(value); } = 4;

    /// <summary>
    /// How often each order is tried at first; the best third is tried again until it was tried twice as often, and so on.
    /// </summary>
    public int Tries { get; init => field = AtLeastOne(value); } = 3;

    /// <summary>See <see cref="Options"/>.</summary>
    public int Places { get; init => field = AtLeastOne(value); } = 6;

    private static int AtLeastOne(int value) => value >= 1
        ? value
        : throw new ArgumentOutOfRangeException(nameof(value), value, "Without any the fighter would try nothing.");
}

/// <summary>What a <see cref="TryingFighter"/> chose, and how good it was.</summary>
/// <param name="Gain">
/// How much better it ended than the best order without the ability it uses (none: than doing nothing): 1 is as much as
/// a side has left on average.
/// </param>
public sealed record Choice(int Turn, Actor Actor, Order Order, float Value, float Gain, int Orders);

/// <summary>
/// A fighter that is told nothing about what is good: it lists what the rules allow (<see cref="Options"/>), tries each
/// in copies of the game in which <see cref="SimpleFighter"/>s play both sides on for some turns, and does what ended
/// best. What a simple fighter would do is always among the orders. The copies roll other dice than the game will.
/// </summary>
public sealed class TryingFighter(Random random, Thoroughness thoroughness) : IFighter
{
    private static readonly Manner[] Manners = [Manner.Careful, Manner.Evasive, Manner.Charging];

    /// <summary>How both sides go on in one try after the other.</summary>
    private static readonly (Manner Own, Manner Enemy)[] Ways =
    [
        (Manner.Careful, Manner.Charging), (Manner.Charging, Manner.Careful), (Manner.Evasive, Manner.Charging),
        (Manner.Careful, Manner.Careful), (Manner.Charging, Manner.Charging), (Manner.Evasive, Manner.Careful)
    ];

    private readonly Options _options = new(random, thoroughness.Places);

    /// <summary>It has decided what to do.</summary>
    public event Action<Choice> Chosen = delegate { };

    public void Plan(Session session, Peer me)
    {
        foreach (var actor in new Side(me).Friends.Where(friend => friend.Lifecycle.IsCompleted
                                                                   && friend.Player.Equals(me.Player)).ToList())
        {
            var orders = _options.InPlanning(me, actor);
            if (orders.Count == 0)
                continue;

            var best = Best(session, me, actor, [Order.Nothing, ..orders]);
            best.Order.Give(session, me, actor.InstanceId);
        }
    }

    public void Act(Session session, Peer me, Actor actor)
    {
        // Its first move or strike, then once more from where that led (e.g. it moved and may still strike)
        for (var i = 0; i < 2 && Fighting.IsInAction(me, actor.InstanceId); i++)
        {
            var simple = Manners.Select(manner => new SimpleFighter(new Random(random.Next()), manner).Decide(me, actor)).ToList();
            if (IsNearTheFight(me, actor) is false)
            {
                simple[^1].Give(session, me, actor.InstanceId);
                return;
            }

            var orders = simple.Concat(_options.InAction(me, actor)).Append(Order.Nothing)
                .DistinctBy(order => string.Join("|", order.Steps)).ToList();
            var best = Best(session, me, actor, orders);
            if (best.Order.Steps.Count == 0 || best.Order.Give(session, me, actor.InstanceId) is false)
                return;
        }
    }

    /// <summary>
    /// Whether it and some foe could come to blows within their next actions; farther away it only comes closer, as a
    /// charging fighter does.
    /// </summary>
    private static bool IsNearTheFight(Peer me, Actor actor) => new Side(me) is var side
                                                                && side.Foes.Any(foe =>
                                                                    Side.Gap(Side.AreaOf(actor), Side.AreaOf(foe))
                                                                    <= Side.ReachOf(actor) + Side.ReachOf(foe) + 2);

    private sealed class Tried(Order order)
    {
        public Order Order { get; } = order;
        public Dictionary<Manner, List<float>> Values { get; } = Manners.ToDictionary(manner => manner, _ => new List<float>());

        /// <summary>
        /// As good as with the best of the own ways to go on, each against both ways of the enemy; not at all when it
        /// turned out to be impossible.
        /// </summary>
        public float Value => IsPossible
            ? Values.Values.Where(values => values.Count > 0).Select(values => values.Average()).DefaultIfEmpty(0).Max()
            : float.NegativeInfinity;

        public bool IsPossible { get; set; } = true;
        public int Count { get; set; }
    }

    private Choice Best(Session session, Peer me, Actor actor, IReadOnlyList<Order> orders)
    {
        var tried = orders.Select(order => new Tried(order)).ToList();
        if (tried.Count > 1)
        {
            // The same dice for every order, so they are compared and not the luck
            var now = Strengths.Of(me);
            var dice = Enumerable.Range(0, 64).Select(_ => random.Next()).ToArray();
            var field = tried;
            for (var tries = thoroughness.Tries; ; tries *= 2)
            {
                foreach (var each in field)
                    for (; each.IsPossible && each.Count < tries; each.Count++)
                        Try(session, me, actor, each, each.Count, dice[each.Count / Ways.Length % dice.Length], now);

                if (field.Count <= 3 || tries >= 2 * thoroughness.Tries)
                    break;
                field = field.OrderByDescending(each => each.Value).Take(Math.Max(3, field.Count / 3)).ToList();
            }
        }

        // Only orders tried as often are compared; of equals the first, which is what a simple fighter would do
        var most = tried.Max(each => each.Count);
        var best = tried.Where(each => each.Count == most && each.IsPossible).MaxBy(each => each.Value) ?? new Tried(Order.Nothing);
        var without = tried.Where(each => each.IsPossible && (best.Order.Ability is { } ability
            ? ability.Equals(each.Order.Ability) is false
            : each.Order.Steps.Count == 0)).Select(each => each.Value).DefaultIfEmpty(best.Value).Max();
        var choice = new Choice(session.Peers[0].Game.Turns.CurrentTurn, actor, best.Order, best.Value,
            best.Value - without, orders.Count);
        Chosen(choice);
        return choice;
    }

    /// <summary>Tries the order once in a copy of the game.</summary>
    private void Try(Session session, Peer me, Actor actor, Tried tried, int number, int dice,
        Strengths now)
    {
        var copy = session.Copy();
        copy.ComparesPeers = false;
        foreach (var peer in copy.Peers)
            peer.Game.Random.Set(dice);

        var index = session.Peers.ToList().IndexOf(me);
        var self = copy.Peers[index];
        if (tried.Order.Give(copy, self, actor.InstanceId) is false && tried.Order.Steps.Count > 0
                                                                    && self.Game.Entities.GetById(actor.InstanceId) is not null)
        {
            tried.IsPossible = false;
            return;
        }

        var (mine, theirs) = Ways[number % Ways.Length];
        var fighters = copy.Peers.Select((peer, i) => (IFighter)new SimpleFighter(new Random(dice + i),
            peer.Player.Team.IsAllyTo(me.Player.Team) ? mine : theirs)).ToList();
        if (Fighting.IsInAction(self, actor.InstanceId))
            Fighting.FinishAction(copy, fighters, self.Game.Turns.ActorInAction!,
                acts: tried.Order.Steps is [.., Order.MoveTo]); // a move may be followed by a strike
        Fighting.PlayOn(copy, fighters, self.Game.Turns.CurrentTurn + thoroughness.Turns);
        tried.Values[mine].Add(Strengths.Of(self).Since(now));
    }

    /// <summary>
    /// What is left of both sides, each entity counting half by its vitals and half by being there
    /// (<see cref="Side.WeightOf"/>).
    /// </summary>
    private readonly record struct Strengths(float Own, float Enemy)
    {
        public static Strengths Of(Peer peer) => new Side(peer) is var side
            ? new Strengths(side.Friends.Sum(Left), side.Foes.Sum(Left))
            : default;

        private static float Left(Actor actor)
        {
            var maximum = Math.Max(1, (actor.Stats.Health?.MaxAmount ?? 0) + (actor.Stats.Shields?.MaxAmount ?? 0));
            return Side.WeightOf(actor) * (0.5f + 0.5f * Side.VitalsOf(actor) / maximum);
        }

        /// <summary>
        /// What the enemy lost since then minus what the own side did, in the same measure, so that one weak unit for three
        /// strong ones is a good trade even if it was the last one. 1 is as much as a side had on average.
        /// </summary>
        public float Since(Strengths then)
            => (then.Enemy - Enemy - (then.Own - Own)) / Math.Max(1, (then.Own + then.Enemy) / 2);
    }
}
