namespace LowAgeCore;

/// <summary>
/// The game's statistics, for each of its players: a row per turn (<see cref="MetricsRow"/>: resources spent and gained,
/// units and structures, damage, healing, kills, movement, initiative and vision) and what happened in it
/// (<see cref="MetricsHappening"/>). A turn is published when the next planning phase starts, or when the game is over;
/// whoever hosts the game writes it (<see cref="MetricsFiles"/>). Every player's peer publishes them all, the same ones, so
/// a game is known as a whole wherever it was played (decided); a game without a perspective (the server's) publishes none.
/// </summary>
public sealed class Metrics
{
    /// <summary>A player's row of a turn is complete.</summary>
    public event Action<MetricsRow> Published = delegate { };

    /// <summary>What happened to a player in a turn is complete (turn 0: what they start with).</summary>
    public event Action<IReadOnlyList<MetricsHappening>> HappeningsPublished = delegate { };

    private readonly GameWorld _world;
    private readonly Func<Player, bool> _isDefeated;
    private readonly Func<Entity, Player, bool> _isVisibleTo;
    private readonly ScrapsWorth _worth;
    private readonly List<MetricsHappening> _happenings = [];
    private readonly HashSet<Guid> _replacing = [];

    /// <summary>The going turn's row of each player, by their stable id (none before the first planning phase).</summary>
    private readonly SortedDictionary<int, MetricsRow> _rows = [];
    private bool _initiativeQueueWasUpdatedThisTurn;

    /// <param name="isDefeated">Whether a player lost the game.</param>
    /// <param name="isVisibleTo">Whether a player sees an entity.</param>
    public Metrics(GameWorld world, Func<Player, bool> isDefeated, Func<Entity, Player, bool> isVisibleTo)
    {
        _world = world;
        _isDefeated = isDefeated;
        _isVisibleTo = isVisibleTo;
        _worth = new ScrapsWorth(world.Content);
        if (world.Perspective is null)
            return;

        world.Turns.WhenPhaseStarted += OnWhenPhaseStarted;
        world.Turns.InitiativeQueueUpdated += OnInitiativeQueueUpdated;
        world.Resources.ResourcesSpent += OnResourcesSpent;
        world.Resources.ResourcesGained += OnResourcesGained;
        world.Resources.PlayerResourcesUpdated += OnPlayerResourcesUpdated;
        world.Entities.RawDamageDone += OnRawDamageDone;
        world.Entities.FinalDamageDone += OnFinalDamageDone;
        world.Entities.EntityHealed += OnEntityHealed;
        world.Entities.EntityDestroyed += OnEntityDestroyed;
        world.Entities.UnitMoved += OnUnitMoved;
        world.Entities.EntityPlaced += OnEntityPlaced;
        world.Entities.EntityReplaced += OnEntityReplaced;
        world.Research.ResearchGained += OnResearchGained;
    }

    /// <summary>A player lost; once the game is over, so is its last turn.</summary>
    public void OnGameLost(GameLostEvent lost, bool isGameOver)
    {
        if (_world.Perspective is null)
            return;

        _happenings.Add(new MetricsHappening { PlayerStableId = lost.PlayerStableId, Turn = _world.Turns.CurrentTurn,
            Kind = lost is PlayerResignedEvent ? MetricsHappeningKind.Resigned : MetricsHappeningKind.Defeated });
        if (isGameOver)
            Publish();
    }

    private void Publish()
    {
        foreach (var row in _rows.Values.ToList())
            Published(row);
        _rows.Clear();

        foreach (var ofPlayer in _happenings.GroupBy(happening => happening.PlayerStableId).OrderBy(each => each.Key).ToList())
            HappeningsPublished(ofPlayer.ToList());
        _happenings.Clear();
    }

    private MetricsRow? RowOf(Player player) => _rows.GetValueOrDefault(player.StableId);

    private void OnWhenPhaseStarted(int turn, TurnPhase phase)
    {
        if (phase.Equals(TurnPhase.Planning) is false)
            return;

        Publish();
        _initiativeQueueWasUpdatedThisTurn = false;
        foreach (var player in _world.Players)
        {
            var row = _rows[player.StableId] = new MetricsRow
            {
                PlayerStableId = player.StableId,
                PlayerName = player.Name,
                FactionId = player.Faction.ToString(),
                Turn = turn,
                IsAi = player.IsAi,
                GameVersion = Save.CurrentGameVersion
            };
            AddStartOfTurnMetrics(row, player);
        }
    }

    private void AddStartOfTurnMetrics(MetricsRow row, Player player)
    {
        // What every peer has, so that each tells the same
        var actors = _world.Entities.All.OfType<Actor>().Where(actor => actor.Player.Equals(player) && actor.Lifecycle.IsOnEveryPeer).ToList();
        var units = actors.OfType<Unit>().ToList();
        row.NumberOfUnits = units.Count;
        row.UnitHpSum = (int)units.Sum(Vitals);
        row.ArmyScraps = (int)Math.Round(units.Where(unit => unit.Lifecycle.IsCompleted).Sum(_worth.WorthInAFight));

        var structures = actors.OfType<Structure>().ToList();
        row.NumberOfStructures = structures.Count;
        row.StructureHpSum = (int)structures.Sum(Vitals);

        row.TilesVisibleStartOfTurn = _world.Map?.Grid.RevealedTilesByAllPlayers
            .Count(tile => tile.IsVisibleTo(player)) ?? 0;
    }

    private static float Vitals(Actor actor)
        => (actor.Stats.Health?.CurrentAmount ?? 0) + (actor.Stats.Shields?.CurrentAmount ?? 0);

    private void OnResourcesSpent(Player player, IList<Payment> resourcesSpent, bool isRefund)
    {
        if (RowOf(player) is not { } row)
            return;

        foreach (var resourceSpent in resourcesSpent)
        {
            var spentAmount = isRefund ? resourceSpent.Amount * -1 : resourceSpent.Amount;

            if (resourceSpent.Resource.Equals(ResourceId.Scraps))
                row.ResourcesScrapsSpent += spentAmount;
            if (resourceSpent.Resource.Equals(ResourceId.MeleeWeapon))
                row.ResourcesMeleeWeaponsSpent += spentAmount;
            if (resourceSpent.Resource.Equals(ResourceId.RangedWeapon))
                row.ResourcesRangedWeaponsSpent += spentAmount;
            if (resourceSpent.Resource.Equals(ResourceId.SpecialWeapon))
                row.ResourcesSpecialWeaponsSpent += spentAmount;
        }
    }

    private void OnResourcesGained(Player player, IList<Payment> resourcesGained)
    {
        if (RowOf(player) is not { } row)
            return;

        foreach (var resourceGained in resourcesGained)
        {
            if (resourceGained.Resource.Equals(ResourceId.Scraps))
                row.ResourcesScrapsGained += resourceGained.Amount;
            if (resourceGained.Resource.Equals(ResourceId.Celestium))
                row.ResourcesCelestiumGained += resourceGained.Amount;
            if (resourceGained.Resource.Equals(ResourceId.Population))
                row.ResourcesPopulationGained += resourceGained.Amount;
            if (resourceGained.Resource.Equals(ResourceId.MeleeWeapon))
                row.ResourcesMeleeWeaponsGained += resourceGained.Amount;
            if (resourceGained.Resource.Equals(ResourceId.RangedWeapon))
                row.ResourcesRangedWeaponsGained += resourceGained.Amount;
            if (resourceGained.Resource.Equals(ResourceId.SpecialWeapon))
                row.ResourcesSpecialWeaponsGained += resourceGained.Amount;
            if (resourceGained.Resource.Equals(ResourceId.WeaponStorage))
                row.ResourcesWeaponStorageGained += resourceGained.Amount;
            if (resourceGained.Resource.Equals(ResourceId.Faith))
                row.ResourcesFaithGained += resourceGained.Amount;
        }
    }

    private void OnPlayerResourcesUpdated(Player player, IList<Payment> currentStockpile)
    {
        if (RowOf(player) is not { } row)
            return;

        int AmountOf(ResourceId resource) => currentStockpile.FirstOrDefault(r => r.Resource.Equals(resource))?.Amount ?? 0;

        row.ResourcesScrapsUnspent = AmountOf(ResourceId.Scraps);
        row.ResourcesWeaponsSpaceRemaining = AmountOf(ResourceId.WeaponStorage) - AmountOf(ResourceId.MeleeWeapon)
                                             - AmountOf(ResourceId.RangedWeapon) - AmountOf(ResourceId.SpecialWeapon);
    }

    private void OnInitiativeQueueUpdated(IList<Actor> actors)
    {
        if (_initiativeQueueWasUpdatedThisTurn || _rows.Count == 0)
            return;

        foreach (var row in _rows.Values)
        {
            var playerActors = actors.Where(actor => actor.Player.StableId == row.PlayerStableId).ToList();
            row.ActorsWithActionAtActionPhaseStart = playerActors.Count;
            row.InitiativeSumAtActionPhaseStart = playerActors.Sum(actor => actor.Stats.Initiative?.CurrentAmount ?? 0);
        }

        _initiativeQueueWasUpdatedThisTurn = true;
    }

    private void OnRawDamageDone(Entity to, Actor from, int amount, DamageType type)
    {
        if (RowOf(from.Player) is not { } row)
            return;

        if (type.Equals(DamageType.Melee))
            row.RawMeleeDamageDone += amount;
        if (type.Equals(DamageType.Ranged))
            row.RawRangedDamageDone += amount;
    }

    private void OnFinalDamageDone(Entity to, Actor from, int amount, DamageType type)
    {
        if (RowOf(to.Player) is { } targetRow)
        {
            if (type.Equals(DamageType.Melee))
                targetRow.MeleeDamageReceived += amount;
            if (type.Equals(DamageType.Ranged))
                targetRow.RangedDamageReceived += amount;
            if (type.Equals(DamageType.Pure))
                targetRow.PureDamageReceived += amount;
        }

        if (amount > 0)
            AddHit(from, to, amount);

        if (RowOf(from.Player) is { } sourceRow)
        {
            if (type.Equals(DamageType.Melee))
                sourceRow.FinalMeleeDamageDone += amount;
            if (type.Equals(DamageType.Ranged))
                sourceRow.FinalRangedDamageDone += amount;
            if (type.Equals(DamageType.Pure))
                sourceRow.FinalPureDamageDone += amount;
        }
    }

    private void OnUnitMoved(Unit unit, float movementSpent, IReadOnlyList<Tile> passed)
    {
        if (RowOf(unit.Player) is { } row)
            row.MovedAmount += movementSpent;
    }

    private void OnEntityHealed(Entity entity, int amount)
    {
        if (RowOf(entity.Player) is { } row)
            row.HealingDone += amount;
    }

    private void AddHit(Actor from, Entity to, int amount)
    {
        var known = _happenings.FirstOrDefault(happening => happening.Kind is MetricsHappeningKind.Hit
            && happening.InstanceId == from.InstanceId && happening.OtherInstanceId == to.InstanceId);
        if (known is not null)
        {
            known.Amount += amount;
            return;
        }

        _happenings.Add(new MetricsHappening
        {
            PlayerStableId = from.Player.StableId, Turn = _world.Turns.CurrentTurn, Kind = MetricsHappeningKind.Hit,
            Id = from.Blueprint.Id.ToString(), InstanceId = from.InstanceId, X = to.PrimaryPosition.X, Y = to.PrimaryPosition.Y,
            Amount = amount, OtherId = to.Blueprint.Id.ToString(), OtherInstanceId = to.InstanceId,
            IsAgainstEnemy = to.Player.Team.IsEnemyTo(from.Player.Team), SawOther = _isVisibleTo(to, from.Player)
        });
    }

    private void OnEntityPlaced(Entity entity)
    {
        // Something an ability creates or an upgrade puts there was not placed by the player
        if (entity is Actor { CreatedBy: null } && _replacing.Remove(entity.InstanceId) is false)
            _happenings.Add(About(entity, MetricsHappeningKind.Placed, entity.Blueprint.Id.ToString()));
    }

    private void OnEntityReplaced(Entity replaced, Entity by)
    {
        _replacing.Add(by.InstanceId);
        _happenings.RemoveAll(happening => happening.Kind is MetricsHappeningKind.Lost && happening.InstanceId == replaced.InstanceId);
        if (replaced is not Actor actor)
            return;

        var creating = _world.Content.Effects.OfType<Data.CreateEntity>()
            .Where(effect => effect.EntityToCreate.Equals(by.Blueprint.Id)).Select(effect => effect.Id).ToHashSet();
        if (actor.Abilities.OfType<Instant>().FirstOrDefault(ability => ability.Blueprint.Effects.Any(creating.Contains)) is { } upgrade)
            _happenings.Add(About(by, MetricsHappeningKind.Upgraded, upgrade.Blueprint.Id.ToString(),
                amount: upgrade.Blueprint.Cost.Where(payment => payment.Resource.Equals(ResourceId.Scraps)).Sum(payment => payment.Amount)));
    }

    private void OnResearchGained(Player player, ResearchId research) => _happenings.Add(new MetricsHappening
    {
        PlayerStableId = player.StableId, Turn = _world.Turns.CurrentTurn, Kind = MetricsHappeningKind.Researched, Id = research.ToString()
    });

    private MetricsHappening About(Entity entity, MetricsHappeningKind kind, string id, Entity? other = null, int? amount = null) => new()
    {
        PlayerStableId = entity.Player.StableId, Turn = _world.Turns.CurrentTurn, Kind = kind, Id = id, InstanceId = entity.InstanceId,
        X = entity.PrimaryPosition.X, Y = entity.PrimaryPosition.Y, Amount = amount ?? _worth.PriceOf(entity.Blueprint.Id) ?? 0, OtherId = other?.Blueprint.Id.ToString() ?? "",
        OtherInstanceId = other?.InstanceId ?? Guid.Empty, IsAgainstEnemy = other?.Player.Team.IsEnemyTo(entity.Player.Team) is true,
        SawOther = other is not null && _isVisibleTo(other, entity.Player)
    };

    private void OnEntityDestroyed(Entity entity, Entity? source, bool triggersOnDeathBehaviours)
    {
        // A defeat takes everything the player has: that is no loss of its own
        if (entity is Actor && entity.Departure is null && _isDefeated(entity.Player) is false
            && entity.Lifecycle.State is (EntityLifecycleState.Placed or EntityLifecycleState.Completed))
            _happenings.Add(About(entity, MetricsHappeningKind.Lost, entity.Blueprint.Id.ToString(), source,
                (int)Math.Round(_worth.WholeWorthOf(entity))));

        if (entity.Departure is not null || source is null || source.Equals(entity) || RowOf(source.Player) is not { } row)
            return;

        row.KilledAmount++;
    }
}
