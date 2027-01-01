using System.Globalization;
using LowAgeCommon;

namespace LowAgeCore;

/// <summary>
/// <para>
/// The game's happenings as the perspective's player saw them, oldest first: phases starting, moves, attacks (with the
/// damage they did), damage and heals from anything else, entities placed, completed, destroyed and leaving without
/// dying (doodads left out, and an entity cancelled while the player was still placing it or waiting as a candidate),
/// abilities used
/// (passives, a build's and a research's steps only through what they bring about), behaviours applied and ended,
/// the player's research gained and resources running out, players defeated; an entity replacing another as one
/// entry. A happening is logged when the player sees an entity
/// it is about (or a tile a move passes), the player's own research and resources always, nothing of turn 0 (the
/// game's set-up).
/// </para>
/// <para>
/// Each game event's happenings are added together once it is applied, damage from one source merged into one entry
/// (its attack's, if it attacked). Entries the perspective's player commanded themselves are marked
/// (<see cref="EventLogEntry.Commanded"/>): what a game event carrying out their command (<see cref="ICommandEvent"/>)
/// did by their own entities or nobody's, except the end of work started before (research finished, a build
/// completed in a later phase than it was placed), a reminder. An entity complete as it is placed is logged once, as
/// appearing.
/// </para>
/// </summary>
public sealed class EventLog
{
    /// <summary>An entry was added (after its game event was applied).</summary>
    public event Action<EventLogEntry> Added = delegate { };

    public IReadOnlyList<EventLogEntry> Entries => _entries;

    private readonly GameWorld _world;
    private readonly Player _player;
    private readonly Vision _vision;
    private readonly List<EventLogEntry> _entries = [];
    private readonly List<EventLogEntry> _pending = [];
    private readonly Dictionary<Entity, (EventLogEntry Entry, string Brief, int Total)> _damageBySource = [];
    private readonly Dictionary<EventLogEntry, (Entity Owner, Data.Behaviour Behaviour, Entity? Source)>
        _behaviourEntries = [];
    private readonly HashSet<ResourceId> _negative = [];
    private readonly HashSet<Entity> _placedNow = [];
    private readonly Dictionary<Entity, (int Turn, TurnPhase Phase)> _placedAt = [];
    private int _applying;
    private bool _commanded;

    /// <summary>Who loses the game with the event being applied, and everything they had with it.</summary>
    private Player? _defeated;

    public EventLog(GameWorld world, Player player, Vision vision, AbilityExecution abilityExecution)
    {
        _world = world;
        _player = player;
        _vision = vision;

        world.Turns.AfterPhaseStarted += OnPhaseStarted;
        world.Entities.UnitMoved += OnUnitMoved;
        world.Entities.FinalDamageDone += OnFinalDamageDone;
        world.Entities.EntityHealed += OnEntityHealed;
        world.Entities.EntityPlaced += OnEntityPlaced;
        world.Entities.EntityDestroyed += OnEntityDestroyed;
        world.Entities.EntityReplaced += OnEntityReplaced;
        world.Entities.Added += OnEntityAdded;
        world.Entities.Removed += OnEntityRemoved;
        world.Research.ResearchGained += OnResearchGained;
        world.Resources.PlayerResourcesUpdated += OnPlayerResourcesUpdated;
        abilityExecution.Executing += OnAbilityExecuting;
    }

    /// <summary>A game event starts being applied: its happenings are gathered until <see cref="EndEvent"/>.</summary>
    public void BeginEvent(IGameEvent gameEvent)
    {
        _applying++;
        if (_applying > 1)
            return;

        _commanded = gameEvent is ICommandEvent command && command.IsCommandOf(_player, _world);
        switch (gameEvent)
        {
            case EntityAttackedEvent attacked:
                OnAttacked(attacked);
                break;
            case GameLostEvent lost:
                _defeated = _world.PlayerOf(lost.PlayerStableId);
                OnGameLost(lost);
                break;
        }
    }

    /// <summary>The game event was applied: its happenings are added.</summary>
    public void EndEvent()
    {
        _applying--;
        if (_applying > 0)
            return;

        Flush();
        _commanded = false;
        _defeated = null;
    }

    private void Flush()
    {
        var pending = Gathered(_pending.Except(BehavioursRenewed()).ToList());
        _pending.Clear();
        _behaviourEntries.Clear();
        _damageBySource.Clear();
        _placedNow.Clear();

        foreach (var entry in pending)
        {
            _entries.Add(entry);
            Added(entry);
        }
    }

    /// <summary>
    /// A behaviour that ended and was applied again on the same entity within one game event (e.g. an aura searched
    /// anew as its source moves) didn't change: both entries go.
    /// </summary>
    private IEnumerable<EventLogEntry> BehavioursRenewed() => _behaviourEntries
        .GroupBy(pair => (pair.Value.Owner, pair.Value.Behaviour.Id))
        .SelectMany(group =>
        {
            var ended = group.Where(pair => pair.Key.Kind is EventLogEntry.Kinds.BehaviourEnded)
                .Select(pair => pair.Key).ToList();
            var applied = group.Where(pair => pair.Key.Kind is EventLogEntry.Kinds.BehaviourApplied)
                .Select(pair => pair.Key).ToList();
            var renewed = Math.Min(ended.Count, applied.Count);
            return ended.Take(renewed).Concat(applied.Take(renewed));
        });

    /// <summary>
    /// A behaviour that came to, or ended on, several entities within one game event by the same source (e.g. a Power
    /// Pole's shields for everyone around it) is one entry naming them all, where the first was; not for what stands out
    /// on its own (<see cref="EventLogEntry.Minor"/>: an enemy's behaviour on the player's entity).
    /// </summary>
    private List<EventLogEntry> Gathered(List<EventLogEntry> pending)
    {
        var groups = pending.Where(entry => entry.Minor && _behaviourEntries.ContainsKey(entry))
            .GroupBy(entry => (entry.Kind, _behaviourEntries[entry].Behaviour.Id, _behaviourEntries[entry].Source))
            .Where(group => group.Select(entry => _behaviourEntries[entry].Owner).Distinct().Count() > 1);
        foreach (var group in groups.ToList())
        {
            var first = group.First();
            var (_, behaviour, source) = _behaviourEntries[first];
            var owners = group.Select(entry => _behaviourEntries[entry].Owner).ToList();
            var others = owners.Distinct().Count() - 1;
            var who = $"{owners[0].Blueprint.DisplayName} and {others} other{(others > 1 ? "s" : "")}";
            var isApplied = first.Kind is EventLogEntry.Kinds.BehaviourApplied;
            var from = source is null || isApplied is false ? string.Empty : $" from {NameOf(source)}";
            var all = string.Join("\n", owners.GroupBy(owner => owner)
                .Select(times => Owned(times.Key) + (times.Count() > 1 ? $" (×{times.Count()})" : "")));
            pending[pending.IndexOf(first)] = first with
            {
                Brief = isApplied ? $"{who} got {behaviour.DisplayName}" : $"{behaviour.DisplayName} ended on {who}",
                Details = isApplied
                    ? $"Got {behaviour.DisplayName}{from}:\n{all}\n\n{behaviour.Description}"
                    : $"{behaviour.DisplayName} ended on:\n{all}",
                Entities = group.SelectMany(entry => entry.Entities).Distinct().ToList()
            };
            foreach (var entry in group.Skip(1))
                pending.Remove(entry);
        }

        return pending;
    }

    private EventLogEntry? Add(EventLogEntry.Kinds kind, string brief, string details, Player? player,
        IList<Entity> entities, Vector2Int? position = null, bool minor = false, bool reminder = false)
    {
        var turns = _world.Turns;
        if (turns.CurrentTurn < 1)
            return null;

        var entry = new EventLogEntry
        {
            Kind = kind,
            Turn = turns.CurrentTurn,
            Phase = turns.CurrentPhase,
            Brief = brief,
            Details = details,
            Player = player,
            Entities = entities,
            Position = position ?? entities.FirstOrDefault()?.PrimaryPosition,
            Commanded = _commanded && (player is null || player.Equals(_player)) && reminder is false,
            Minor = minor,
            FromSavedGame = _world.LoadingSavedGame()
        };

        _pending.Add(entry);
        if (_applying == 0)
            Flush();
        return entry;
    }

    private bool Sees(Entity entity) => _vision.IsVisibleTo(entity, _player);

    /// <summary>A doodad comes and goes without an entry, unless it stands in as a unit or structure.</summary>
    private static bool IsScenery(Entity entity) => entity is Doodad { StandsIn: false };

    private string NameOf(Entity entity) => Sees(entity) ? entity.Blueprint.DisplayName : "Something unseen";

    private static string Owned(Entity entity) => $"{entity.Blueprint.DisplayName} ({entity.Player.Name})";

    private static string HealthOf(Entity entity)
    {
        if (entity is not { Vitals: not null, Stats: { } stats })
            return string.Empty;

        var parts = new List<string>();
        if (stats.Health is { } health)
            parts.Add($"{Number(health.CurrentAmount)}/{Number(health.MaxAmount)} health");
        if (stats.HasShields && stats.Shields is { } shields)
            parts.Add($"{Number(shields.CurrentAmount)}/{Number(shields.MaxAmount)} shields");
        return string.Join(", ", parts);
    }

    private static string Number(float amount) => amount.ToString("0.#", CultureInfo.InvariantCulture);

    private void OnPhaseStarted(int turn, TurnPhase phase)
        => Add(EventLogEntry.Kinds.PhaseStarted, $"Turn {turn}: {phase.ToDisplayValue()} phase",
            $"Turn {turn}: the {phase.ToDisplayValue().ToLower()} phase started.", null, []);

    private void OnUnitMoved(Unit unit, float movementSpent, IReadOnlyList<Tile> passed)
    {
        var seenTiles = passed.Where(tile => tile.IsVisibleTo(_player)).ToList();
        if (unit.Player.Equals(_player) is false && seenTiles.Count == 0 && Sees(unit) is false)
            return;

        var from = passed.FirstOrDefault();
        var to = passed.LastOrDefault();
        var seesStart = from is not null && (unit.Player.Equals(_player) || from.IsVisibleTo(_player));
        var seesEnd = to is not null && (unit.Player.Equals(_player) || to.IsVisibleTo(_player));
        var details = $"{Owned(unit)} moved" +
                      (seesStart ? $" from {from!.Position}" : " from out of sight") +
                      (seesEnd ? $" to {to!.Position}" : " out of sight") +
                      $" ({Number(movementSpent)} movement).";
        Add(EventLogEntry.Kinds.Moved, $"{unit.Blueprint.DisplayName} moved", details, unit.Player, [unit],
            seesEnd ? to!.Position : seenTiles.LastOrDefault()?.Position);
    }

    private void OnAttacked(EntityAttackedEvent attacked)
    {
        if (_world.Entities.GetById(attacked.SourceId) is not Actor source
            || _world.Entities.GetById(attacked.TargetId) is not { } target
            || (Sees(source) || Sees(target)) is false)
            return;

        var brief = $"{NameOf(source)} attacked {NameOf(target)}";
        var entry = Add(EventLogEntry.Kinds.Attacked, brief,
            $"{(Sees(source) ? Owned(source) : NameOf(source))} attacked " +
            $"{(Sees(target) ? Owned(target) : NameOf(target))} ({attacked.AttackType.ToDisplayValue().ToLower()}).",
            source.Player, [source, target], (Sees(target) ? target : source).PrimaryPosition);
        if (entry is not null)
            _damageBySource[source] = (entry, brief, 0);
    }

    private void OnFinalDamageDone(Entity to, Actor from, int amount, DamageType type)
    {
        if (Sees(to) is false)
            return;

        var line = $"{Owned(to)} took {amount} {type.ToDisplayValue().ToLower()} damage" +
                   (to.Lifecycle.IsBeingDestroyed || HealthOf(to) == string.Empty ? "." : $" ({HealthOf(to)} left).");
        if (_applying > 0 && _damageBySource.TryGetValue(from, out var merged))
        {
            var total = merged.Total + amount;
            if (merged.Entry.Kind is not EventLogEntry.Kinds.Attacked && from.Equals(to) is false)
                merged.Brief = $"{NameOf(from)} dealt";
            _damageBySource[from] = merged with { Total = total };
            merged.Entry.Details += "\n" + line;
            merged.Entry.Brief = merged.Entry.Kind is EventLogEntry.Kinds.Attacked
                ? $"{merged.Brief} ({total} damage)"
                : $"{merged.Brief} {total} damage";
            return;
        }

        var brief = $"{NameOf(from)} {(from.Equals(to) ? "took" : "dealt")}";
        var entry = Add(EventLogEntry.Kinds.Damaged, $"{brief} {amount} damage",
            $"{(Sees(from) ? Owned(from) : NameOf(from))} dealt damage:\n{line}", from.Player, [from, to],
            to.PrimaryPosition);
        if (entry is not null && _applying > 0)
            _damageBySource[from] = (entry, brief, amount);
    }

    private void OnEntityHealed(Entity entity, int amount)
    {
        if (amount <= 0 || Sees(entity) is false)
            return;

        Add(EventLogEntry.Kinds.Healed, $"{entity.Blueprint.DisplayName} healed {amount}",
            $"{Owned(entity)} was healed by {amount}"
            + (HealthOf(entity) == string.Empty ? "." : $" ({HealthOf(entity)})."),
            null, [entity]);
    }

    private void OnEntityPlaced(Entity entity)
    {
        if (IsScenery(entity) || Sees(entity) is false)
            return;

        if (_applying > 0)
            _placedNow.Add(entity);
        _placedAt[entity] = (_world.Turns.CurrentTurn, _world.Turns.CurrentPhase);

        var building = entity.Lifecycle.HasCost;
        Add(EventLogEntry.Kinds.Placed,
            building ? $"{entity.Blueprint.DisplayName} is being built" : $"{entity.Blueprint.DisplayName} appeared",
            $"{Owned(entity)} {(building ? "started being built" : "appeared")} at {entity.PrimaryPosition}.",
            entity.Player, [entity]);
    }

    private void OnEntityCompleted(Entity entity)
    {
        if (IsScenery(entity) || entity.Lifecycle.IsCompleted is false || _placedNow.Contains(entity)
            || Sees(entity) is false)
            return;

        var builtOverTime = _placedAt.TryGetValue(entity, out var placed) is false
                            || placed != (_world.Turns.CurrentTurn, _world.Turns.CurrentPhase);
        Add(EventLogEntry.Kinds.Completed, $"{entity.Blueprint.DisplayName} finished building",
            $"{Owned(entity)} finished building at {entity.PrimaryPosition}.", entity.Player, [entity],
            reminder: builtOverTime);
    }

    private void OnEntityDestroyed(Entity entity, Entity? source, bool triggersOnDeathBehaviours)
    {
        if (IsScenery(entity) || HasEnteredTheGame(entity) is false || Sees(entity) is false)
            return;

        if (entity.Departure is { } departure)
        {
            var through = departure.Through is { } ability ? $" ({ability.Blueprint.DisplayName})" : string.Empty;
            Add(EventLogEntry.Kinds.Departed, $"{entity.Blueprint.DisplayName} left the game{through}",
                $"{Owned(entity)} left the game{through} at {entity.PrimaryPosition}.", entity.Player, [entity]);
            return;
        }

        var by = source is null || source.Equals(entity) ? string.Empty : $" by {NameOf(source)}";
        Add(EventLogEntry.Kinds.Destroyed, $"{entity.Blueprint.DisplayName} destroyed{by}",
            $"{Owned(entity)} was destroyed{by} at {entity.PrimaryPosition}.",
            source?.Player, source is null ? [entity] : [entity, source], minor: entity.Player.Equals(_defeated));
    }

    /// <summary>
    /// An entity took another's place (e.g. a unit turning into another): one entry saying the one became the other, in
    /// place of the replaced one's destruction and the other's appearance.
    /// </summary>
    private void OnEntityReplaced(Entity replaced, Entity by)
    {
        _pending.RemoveAll(entry =>
            (entry.Kind is EventLogEntry.Kinds.Destroyed && replaced.Equals(entry.Entities.FirstOrDefault()))
            || (entry.Kind is EventLogEntry.Kinds.Placed && by.Equals(entry.Entities.FirstOrDefault())));
        if (Sees(by) is false)
            return;

        Add(EventLogEntry.Kinds.Placed, $"{replaced.Blueprint.DisplayName} became {by.Blueprint.DisplayName}",
            $"{Owned(replaced)} became {by.Blueprint.DisplayName} at {by.PrimaryPosition}.", by.Player, [by]);
    }

    /// <summary>An entity still being placed or waiting as a candidate is the player's own plan, not yet in the game.</summary>
    private static bool HasEnteredTheGame(Entity entity)
        => entity.Lifecycle.State is EntityLifecycleState.Placed or EntityLifecycleState.Completed;

    private void OnAbilityExecuting(Ability ability, IAbilityFocus focus)
    {
        if (ability is Build or Research or Passive || Sees(ability.Owner) is false)
            return;

        var owner = ability.Owner;
        Add(EventLogEntry.Kinds.AbilityUsed, $"{owner.Blueprint.DisplayName} used {ability.Blueprint.DisplayName}",
            $"{Owned(owner)} used {ability.Blueprint.DisplayName}.\n\n{ability.Blueprint.Description}",
            owner.Player, [owner]);
    }

    private void OnBehaviourStarted(Behaviour behaviour)
    {
        var owner = behaviour.Owner;
        if (behaviour.History is null || Sees(owner) is false)
            return;

        behaviour.Ended += OnBehaviourEnded;
        var source = behaviour.Applied?.SourceEntityOrNull;
        var from = source is null || source.Equals(owner) ? string.Empty : $" from {NameOf(source)}";
        var byAnotherPlayer = source is not null && source.Player.Equals(owner.Player) is false;
        var entry = Add(EventLogEntry.Kinds.BehaviourApplied,
            $"{owner.Blueprint.DisplayName} got {behaviour.Blueprint.DisplayName}",
            $"{Owned(owner)} got {behaviour.Blueprint.DisplayName}{from}.\n\n{behaviour.Blueprint.Description}",
            source?.Player, source is null ? [owner] : [owner, source],
            minor: (owner.Player.Equals(_player) && byAnotherPlayer) is false);
        if (entry is not null && _applying > 0)
            _behaviourEntries[entry] = (owner, behaviour.Blueprint, source);
    }

    private void OnBehaviourEnded(Behaviour behaviour)
    {
        behaviour.Ended -= OnBehaviourEnded;
        var owner = behaviour.Owner;
        if (owner.Lifecycle.IsBeingDestroyed || Sees(owner) is false)
            return;

        var entry = Add(EventLogEntry.Kinds.BehaviourEnded,
            $"{behaviour.Blueprint.DisplayName} ended on {owner.Blueprint.DisplayName}",
            $"{behaviour.Blueprint.DisplayName} ended on {Owned(owner)}.", null, [owner], minor: true);
        if (entry is not null && _applying > 0)
            _behaviourEntries[entry] = (owner, behaviour.Blueprint, behaviour.Applied?.SourceEntityOrNull);
    }

    private void OnResearchGained(Player player, ResearchId researchId)
    {
        if (player.Equals(_player) is false)
            return;

        var research = _world.Research.GetResearchById(researchId);
        Add(EventLogEntry.Kinds.ResearchGained, $"Research finished: {research.DisplayName}",
            $"{research.DisplayName} researched.\n\n{research.Description}", player, [], reminder: true);
    }

    private void OnPlayerResourcesUpdated(Player player, IList<Payment> stockpile)
    {
        if (player.Equals(_player) is false || player.Equals(_defeated))
            return;

        foreach (var payment in stockpile)
        {
            if (payment.Amount >= 0)
            {
                _negative.Remove(payment.Resource);
                continue;
            }

            if (_negative.Add(payment.Resource) is false)
                continue;

            var resource = _world.Content.Resources.First(r => r.Id.Equals(payment.Resource));
            Add(EventLogEntry.Kinds.ResourceNegative, $"Not enough {resource.DisplayName}",
                $"{resource.DisplayName} is at {Number(payment.Amount)}." +
                (resource.NegativeIncomeDescription == string.Empty ? string.Empty
                    : $"\n\n{resource.NegativeIncomeDescription}"), player, []);
        }
    }

    private void OnGameLost(GameLostEvent lost)
    {
        var player = _world.PlayerOf(lost.PlayerStableId);
        var (title, text) = lost is PlayerResignedEvent
            ? ($"{player.Name} resigned", $"{player.Name} gave up and lost the game.")
            : ($"{player.Name} was defeated", $"{player.Name} lost the game.");
        Add(EventLogEntry.Kinds.PlayerDefeated, title, text, player, []);
    }

    private void OnEntityAdded(Entity entity)
    {
        entity.Completed += OnEntityCompleted;
        entity.BehaviourStarted += OnBehaviourStarted;
    }

    private void OnEntityRemoved(Entity entity)
    {
        entity.Completed -= OnEntityCompleted;
        entity.BehaviourStarted -= OnBehaviourStarted;
        _placedAt.Remove(entity);
    }
}
