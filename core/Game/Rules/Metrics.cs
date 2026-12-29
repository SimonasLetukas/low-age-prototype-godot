namespace LowAgeCore;

/// <summary>
/// The game's statistics for this peer's player, a row per turn: resources spent and gained, units and structures,
/// damage, healing, kills, movement, initiative and vision. A turn's row is published when the next planning phase
/// starts; the engine writes it. Each peer publishes only its own player's rows (the owner's peer is the one that
/// knows all of its player's spending, e.g. refunds of plans no other peer saw), so every player's rows are published
/// once per session; a game without a perspective (the server's) publishes none.
/// </summary>
public sealed class Metrics
{
    /// <summary>A turn's row of this peer's player is complete.</summary>
    public event Action<MetricsRow> Published = delegate { };

    private readonly GameWorld _world;
    private MetricsRow? _row;
    private bool _initiativeQueueWasUpdatedThisTurn;

    public Metrics(GameWorld world)
    {
        _world = world;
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
    }

    /// <summary>The row of this peer's player for the player (none for others, or before the first planning phase).</summary>
    private MetricsRow? RowOf(Player player) => player.Equals(_world.Perspective) ? _row : null;

    private void OnWhenPhaseStarted(int turn, TurnPhase phase)
    {
        if (phase.Equals(TurnPhase.Planning) is false)
            return;

        if (_row is not null)
            Published(_row);

        var player = _world.Perspective!;
        _row = new MetricsRow
        {
            PlayerStableId = player.StableId,
            PlayerName = player.Name,
            FactionId = player.Faction.ToString(),
            Turn = turn
        };
        _initiativeQueueWasUpdatedThisTurn = false;

        AddStartOfTurnMetrics(_row, player);
    }

    private void AddStartOfTurnMetrics(MetricsRow row, Player player)
    {
        var units = _world.Entities.All.OfType<Unit>().Where(unit => unit.Player.Equals(player)).ToList();
        row.NumberOfUnits = units.Count;
        row.UnitHpSum = (int)units.Sum(Vitals);

        var structures = _world.Entities.All.OfType<Structure>().Where(structure => structure.Player.Equals(player))
            .ToList();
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

        row.ResourcesWeaponsSpaceRemaining = AmountOf(ResourceId.WeaponStorage) - AmountOf(ResourceId.MeleeWeapon)
                                             - AmountOf(ResourceId.RangedWeapon) - AmountOf(ResourceId.SpecialWeapon);
    }

    private void OnInitiativeQueueUpdated(IList<Actor> actors)
    {
        if (_initiativeQueueWasUpdatedThisTurn || _row is null)
            return;

        var playerActors = actors.Where(actor => actor.Player.Equals(_world.Perspective)).ToList();
        _row.ActorsWithActionAtActionPhaseStart = playerActors.Count;
        _row.InitiativeSumAtActionPhaseStart = playerActors.Sum(actor => actor.Stats.Initiative?.CurrentAmount ?? 0);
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

    private void OnEntityDestroyed(Entity entity, Entity? source, bool triggersOnDeathBehaviours)
    {
        if (entity.Departure is not null || source is null || source.Equals(entity) || RowOf(source.Player) is not { } row)
            return;

        row.KilledAmount++;
    }
}

/// <summary>
/// A player's statistics for one turn (see <see cref="Metrics"/>); the engine writes the properties in this order.
/// </summary>
public sealed class MetricsRow
{
    public required int PlayerStableId { get; init; }
    public required int Turn { get; init; }
    public required string PlayerName { get; init; }
    public required string FactionId { get; init; }

    public int ResourcesScrapsSpent { get; set; }
    public int ResourcesMeleeWeaponsSpent { get; set; }
    public int ResourcesRangedWeaponsSpent { get; set; }
    public int ResourcesSpecialWeaponsSpent { get; set; }

    public int ResourcesScrapsGained { get; set; }
    public int ResourcesCelestiumGained { get; set; }
    public int ResourcesPopulationGained { get; set; }
    public int ResourcesMeleeWeaponsGained { get; set; }
    public int ResourcesRangedWeaponsGained { get; set; }
    public int ResourcesSpecialWeaponsGained { get; set; }
    public int ResourcesWeaponStorageGained { get; set; }
    public int ResourcesFaithGained { get; set; }

    public int ResourcesWeaponsSpaceRemaining { get; set; }

    public int NumberOfUnits { get; set; }
    public int UnitHpSum { get; set; }
    public int NumberOfStructures { get; set; }
    public int StructureHpSum { get; set; }

    public int RawMeleeDamageDone { get; set; }
    public int FinalMeleeDamageDone { get; set; }
    public int MeleeDamageReceived { get; set; }
    public int RawRangedDamageDone { get; set; }
    public int FinalRangedDamageDone { get; set; }
    public int RangedDamageReceived { get; set; }
    public int FinalPureDamageDone { get; set; }
    public int PureDamageReceived { get; set; }

    public int HealingDone { get; set; }
    public float MovedAmount { get; set; }
    public int KilledAmount { get; set; }
    public float InitiativeSumAtActionPhaseStart { get; set; }
    public int ActorsWithActionAtActionPhaseStart { get; set; }
    public int TilesVisibleStartOfTurn { get; set; }
}
