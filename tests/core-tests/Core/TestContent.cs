using LowAgeCommon;
using LowAgeData;

namespace LowAgeTests.Core;

/// <summary>
/// Content (a data <see cref="Blueprint"/>) built for a test from exactly what the test declares, plus the few
/// defaults the core always needs: the <see cref="DefaultTiles"/>, the <see cref="DefaultResources"/> and the test
/// players' factions (using those resources, without starting entities). Tests do not depend on the real content
/// (data/data.json); <see cref="RealContentTests"/> checks that one.
/// </summary>
public sealed class TestContent
{
    public static IList<Data.Tile> DefaultTiles =>
    [
        new(TileId.Grass, nameof(TileId.Grass), "", Terrain.Grass, 1f),
        new(TileId.Mountains, nameof(TileId.Mountains), "", Terrain.Mountains, float.PositiveInfinity),
        new(TileId.Marsh, nameof(TileId.Marsh), "", Terrain.Marsh, 2f),
        new(TileId.HighGround, nameof(TileId.HighGround), "", Terrain.HighGround, 1f)
    ];

    /// <summary>Scraps (consumable, banked) and celestium (non-consumable).</summary>
    public static IList<Resource> DefaultResources =>
    [
        new(ResourceId.Scraps, nameof(ResourceId.Scraps), "", hasLimit: false, isConsumable: true,
            hasBank: true),
        new(ResourceId.Celestium, nameof(ResourceId.Celestium), "", hasLimit: false, isConsumable: false,
            hasBank: false)
    ];

    private readonly List<Data.Unit> _units = [];
    private readonly List<Data.Structure> _structures = [];
    private readonly List<Data.Doodad> _doodads = [];
    private readonly List<Data.Ability> _abilities = [];
    private readonly List<Data.Behaviour> _behaviours = [];
    private readonly List<Data.Effect> _effects = [];
    private readonly List<ResearchDefinition> _researches = [];
    private readonly List<Resource> _resources = [];
    private readonly List<Faction> _factions = [];
    private readonly List<Data.Tile> _tiles = [];
    private readonly List<Mask> _masks = [];

    public TestContent With(params Data.Unit[] units) => Add(_units, units);
    public TestContent With(params Data.Structure[] structures) => Add(_structures, structures);
    public TestContent With(params Data.Doodad[] doodads) => Add(_doodads, doodads);
    public TestContent With(params Data.Ability[] abilities) => Add(_abilities, abilities);
    public TestContent With(params Data.Behaviour[] behaviours) => Add(_behaviours, behaviours);
    public TestContent With(params Data.Effect[] effects) => Add(_effects, effects);
    public TestContent With(params ResearchDefinition[] researches) => Add(_researches, researches);

    public TestContent With(params Mask[] masks) => Add(_masks, masks);

    /// <summary>Resources besides (or replacing, by id) the defaults.</summary>
    public TestContent With(params Resource[] resources) => Add(_resources, resources);

    /// <summary>Factions replacing the default ones (by id).</summary>
    public TestContent With(params Faction[] factions) => Add(_factions, factions);

    /// <summary>Tiles besides (or replacing, by id) the defaults.</summary>
    public TestContent With(params Data.Tile[] tiles) => Add(_tiles, tiles);

    /// <summary>Only the defaults (for tests that need no entities, abilities or behaviours).</summary>
    public static Blueprint Default => new TestContent().Build();

    public Blueprint Build()
    {
        var resources = Merge(DefaultResources, _resources, resource => resource.Id);
        var defaultFactions = new[] { FactionId.Revelators, FactionId.Uee }
            .Select(id => new Faction(id, id.ToString(), "", resources.Select(r => r.Id).ToList(), TestBlueprints.Start([])));

        return new Blueprint
        {
            Resources = resources,
            Factions = Merge(defaultFactions, _factions, faction => faction.Id),
            Researches = _researches.ToList(),
            Entities = new EntityBlueprint
            {
                Units = _units.ToList(),
                Structures = _structures.ToList(),
                Doodads = _doodads.ToList()
            },
            Tiles = Merge(DefaultTiles, _tiles, tile => tile.Id),
            Abilities = _abilities.ToList(),
            Effects = _effects.ToList(),
            Behaviours = _behaviours.ToList(),
            Masks = _masks.ToList()
        };
    }

    private TestContent Add<T>(List<T> list, IEnumerable<T> items)
    {
        list.AddRange(items);
        return this;
    }

    private static List<T> Merge<T, TId>(IEnumerable<T> defaults, IList<T> declared, Func<T, TId> idOf)
        where TId : notnull
    {
        var declaredIds = declared.Select(idOf).ToHashSet();
        return defaults.Where(item => declaredIds.Contains(idOf(item)) is false).Concat(declared).ToList();
    }
}

/// <summary>
/// Data blueprints for tests, with neutral defaults; a test states the values it relies on.
/// </summary>
public static class TestBlueprints
{
    /// <summary>A faction's starting setups with only one: these entities and resources.</summary>
    public static IList<StartingSetup> Start(IList<EntityId> entities, params Payment[] resources)
        => [new StartingSetup(new StartingSetupId("test-setup"), "", "", entities, resources)];

    /// <summary>
    /// A unit with health and movement (and the other stats only when given; 0 means none), and the attributes given.
    /// </summary>
    public static Data.Unit Unit(string id = "test-unit", int health = 10, int movement = 3, int size = 1,
        int shields = 0, int initiative = 0, int vision = 0, int meleeAttack = 0, int rangedAttack = 0,
        int rangedDistance = 4, IList<AbilityId>? abilities = null, FactionId? faction = null,
        IList<ActorAttribute>? attributes = null) => new(
        new UnitId(id), id, "",
        Stats(health, shields, movement, initiative, vision, meleeAttack, rangedAttack, rangedDistance),
        faction ?? FactionId.Uee, attributes ?? [], abilities ?? [], size);

    /// <summary>A structure with health (and the other stats only when given; 0 means none).</summary>
    public static Data.Structure Structure(string id = "test-structure", int health = 10, Vector2Int? size = null,
        int shields = 0, int vision = 0, IList<AbilityId>? abilities = null, IList<Area>? walkableAreas = null,
        FactionId? faction = null) => new(
        new StructureId(id), id, "",
        Stats(health, shields, 0, 0, vision, 0, 0, 0),
        faction ?? FactionId.Uee, [], abilities ?? [], size: size ?? new Vector2Int(2, 2),
        walkableAreas: walkableAreas);

    private static List<Data.Stat> Stats(int health, int shields, int movement, int initiative, int vision,
        int meleeAttack, int rangedAttack, int rangedDistance)
    {
        List<Data.Stat> stats = [];
        if (health > 0)
            stats.Add(new Data.CombatStat(health, true, StatType.Health));
        if (shields > 0)
            stats.Add(new Data.CombatStat(shields, true, StatType.Shields));
        if (movement > 0)
            stats.Add(new Data.CombatStat(movement, true, StatType.Movement, allowsOverflow: true));
        if (initiative > 0)
            stats.Add(new Data.CombatStat(initiative, true, StatType.Initiative));
        if (vision > 0)
            stats.Add(new Data.CombatStat(vision, false, StatType.Vision, minAmount: 1));
        if (meleeAttack > 0)
            stats.Add(new Data.AttackStat("Melee", meleeAttack, AttackType.Melee, 1, 1));
        if (rangedAttack > 0)
            stats.Add(new Data.AttackStat("Ranged", rangedAttack, AttackType.Ranged, 1, rangedDistance));
        return stats;
    }
}
