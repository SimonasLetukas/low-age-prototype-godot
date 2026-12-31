namespace LowAgeBalance;

/// <summary>
/// What a player knows: everything of their own, and of the enemy what they saw, where it was then. Units are forgotten
/// after some turns, structures aren't.
/// </summary>
public sealed class Knowledge(Peer me, IReadOnlyDictionary<string, int> prices)
{
    /// <summary>Someone of the enemy's.</summary>
    /// <param name="At">Where they were seen last.</param>
    public sealed record Seen(Actor Actor, Area At, int Turn);

    private const int TurnsRemembered = 6;

    private readonly Dictionary<Guid, Seen> _seen = [];
    private float? _priceOfWeight;

    public Game Game => me.Game;
    public LocalPlayer Player => me.LocalPlayer;
    public Peer Peer => me;
    public int Turn => Game.Turns.CurrentTurn;

    /// <summary>The own actors, also those planned or being made.</summary>
    public List<Actor> Own => Game.Entities.All.OfType<Actor>().Where(actor => actor.Player.Equals(Player.Player)
        && actor.Lifecycle.IsBeingDestroyed is false && actor.Lifecycle.State is not EntityLifecycleState.InPlacement).ToList();

    public List<Actor> OwnCompleted => Own.Where(actor => actor.Lifecycle.IsCompleted).ToList();

    public List<Seen> Foes => _seen.Values.ToList();

    /// <summary>What is seen now is remembered; what isn't where it was seen, or was too long ago, is forgotten.</summary>
    public void Look()
    {
        foreach (var foe in Game.Entities.All.OfType<Actor>().Where(actor => actor.Lifecycle.IsOnEveryPeer
                     && actor.Lifecycle.IsBeingDestroyed is false && actor.Player.Team.IsEnemyTo(Player.Player.Team) && Player.Sees(actor)))
            _seen[foe.InstanceId] = new Seen(foe, Side.AreaOf(foe), Turn);

        foreach (var (id, seen) in _seen.ToList())
        {
            var isLate = seen.Actor is Unit && (Turn - seen.Turn > TurnsRemembered || seen.Turn < Turn && SeesAllOf(seen.At));
            if (isLate || Game.Entities.GetById(id) is null)
                _seen.Remove(id);
        }
    }

    private bool SeesAllOf(Area area) => area.ToList().All(at => Game.Map!.Grid.GetTile(at, false)?.IsVisibleTo(Player.Player) is true);

    /// <summary>Someone who makes things instead of fighting.</summary>
    public static bool IsWorker(Actor actor) => actor is Unit && actor.Abilities.OfType<Build>().Any();

    public static bool IsFighter(Actor actor) => actor is Unit && IsWorker(actor) is false;

    /// <summary>
    /// What a fighter counts in Scraps, less when hurt; nothing for anyone else. One that nobody can buy counts as others
    /// of its weight (<see cref="Side.WeightOf"/>) cost.
    /// </summary>
    public float WorthOf(Actor actor)
    {
        if (IsFighter(actor) is false)
            return 0;
        var price = PriceOf(actor.Blueprint.Id) ?? Side.WeightOf(actor) * (_priceOfWeight ??= PriceOfWeight());
        return price * Side.VitalsOf(actor) / Math.Max(1, Side.MostVitalsOf(actor));
    }

    public float? PriceOf(Data.EntityId unit) => prices.TryGetValue(unit.ToString().Split('-', 2)[1], out var price) ? price : null;

    private float PriceOfWeight()
    {
        var priced = Game.Entities.All.OfType<Unit>().Where(unit => IsFighter(unit) && PriceOf(unit.Blueprint.Id) is not null).ToList();
        return priced.Count == 0 ? 1 : priced.Average(unit => PriceOf(unit.Blueprint.Id)!.Value / Side.WeightOf(unit));
    }

    /// <summary>The own structure everything started from: the first that can still make something.</summary>
    public Area Home => Side.AreaOf(Own.OfType<Structure>().FirstOrDefault(each => each.Abilities.OfType<Build>().Any()) ?? Own[0]);

    /// <summary>Where the enemy started, as far as a player can tell: across from the own start.</summary>
    public Area EnemyStart
    {
        get
        {
            var (map, home) = (Game.Map!, Home);
            var own = map.StartingAreas.TryGetValue(Player.Player.StableId, out var area) ? area : home;
            return new Area(map.Size.X - own.Start.X - own.Size.X, map.Size.Y - own.Start.Y - own.Size.Y, own.Size.X, own.Size.Y);
        }
    }
}
