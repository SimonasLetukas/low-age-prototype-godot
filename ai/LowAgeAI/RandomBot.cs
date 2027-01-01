using LowAgeCommon;

namespace LowAgeAI;

/// <summary>
/// <para>
/// Decides at random what a player does, through the game's <see cref="LocalPlayer"/> only: commands a human could
/// issue (their own entities, what they see, their turn). Refused commands are fine (a human tries things too). How
/// likely each choice is comes from its <see cref="BotWeights"/>; its random choices are the player's input, not game
/// rules.
/// </para>
/// <para>
/// A decision is a sequence of steps: after each <see cref="AiStep.Wait"/> the bot expects the commands it issued so
/// far to have been applied by its game before it goes on (its <see cref="AiController"/> waits for that), since what
/// it decides next depends on their outcome.
/// </para>
/// </summary>
public sealed class RandomBot(Game game, Random random, BotWeights? weights = null) : IAiDecisions
{
    private LocalPlayer Player => game.LocalPlayer
                                  ?? throw new InvalidOperationException("A bot needs a game with a perspective.");

    public BotWeights Weights { get; } = weights ?? BotWeights.Default;

    /// <summary>Commands the bot issued that the game accepted, by kind.</summary>
    public Dictionary<string, int> Accepted { get; } = [];

    /// <summary>Commands the game refused, by kind and message (to see what the bot runs into).</summary>
    public Dictionary<string, Dictionary<string, int>> Refused { get; } = [];

    /// <summary>The bot is about to give a command (e.g. to note the state before it).</summary>
    public event Action<AiCommand> Issuing = delegate { };

    /// <summary>The bot gave a command, which the game accepted or refused (with its message).</summary>
    public event Action<AiCommand, ValidationResult> Issued = delegate { };

    /// <summary>
    /// The planning phase: some of the player's actors (complete or not) use one or more planning abilities (build,
    /// research, target, instant), help building, stop building, are put to sleep or are cancelled; then the player ends
    /// the phase.
    /// </summary>
    public IEnumerable<AiStep> PlanPlanningPhase()
    {
        foreach (var actor in OwnActors().Where(_ => Chance(Weights.UseActor)))
        {
            if (actor.Lifecycle.IsCompleted is false)
            {
                foreach (var step in UseAbilities(actor)) // refused: it isn't complete
                    yield return step;
                continue;
            }

            foreach (var build in actor.Abilities.OfType<Build>().Where(build => build.FocusQueue.Any()))
            {
                if (Chance(Weights.StopBuilding))
                {
                    Issue(new AiCommand("stop building") { Actor = actor, Ability = build },
                        () => Player.CancelActivations(build));
                    yield return AiStep.Wait;
                }
            }

            foreach (var step in UseAbilities(actor))
                yield return step;

            if (Player.CanSleep(actor) && Chance(Weights.Sleep))
            {
                Issue(new AiCommand("sleep") { Actor = actor }, () => Player.ChangeSleep(actor));
                yield return AiStep.Wait;
            }
        }

        // Only a candidate (placed this planning phase) can be cancelled by its player: a placed entity being built has
        // no such command
        foreach (var candidate in OwnActors().Where(actor => actor.Lifecycle.IsCandidate))
        {
            if (Chance(Weights.CancelOwnProgress) is false)
                continue;

            Issue(new AiCommand("cancel own") { Actor = candidate, Target = candidate },
                () => Player.CancelCandidate(candidate));
            yield return AiStep.Wait;
        }

        if (Weights.Resign > 0 && Chance(Weights.Resign) && Issue(new AiCommand("resign"), Player.Resign).IsValid)
            yield break;

        Player.EndTurn();
    }

    /// <summary>
    /// The player's actor in action: maybe attacks, maybe uses an action ability, maybe moves (toward an enemy, next to
    /// one, anywhere or not at all), maybe attacks or uses an ability again, then ends its action. An actor that must
    /// attack and has a legal attack first tries to end its action (refused), then attacks as it must (before and after
    /// its move); its action may end on its own once it has nothing left to do.
    /// </summary>
    public IEnumerable<AiStep> Act(Actor actor)
    {
        if (LocalPlayer.MustAttack(actor))
        {
            if (Player.LegalAttacks(actor).Count > 0
                && Issue(new AiCommand("end forced") { Actor = actor }, Player.EndTurn).IsValid)
                yield break;

            foreach (var step in AttackAsItMust(actor))
                yield return step;
        }

        foreach (var step in AttackWhatItCan(actor))
            yield return step;
        if (Chance(Weights.AbilityBeforeMove))
            foreach (var step in UseAbilities(actor))
                yield return step;

        if (actor is Unit unit && unit.ActionEconomy.CanMove && Chance(Weights.Move))
        {
            foreach (var step in Move(unit))
                yield return step;
            foreach (var step in AttackAsItMust(actor))
                yield return step;
            foreach (var step in AttackWhatItCan(actor))
                yield return step;
        }

        if (Exists(actor) && Chance(Weights.AbilityAfterMove))
            foreach (var step in UseAbilities(actor))
                yield return step;

        Player.EndTurn();
    }

    private IEnumerable<AiStep> Move(Unit unit)
    {
        var targets = game.Movement.GetMoveTargets(unit)
            .Where(point => point.Position.Equals(unit.PrimaryPosition) is false)
            .ToList();
        if (targets.Count == 0)
            yield break;

        var nearest = NearestEnemy(unit);
        var nextToEnemy = nearest is null
            ? []
            : targets.Where(point => nearest.OccupyingPositions.Any(position => IsNextTo(point.Position, position)))
                .ToList();
        MultipurposePathfinding.Point target;
        if (Chance(Weights.MoveToward))
        {
            var goal = nearest?.PrimaryPosition ?? EnemyStart();
            target = targets.MinBy(point => Distance(point.Position, goal))!;
        }
        else if (nextToEnemy.Count > 0 && Chance(Weights.MoveNextTo))
            target = Pick(nextToEnemy);
        else
            target = Pick(targets);

        Issue(new AiCommand("move") { Actor = unit, Destination = target }, () => Player.RequestMove(unit, target));
        yield return AiStep.Wait;
    }

    /// <summary>While the actor must attack and has a legal attack, it makes one of them (any team).</summary>
    private IEnumerable<AiStep> AttackAsItMust(Actor actor)
    {
        for (var attack = 0; attack < 10 && Exists(actor) && LocalPlayer.MustAttack(actor); attack++)
        {
            var legal = Player.LegalAttacks(actor);
            if (legal.Count == 0)
                yield break;

            var (target, type) = Pick(legal);
            Issue(new AiCommand("forced attack") { Actor = actor, Target = target, AttackType = type },
                () => Player.RequestAttack(actor, target, type));
            yield return AiStep.Wait;
        }
    }

    private IEnumerable<AiStep> AttackWhatItCan(Actor actor)
    {
        for (var attack = 0; attack < 3 && Exists(actor); attack++)
        {
            if (Chance(Weights.AttackAlly))
            {
                var allies = game.Entities.All.Where(entity => entity.Equals(actor) is false && Player.Owns(entity)
                                                               && entity.Lifecycle.IsCandidate is false).ToList();
                if (allies.Count > 0)
                {
                    var ally = Pick(allies);
                    var allyType = Pick([Data.AttackType.Melee, Data.AttackType.Ranged]);
                    Issue(new AiCommand("attack ally") { Actor = actor, Target = ally, AttackType = allyType },
                        () => Player.RequestAttack(actor, ally, allyType));
                    yield return AiStep.Wait;
                }
            }

            var tileAttacks = new[] { Data.AttackType.Melee, Data.AttackType.Ranged }
                .Where(type => actor.OverrideOf(type) is { TargetsTiles: true, Disabled: false } && actor.CanAttack(type))
                .ToList();
            if (tileAttacks.Count > 0 && Chance(Weights.AttackTile))
            {
                var tileType = Pick(tileAttacks);
                var tiles = actor.GetAttackableTiles(tileType, game.Map!);
                if (tiles.Count > 0)
                {
                    var tile = Pick(tiles);
                    Issue(new AiCommand("attack tile") { Actor = actor, Tile = tile, AttackType = tileType },
                        () => Player.RequestAttack(actor, tile, tileType));
                    yield return AiStep.Wait;
                    continue;
                }
            }

            var options = Enemies()
                .SelectMany(enemy => new[] { Data.AttackType.Melee, Data.AttackType.Ranged }
                    .Select(type => (Enemy: enemy, Type: type)))
                .Where(option => Player.ValidateAttack(actor, option.Enemy, option.Type).IsValid)
                .ToList();
            if (options.Count == 0 || Chance(Weights.Attack) is false)
                yield break;

            var (enemy, type) = Pick(options);
            Issue(new AiCommand("attack") { Actor = actor, Target = enemy, AttackType = type },
                () => Player.RequestAttack(actor, enemy, type));
            yield return AiStep.Wait;
        }
    }

    /// <summary>Tries one ability of the actor, then maybe more (some don't take an action).</summary>
    private IEnumerable<AiStep> UseAbilities(Actor actor)
    {
        for (var used = 0; used < Weights.MaximumAbilities && Exists(actor); used++)
        {
            if (used > 0 && Chance(Weights.AnotherAbility) is false)
                yield break;

            var abilities = actor.Abilities.Where(ability => ability.Disabled is false && Player.CanUse(ability))
                .ToList();
            if (abilities.Count == 0)
                yield break;

            Use(Pick(abilities));
            yield return AiStep.Wait;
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
                {
                    var item = Pick(researchable).Name;
                    Issue(new AiCommand("research") { Actor = research.Owner, Ability = research, Research = item },
                        () => Player.Research(research, item));
                }
                break;
            case Target target:
                UseTarget(target);
                break;
            case Instant instant:
                Issue(new AiCommand("instant") { Actor = instant.Owner, Ability = instant },
                    () => Player.UseInstant(instant));
                break;
            case Toggle toggle when Chance(Weights.SwitchToggle):
                Issue(new AiCommand("toggle") { Actor = toggle.Owner, Ability = toggle },
                    () => Player.UseToggle(toggle));
                break;
            // Passives aren't used
        }
    }

    private void UseTarget(Target target)
    {
        for (var attempt = 0; attempt < 5; attempt++)
        {
            ValidationResult result;
            if (target.HasSecondAim)
            {
                if (UseSecondAim(target) is not { } twice)
                    continue;
                result = twice;
            }
            else if (Chance(Weights.TargetTile))
            {
                var map = game.Map!;
                var inReach = Chance(Weights.TargetTileInReach) ? target.GetTargetPositions().ToList() : [];
                var tile = map.Grid.GetHighestTile(inReach.Count > 0
                    ? Pick(inReach)
                    : new Vector2Int(random.Next(map.Size.X), random.Next(map.Size.Y)));
                if (tile is null)
                    continue;
                result = Issue(new AiCommand("target tile") { Actor = target.Owner, Ability = target, Tile = tile },
                    () => Player.UseTarget(target, tile, null));
            }
            else
            {
                var candidates = game.Entities.All.Where(entity => Player.Sees(entity)
                                                                    && entity.Lifecycle.IsCandidate is false)
                    .ToList();
                if (candidates.Count == 0)
                    continue;
                var entity = Pick(candidates);
                result = Issue(new AiCommand("target") { Actor = target.Owner, Ability = target, Target = entity },
                    () => Player.UseTarget(target, null, entity));
            }

            if (result.IsValid)
                return;
        }
    }

    /// <summary>
    /// Aims at a seen entity, one the ability can be aimed at if there is any, then at a tile around it. None without one.
    /// </summary>
    private ValidationResult? UseSecondAim(Target target)
    {
        var map = game.Map!;
        var seen = game.Entities.All.Where(entity => Player.Sees(entity) && entity.Lifecycle.IsCandidate is false).ToList();
        var valid = seen.Where(entity => target.ValidateFirstAim(entity).IsValid).ToList();
        if (seen.Count == 0)
            return null;

        var entity = Pick(valid.Count > 0 ? valid : seen);
        var around = Chance(Weights.SecondAimInReach) ? target.GetSecondTargetPositions(entity).ToList() : [];
        var tile = map.Grid.GetHighestTile(around.Count > 0
            ? Pick(around)
            : new Vector2Int(random.Next(map.Size.X), random.Next(map.Size.Y)));
        return tile is null
            ? null
            : Issue(new AiCommand("target twice") { Actor = target.Owner, Ability = target, Target = entity, Tile = tile },
                () => Player.UseTarget(target, tile, entity));
    }

    private void UseBuild(Build build)
    {
        var beingBuilt = game.Entities.All
            .Where(entity => Player.Owns(entity) && entity.Lifecycle.State is EntityLifecycleState.Placed
                             && build.Selection.Any(item => item.Name.Equals(entity.Blueprint.Id)))
            .ToList();
        var abandoned = beingBuilt.Where(entity => entity.CreationProgress is { Helpers.Count: 0 }).ToList();
        if (abandoned.Count > 0 && Chance(Weights.HelpWithoutHelpers))
        {
            var entity = Pick(abandoned);
            Issue(new AiCommand("help abandoned") { Actor = build.Owner, Ability = build, Target = entity },
                () => Player.HelpBuild(build, entity));
            return;
        }

        if (beingBuilt.Count > 0 && Chance(Weights.Help))
        {
            var entity = Pick(beingBuilt);
            Issue(new AiCommand("help") { Actor = build.Owner, Ability = build, Target = entity },
                () => Player.HelpBuild(build, entity));
            return;
        }

        var selectable = build.Selection.Where(item => build.IsSelectable(item.Name)).ToList();
        if (selectable.Count == 0)
            return;

        var preview = Player.BeginPlacement(build, Pick(selectable).Name);
        // A build that can go anywhere on the map has no placement area: it is placed where the player sees
        var area = preview.PlacementArea.Count > 0 ? preview.PlacementArea : VisibleGround();
        for (var attempt = 0; attempt < 4; attempt++)
        {
            if (attempt > 0 && Chance(Weights.RetryPlacement) is false)
                break;

            if (Chance(Weights.Rotate))
                preview.Rotate();
            var tiles = area.OrderBy(_ => random.Next()).Take(15).ToList();
            if (tiles.Any(tile => preview.MoveTo(tile.Position)) is false || Chance(Weights.ConfirmPlacement) is false)
                continue;

            var command = new AiCommand(attempt == 0 ? "build" : "build retried")
                { Actor = build.Owner, Ability = build, Target = preview.Entity };
            var result = Issue(command, () => Player.ConfirmPlacement(preview));
            if (result.IsValid)
                return;
        }

        if (preview.Entity.Lifecycle.State is EntityLifecycleState.InPlacement)
            Player.CancelPlacement(preview);
    }

    /// <summary>The ground tiles the player sees, row by row.</summary>
    private IReadOnlyCollection<Tile> VisibleGround()
    {
        var map = game.Map!;
        var tiles = new List<Tile>();
        for (var y = 0; y < map.Size.Y; y++)
        for (var x = 0; x < map.Size.X; x++)
        {
            if (map.Grid.GetTile(new Vector2Int(x, y), false) is { } tile && tile.IsVisibleTo(Player.Player))
                tiles.Add(tile);
        }

        return tiles;
    }

    /// <summary>The player's actors, complete or not (candidates and entities being built too).</summary>
    private IEnumerable<Actor> OwnActors() => game.Entities.All.OfType<Actor>()
        .Where(actor => Player.Owns(actor) && actor.Lifecycle.State is not EntityLifecycleState.InPlacement
                                           && actor.Lifecycle.IsBeingDestroyed is false)
        .ToList();

    /// <summary>
    /// What the player can attack as its enemies: their actors, and what stands for one when aimed at (see
    /// <see cref="Entity.AimedAt"/>, e.g. a cart tethered to its hauler) or in as one (<see cref="Doodad.StandsIn"/>).
    /// </summary>
    private IList<Entity> Enemies() => game.Entities.All
        .Where(entity => entity.AimedAt is { Vitals: not null } hurt && Player.Owns(hurt) is false && Player.Sees(entity)
                         && entity.Lifecycle.IsCandidate is false && entity.Lifecycle.IsBeingDestroyed is false)
        .ToList();

    private Entity? NearestEnemy(Unit unit) => Enemies().MinBy(enemy => Distance(enemy.PrimaryPosition,
        unit.PrimaryPosition));

    private bool Exists(Actor actor) => actor.Lifecycle.IsBeingDestroyed is false
                                        && game.Entities.GetById(actor.InstanceId) is not null;

    /// <summary>Where the enemy started, as far as a player can tell: the mirror of the player's own start area.</summary>
    private Vector2Int EnemyStart()
    {
        var map = game.Map!;
        if (map.StartingAreas.TryGetValue(Player.Player.StableId, out var own) is false)
            return new Vector2Int(map.Size.X / 2, map.Size.Y / 2);

        var centre = own.Start + new Vector2Int(own.Size.X / 2, own.Size.Y / 2);
        return new Vector2Int(map.Size.X - 1 - centre.X, map.Size.Y - 1 - centre.Y);
    }

    private static bool IsNextTo(Vector2Int a, Vector2Int b)
        => a.Equals(b) is false && Math.Abs(a.X - b.X) <= 1 && Math.Abs(a.Y - b.Y) <= 1;

    private static float Distance(Vector2Int a, Vector2Int b)
        => MathF.Sqrt(MathF.Pow(a.X - b.X, 2) + MathF.Pow(a.Y - b.Y, 2));

    private bool Chance(double probability) => random.NextDouble() < probability;

    private T Pick<T>(IList<T> items) => items[random.Next(items.Count)];

    /// <summary>Gives the command (telling who listens before and after) and counts its result.</summary>
    private ValidationResult Issue(AiCommand command, Func<ValidationResult> give)
    {
        Issuing(command);
        var result = give();
        Issued(command, result);
        Count(result, command.Kind);
        return result;
    }

    private void Count(ValidationResult result, string kind)
    {
        if (result.IsValid)
        {
            Accepted[kind] = Accepted.GetValueOrDefault(kind) + 1;
            return;
        }

        var messages = Refused.TryGetValue(kind, out var existing) ? existing : Refused[kind] = [];
        messages[result.Message] = messages.GetValueOrDefault(result.Message) + 1;
    }
}
