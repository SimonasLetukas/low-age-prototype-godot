using LowAgeAI;
using Payment = LowAgeData.Payment;

namespace LowAgeRunner;

/// <summary>
/// <para>
/// The contracts of the commands the bots give (each bot reports them, <see cref="RandomBot.Issuing"/> and
/// <see cref="RandomBot.Issued"/>): a command the game accepts takes effect on every peer, and a refused one says why.
/// Checked once the session settled after the command (<see cref="Verify"/>), or when the event that decides it is
/// applied:
/// </para>
/// <list type="bullet">
/// <item>a move ends on its target on every peer, with the path's cost spent, and goes through an enemy unit only when
/// its unit passes units (<see cref="Unit.Passage"/>);</item>
/// <item>an attack lands on every peer (its target takes damage from it, possibly intercepted; not when its attacker
/// was destroyed before it applied, e.g. by its own on-hit effects, see <see cref="Combat.Apply"/>) and uses the attacker's
/// attack action (all of them when that left too little ammunition for another), a forced attack (an actor that must
/// attack) on any team's unit too, and uses the attacker's ammunition for its type on every peer; everyone its preview
/// (<see cref="Vitals.PreviewAttack"/>) said it would hurt is hurt, those taking a share of it too;</item>
/// <item>an attack an ability stands in for (<see cref="AttackOverride"/>), also one on a tile, is that ability queued on
/// the target or executed, and uses the attack's action;</item>
/// <item>an actor that must attack can't end its action while it has a legal attack ("This unit must attack.");</item>
/// <item>an attack whose on-hit effects tied the target to the attacker in one body (a grasp) brought the two onto the
/// same tiles;</item>
/// <item>an actor that isn't complete (being placed, built or trained) uses no ability, refused for that reason
/// (<see cref="AbilityValidator.ActorIsCompleted"/>);</item>
/// <item>an ability is queued, then executed or requeued, never dropped without a reason (its owner, the entity it
/// builds or targets gone, its player cancelling it, or the ability replaced before the activation was sent);</item>
/// <item>an ability whose cost takes several turns pays its consumable part once: queued again for the next turn, it
/// reserves none (a looping one, starting anew, does);</item>
/// <item>an executed ability that creates an entity (a doodad, a unit) puts it on its tile on every peer, unless its
/// effects no longer validated when it executed (its tile taken by then: nothing is created) or never came to run (its
/// user died at its planned action's start); one destroyed right where it appeared (onto a flame) is fine;</item>
/// <item>an executed target ability does to each actor, on every peer, the damage its preview said right before
/// (<see cref="Target.PreviewDamage"/>), destroying those it said it would; one during which something dies isn't
/// compared (the preview doesn't show what a death sets off);</item>
/// <item>a placement becomes a candidate where it stood, then is placed there on every peer when the planning phase
/// ends (it may be destroyed right there, e.g. by a doodad hurting what is placed onto it), or cancelled for a
/// conflict;</item>
/// <item>cancelling a candidate refunds what placing it paid and the builder's action; stopping a build empties the
/// ability's queue and gives the action back;</item>
/// <item>an executed switch of a toggle leaves it in that mode on every peer (unless it was skipped, e.g. silenced
/// on its way, see <see cref="Ability.StillStands"/>, or its effects no longer validated when it executed);</item>
/// <item>a resignation is a loss of its player on every peer.</item>
/// </list>
/// See docs/claude/testing.md, bot games.
/// </summary>
public sealed class CommandContracts
{
    /// <summary>A broken contract, found on a peer's game (none: about the session).</summary>
    public event Action<Peer?, BotFinding> Found = delegate { };

    /// <summary>How often each contract was checked (to see what the bots exercised).</summary>
    public Dictionary<string, int> Checked { get; } = [];

    private readonly Session _session;
    private readonly List<Pending> _pending = [];
    private readonly Dictionary<Peer, List<(Guid Target, Guid Source)>> _damage = [];
    private readonly Dictionary<Peer, List<(Guid Unit, float Spent)>> _moves = [];
    private readonly Dictionary<Guid, Candidate> _candidates = [];
    private readonly HashSet<Guid> _cancelledCandidates = [];
    private readonly Dictionary<Peer, Dictionary<IActiveAbilityFocus, TrackedFocus>> _foci = [];

    /// <summary>
    /// Each peer's damage preview of the execution it is applying, every actor's vitals before it, and the entities
    /// destroyed during it.
    /// </summary>
    private readonly Dictionary<Peer, Previewed> _previews = [];

    private sealed record Previewed(Guid Execution, Dictionary<Guid, (int Damage, bool IsLethal)> Preview,
        Dictionary<Guid, int> Vitals, HashSet<Guid> Destroyed);

    /// <summary>
    /// Counted for each target ability's execution during which something was destroyed: not compared with its preview,
    /// which doesn't show what a death sets off (see <see cref="CheckDamageAsPreviewed"/>).
    /// </summary>
    public const string NotComparedForDeaths = "executed target abilities with a death, not compared with their preview";

    /// <summary>
    /// Entities each peer placed and then saw destroyed, with where they were placed (e.g. placed onto a doodad that
    /// hurts what comes onto it).
    /// </summary>
    private readonly Dictionary<Peer, Dictionary<Guid, LowAgeCommon.Vector2Int>> _placedThenDestroyed = [];

    /// <summary>The event each peer is applying.</summary>
    private readonly Dictionary<Peer, IGameEvent> _applying = [];

    /// <summary>
    /// The attacks each peer applied after their attacker was destroyed (e.g. by its own on-hit effects): they do nothing.
    /// </summary>
    private readonly Dictionary<Peer, HashSet<Guid>> _attackerGone = [];

    /// <summary>The contract counted for each attack whose attacker was destroyed before it applied.</summary>
    public const string AttackerGoneFirst = "attacks whose attacker was destroyed before they applied do nothing";

    /// <summary>The contract counted for each target ability's execution whose damage was previewed.</summary>
    public const string DamageAsPreviewed = "executed target abilities do the damage previewed";

    /// <summary>How much of the session's log was searched for executions.</summary>
    private int _executionsChecked;

    /// <summary>
    /// What the commanding peer looked like right before the command (commands are given one at a time).
    /// </summary>
    private Before? _before;

    private sealed record Before(int LogIndex, Dictionary<Peer, int> DamageIndex, Dictionary<Peer, int> MoveIndex,
        IList<Payment> Stockpile,
        float Movement, int AttackActions, IList<Guid> Building, (Guid Id, int PointId)? Dragged, Entity? AimedAt,
        Entity? EnemyPassed, IList<int> Ammunition, IList<Entity> Previewed);

    /// <summary>The contract counted for everyone beside its target an attack's preview said it would hurt.</summary>
    public const string OthersHurt = "attacks hurt the others their preview names (shares, tethers, splash)";

    /// <summary>The contract counted for each accepted move going through an enemy unit.</summary>
    public const string MovesThroughEnemyUnits = "moves through enemy units are by units passing units";

    private sealed record Pending(Peer Peer, AiCommand Command, Before Before);

    private sealed record Candidate(Peer Peer, Guid Id, LowAgeCommon.Vector2Int Position, int Turn, Guid Builder,
        IList<Payment> Paid);

    private sealed record TrackedFocus(Actor Owner, Ability Ability, int LogIndex);

    public CommandContracts(Session session, IReadOnlyList<AiController> controllers)
    {
        _session = session;
        _executionsChecked = session.Log.Count;
        foreach (var actor in session.Peers[0].Game.Entities.All.OfType<Actor>())
            actor.AbilityReplaced += (_, _) => Count(AbilitiesModified);
        session.Peers[0].Game.Entities.Added += entity =>
        {
            if (entity is Actor actor)
                actor.AbilityReplaced += (_, _) => Count(AbilitiesModified);
        };
        foreach (var (peer, controller) in session.Peers.Zip(controllers))
        {
            _damage[peer] = [];
            _moves[peer] = [];
            _foci[peer] = new Dictionary<IActiveAbilityFocus, TrackedFocus>(ReferenceEqualityComparer.Instance);
            foreach (var actor in peer.Game.Entities.All.OfType<Actor>())
                actor.Interrupted += interrupted => RecordInterrupted(peer, interrupted);
            peer.Game.Entities.Added += entity =>
            {
                if (entity is Actor actor)
                    actor.Interrupted += interrupted => RecordInterrupted(peer, interrupted);
            };
            controller.Bot.Issuing += command => Issuing(peer, command);
            controller.Bot.Issued += (command, result) => Issued(peer, command, result);
            peer.Game.Entities.RawDamageDone += (target, source, _, _) =>
                _damage[peer].Add((target.InstanceId, source.InstanceId));
            peer.Game.Entities.UnitMoved += (unit, spent, _) => _moves[peer].Add((unit.InstanceId, spent));
            peer.EventApplying += (applying, gameEvent) => _applying[applying] = gameEvent;
            _attackerGone[peer] = [];
            peer.EventApplying += (applying, gameEvent) =>
            {
                if (gameEvent is EntityAttackedEvent attack
                    && applying.Game.Entities.GetById(attack.SourceId) is not Actor { Lifecycle.IsBeingDestroyed: false })
                    _attackerGone[applying].Add(attack.Id);
            };
            _placedThenDestroyed[peer] = [];
            _createdBy[peer] = [];
            peer.Game.Entities.Added += entity =>
            {
                if (_applying.GetValueOrDefault(peer) is AbilityExecutionRequestedEvent creating)
                    _createdBy[peer].Add((creating.Id, entity.InstanceId));
            };
            peer.Game.Entities.EntityDestroyed += (entity, _, _) =>
            {
                if (entity.Lifecycle.State is EntityLifecycleState.Placed or EntityLifecycleState.Completed)
                    _placedThenDestroyed[peer][entity.InstanceId] = entity.PrimaryPosition;
            };
            peer.Game.Entities.EntityDestroyed += (entity, _, _) =>
                _previews.GetValueOrDefault(peer)?.Destroyed.Add(entity.InstanceId);
            peer.Game.AbilityExecution.Executing += (ability, focus) => PreviewDamage(peer, ability, focus);
            peer.Game.AbilityExecution.Executing += (ability, focus) => RecordWhetherItCreates(peer, ability, focus);
            peer.EventApplied += (applying, gameEvent, _) =>
            {
                if (gameEvent is PlanningPhaseEndedResponseEvent ended)
                    CheckPlacements(applying, ended);
                if (gameEvent is AbilityExecutionRequestedEvent execution)
                {
                    CheckToggleSwitched(applying, execution);
                    CheckDamageAsPreviewed(applying, execution);
                    RecordWhatAppeared(applying, execution);
                    CheckCreatedWherePreviewed(applying, execution);
                }
            };
        }
    }

    /// <summary>Checks the contracts of the commands given so far, once the session settled after them.</summary>
    public void Verify()
    {
        foreach (var pending in _pending)
        {
            switch (pending.Command.Kind)
            {
                case "move":
                    CheckMove(pending);
                    break;
                case "attack" or "attack ally" or "forced attack":
                    CheckAttack(pending);
                    break;
                case "attack tile":
                    CheckOverride(pending, pending.Command.Actor!.OverrideOf(pending.Command.AttackType!)!);
                    break;
                case "research" or "instant" or "toggle" or "target" or "target tile" or "target twice" or "help" or "help abandoned"
                    or "build" or "build retried":
                    CheckQueued(pending);
                    break;
                case "resign":
                    CheckResigned(pending);
                    break;
            }
        }

        _pending.Clear();
        CheckCreatedEntities();
        TrackFoci();
    }

    /// <summary>The peer's bot is about to give the command (called by the bots; tests may call it).</summary>
    public void Issuing(Peer peer, AiCommand command)
    {
        var actor = command.Actor;
        _before = new Before(_session.Log.Count, _damage.ToDictionary(pair => pair.Key, pair => pair.Value.Count),
            _moves.ToDictionary(pair => pair.Key, pair => pair.Value.Count),
            peer.Game.Resources.GetCurrentPlayerStockpile(peer.Player).ToList(),
            actor is Unit unit ? unit.Movement.CurrentAmount : 0,
            actor is not null && command.AttackType is { } type ? AttackActions(actor, type) : 0,
            command.Ability is Build build ? Building(build).ToList()
                : command.Kind == "sleep" ? actor!.Abilities.OfType<Build>().SelectMany(Building).ToList()
                : [],
            Dragged(peer, command), command.Target?.AimedAt, EnemyPassed(peer, command),
            actor is not null && command.AttackType is { } attackType
                ? Combat.AmmunitionsFor(actor, attackType).Select(ammunition => ammunition.Amount).ToList()
                : [],
            actor is not null && command.AttackType is { } previewed && command.Target?.AimedAt.Vitals is { } vitals
                ? vitals.PreviewAttack(actor, previewed).Where(entry => entry.Damage > 0).Select(entry => entry.Entity).ToList()
                : []);
    }

    private static IEnumerable<Guid> Building(Build build) => build.FocusQueue.Select(focus => focus.EntityToBuildId);

    /// <summary>An enemy unit on a tile the move command's path goes through (not where it starts or ends), if any.</summary>
    private static Entity? EnemyPassed(Peer peer, AiCommand command)
    {
        if (command is not { Kind: "move", Actor: Unit mover, Destination: { } destination })
            return null;

        var body = peer.Game.Movement.BodyOf(mover).Members;
        var path = peer.Game.Movement.FindPath(mover, destination);
        return peer.Game.Map!.Grid.GetDilated(path.Skip(1).SkipLast(1), mover.Size.X)
            .SelectMany(tile => tile.GetOccupants().Where(occupant => occupant.CountsAsUnit))
            .Where(unit => body.Contains(unit) is false)
            .FirstOrDefault(unit => unit.Player.Team.IsAllyTo(mover.Player.Team) is false);
    }

    /// <summary>What a move command's unit drags along and where the follow puts it, by the path it will take.</summary>
    private static (Guid Id, int PointId)? Dragged(Peer peer, AiCommand command)
    {
        if (command is not { Kind: "move", Actor: Unit mover, Destination: { } destination }
            || peer.Game.Movement.FollowerOf(mover) is not { } follower)
            return null;

        var path = peer.Game.Movement.FindPath(mover, destination);
        return peer.Game.Map!.Pathfinding.GetFollowerPoints(path, mover.Size.X, follower, mover.Climbing,
                peer.Game.Movement.BodyOf(mover).For(mover))
            .LastOrDefault() is { } end
            ? (follower.Id, end.Id)
            : null;
    }

    /// <summary>The contract counted for each ability an actor that isn't complete was told to use.</summary>
    public const string IncompleteActorsRefused = "actors that aren't complete use no ability";

    /// <summary>The peer's bot gave the command (called by the bots; tests may call it).</summary>
    public void Issued(Peer peer, AiCommand command, ValidationResult result)
    {
        var before = _before!;
        _before = null;
        if (command.Kind == "end forced")
        {
            Count("an action that must attack doesn't end while it can");
            if (result.IsValid || result.Message != "This unit must attack.")
                Found(peer, new BotFinding("Command: an action that must attack ended", BotChecks.Describe(command.Actor),
                    $"{command.Actor?.InstanceId}/end forced", result.IsValid
                        ? "its action ended while it had a legal attack"
                        : $"refused for another reason: {result.Message}"));
            return;
        }

        if (command is { Ability: { } used, Actor: { Lifecycle.IsCompleted: false } incomplete })
        {
            Count(IncompleteActorsRefused);
            if (result.IsValid || result.Message != AbilityValidator.ActorIsCompleted.NotCompleted(incomplete).Message)
                Found(peer, new BotFinding("Command: an actor that isn't complete used an ability",
                    BotChecks.Describe(incomplete), $"{incomplete.InstanceId}/{used.Blueprint.Id}/incomplete",
                    $"{command.Kind} with {used.Blueprint.Id} was " +
                    (result.IsValid ? "accepted" : $"refused for another reason: {result.Message}")));
        }

        if (result.IsValid is false)
        {
            Count("refusals have a message");
            if (string.IsNullOrWhiteSpace(result.Message))
                Found(peer, new BotFinding("Command: a refusal without a message", $"{command.Kind} command",
                    $"refusal/{command.Kind}", $"the game refused a {command.Kind} command without saying why"));
            return;
        }

        if (command is { Target: Doodad { AimedAt: not Actor, StandsIn: false }, Kind: "attack" or "attack ally"
                or "forced attack" or "target" or "target twice" })
            Found(peer, new BotFinding("Command: a doodad was targeted", BotChecks.Describe(command.Target!),
                $"{command.Target!.InstanceId}/targeted", $"the {command.Kind} command on it was accepted"));

        if (command is { Kind: "move", Actor: Unit mover } && before.EnemyPassed is { } passed)
        {
            Count(MovesThroughEnemyUnits);
            if (mover.Passage.IsNone)
                Found(peer, new BotFinding("Command: a move went through an enemy unit", BotChecks.Describe(mover),
                    $"{mover.InstanceId}/through", $"its path to {command.Destination!.Position} goes through " +
                                                   $"{BotChecks.Describe(passed)}, but it doesn't pass units"));
        }

        _pending.Add(new Pending(peer, command, before));
        switch (command.Kind)
        {
            case "build" or "build retried":
                CheckCandidate(peer, command, before);
                break;
            case "cancel own":
                CheckCancelledCandidate(peer, command, before);
                break;
            case "stop building":
                CheckStoppedBuilding(peer, command, before);
                break;
            case "sleep":
                CheckSleep(peer, command.Actor!, before);
                break;
        }
    }

    /// <summary>The contract counted for each accepted resignation.</summary>
    public const string Resignations = "resignations are losses on every peer";

    private void CheckResigned(Pending pending)
    {
        Count(Resignations);
        foreach (var peer in _session.Peers.Where(peer => peer.Game.Defeat.IsDefeated(pending.Peer.Player) is false))
            Found(peer, new BotFinding("Command: a resignation didn't lose the game",
                $"player {pending.Peer.Player.StableId}", $"{pending.Peer.Player.StableId}/resigned",
                "its player gave up, but isn't defeated here"));
    }

    private void CheckMove(Pending pending)
    {
        var (_, command, before) = pending;
        var unitId = command.Actor!.InstanceId;
        var destination = command.Destination!;
        if (_session.Log.Skip(before.LogIndex).OfType<UnitMovedAlongPathEvent>()
            .Any(moved => moved.EntityInstanceId == unitId) is false)
        {
            Found(pending.Peer, new BotFinding("Command: an accepted move never reached the game",
                BotChecks.Describe(command.Actor), $"{unitId}/move",
                $"the move to {destination.Position} was accepted, but no move event was relayed"));
            return;
        }

        Count("moves end on their target with the path's cost spent");
        if (before.Dragged is var (draggedId, draggedTo))
        {
            Count("dragged entities end where the follow puts them");
            foreach (var peer in _session.Peers)
            {
                if (peer.Game.Entities.GetById(draggedId) is not { } dragged || dragged.Lifecycle.IsBeingDestroyed)
                    continue;

                if (peer.Game.Map!.Grid.GetTileOf(dragged)?.Point.Id != draggedTo)
                    Found(peer, new BotFinding("Command: a dragged entity didn't end where the follow puts it",
                        BotChecks.Describe(dragged), $"{draggedId}/dragged",
                        $"{BotChecks.Describe(command.Actor)} moved to {destination.Position}, dragging it"));
            }
        }

        // What the move cost, as the commanding peer's game spent it when it moved the unit along the path (a move is
        // made in parts where doodads act on it on the way, see Movement.Apply)
        var partsHere = _moves[pending.Peer].Skip(before.MoveIndex[pending.Peer]).Where(move => move.Unit == unitId)
            .Select(move => move.Spent).ToList();
        var spentHere = partsHere.Count > 0 ? partsHere.Sum() : (float?)null;
        foreach (var peer in _session.Peers)
        {
            if (peer.Game.Entities.GetById(unitId) is not Unit unit || unit.Lifecycle.IsBeingDestroyed)
                continue;

            if (unit.PrimaryPosition.Equals(destination.Position) is false
                || unit.IsPointOnHighGround != destination.IsHighGround)
                Found(peer, new BotFinding("Command: a move didn't end on its target", BotChecks.Describe(unit),
                    $"{unitId}/move target",
                    $"it was sent to {destination.Position}{(destination.IsHighGround ? " (high ground)" : "")}"));

            var moves = _moves[peer].Skip(before.MoveIndex[peer]).Where(move => move.Unit == unitId).ToList();
            // Stopping in costly terrain can cost a little more than the movement left (the pathfinding counts half of
            // a tile's cost when entering it): nothing is left then
            var spent = moves.Sum(move => move.Spent);
            if (moves.Count == 0 || moves.Any(move => move.Spent <= 0 || float.IsFinite(move.Spent) is false)
                || spent != spentHere
                || Math.Abs(Math.Max(before.Movement - spent, 0) - unit.Movement.CurrentAmount) > 0.001f)
                Found(peer, new BotFinding("Command: a move didn't spend the path's cost", BotChecks.Describe(unit),
                    $"{unitId}/move cost",
                    $"its movement went from {before.Movement} to {unit.Movement.CurrentAmount}; it moved " +
                    $"in {moves.Count} parts, spending {string.Join(", ", moves.Select(move => move.Spent))} " +
                    $"(the commanding peer spent {spentHere?.ToString() ?? "nothing"})"));
        }
    }

    /// <summary>The contract counted for each accepted attack an ability stood in for.</summary>
    public const string AttacksOverridden = "attacks an ability stands in for queue (or execute) it";

    /// <summary>
    /// The attack was an ability standing in for it: it is queued on the target (or executed), and the attack's action is
    /// spent on the peer whose command it was (the others hear of it as it executes).
    /// </summary>
    private void CheckOverride(Pending pending, AttackOverride attackOverride)
    {
        var (peer, command, before) = pending;
        CheckQueued(pending with { Command = command with { Ability = attackOverride } });
        Count(AttacksOverridden);
        var source = attackOverride.Owner;
        if (peer.Game.Entities.GetById(source.InstanceId) is null || source.Lifecycle.IsBeingDestroyed)
            return;

        var actions = AttackActions(source, command.AttackType!);
        if (actions != before.AttackActions - 1)
            Found(peer, new BotFinding("Command: an attack didn't use the attacker's action",
                BotChecks.Describe(source), $"{source.InstanceId}/attack action",
                $"{command.AttackType} attack actions went from {before.AttackActions} to {actions} with " +
                $"{attackOverride.Blueprint.Id}"));
    }

    private void CheckAttack(Pending pending)
    {
        var (_, command, before) = pending;
        var sourceId = command.Actor!.InstanceId;
        // An attack aimed at what stands for an actor (a cart tethered to its hauler) lands on the actor
        var aimedAt = before.AimedAt ?? command.Target!;
        var targetId = aimedAt.InstanceId;
        var attackEvent = _session.Log.Skip(before.LogIndex).OfType<EntityAttackedEvent>()
            .FirstOrDefault(attack => attack.SourceId == sourceId && attack.TargetId == targetId);
        if (attackEvent is null && command.Actor.OverrideOf(command.AttackType!) is { } attackOverride)
        {
            CheckOverride(pending, attackOverride);
            return;
        }

        if (attackEvent is null)
        {
            Found(pending.Peer, new BotFinding("Command: an accepted attack never reached the game",
                BotChecks.Describe(command.Actor), $"{sourceId}/attack",
                $"the attack on {BotChecks.Describe(command.Target)} was accepted, but no attack event was relayed"));
            return;
        }

        Count("attacks land and use the attacker's action");
        foreach (var peer in _session.Peers)
        {
            if (_attackerGone[peer].Contains(attackEvent.Id))
            {
                Count(AttackerGoneFirst);
                continue;
            }

            if (aimedAt.Vitals is not null && _damage[peer].Skip(before.DamageIndex[peer])
                    .Contains((targetId, sourceId)) is false)
                Found(peer, new BotFinding("Command: an attack didn't land", BotChecks.Describe(command.Actor),
                    $"{sourceId}/{targetId}/landed",
                    $"its {command.AttackType} attack on {BotChecks.Describe(command.Target)} did no damage there " +
                    "(not even intercepted)"));

            // Those destroyed meanwhile (e.g. by the attacker's on-hit effects, before the attack itself) may have been spared
            if (peer.Game.Entities.GetById(targetId) is not null)
            {
                foreach (var previewed in before.Previewed.Where(entity => entity.InstanceId != targetId
                                                                           && peer.Game.Entities.GetById(entity.InstanceId) is not null))
                {
                    Count(OthersHurt);
                    if (_damage[peer].Skip(before.DamageIndex[peer]).Contains((previewed.InstanceId, sourceId)) is false)
                        Found(peer, new BotFinding("Command: an attack didn't hurt whom its preview said",
                            BotChecks.Describe(command.Actor), $"{sourceId}/{previewed.InstanceId}/previewed",
                            $"its {command.AttackType} attack on {BotChecks.Describe(command.Target)} did no damage to " +
                            $"{BotChecks.Describe(previewed)}"));
                }
            }

            if (peer.Game.Entities.GetById(sourceId) is not Actor source || source.Lifecycle.IsBeingDestroyed)
                continue;

            var ammunitions = Combat.AmmunitionsFor(source, command.AttackType!);
            var actions = AttackActions(source, command.AttackType!);
            var outOfAmmunition = ammunitions.Any(ammunition => ammunition.IsShort);
            if (actions != (outOfAmmunition ? 0 : before.AttackActions - 1))
                Found(peer, new BotFinding("Command: an attack didn't use the attacker's action",
                    BotChecks.Describe(source), $"{sourceId}/attack action",
                    $"{command.AttackType} attack actions went from {before.AttackActions} to {actions}"));

            if (ammunitions.Count > 0 && ammunitions.Count == before.Ammunition.Count)
            {
                Count("attacks use the attacker's ammunition");
                var expected = ammunitions.Zip(before.Ammunition, (ammunition, amount) =>
                    Math.Max(0, amount - ammunition.Blueprint.AmmunitionAmountLostOnHit));
                if (ammunitions.Select(ammunition => ammunition.Amount).SequenceEqual(expected) is false)
                    Found(peer, new BotFinding("Command: an attack didn't use the attacker's ammunition",
                        BotChecks.Describe(source), $"{sourceId}/ammunition",
                        $"its ammunition went from {string.Join(", ", before.Ammunition)} to " +
                        string.Join(", ", ammunitions.Select(ammunition => ammunition.Amount))));
            }

            CheckSeized(peer, source, targetId);
        }
    }

    /// <summary>
    /// A tether its on-hit effects applied to the target, holding the two in one body (a grasp), brought them onto the
    /// same tiles.
    /// </summary>
    private void CheckSeized(Peer peer, Actor source, Guid targetId)
    {
        if (peer.Game.Entities.GetById(targetId) is not { } target
            || target.Behaviours.OfType<Tether>().Any(tether => source.Equals(tether.Source) && tether.HoldsInBody)
            is false)
            return;

        Count("a grasp brings the two onto the same tiles");
        if (source.OccupyingPositions.All(target.OccupyingPositions.Contains) is false
            && target.OccupyingPositions.All(source.OccupyingPositions.Contains) is false)
            Found(peer, new BotFinding("Command: a grasp left the two apart", BotChecks.Describe(source),
                $"{source.InstanceId}/{targetId}/seized",
                $"its attack tied {BotChecks.Describe(target)} to it in one body, but they stand on different tiles"));
    }

    private void CheckQueued(Pending pending)
    {
        var (peer, command, before) = pending;
        var owner = command.Actor!;
        var ability = command.Ability!;
        if (peer.Game.Entities.GetById(owner.InstanceId) is null || owner.Lifecycle.IsBeingDestroyed)
            return;

        Count("accepted abilities are queued (or executed)");
        var executed = _session.Log.Skip(before.LogIndex).OfType<AbilityExecutionRequestedEvent>()
            .Any(execution => execution.SourceActorId == owner.InstanceId
                              && execution.AbilityId.Equals(ability.Blueprint.Id));
        if (executed is false && BotChecks.Foci(ability).Any() is false)
            Found(peer, new BotFinding("Command: an accepted ability wasn't queued", BotChecks.Describe(owner),
                $"{owner.InstanceId}/{ability.Blueprint.Id}/queued",
                $"{command.Kind} with {ability.Blueprint.Id} was accepted, but it has nothing queued and didn't " +
                "execute"));
    }

    /// <summary>Counted for each ability another one replaced (on one peer: a signal, not a contract).</summary>
    public const string AbilitiesModified = "abilities modified";

    /// <summary>The contract counted for each creating execution whose entity is on its tile on every peer.</summary>
    public const string CreatedEntities = "created entities are on their tile on every peer";

    /// <summary>
    /// The contract counted for each creating execution whose effects no longer validated (nothing created).
    /// </summary>
    public const string CreatedNothing = "creations whose tile was taken by then create nothing";

    /// <summary>Counted for each creating execution whose entity was destroyed right where it appeared.</summary>
    public const string CreatedThenDestroyed = "created entities destroyed where they appeared (e.g. onto a flame)";

    /// <summary>Per peer, the entities each execution created (by the execution's event id).</summary>
    private readonly Dictionary<Peer, List<(Guid Execution, Guid Entity)>> _createdBy = [];

    /// <summary>Per peer, whether each creating execution's effects validated right before they ran.</summary>
    private readonly Dictionary<Peer, Dictionary<Guid, bool>> _creates = [];

    private void RecordWhetherItCreates(Peer peer, Ability ability, IAbilityFocus abilityFocus)
    {
        if (ability is not Target target || abilityFocus is not TargetFocus focus
            || _applying.GetValueOrDefault(peer) is not AbilityExecutionRequestedEvent execution)
            return;

        var (tile, entity) = target.TargetsOf(focus);
        var effects = target.GetEffects(tile, entity).ToList();
        _creates.TryAdd(peer, []);
        _creates[peer][execution.Id] = AbilityValidator
            .With([new AbilityValidator.EffectsValidatorsPass { Effects = effects }]).Validate().IsValid;
    }

    /// <summary>The executions aimed at a tile since the last time: the entity each creates is there.</summary>
    private void CheckCreatedEntities()
    {
        foreach (var execution in _session.Log.Skip(_executionsChecked).OfType<AbilityExecutionRequestedEvent>())
            CheckCreatedEntity(execution);
        _executionsChecked = _session.Log.Count;
    }

    /// <summary>What the creating ability of the execution creates and where (none: it creates nothing).</summary>
    private (Data.EntityId Created, LowAgeCommon.Vector2Int Tile)? CreationOf(AbilityExecutionRequestedEvent execution)
    {
        var content = _session.Peers[0].Game.Content;
        if (execution.Focus is not TargetFocus { TargetTile: { } tile }
            || content.Abilities.OfType<Data.Target>()
                .FirstOrDefault(ability => ability.Id.Equals(execution.AbilityId)) is not { } target)
            return null;

        var createdId = content.Effects.OfType<Data.CreateEntity>()
            .Where(effect => target.Effects.Contains(effect.Id))
            .Select(effect => effect.EntityToCreate)
            .FirstOrDefault(id => content.Entities.Doodads.Any(doodad => doodad.Id.Equals(id))
                                  || content.Entities.Units.Any(unit => unit.Id.Equals(id)));
        return createdId is null ? null : (createdId, tile.Position);
    }

    /// <summary>Per peer, whether each creating execution's entity appeared on its tile (or died there).</summary>
    private readonly Dictionary<Peer, Dictionary<Guid, (bool Appeared, bool Destroyed)>> _appeared = [];

    /// <summary>
    /// Right after a creating execution applied on the peer (a unit may move off its tile later): its entity is on its
    /// tile, or was destroyed right there (a doodad on the tile does to a created unit what it does to one placed
    /// there).
    /// </summary>
    private void RecordWhatAppeared(Peer peer, AbilityExecutionRequestedEvent execution)
    {
        if (CreationOf(execution) is not var (createdId, tile))
            return;

        var onTile = peer.Game.Entities.All.Any(entity => entity.Blueprint.Id.Equals(createdId)
                                                         && entity.Lifecycle.IsBeingDestroyed is false
                                                         && entity.OccupyingPositions.Contains(tile));
        var destroyed = _createdBy[peer].Any(created => created.Execution == execution.Id
                                                        && _placedThenDestroyed[peer].ContainsKey(created.Entity));
        _appeared.TryAdd(peer, []);
        _appeared[peer][execution.Id] = (onTile || destroyed, destroyed && onTile is false);
    }

    private void CheckCreatedEntity(AbilityExecutionRequestedEvent execution)
    {
        if (CreationOf(execution) is not var (createdId, tile))
            return;

        var willCreate = _session.Peers.Select(peer => _creates.GetValueOrDefault(peer) is { } records
                                                       && records.TryGetValue(execution.Id, out var creates)
            ? creates
            : (bool?)null).ToList();
        if (willCreate.All(creates => creates is null))
            return; // Its effects never came to run: e.g. its user died at the start of its planned action

        if (willCreate.All(creates => creates is false))
        {
            Count(CreatedNothing);
            return;
        }

        Count(CreatedEntities);
        foreach (var peer in _session.Peers)
        {
            var (appeared, destroyed) = _appeared.GetValueOrDefault(peer)?.GetValueOrDefault(execution.Id) ?? default;
            if (destroyed)
                Count(CreatedThenDestroyed);
            if (appeared)
                continue;

            Found(peer, new BotFinding("Command: a created entity isn't on its tile", $"{execution.AbilityId}",
                $"{execution.Id}/created", $"it was executed on {tile}, but no {createdId} appeared there"));
        }
    }

    /// <summary>
    /// Records the activations an interruption drops: their ability may be enabled again before the session settles
    /// (e.g. what disabled it died within the same action).
    /// </summary>
    private void RecordInterrupted(Peer peer, Actor actor)
    {
        foreach (var (focus, item) in _foci[peer])
            if (ReferenceEquals(item.Owner, actor) && item.Ability.Disabled)
                _interrupted.Add(focus);
    }

    /// <summary>
    /// Every focus queued on the peers' own actors is followed; one that leaves its queue must have been executed or
    /// have a reason to be dropped.
    /// </summary>
    private void TrackFoci()
    {
        foreach (var peer in _session.Peers)
        {
            var game = peer.Game;
            var tracked = _foci[peer];
            var current = game.Entities.All.OfType<Actor>()
                .Where(actor => actor.Player.Equals(peer.Player) && actor.Lifecycle.IsBeingDestroyed is false)
                .SelectMany(actor => actor.Abilities.SelectMany(ability => BotChecks.Foci(ability)
                    .Select(focus => (Focus: focus, Owner: actor, Ability: ability))))
                .ToList();

            foreach (var (focus, owner, ability) in current.Where(item => tracked.ContainsKey(item.Focus) is false))
                tracked[focus] = new TrackedFocus(owner, ability, _session.Log.Count);

            // A loss among the planned actions leaves the game there, with what they paid still reserved
            if (game.Turns.CurrentPhase.Equals(Data.TurnPhase.Planning) && game.Defeat.IsGameOver is false)
                foreach (var (focus, owner, ability) in current.Where(item => item.Ability.Blueprint.Loops is false
                                                                              && item.Focus.NonConsumableResourcesPaidSoFar.Any()))
                {
                    Count("costs over several turns pay their consumable part once");
                    if (focus.Reservation.ReservedConsumableResources.Any())
                        Found(peer, new BotFinding("Command: a consumable cost paid again", BotChecks.Describe(owner),
                            $"{owner.InstanceId}/{ability.Blueprint.Id}/paid again",
                            $"{ability.Blueprint.Id}, still being paid, reserved its consumable cost for another turn"));
                }

            var queued = current.Select(item => item.Focus).ToHashSet(ReferenceEqualityComparer.Instance);
            foreach (var (focus, item) in tracked.Where(pair => queued.Contains(pair.Key) is false).ToList())
            {
                tracked.Remove(focus);
                CheckBuildNotAbandoned(peer, focus, item);
                Count($"queued activations leave only for a reason ({DroppedFor(game, focus, item) ?? "none"})");
                if (DroppedFor(game, focus, item) is null)
                    Found(peer, new BotFinding("Command: an ability's activation was dropped without executing",
                        BotChecks.Describe(item.Owner), $"{item.Owner.InstanceId}/{item.Ability.Blueprint.Id}/dropped",
                        $"a {focus.GetType().Name} of {item.Ability.Blueprint.Id} left its queue without being " +
                        "executed, cancelled by its player, or losing its owner or target"));
            }
        }
    }

    /// <summary>
    /// A build's focus leaves its queue when its building is complete, gone or stopped by its player, when its ability is
    /// disabled (its activations are dropped: e.g. its builder seized by a Parasite), when its builder no longer reaches
    /// what it builds (its area changed: e.g. enemies or a structure now cut a melee reach's diagonal to it), or while
    /// others keep building it: never leaving an unfinished building that nobody builds anymore (an execution doesn't
    /// make that fine: a build takes several executions until its building is complete).
    /// </summary>
    private void CheckBuildNotAbandoned(Peer peer, IActiveAbilityFocus focus, TrackedFocus item)
    {
        if (focus is not BuildFocus build)
            return;

        Count("builds leave their queue only with their building complete, gone, stopped or built by others");
        var game = peer.Game;
        if (_stopped.Contains(item.Ability)
                                          || _interrupted.Contains(focus)
                                          || item.Ability.Disabled
                                          || game.Entities.GetById(build.EntityToBuildId) is { } built
                                          && item.Ability is Build ability && Reaches(game, ability, built) is false
                                          || game.Entities.GetById(item.Owner.InstanceId) is not
                                              { Lifecycle.IsBeingDestroyed: false }
                                          || game.Entities.GetById(build.EntityToBuildId) is not
                                              { Lifecycle.IsBeingDestroyed: false } building
                                          || building.Lifecycle.IsCompleted
                                          || building.CreationProgress is not { Helpers.Count: 0 })
            return;

        Found(peer, new BotFinding("Command: a build stopped before its building was complete",
            BotChecks.Describe(item.Owner), $"{item.Owner.InstanceId}/{item.Ability.Blueprint.Id}/abandoned",
            $"{item.Ability.Blueprint.Id} left its queue while {BotChecks.Describe(building)} isn't complete, and " +
            "nobody builds it anymore"));
    }

    /// <summary>Whether the build's area (as it is now) holds one of the building's tiles.</summary>
    private static bool Reaches(Game game, Build build, Entity building)
    {
        if (build.GetTargetTiles() is { } tiles)
            return game.Map!.Grid.GetHighestTiles(building.OccupyingPositions).OfType<Tile>().Any(tiles.Contains);

        return build.WholeMapIsTargeted || build.GetTargetPositions().Intersect(building.OccupyingPositions).Any();
    }

    /// <summary>Why the focus may have left its queue (null: no reason).</summary>
    private string? DroppedFor(Game game, IActiveAbilityFocus focus, TrackedFocus item)
    {
        bool Gone(Guid id) => game.Entities.GetById(id) is not { Lifecycle.IsBeingDestroyed: false };

        if (Gone(item.Owner.InstanceId))
            return "its owner is gone";
        if (_session.Log.OfType<AbilityExecutionRequestedEvent>().Any(execution
                => execution.SourceActorId == item.Owner.InstanceId
                   && execution.AbilityId.Equals(item.Ability.Blueprint.Id) && execution.Focus.Equals(focus)))
            return "it was executed";
        return focus switch
        {
            BuildFocus build when Gone(build.EntityToBuildId) || _cancelledCandidates.Contains(build.EntityToBuildId)
                => "what it builds is gone",
            TargetFocus { TargetEntity: { } target } when Gone(target) => "its target is gone",
            _ when _stopped.Contains(item.Ability) => "its player stopped it",
            _ when item.Ability.Disabled || _interrupted.Contains(focus) => "its ability is disabled",
            _ when item.Owner.Abilities.Contains(item.Ability) is false
                => "its ability was replaced before the activation was sent",
            _ => null
        };
    }

    private readonly HashSet<Ability> _stopped = new(ReferenceEqualityComparer.Instance);
    private readonly HashSet<IActiveAbilityFocus> _interrupted = new(ReferenceEqualityComparer.Instance);

    private void CheckCandidate(Peer peer, AiCommand command, Before before)
    {
        var entity = command.Target!;
        var paid = Difference(before.Stockpile, peer.Game.Resources.GetCurrentPlayerStockpile(peer.Player));
        _candidates[entity.InstanceId] = new Candidate(peer, entity.InstanceId, entity.PrimaryPosition,
            peer.Game.Turns.CurrentTurn, command.Actor!.InstanceId, paid);

        Count("accepted placements are candidates");
        if (entity.Lifecycle.IsCandidate is false || peer.Game.Entities.GetById(entity.InstanceId) is null)
            Found(peer, new BotFinding("Command: an accepted placement isn't a candidate", BotChecks.Describe(entity),
                $"{entity.InstanceId}/candidate", "its placement was accepted, but it isn't a candidate"));
    }

    /// <summary>
    /// When the planning phase ends on a peer, every candidate the bots placed in it (and didn't cancel) is placed
    /// where it stood, or cancelled for a conflict.
    /// </summary>
    private void CheckPlacements(Peer peer, PlanningPhaseEndedResponseEvent ended)
    {
        foreach (var candidate in _candidates.Values.Where(candidate => candidate.Turn == peer.Game.Turns.CurrentTurn
                                                                        && _cancelledCandidates.Contains(candidate.Id)
                                                                        is false))
        {
            var entity = peer.Game.Entities.GetById(candidate.Id);
            if (ended.CancelledCandidateEntities.Contains(candidate.Id))
            {
                Count("placements cancelled for a conflict are gone");
                if (entity is { Lifecycle.IsBeingDestroyed: false })
                    Found(peer, new BotFinding("Command: a placement cancelled for a conflict is still there",
                        BotChecks.Describe(entity), $"{candidate.Id}/conflict",
                        "the server cancelled its placement, but it is still in the game"));
                continue;
            }

            if (entity is null && _placedThenDestroyed[peer].TryGetValue(candidate.Id, out var placedAt)
                               && placedAt.Equals(candidate.Position))
            {
                Count("placements destroyed where they were placed");
                continue;
            }

            Count("placements are placed where they stood");
            if (entity is null
                || entity.Lifecycle.State is not (EntityLifecycleState.Placed or EntityLifecycleState.Completed)
                || entity.PrimaryPosition.Equals(candidate.Position) is false)
                Found(peer, new BotFinding("Command: a placement wasn't placed where it stood",
                    entity is null ? $"placed entity {candidate.Id.ToString()[..8]}" : BotChecks.Describe(entity),
                    $"{candidate.Id}/placed",
                    $"it stood at {candidate.Position} as a candidate, but after the planning phase it is " +
                    (entity is null ? "not in the game" : $"{entity.Lifecycle.State} at {entity.PrimaryPosition}")));
        }
    }

    private void CheckCancelledCandidate(Peer peer, AiCommand command, Before before)
    {
        var entity = command.Target!;
        _cancelledCandidates.Add(entity.InstanceId);
        if (_candidates.TryGetValue(entity.InstanceId, out var candidate) is false)
            return;

        Count("cancelled candidates refund their payment");
        var refunded = Difference(before.Stockpile, peer.Game.Resources.GetCurrentPlayerStockpile(peer.Player));
        var missing = Difference(refunded, candidate.Paid.Select(payment => new Payment(payment.Resource,
            -payment.Amount)).ToList());
        if (missing.Count > 0)
            Found(peer, new BotFinding("Command: a cancel didn't refund the payment", BotChecks.Describe(entity),
                $"{entity.InstanceId}/refund",
                $"placing it paid {Describe(candidate.Paid, negate: true)}, cancelling it refunded " +
                $"{Describe(refunded, negate: false)}"));

        if (peer.Game.Entities.GetById(candidate.Builder) is Actor builder)
            CheckActionBack(peer, builder, "cancelling its candidate");
    }

    private void CheckStoppedBuilding(Peer peer, AiCommand command, Before before)
    {
        var actor = command.Actor!;
        var build = (Build)command.Ability!;
        _stopped.Add(build);
        foreach (var id in before.Building)
            _cancelledCandidates.Add(id);

        Count("stopped builds leave nothing queued and cost nothing");
        if (build.FocusQueue.Count > 0 || actor.WorkingOn.Any(working => working.Ability.Equals(build)))
            Found(peer, new BotFinding("Command: stopping a build left it queued", BotChecks.Describe(actor),
                $"{actor.InstanceId}/{build.Blueprint.Id}/stopped",
                $"it still has {build.FocusQueue.Count} queued and works on it: " +
                $"{actor.WorkingOn.Any(working => working.Ability.Equals(build))}"));

        var lost = Difference(before.Stockpile, peer.Game.Resources.GetCurrentPlayerStockpile(peer.Player))
            .Where(payment => payment.Amount < 0).ToList();
        if (lost.Count > 0)
            Found(peer, new BotFinding("Command: stopping a build cost resources", BotChecks.Describe(actor),
                $"{actor.InstanceId}/{build.Blueprint.Id}/stop cost",
                $"stopping it took {Describe(lost, negate: true)}"));

        CheckActionBack(peer, actor, "stopping its build");
    }

    /// <summary>The contract counted for each actor put to sleep.</summary>
    public const string Sleeping = "who falls asleep plans nothing, costs nothing and isn't asked about";

    /// <summary>
    /// An actor put to sleep has nothing activated any more, with what it paid back, and isn't among those that could start
    /// something (one woken keeps what it has).
    /// </summary>
    private void CheckSleep(Peer peer, Actor actor, Before before)
    {
        if (peer.Game.LocalPlayer!.SleepOf(actor) is Sleep.None)
            return;

        foreach (var ability in actor.Abilities)
            _stopped.Add(ability);
        foreach (var id in before.Building)
            _cancelledCandidates.Add(id);

        Count(Sleeping);
        var stillPlans = actor.Abilities.Where(ability => ability.IsActivated).Select(ability => ability.Blueprint.Id).ToList();
        if (stillPlans.Count > 0 || actor.WorkingOn.Count > 0)
            Found(peer, new BotFinding("Command: an actor put to sleep still plans something", BotChecks.Describe(actor),
                $"{actor.InstanceId}/sleep plans", $"activated: {string.Join(", ", stillPlans)}; it works on " +
                                                   $"{string.Join(", ", actor.WorkingOn.Select(working => working.Ability.Blueprint.Id))}"));

        if (peer.Game.LocalPlayer.ActorsWithPlanningAbilities().Contains(actor))
            Found(peer, new BotFinding("Command: a sleeping actor is still asked about", BotChecks.Describe(actor),
                $"{actor.InstanceId}/sleep listed", "it is among the actors that could start something"));

        var lost = Difference(before.Stockpile, peer.Game.Resources.GetCurrentPlayerStockpile(peer.Player))
            .Where(payment => payment.Amount < 0).ToList();
        if (lost.Count > 0)
            Found(peer, new BotFinding("Command: putting an actor to sleep cost resources", BotChecks.Describe(actor),
                $"{actor.InstanceId}/sleep cost", $"it took {Describe(lost, negate: true)}"));

        CheckActionBack(peer, actor, "falling asleep");
    }

    /// <summary>An actor that no longer works on an ability that took its action has its ability action back.</summary>
    private void CheckActionBack(Peer peer, Actor actor, string after)
    {
        if (actor.Lifecycle.IsCompleted is false || actor.WorkingOn.Any(working => working.ConsumesAction)
                                                 || actor.ActionEconomy.Config.MaxAbilitiesInPlanningPhase == 0
                                                 || peer.Game.Turns.CurrentPhase.Equals(Data.TurnPhase.Planning)
                                                 is false)
            return;

        Count("cancels give the action back");
        if (actor.ActionEconomy.CanUseAbilityAction is false)
            Found(peer, new BotFinding("Command: a cancel didn't give the action back", BotChecks.Describe(actor),
                $"{actor.InstanceId}/action back",
                $"after {after} it works on nothing that takes its action, but has no ability action"));
    }

    private void Count(string contract) => Checked[contract] = Checked.GetValueOrDefault(contract) + 1;

    /// <summary>
    /// Right before a target ability's effects execute on a peer (after its planned action started): what its preview
    /// says they will do.
    /// </summary>
    private void PreviewDamage(Peer peer, Ability ability, IAbilityFocus abilityFocus)
    {
        _previews.Remove(peer);
        if (ability is not Target target || abilityFocus is not TargetFocus focus
            || _applying.GetValueOrDefault(peer) is not AbilityExecutionRequestedEvent execution)
            return;

        var (tile, entity) = target.TargetsOf(focus);
        _previews[peer] = new Previewed(execution.Id,
            target.PreviewDamage(tile, entity).ToDictionary(pair => pair.Key.InstanceId, pair => pair.Value),
            peer.Game.Entities.All.Where(hurt => hurt.Vitals is not null)
                .ToDictionary(hurt => hurt.InstanceId, hurt => (int)hurt.Stats!.GetCurrentVitals(false)), []);
        if (target.HasSecondAim)
            _planned[peer] = (execution.Id, target.PreviewCreations(tile, entity)
                .Where(creation => creation.Result.IsValid).Select(creation => creation.Creation).ToList());
    }

    /// <summary>Per peer, what the ability with a second aim executing now said it would create.</summary>
    private readonly Dictionary<Peer, (Guid Execution, IList<Creation> Creations)> _planned = [];

    /// <summary>The contract counted for each entity created where a second aim previewed it.</summary>
    public const string CreatedWherePreviewed = "what a second aim places stands where it was previewed";

    /// <summary>
    /// Right after an ability with a second aim executed on the peer: what its preview said it would create covers the area
    /// it said, or was destroyed at once.
    /// </summary>
    private void CheckCreatedWherePreviewed(Peer peer, AbilityExecutionRequestedEvent execution)
    {
        if (_planned.Remove(peer, out var planned) is false || planned.Execution != execution.Id)
            return;

        foreach (var creation in planned.Creations)
        {
            Count(CreatedWherePreviewed);
            if (peer.Game.Entities.All.Any(entity => entity.Blueprint.Id.Equals(creation.Blueprint.Id)
                                                     && entity.Player.Equals(creation.For)
                                                     && new LowAgeCommon.Area(entity.PrimaryPosition, entity.Size)
                                                         .Equals(creation.Area))
                || _createdBy[peer].Any(created => created.Execution == execution.Id
                                                   && _placedThenDestroyed[peer].ContainsKey(created.Entity)))
                continue;

            Found(peer, new BotFinding("Command: what a second aim places isn't where it was previewed",
                $"{execution.AbilityId}", $"{execution.Id}/{creation.Blueprint.Id}",
                $"{creation.Blueprint.Id} should cover {creation.Area.Size} from {creation.Area.Start}"));
        }
    }

    private void CheckToggleSwitched(Peer peer, AbilityExecutionRequestedEvent execution)
    {
        if (execution.Focus is not ToggleFocus focus
            || peer.Game.Entities.GetById(execution.SourceActorId) is not Actor { Lifecycle.IsBeingDestroyed: false } actor
            || actor.Abilities.OfType<Toggle>().FirstOrDefault(toggle => toggle.Blueprint.Id.Equals(execution.AbilityId))
                is not { } toggle
            || toggle.StillStands(focus) is false
            || (focus.SwitchesOn ? toggle.Blueprint.OnActivatedEffects : toggle.Blueprint.OnDeactivatedEffects).Count == 0)
            return;

        Count("an executed toggle switch leaves it in that mode on every peer");
        if (toggle.IsOn != focus.SwitchesOn)
            Found(peer, new BotFinding("Command: a toggle didn't switch", BotChecks.Describe(actor),
                $"{execution.Id}/toggle", $"its {execution.AbilityId} was switched {(focus.SwitchesOn ? "on" : "off")}" +
                                          $", but it is {(toggle.IsOn ? "on" : "off")}"));
    }

    /// <summary>
    /// Right after: everyone who can be hurt lost what the preview said, and those it said would die are gone. The
    /// preview leaves out what a death during the execution sets off (an explosion, a population deficit ending, an aura
    /// leaving), which can change every hit after it, also a lethal one: an execution during which something was
    /// destroyed isn't compared. It previews damage only, not heals: one it said nothing about may have gained.
    /// </summary>
    private void CheckDamageAsPreviewed(Peer peer, AbilityExecutionRequestedEvent execution)
    {
        if (_previews.Remove(peer, out var previewed) is false || previewed.Execution != execution.Id)
            return;

        if (previewed.Destroyed.Count > 0)
        {
            Count(NotComparedForDeaths);
            return;
        }

        Count(DamageAsPreviewed);
        foreach (var (id, before) in previewed.Vitals)
        {
            var hurt = peer.Game.Entities.GetById(id);
            var lost = before - (hurt is null || hurt.Lifecycle.IsBeingDestroyed
                ? 0
                : (int)hurt.Stats!.GetCurrentVitals(false));
            var (damage, isLethal) = previewed.Preview.GetValueOrDefault(id);
            var destroyed = hurt is null || hurt.Lifecycle.IsBeingDestroyed;
            if ((lost == damage || (lost < 0 && damage == 0)) && destroyed == isLethal)
                continue;

            Found(peer, new BotFinding("Command: an ability's damage isn't what its preview said",
                $"{execution.AbilityId}", $"{execution.Id}/{id}/damage",
                $"the preview said {damage}{(isLethal ? ", lethal," : "")} to {id}, but it lost {lost}" +
                (destroyed ? " and was destroyed" : "")));
        }
    }

    private static int AttackActions(Actor actor, Data.AttackType type) => type.Equals(Data.AttackType.Melee)
        ? actor.ActionEconomy.MeleeAttackActions
        : actor.ActionEconomy.RangedAttackActions;

    /// <summary>
    /// How much each resource changed from the first stockpile to the second (only those that changed).
    /// </summary>
    private static IList<Payment> Difference(IEnumerable<Payment> from, IEnumerable<Payment> to)
    {
        var amounts = new Dictionary<Data.ResourceId, int>();
        foreach (var payment in from)
            amounts[payment.Resource] = amounts.GetValueOrDefault(payment.Resource) - payment.Amount;
        foreach (var payment in to)
            amounts[payment.Resource] = amounts.GetValueOrDefault(payment.Resource) + payment.Amount;
        return amounts.Where(pair => pair.Value != 0).Select(pair => new Payment(pair.Key, pair.Value)).ToList();
    }

    private static string Describe(IEnumerable<Payment> payments, bool negate)
    {
        var text = string.Join(", ", payments.Select(payment => $"{(negate ? -payment.Amount : payment.Amount)} " +
                                                                 $"{payment.Resource}"));
        return text.Length == 0 ? "nothing" : text;
    }
}
