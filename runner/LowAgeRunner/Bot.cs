using LowAgeCommon;

namespace LowAgeRunner;

/// <summary>
/// Plays one peer's player at random, through the peer's <see cref="LocalPlayer"/> only: commands a human could issue
/// (their own entities, what they see, their turn). Refused commands are fine (a human tries things too); what it
/// looks for is exceptions and peers drifting apart. Its random choices are the player's input, not game rules.
/// </summary>
public sealed class Bot(Session session, Peer peer, Random random)
{
    private LocalPlayer Player => peer.LocalPlayer;
    private Game Game => peer.Game;

    /// <summary>Commands the bot issued that the game accepted, by kind.</summary>
    public Dictionary<string, int> Accepted { get; } = [];

    /// <summary>
    /// The planning phase: some of the player's actors use a planning ability (build, research, target, instant) or
    /// help building; then the player ends the phase.
    /// </summary>
    public void PlanPlanningPhase()
    {
        foreach (var actor in OwnActors().Where(_ => random.NextDouble() < 0.6))
        {
            var abilities = actor.Abilities.Where(ability => ability.Disabled is false && Player.CanUse(ability))
                .ToList();
            if (abilities.Count == 0)
                continue;

            Use(abilities[random.Next(abilities.Count)]);
            session.Run();
        }

        Player.EndTurn();
    }

    /// <summary>
    /// The player's actor in action: attacks what it can, moves (toward the nearest enemy it sees, otherwise toward
    /// where the enemy started: the map's mirror of its own start, like a player knows the map; or at random), sometimes
    /// uses an action ability, then ends its action.
    /// </summary>
    public void Act(Actor actor)
    {
        AttackWhatItCan(actor);

        if (actor is Unit unit && unit.ActionEconomy.CanMove)
        {
            var targets = Game.Movement.GetMoveTargets(unit)
                .Where(point => point.Position.Equals(unit.PrimaryPosition) is false)
                .ToList();
            if (targets.Count > 0)
            {
                var goal = NearestEnemy(unit)?.PrimaryPosition ?? EnemyStart();
                var target = random.NextDouble() < 0.8
                    ? targets.MinBy(point => Distance(point.Position, goal))!
                    : targets[random.Next(targets.Count)];
                Count(Player.RequestMove(unit, target), "move");
                session.Run();
            }

            AttackWhatItCan(actor);
        }

        if (random.NextDouble() < 0.5)
        {
            var abilities = actor.Abilities.Where(ability => ability.Disabled is false && Player.CanUse(ability))
                .ToList();
            if (abilities.Count > 0)
            {
                Use(abilities[random.Next(abilities.Count)]);
                session.Run();
            }
        }

        Player.EndTurn();
    }

    private void AttackWhatItCan(Actor actor)
    {
        for (var attack = 0; attack < 3; attack++)
        {
            var options = Enemies()
                .SelectMany(enemy => new[] { Data.AttackType.Melee, Data.AttackType.Ranged }
                    .Select(type => (Enemy: enemy, Type: type)))
                .Where(option => Player.ValidateAttack(actor, option.Enemy, option.Type).IsValid)
                .ToList();
            if (options.Count == 0)
                return;

            var (enemy, type) = options[random.Next(options.Count)];
            Count(Player.RequestAttack(actor, enemy, type), "attack");
            session.Run();
            if (actor.Lifecycle.IsBeingDestroyed || Game.Entities.GetById(actor.InstanceId) is null)
                return;
        }
    }

    private void Use(Ability ability)
    {
        switch (ability)
        {
            case Build build:
                UseBuild(build);
                break;
            case Research research:
                var researchable = research.Selection.Where(item => research.IsSelectable(item.Name)).ToList();
                if (researchable.Count > 0)
                    Count(Player.Research(research, researchable[random.Next(researchable.Count)].Name), "research");
                break;
            case Target target:
                var candidates = Game.Entities.All.Where(entity => Player.Sees(entity)
                                                                    && entity.Lifecycle.IsCandidate is false)
                    .ToList();
                for (var attempt = 0; attempt < 5 && candidates.Count > 0; attempt++)
                {
                    var result = Player.UseTarget(target, null, candidates[random.Next(candidates.Count)]);
                    Count(result, "target");
                    if (result.IsValid)
                        break;
                }

                break;
            case Instant instant:
                Count(Player.UseInstant(instant), "instant");
                break;
            // Passives aren't used; toggles aren't implemented by the core yet (their rules throw)
        }
    }

    private void UseBuild(Build build)
    {
        // Help building something of the player's that is being built, sometimes
        var beingBuilt = Game.Entities.All
            .Where(entity => Player.Owns(entity) && entity.Lifecycle.State is EntityLifecycleState.Placed
                             && build.Selection.Any(item => item.Name.Equals(entity.Blueprint.Id)))
            .ToList();
        if (beingBuilt.Count > 0 && random.NextDouble() < 0.3)
        {
            Count(Player.HelpBuild(build, beingBuilt[random.Next(beingBuilt.Count)]), "help");
            return;
        }

        var selectable = build.Selection.Where(item => build.IsSelectable(item.Name)).ToList();
        if (selectable.Count == 0)
            return;

        var preview = Player.BeginPlacement(build, selectable[random.Next(selectable.Count)].Name);
        var tiles = preview.PlacementArea.OrderBy(_ => random.Next()).Take(15).ToList();
        if (tiles.Any(tile => preview.MoveTo(tile.Position)) && random.NextDouble() < 0.9)
        {
            if (random.NextDouble() < 0.5)
                preview.Rotate();
            if (preview.DetermineValidity())
            {
                var result = Player.ConfirmPlacement(preview);
                Count(result, "build");
                if (result.IsValid)
                    return;
            }
        }

        if (preview.Entity.Lifecycle.State is EntityLifecycleState.InPlacement)
            Player.CancelPlacement(preview);
    }

    private IEnumerable<Actor> OwnActors() => Game.Entities.All.OfType<Actor>()
        .Where(actor => Player.Owns(actor) && actor.Lifecycle.IsCompleted && actor.Lifecycle.IsBeingDestroyed is false)
        .ToList();

    private IList<Entity> Enemies() => Game.Entities.All
        .Where(entity => Player.Owns(entity) is false && Player.Sees(entity)
                         && entity.Lifecycle.IsCandidate is false && entity.Lifecycle.IsBeingDestroyed is false)
        .ToList();

    private Entity? NearestEnemy(Unit unit) => Enemies().MinBy(enemy => Distance(enemy.PrimaryPosition,
        unit.PrimaryPosition));

    /// <summary>Where the enemy started, as far as a player can tell: the mirror of the player's own start area.</summary>
    private Vector2Int EnemyStart()
    {
        var map = Game.Map!;
        if (map.StartingAreas.TryGetValue(peer.Player.StableId, out var own) is false)
            return new Vector2Int(map.Size.X / 2, map.Size.Y / 2);

        var centre = own.Start + new Vector2Int(own.Size.X / 2, own.Size.Y / 2);
        return new Vector2Int(map.Size.X - 1 - centre.X, map.Size.Y - 1 - centre.Y);
    }

    private static float Distance(Vector2Int a, Vector2Int b)
        => MathF.Sqrt(MathF.Pow(a.X - b.X, 2) + MathF.Pow(a.Y - b.Y, 2));

    private void Count(ValidationResult result, string kind)
    {
        if (result.IsValid)
            Accepted[kind] = Accepted.GetValueOrDefault(kind) + 1;
    }
}

/// <summary>A game played by bots, one per peer, until it is over or a number of turns was played.</summary>
public sealed class BotGame
{
    public Session Session { get; }
    public IReadOnlyList<Bot> Bots { get; }

    public BotGame(Session session, int seed)
    {
        Session = session;
        Bots = session.Peers.Select(peer => new Bot(session, peer, new Random(seed * 31 + peer.Player.StableId)))
            .ToList();
    }

    /// <summary>
    /// Plays until the game is over or <paramref name="maximumTurns"/> turns were played; it stops right when an
    /// action phase starts (a sync point), so its peers can be compared with a replay of its save.
    /// </summary>
    /// <returns>The last turn played.</returns>
    public int Play(int maximumTurns)
    {
        var game = Session.Peers[0].Game;
        for (var steps = 0; steps < maximumTurns * 200; steps++)
        {
            if (game.Defeat.IsGameOver)
                return game.Turns.CurrentTurn;

            if (game.Turns.CurrentPhase.Equals(Data.TurnPhase.Planning))
            {
                foreach (var (peer, bot) in Session.Peers.Zip(Bots))
                    if (peer.Game.Defeat.IsGameOver is false)
                        bot.PlanPlanningPhase();
                Session.Run();
                if (game.Turns.CurrentTurn >= maximumTurns)
                    return game.Turns.CurrentTurn;
                continue;
            }

            if (game.Turns.ActorInAction is not { } actor)
            {
                Session.Run();
                continue;
            }

            var owner = Session.Peers.Select((peer, index) => (peer, index))
                .First(pair => pair.peer.Player.Equals(actor.Player));
            var ownActor = owner.peer.Game.Entities.GetById(actor.InstanceId) as Actor;
            if (ownActor is null)
                owner.peer.LocalPlayer.EndTurn();
            else
                Bots[owner.index].Act(ownActor);
            Session.Run();
        }

        throw new InvalidOperationException("The bot game made no progress.");
    }
}
