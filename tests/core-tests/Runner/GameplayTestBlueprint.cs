using LowAgeCommon;
using LowAgeTests.Core;
using AttackStat = LowAgeData.AttackStat;
using CombatStat = LowAgeData.CombatStat;
using AreaOfEffectSharing = LowAgeData.AreaOfEffectSharing;
using EndsAt = LowAgeData.EndsAt;
using MapShape = LowAgeData.Map;

namespace LowAgeTests.Runner;

/// <summary>
/// <para>
/// The gameplay test blueprint (testing.md, "Gameplay test blueprint"): test content with the gameplay concepts the real
/// content uses, so scenarios prove the mechanics without depending on the real content's details. Changed only when a
/// concept changes; new concepts are added when content needs them.
/// </para>
/// <para>
/// Faction A (Revelators' id) starts with a leader whose death loses the game, a builder and a fighter, plus material
/// and weapons; faction B (UEE's id) starts with a core whose destruction loses the game, a builder and a fighter, plus
/// material and a faith-like morale income. Material and essence are the default consumable and non-consumable
/// resources (<see cref="TestContent"/>).
/// </para>
/// </summary>
public static class GameplayTestBlueprint
{
    #region Resources

    public static readonly ResourceId Material = ResourceId.Scraps;
    public static readonly ResourceId Essence = ResourceId.Celestium;
    public static readonly ResourceId Storage = new("test-storage");
    public static readonly ResourceId Weapons = new("test-weapons");
    public static readonly ResourceId Morale = new("test-morale");

    private static readonly EffectId MoraleSearch = new("test-morale-search");
    private static readonly EffectId MoraleApply = new("test-morale-apply");
    public static readonly BehaviourId MoraleBuff = new("test-morale-buff");

    private static IEnumerable<Resource> Resources() =>
    [
        new(Storage, "Storage", "", hasLimit: false, isConsumable: false, hasBank: false),
        new(Weapons, "Weapons", "", hasLimit: true, isConsumable: true, hasBank: true, storedAs: Storage,
            value: 1),
        new(Morale, "Morale", "", hasLimit: false, isConsumable: false, hasBank: false,
            positiveIncomeEffects: [MoraleSearch], effectAmountMultipliedByResourceAmount: true)
    ];

    #endregion

    #region Ids

    public static readonly UnitId Builder = new("test-builder");
    public static readonly UnitId Fighter = new("test-fighter");
    public static readonly UnitId Archer = new("test-archer");
    public static readonly UnitId Brute = new("test-brute");
    public static readonly UnitId Leader = new("test-leader");
    public static readonly UnitId Bomber = new("test-bomber");
    public static readonly UnitId Scout = new("test-scout");
    public static readonly UnitId Hauler = new("test-hauler");
    public static readonly UnitId Ox = new("test-ox");
    public static readonly UnitId Ram = new("test-ram");
    public static readonly UnitId Drover = new("test-drover");
    public static readonly UnitId Grub = new("test-grub");
    public static readonly UnitId Spawner = new("test-spawner");
    public static readonly UnitId Leech = new("test-leech");
    public static readonly UnitId Tusker = new("test-tusker");
    public static readonly UnitId Hoplite = new("test-hoplite");
    public static readonly UnitId Warden = new("test-warden");
    public static readonly UnitId Crusher = new("test-crusher");
    public static readonly UnitId Bannerman = new("test-bannerman");
    public static readonly UnitId Conjurer = new("test-conjurer");
    public static readonly UnitId Rider = new("test-rider");
    public static readonly UnitId Sapper = new("test-sapper");
    public static readonly UnitId Spotter = new("test-spotter");
    public static readonly UnitId Captain = new("test-captain");
    public static readonly UnitId Grenadier = new("test-grenadier");
    public static readonly UnitId Mechanic = new("test-mechanic");
    public static readonly UnitId Rig = new("test-rig");
    public static readonly UnitId Turret = new("test-turret");
    public static readonly UnitId Duellist = new("test-duellist");
    public static readonly UnitId Arbalest = new("test-arbalest");
    public static readonly UnitId Bombard = new("test-bombard");
    public static readonly UnitId Sounder = new("test-sounder");
    public static readonly UnitId Tram = new("test-tram");

    public static readonly StructureId Core = new("test-core");
    public static readonly StructureId Hall = new("test-hall");
    public static readonly StructureId Tower = new("test-tower");
    public static readonly StructureId Mound = new("test-mound");
    public static readonly StructureId Mine = new("test-mine");
    public static readonly StructureId Shrine = new("test-shrine");
    public static readonly StructureId Marker = new("test-marker");
    public static readonly StructureId Beacon = new("test-beacon");
    public static readonly StructureId Palisade = new("test-palisade");
    public static readonly StructureId Market = new("test-market");
    public static readonly StructureId Yard = new("test-yard");
    public static readonly StructureId Rampart = new("test-rampart");
    public static readonly StructureId Steps = new("test-steps");
    public static readonly StructureId Belfry = new("test-belfry");
    public static readonly StructureId Keep = new("test-keep");
    public static readonly StructureId Gatehouse = new("test-gatehouse");
    public static readonly StructureId Dynamo = new("test-dynamo");
    public static readonly StructureId Mast = new("test-mast");
    public static readonly StructureId Kiln = new("test-kiln");
    public static readonly StructureId Chapel = new("test-chapel");
    public static readonly StructureId Barracks = new("test-barracks");
    public static readonly StructureId Academy = new("test-academy");
    public static readonly StructureId Reactor = new("test-reactor");
    public static readonly StructureId ReactorPrime = new("test-reactor-prime");

    public static readonly MaskId Current = new("test-current");

    public static readonly DoodadId Puddle = new("test-puddle");
    public static readonly DoodadId Cart = new("test-cart");
    public static readonly DoodadId Wagon = new("test-wagon");
    public static readonly DoodadId Ember = new("test-ember");
    public static readonly DoodadId BlastZone = new("test-blast-zone");
    public static readonly DoodadId Ping = new("test-ping");
    public static readonly DoodadId Echo = new("test-echo");
    public static readonly DoodadId Bulwark = new("test-bulwark");
    public static readonly DoodadId Image = new("test-image");

    public static readonly AbilityId Construct = new("test-construct");
    public static readonly AbilityId Train = new("test-train");
    public static readonly AbilityId Study = new("test-study");
    public static readonly AbilityId Muster = new("test-muster");
    public static readonly AbilityId Ponder = new("test-ponder");
    public static readonly AbilityId Rally = new("test-rally");
    public static readonly AbilityId Focus = new("test-focus");
    public static readonly AbilityId Frenzy = new("test-frenzy");
    public static readonly AbilityId Venom = new("test-venom");
    public static readonly AbilityId Smite = new("test-smite");
    public static readonly AbilityId Strike = new("test-strike");
    public static readonly AbilityId Drain = new("test-drain");
    public static readonly AbilityId Pierce = new("test-pierce");
    public static readonly AbilityId Brace = new("test-brace");
    public static readonly AbilityId Quake = new("test-quake");
    public static readonly AbilityId Shove = new("test-shove");
    public static readonly AbilityId Shockwave = new("test-shockwave");
    public static readonly AbilityId Dread = new("test-dread");
    public static readonly AbilityId Mend = new("test-mend");
    public static readonly AbilityId Hex = new("test-hex");
    public static readonly AbilityId Tithe = new("test-tithe");
    public static readonly AbilityId Plague = new("test-plague");
    public static readonly AbilityId Blast = new("test-blast");
    public static readonly AbilityId Scorch = new("test-scorch");
    public static readonly AbilityId Goad = new("test-goad");
    public static readonly AbilityId Tend = new("test-tend");
    public static readonly AbilityId Pulse = new("test-pulse");
    public static readonly AbilityId Guard = new("test-guard");
    public static readonly AbilityId Aegis = new("test-aegis");
    public static readonly AbilityId Entrench = new("test-entrench");
    public static readonly AbilityId Conjure = new("test-conjure");
    public static readonly AbilityId Spikes = new("test-spikes");
    public static readonly AbilityId Rot = new("test-rot");
    public static readonly AbilityId Fury = new("test-fury");
    public static readonly AbilityId Reinforce = new("test-reinforce");
    public static readonly AbilityId Hush = new("test-hush");
    public static readonly AbilityId Formation = new("test-formation");
    public static readonly AbilityId Reemerge = new("test-reemerge");
    public static readonly AbilityId Fuse = new("test-fuse");
    public static readonly AbilityId Daze = new("test-daze");
    public static readonly AbilityId Alight = new("test-alight");
    public static readonly AbilityId Spot = new("test-spot");
    public static readonly AbilityId Lookout = new("test-lookout");
    public static readonly AbilityId Inspire = new("test-inspire");
    public static readonly AbilityId Aid = new("test-aid");
    public static readonly AbilityId Shells = new("test-shells");
    public static readonly AbilityId Rearm = new("test-rearm");
    public static readonly AbilityId Shrapnel = new("test-shrapnel");
    public static readonly AbilityId Champion = new("test-champion");
    public static readonly AbilityId Stash = new("test-stash");
    public static readonly AbilityId Bastion = new("test-bastion");
    public static readonly AbilityId Heights = new("test-heights");
    public static readonly AbilityId Rise = new("test-rise");
    public static readonly AbilityId Yield = new("test-yield");
    public static readonly AbilityId Devotion = new("test-devotion");
    public static readonly AbilityId Grapple = new("test-grapple");
    public static readonly AbilityId Phase = new("test-phase");
    public static readonly AbilityId Vault = new("test-vault");
    public static readonly AbilityId Spill = new("test-spill");
    public static readonly AbilityId Haul = new("test-haul");
    public static readonly AbilityId Yoke = new("test-yoke");
    public static readonly AbilityId Hitch = new("test-hitch");
    public static readonly AbilityId Wither = new("test-wither");
    public static readonly AbilityId Hatch = new("test-hatch");
    public static readonly AbilityId HatchNow = new("test-hatch-now");
    public static readonly AbilityId HatchFar = new("test-hatch-far");
    public static readonly AbilityId Fling = new("test-fling");
    public static readonly AbilityId DreadWide = new("test-dread-wide");
    public static readonly AbilityId Awe = new("test-awe");
    public static readonly AbilityId Latch = new("test-latch");
    public static readonly AbilityId Fade = new("test-fade");
    public static readonly AbilityId Shelf = new("test-shelf");
    public static readonly AbilityId Barter = new("test-barter");
    public static readonly AbilityId Haggle = new("test-haggle");
    public static readonly AbilityId HallBuilding = new("test-hall-building");
    public static readonly AbilityId TowerBuilding = new("test-tower-building");
    public static readonly AbilityId MineBuilding = new("test-mine-building");
    public static readonly AbilityId ShrineBuilding = new("test-shrine-building");
    public static readonly AbilityId MarkerBuilding = new("test-marker-building");
    public static readonly AbilityId InProduction = new("test-in-production");
    public static readonly AbilityId Raise = new("test-raise");
    public static readonly AbilityId Parapet = new("test-parapet");
    public static readonly AbilityId Stairway = new("test-stairway");
    public static readonly AbilityId Overlook = new("test-overlook");
    public static readonly AbilityId Garrison = new("test-garrison");
    public static readonly AbilityId Gateway = new("test-gateway");
    public static readonly AbilityId Assemble = new("test-assemble");
    public static readonly AbilityId RigAssembling = new("test-rig-assembling");
    public static readonly AbilityId TurretAssembling = new("test-turret-assembling");
    public static readonly AbilityId Man = new("test-man");
    public static readonly AbilityId Fix = new("test-fix");
    public static readonly AbilityId RigMachine = new("test-rig-machine");
    public static readonly AbilityId TurretMachine = new("test-turret-machine");
    public static readonly AbilityId TakeAim = new("test-take-aim");
    public static readonly AbilityId Lunge = new("test-lunge");
    public static readonly AbilityId Volley = new("test-volley");
    public static readonly AbilityId Bombardment = new("test-bombardment");
    public static readonly AbilityId Sound = new("test-sound");
    public static readonly AbilityId Listen = new("test-listen");
    public static readonly AbilityId MastBuilding = new("test-mast-building");
    public static readonly AbilityId Generate = new("test-generate");
    public static readonly AbilityId Conduct = new("test-conduct");
    public static readonly AbilityId Depend = new("test-depend");
    public static readonly AbilityId Stoke = new("test-stoke");
    public static readonly AbilityId Recharge = new("test-recharge");
    public static readonly AbilityId Rewire = new("test-rewire");
    public static readonly AbilityId ConductFar = new("test-conduct-far");
    public static readonly AbilityId RechargeFar = new("test-recharge-far");
    public static readonly AbilityId Procession = new("test-procession");
    public static readonly AbilityId Overhaul = new("test-overhaul");
    public static readonly AbilityId Barrage = new("test-barrage");
    public static readonly AbilityId Insulate = new("test-insulate");

    public static readonly ResearchId Sharpening = new("test-sharpening");
    public static readonly ResearchId Masonry = new("test-masonry");
    public static readonly ResearchId Rope = new("test-rope");
    public static readonly ResearchId Smoke = new("test-smoke");
    public static readonly ResearchId Brood = new("test-brood");
    public static readonly ResearchId Piercing = new("test-piercing");
    public static readonly ResearchId Medicine = new("test-medicine");
    public static readonly ResearchId Wiring = new("test-wiring");

    public static readonly BehaviourId RallyBuff = new("test-rally-buff");
    public static readonly BehaviourId FrenzyAttack = new("test-frenzy-attack");
    public static readonly BehaviourId Poison = new("test-poison");
    public static readonly BehaviourId Ward = new("test-ward");
    public static readonly BehaviourId Dreaded = new("test-dreaded");
    public static readonly BehaviourId Hexed = new("test-hexed");
    public static readonly BehaviourId Crippled = new("test-crippled");
    public static readonly BehaviourId Plagued = new("test-plagued");
    public static readonly BehaviourId Bound = new("test-bound");
    public static readonly BehaviourId Weakened = new("test-weakened");
    public static readonly BehaviourId Guarded = new("test-guarded");
    public static readonly BehaviourId Elevated = new("test-elevated");
    public static readonly BehaviourId Rotting = new("test-rotting");
    public static readonly BehaviourId Furious = new("test-furious");
    public static readonly BehaviourId Reinforced = new("test-reinforced");
    public static readonly BehaviourId InFormation = new("test-in-formation");
    public static readonly BehaviourId Reemerging = new("test-reemerging");
    public static readonly BehaviourId Fused = new("test-fused");
    public static readonly BehaviourId Dazed = new("test-dazed");
    public static readonly BehaviourId AlightingWait = new("test-alighting-wait");
    public static readonly BehaviourId Alighting = new("test-alighting");
    public static readonly BehaviourId Alit = new("test-alit");
    public static readonly BehaviourId Spotted = new("test-spotted");
    public static readonly BehaviourId Watchful = new("test-watchful");
    public static readonly BehaviourId Inspired = new("test-inspired");
    public static readonly BehaviourId ShellsAmmunition = new("test-shells-ammunition");
    public static readonly BehaviourId Rearmed = new("test-rearmed");
    public static readonly BehaviourId ShrapnelBuff = new("test-shrapnel-buff");
    public static readonly BehaviourId Greedy = new("test-greedy");
    public static readonly BehaviourId ChampionBuff = new("test-champion-buff");
    public static readonly BehaviourId CoreBuff = new("test-core-buff");
    public static readonly BehaviourId StashIncome = new("test-stash-income");
    public static readonly BehaviourId ShelfIncome = new("test-shelf-income");
    public static readonly BehaviourId BarterIncome = new("test-barter-income");
    public static readonly BehaviourId HaggleIncome = new("test-haggle-income");
    public static readonly BehaviourId Bartering = new("test-bartering");
    public static readonly BehaviourId CoreIncome = new("test-core-income");
    public static readonly BehaviourId MineIncome = new("test-mine-income");
    public static readonly BehaviourId ShrineIncome = new("test-shrine-income");
    public static readonly BehaviourId TowerHighGround = new("test-tower-high-ground");
    public static readonly BehaviourId TowerAscendable = new("test-tower-ascendable");
    public static readonly BehaviourId MoundHighGround = new("test-mound-high-ground");
    public static readonly BehaviourId MoundAscendable = new("test-mound-ascendable");
    public static readonly BehaviourId RampartHighGround = new("test-rampart-high-ground");
    public static readonly BehaviourId StepsAscendable = new("test-steps-ascendable");
    public static readonly BehaviourId BelfryHighGround = new("test-belfry-high-ground");
    public static readonly BehaviourId KeepHighGround = new("test-keep-high-ground");
    public static readonly BehaviourId GatehouseHighGround = new("test-gatehouse-high-ground");
    public static readonly BehaviourId GatehouseAscendable = new("test-gatehouse-ascendable");
    public static readonly BehaviourId Overlooking = new("test-overlooking");
    public static readonly BehaviourId Garrisoned = new("test-garrisoned");
    public static readonly BehaviourId Grappling = new("test-grappling");
    public static readonly BehaviourId Phasing = new("test-phasing");
    public static readonly BehaviourId Vaulting = new("test-vaulting");
    public static readonly BehaviourId Muddied = new("test-muddied");
    public static readonly BehaviourId PuddleSettling = new("test-puddle-settling");
    public static readonly BehaviourId PuddleSettled = new("test-puddle-settled");
    public static readonly BehaviourId CartTether = new("test-cart-tether");
    public static readonly BehaviourId Hitched = new("test-hitched");
    public static readonly BehaviourId CartFate = new("test-cart-fate");
    public static readonly BehaviourId CartTrail = new("test-cart-trail");
    public static readonly BehaviourId EmberFading = new("test-ember-fading");
    public static readonly BehaviourId Withering = new("test-withering");
    public static readonly BehaviourId Decaying = new("test-decaying");
    public static readonly BehaviourId LeechTether = new("test-leech-tether");
    public static readonly BehaviourId Latched = new("test-latched");
    public static readonly BehaviourId Latching = new("test-latching");
    public static readonly BehaviourId Faded = new("test-faded");
    public static readonly BehaviourId Goaded = new("test-goaded");
    public static readonly BehaviourId HallBuildable = new("test-hall-buildable");
    public static readonly BehaviourId TowerBuildable = new("test-tower-buildable");
    public static readonly BehaviourId MineBuildable = new("test-mine-buildable");
    public static readonly BehaviourId ShrineBuildable = new("test-shrine-buildable");
    public static readonly BehaviourId MarkerBuildable = new("test-marker-buildable");
    public static readonly BehaviourId InProductionBuildable = new("test-in-production-buildable");
    public static readonly BehaviourId RigBuildable = new("test-rig-buildable");
    public static readonly BehaviourId TurretBuildable = new("test-turret-buildable");
    public static readonly BehaviourId Manning = new("test-manning");
    public static readonly BehaviourId Fixed = new("test-fixed");
    public static readonly BehaviourId Hastened = new("test-hastened");
    public static readonly BehaviourId Fixing = new("test-fixing");
    public static readonly BehaviourId RigCrew = new("test-rig-crew");
    public static readonly BehaviourId RigUnmanned = new("test-rig-unmanned");
    public static readonly BehaviourId TurretCrew = new("test-turret-crew");
    public static readonly BehaviourId TurretUnmanned = new("test-turret-unmanned");
    public static readonly BehaviourId AimedAt = new("test-aimed-at");
    public static readonly BehaviourId BlastComing = new("test-blast-coming");
    public static readonly BehaviourId Loading = new("test-loading");
    public static readonly BehaviourId Pinging = new("test-pinging");
    public static readonly BehaviourId Echoing = new("test-echoing");
    public static readonly BehaviourId MastBuildable = new("test-mast-buildable");
    public static readonly BehaviourId Generating = new("test-generating");
    public static readonly BehaviourId Conducting = new("test-conducting");
    public static readonly BehaviourId Depending = new("test-depending");
    public static readonly BehaviourId Starved = new("test-starved");
    public static readonly BehaviourId StokeCold = new("test-stoke-cold");
    public static readonly BehaviourId Shielded = new("test-shielded");
    public static readonly BehaviourId Entrenching = new("test-entrenching");
    public static readonly BehaviourId Entrenched = new("test-entrenched");
    public static readonly BehaviourId Conjured = new("test-conjured");
    public static readonly BehaviourId ImageHurt = new("test-image-hurt");
    public static readonly BehaviourId ImageBurst = new("test-image-burst");
    public static readonly BehaviourId ImageFading = new("test-image-fading");
    public static readonly BehaviourId Shaken = new("test-shaken");
    public static readonly BehaviourId StokeIncome = new("test-stoke-income");
    public static readonly BehaviourId StokeArmour = new("test-stoke-armour");
    public static readonly BehaviourId Recharged = new("test-recharged");
    public static readonly BehaviourId ConductingFar = new("test-conducting-far");
    public static readonly BehaviourId ProcessionBuff = new("test-procession-buff");
    public static readonly BehaviourId ChapelSilent = new("test-chapel-silent");
    public static readonly BehaviourId ChapelMorale = new("test-chapel-morale");

    #endregion

    #region Entities

    private static IEnumerable<Data.Unit> Units() =>
    [
        // Builder: builds structures with helpers, tends one (heals it every turn), and reinforces one (its buff gives at
        // the next planning phase's start, taken back if the builder is interrupted or destroyed: like the Slave's Repair)
        TestBlueprints.Unit(Builder.ToString(), health: 6, movement: 4, initiative: 2, vision: 5, meleeAttack: 1,
            abilities: [InProduction, Construct, Tend, Reinforce]),
        // Melee unit with a self-buff, an extra attack, an on-hit passive, a destroying planning ability and a toggle with
        // a cost and a cooldown, whose buff ends as if its duration ran out when switched off
        TestBlueprints.Unit(Fighter.ToString(), health: 10, movement: 3, initiative: 5, vision: 6, meleeAttack: 3,
            abilities: [InProduction, Rally, Focus, Frenzy, Venom, Smite, Fury]),
        // Ranged unit with targeted damage (flat with a bonus, health-scaled, a special damage type), spills puddles
        TestBlueprints.Unit(Archer.ToString(), health: 6, movement: 3, initiative: 4, vision: 7, rangedAttack: 2,
            rangedDistance: 4, abilities: [InProduction, Strike, Drain, Pierce, Spill],
            attributes: [ActorAttribute.Ranged]),
        // Size 2, armoured and shielded; shakes the ground around a tile it targets, and shoves the units along one of its
        // sides like the ram: this after any move, the shaking only after a step
        new Data.Unit(Brute, "Brute", "",
        [
            new CombatStat(12, true, StatType.Health), new CombatStat(4, true, StatType.Shields),
            new CombatStat(2, false, StatType.MeleeArmour), new CombatStat(1, false, StatType.RangedArmour),
            new CombatStat(2, true, StatType.Movement, allowsOverflow: true),
            new CombatStat(3, true, StatType.Initiative),
            new CombatStat(4, false, StatType.Vision, minAmount: 1), new AttackStat("Smash", 4, AttackType.Melee, 1, 1)
        ], FactionId.Revelators, [ActorAttribute.Armoured], [InProduction, Brace, Quake, Shove], 2),
        // Its action ends with a blast hurting every unit next to it, its own player's too; or it scorches only the
        // enemies next to it; in the planning phase it goads a unit into attacking in its action; in its action it hushes
        // an enemy (silences it) or dazes one (fully disables it, like the UEE's mounting Horrior or idle machines)
        TestBlueprints.Unit(Bomber.ToString(), health: 4, movement: 2, initiative: 3, vision: 4, meleeAttack: 1,
            abilities: [InProduction, Blast, Scorch, Goad, Hush, Daze]),
        // Climbs down from any high ground, at an extra cost, and up onto adjacent high ground (arriving at the end of
        // the action phase), once its player has the research (like Camou)
        TestBlueprints.Unit(Scout.ToString(), health: 6, movement: 4, initiative: 4, vision: 5, meleeAttack: 1,
            abilities: [InProduction, Grapple, Vault]),
        // Born with a cart on its tile, tethered to it, which it drags along and which stands for it when aimed at or
        // damaged (like Pyre and its cargo); armoured; once its player has the research, it moves through units (like
        // Pyre's Phantom Menace)
        new Data.Unit(Hauler, "Hauler", "",
        [
            new CombatStat(8, true, StatType.Health), new CombatStat(1, false, StatType.MeleeArmour),
            new CombatStat(1, false, StatType.RangedArmour),
            new CombatStat(6, true, StatType.Movement, allowsOverflow: true),
            new CombatStat(3, true, StatType.Initiative), new CombatStat(5, false, StatType.Vision, minAmount: 1),
            new AttackStat("Shove", 1, AttackType.Melee, 1, 1)
        ], FactionId.Revelators, [ActorAttribute.Armoured], [InProduction, Haul, Phase]),
        // Hitches an adjacent unit of its own to itself, which it then drags along (a tethered unit, like Parasite's grasp)
        TestBlueprints.Unit(Drover.ToString(), health: 10, movement: 5, initiative: 5, vision: 5, meleeAttack: 1,
            abilities: [InProduction, Hitch]),
        // The hauler's 2×2 kind: born under a wagon of its size, which it drags along (a larger follower)
        new Data.Unit(Ox, "Ox", "",
        [
            new CombatStat(12, true, StatType.Health), new CombatStat(6, true, StatType.Movement, allowsOverflow: true),
            new CombatStat(2, true, StatType.Initiative), new CombatStat(5, false, StatType.Vision, minAmount: 1),
            new AttackStat("Butt", 1, AttackType.Melee, 1, 1)
        ], FactionId.Revelators, [], [InProduction, Yoke, Phase], size: 2),
        // Size 3; shoves the units along the side of it the targeted tile is on a tile away with its melee damage (more
        // against the armoured), hurting more those it can't move (like Big Bad Bull's Unleash the Rage), and sends a
        // shockwave pushing the enemies around a tile away from it; acts last
        new Data.Unit(Ram, "Ram", "",
        [
            new CombatStat(20, true, StatType.Health), new CombatStat(3, true, StatType.Movement, allowsOverflow: true),
            new CombatStat(1, true, StatType.Initiative), new CombatStat(5, false, StatType.Vision, minAmount: 1),
            new AttackStat("Horns", 3, AttackType.Melee, 1, 1, ActorAttribute.Armoured, 2)
        ], FactionId.Revelators, [], [InProduction, Shove, Shockwave], size: 3),
        // Hurt at the end of each of its actions, 1 more each time, until it dies (like the Roach's Degrading Carapace)
        TestBlueprints.Unit(Grub.ToString(), health: 7, movement: 3, initiative: 4, vision: 4, meleeAttack: 1,
            abilities: [Wither]),
        // Size 2; creates a grub on a tile around it when the planning phase ends (like the Mummy's Spawn Roach), and a
        // brute at once in the action phase; once its player has the research, it hatches farther (like Leap of Hunger)
        TestBlueprints.Unit(Spawner.ToString(), health: 12, movement: 2, size: 2, initiative: 3, vision: 5,
            meleeAttack: 1, abilities: [Hatch, HatchNow, Fling], faction: FactionId.Revelators),
        // Its melee touch (1 damage, as an attack never deals less) seizes an enemy unit: it leaps onto the unit and the
        // two stand on its tiles as one body, blocking everyone (like Parasite's Paralysing Grasp); never three on one
        // tile: a seized unit or a seizing leech isn't seized, and a seized leech seizes nobody
        new Data.Unit(Leech, "Leech", "",
        [
            new CombatStat(6, true, StatType.Health), new CombatStat(4, true, StatType.Movement, allowsOverflow: true),
            new CombatStat(7, true, StatType.Initiative), new CombatStat(5, false, StatType.Vision, minAmount: 1),
            new AttackStat("Touch", 1, AttackType.Melee, 1, 1)
        ], FactionId.Revelators, [], [InProduction, Latch]),
        // Faction B's 2×2 unit, to be seized; it can fade, letting every unit through
        new Data.Unit(Tusker, "Tusker", "",
        [
            new CombatStat(14, true, StatType.Health), new CombatStat(3, true, StatType.Movement, allowsOverflow: true),
            new CombatStat(2, true, StatType.Initiative), new CombatStat(5, false, StatType.Vision, minAmount: 1),
            new AttackStat("Gore", 2, AttackType.Melee, 1, 1)
        ], FactionId.Uee, [], [InProduction, Fade], size: 2),
        // Faction B's formation fighter: armoured, more so while another hoplite of its player or an ally stands next to
        // it, corners included, at any level (like the Horrior's Expert Formation)
        new Data.Unit(Hoplite, "Hoplite", "",
        [
            new CombatStat(8, true, StatType.Health), new CombatStat(1, false, StatType.MeleeArmour),
            new CombatStat(1, false, StatType.RangedArmour),
            new CombatStat(3, true, StatType.Movement, allowsOverflow: true),
            new CombatStat(3, true, StatType.Initiative), new CombatStat(5, false, StatType.Vision, minAmount: 1),
            new AttackStat("Spear", 2, AttackType.Melee, 1, 1)
        ], FactionId.Uee, [ActorAttribute.Armoured], [InProduction, Formation]),
        // Faction B's 2×2 protector: takes half of the melee and ranged damage done to the other units of its side within
        // 2 of it, each warden half of the hit as it comes in, through its armour (like the Vessel's Absorbent Field)
        new Data.Unit(Warden, "Warden", "",
        [
            new CombatStat(30, true, StatType.Health), new CombatStat(1, false, StatType.RangedArmour),
            new CombatStat(4, true, StatType.Movement, allowsOverflow: true),
            new CombatStat(4, true, StatType.Initiative), new CombatStat(6, false, StatType.Vision, minAmount: 1),
            new AttackStat("Bump", 1, AttackType.Melee, 1, 1)
        ], FactionId.Uee, [], [InProduction, Aegis, Entrench], size: 2),
        // Entrenches as the warden does, 1×1
        new Data.Unit(Bannerman, "Bannerman", "",
        [
            new CombatStat(10, true, StatType.Health), new CombatStat(0, false, StatType.MeleeArmour),
            new CombatStat(0, false, StatType.RangedArmour), new CombatStat(4, true, StatType.Movement, allowsOverflow: true),
            new CombatStat(5, true, StatType.Initiative), new CombatStat(6, false, StatType.Vision, minAmount: 1),
            new AttackStat("Pole", 1, AttackType.Melee, 1, 1)
        ], FactionId.Uee, [], [InProduction, Entrench]),
        // Puts an image of an enemy unit near it (like the Omen's Rendition)
        TestBlueprints.Unit(Conjurer.ToString(), health: 10, movement: 4, initiative: 6, vision: 12, meleeAttack: 8,
            rangedAttack: 4, rangedDistance: 5, abilities: [InProduction, Conjure]),
        // Hits hard, near and far
        TestBlueprints.Unit(Crusher.ToString(), health: 30, movement: 6, initiative: 6, vision: 10, meleeAttack: 9,
            rangedAttack: 5, rangedDistance: 4, abilities: [InProduction, Smite], faction: FactionId.Revelators),
        // Faction B's fragile rider: when it dies, a hoplite reemerges on its tile, or next to it when that is taken
        // (like the Surfer's Dismount, nothing disables it); it can
        // alight, turning into a hoplite in its place after a wait, unable to act meanwhile (like the Horrior's Mount)
        TestBlueprints.Unit(Rider.ToString(), health: 2, movement: 6, initiative: 5, vision: 5, meleeAttack: 1,
            abilities: [InProduction, Reemerge, Alight]),
        // Faction A's sapper: it blows up when it dies, hurting every unit next to it, and its melee attack blows it up
        // (like the Gorger's Fanatic Detonation)
        TestBlueprints.Unit(Sapper.ToString(), health: 4, movement: 3, initiative: 3, vision: 4, meleeAttack: 1,
            abilities: [InProduction, Fuse], faction: FactionId.Revelators),
        // Faction B's spotter: its ranged hits mark the enemy units they hit; another kind of unit's attack on a marked
        // unit, from the marked unit's enemies, consumes the mark for extra melee damage dealt by the spotter (like the
        // Marksman's Critical Mark)
        TestBlueprints.Unit(Spotter.ToString(), health: 6, movement: 3, initiative: 6, vision: 7, meleeAttack: 1,
            rangedAttack: 2, rangedDistance: 4, abilities: [InProduction, Spot], attributes: [ActorAttribute.Ranged]),
        // Faction B's captain: sees farther from its birth on; in its action it can lead an adjacent ranged unit of its
        // player or an ally, whose ranged attack reaches one tile farther until the end of that unit's next action or
        // until the two are no longer adjacent; with medicine, at each planning phase's start it heals the units of its
        // player and allies next to it (like the Hawk's Tactical Goggles, Leadership and Health Kit)
        TestBlueprints.Unit(Captain.ToString(), health: 6, movement: 4, initiative: 5, vision: 3, meleeAttack: 1,
            abilities: [InProduction, Lookout, Inspire, Aid]),
        // Faction B's grenadier: two shells for its ranged attacks, each one hitting its target and splashing every unit
        // of any player on its tiles or next to them, as one area hit; no ranged attack without a shell; its action can
        // go to reloading (like the Mortar's Deadly Ammunition and Reload); once its player has the research, its ranged
        // attacks ignore their target's armour (like Piercing Blast). Acts first
        TestBlueprints.Unit(Grenadier.ToString(), health: 8, movement: 3, initiative: 8, vision: 7, meleeAttack: 1,
            rangedAttack: 3, rangedDistance: 4, abilities: [InProduction, Shells, Rearm, Shrapnel],
            attributes: [ActorAttribute.Ranged]),
        // Faction B's mechanic: assembles machines on the tiles its melee attack reaches (by level and path), helped by
        // other mechanics up to each machine's limit, each adding its player's production (like the Engineer's
        // Assemble Machine), mans a machine it reaches, leaving the game (like the Engineer's Operate), and fixes a
        // hurt structure or machine it reaches, or takes a turn off a rider's alighting, at the next planning phase's
        // start (like the Engineer's Repair)
        TestBlueprints.Unit(Mechanic.ToString(), health: 6, movement: 4, initiative: 3, vision: 5, meleeAttack: 1,
            abilities: [InProduction, Assemble, Man, Fix]),
        // A 2×2 machine assembled on unoccupied low ground by up to 3 mechanics, fully disabled until 2 man it (like the
        // Cannon)
        TestBlueprints.Unit(Rig.ToString(), health: 10, movement: 1, initiative: 2, vision: 5, rangedAttack: 3,
            rangedDistance: 5, size: 2, abilities: [RigAssembling, RigMachine], attributes: [ActorAttribute.Ranged]),
        // A machine assembled only onto a belfry's or a keep's high ground, by 1 mechanic, manned by 1, whose
        // ranged attack aims at a new target and hits one it aimed at (like the Ballista)
        new Data.Unit(Turret, "Turret", "",
        [
            new CombatStat(6, true, StatType.Health), new CombatStat(0, true, StatType.Movement, allowsOverflow: true),
            new CombatStat(2, true, StatType.Initiative), new CombatStat(5, false, StatType.Vision, minAmount: 1),
            new AttackStat("Bolt", 2, AttackType.Ranged, 1, 4)
        ], FactionId.Uee, [ActorAttribute.Ranged], [TurretAssembling, TurretMachine, TakeAim]),
        // Abilities stand in for both its attacks: a lunge farther than its melee attack, falling back to it while cooling
        // down, and a volley as far as its ranged attack
        TestBlueprints.Unit(Duellist.ToString(), health: 12, movement: 3, initiative: 5, vision: 6, meleeAttack: 3,
            rangedAttack: 2, rangedDistance: 4, abilities: [InProduction, Lunge, Volley]),
        // Aims like the turret, on foot
        TestBlueprints.Unit(Arbalest.ToString(), health: 6, movement: 2, initiative: 2, vision: 6, rangedAttack: 2,
            rangedDistance: 4, abilities: [InProduction, TakeAim]),
        // A 2×2 unit whose ranged attack marks a tile, also one it doesn't see, and blasts it at the end of its next
        // action, which goes to loading (like the Cannon's Heat Up); hits structures harder
        new Data.Unit(Bombard, "Bombard", "",
        [
            new CombatStat(10, true, StatType.Health), new CombatStat(2, true, StatType.Movement, allowsOverflow: true),
            new CombatStat(9, true, StatType.Initiative), new CombatStat(3, false, StatType.Vision, minAmount: 1),
            new AttackStat("Shell", 3, AttackType.Ranged, 1, 6, ActorAttribute.Structure, 4)
        ], FactionId.Uee, [ActorAttribute.Ranged], [InProduction, Bombardment], size: 2),
        // Can't move or attack: shows its player a tile and those adjacent to it through the next planning phase and, once
        // its player has the research, where the enemy units around it stood in the fog when the planning phase started
        // (like the Radar)
        new Data.Unit(Sounder, "Sounder", "",
        [
            new CombatStat(10, true, StatType.Health), new CombatStat(0, true, StatType.Movement),
            new CombatStat(9, true, StatType.Initiative), new CombatStat(2, false, StatType.Vision, minAmount: 1)
        ], FactionId.Uee, [ActorAttribute.Mechanical], [InProduction, Sound, Listen]),
        // Depends on current as the kiln does, and rallies itself (a unit, as the Radar)
        TestBlueprints.Unit(Tram.ToString(), health: 10, movement: 4, initiative: 3, vision: 3, meleeAttack: 1,
            abilities: [InProduction, Depend, Rally]),
        // Faction A's key unit: an aura, healing, silencing, resources; the game is lost when it dies
        TestBlueprints.Unit(Leader.ToString(), health: 15, movement: 3, initiative: 6, vision: 6, meleeAttack: 2,
            abilities: [Champion, Stash, Dread, Mend, Hex, Tithe, Plague, Awe])
    ];

    private static List<Data.Stat> StructureStats(int health, int vision) =>
    [
        new CombatStat(health, true, StatType.Health), new CombatStat(1, false, StatType.MeleeArmour),
        new CombatStat(1, false, StatType.RangedArmour), new CombatStat(vision, false, StatType.Vision, minAmount: 1)
    ];

    private static IEnumerable<Data.Structure> Structures() =>
    [
        // Faction B's key structure: the game is lost when it is destroyed; it researches
        new(Core, "Core", "", StructureStats(30, 5), FactionId.Uee, [ActorAttribute.Structure],
            [Bastion, Study], size: new Vector2Int(2, 2)),
        // Multi-tile, rotatable, with a walkable area units are produced into
        new(Hall, "Hall", "", StructureStats(40, 4), FactionId.Revelators,
            [ActorAttribute.Structure], [HallBuilding, Train],
            size: new Vector2Int(3, 3), walkableAreas: [new Area(new Vector2Int(1, 0), new Vector2Int(1, 3))]),
        // High ground with an ascendable path locked for enemies (like the Outpost)
        new(Tower, "Tower", "", StructureStats(30, 6), FactionId.Uee, [ActorAttribute.Structure],
            [TowerBuilding, Heights], size: new Vector2Int(2, 3)),
        // High ground anyone can step onto from its walkable side (like a Citadel), with almost no vision of its own
        new(Mound, "Mound", "", StructureStats(30, 1), FactionId.Uee, [ActorAttribute.Structure], [Rise],
            size: new Vector2Int(3, 3), walkableAreas: [new Area(new Vector2Int(2, 0), new Vector2Int(1, 3))]),
        // Income on a material tile, with a helper limit
        new(Mine, "Mine", "", StructureStats(20, 2), FactionId.Revelators,
            [ActorAttribute.Structure], [MineBuilding, Yield], size: new Vector2Int(1, 1)),
        // Faction resource income
        new(Shrine, "Shrine", "", StructureStats(20, 2), FactionId.Uee,
            [ActorAttribute.Structure], [ShrineBuilding, Devotion], size: new Vector2Int(1, 1)),
        // Without a build time (only a consumable cost): complete at once; carries the dread aura too (an aura owner
        // that isn't a key entity)
        new(Marker, "Marker", "", StructureStats(5, 1), FactionId.Uee,
            [ActorAttribute.Structure], [MarkerBuilding, Dread], size: new Vector2Int(1, 1)),
        // Its planning-phase instant heals the units around it, the adjacent ones more but weakened (like the Obelisk's
        // Celestium Discharge)
        new(Beacon, "Beacon", "", StructureStats(20, 4), FactionId.Revelators, [ActorAttribute.Structure], [Pulse],
            size: new Vector2Int(2, 2)),
        // Rotatable 2×1, placed at once like the marker: an aura around its first tile's end and spikes around the
        // other end, both custom areas turning with it (like the Barricade's Protective Shield and Caltrops); switched on,
        // it rots, hurting itself at each action phase's start until switched off (like the Barricade's Decompose)
        new(Palisade, "Palisade", "", StructureStats(20, 2), FactionId.Revelators, [ActorAttribute.Structure],
            [MarkerBuilding, Guard, Spikes, Rot], size: new Vector2Int(2, 1)),
        // Holds 4 stored resources and exchanges them, one exchange at a time (like the Shack's weapon exchange)
        new(Market, "Market", "", StructureStats(20, 2), FactionId.Revelators, [ActorAttribute.Structure],
            [Shelf, Barter, Haggle], size: new Vector2Int(1, 1)),
        // Raises fortifications anywhere on the low ground, without an action, any number in a planning phase (like
        // the Battery Core's builds of walls, stairs and towers)
        new(Yard, "Yard", "", StructureStats(20, 2), FactionId.Uee, [ActorAttribute.Structure], [Raise],
            size: new Vector2Int(1, 1)),
        // 1×1 high ground without a path of its own: units come up from steps or another rampart next to it; it gives
        // the shared high ground buff (like the Wall)
        new(Rampart, "Rampart", "", StructureStats(20, 2), FactionId.Uee, [ActorAttribute.Structure],
            [MarkerBuilding, Parapet], size: new Vector2Int(1, 1)),
        // A rotatable 2×1 path up onto the high ground next to it that never closes (like the Stairs)
        new(Steps, "Steps", "", StructureStats(20, 2), FactionId.Uee, [ActorAttribute.Structure],
            [MarkerBuilding, Stairway], size: new Vector2Int(2, 1)),
        // 1×1 high ground whose collision search gives every unit on top its own buff in place of the shared one: +2
        // vision, +1 ranged distance and +1 ranged damage (like the Watchtower's Vantage Point)
        new(Belfry, "Belfry", "", StructureStats(20, 2), FactionId.Uee, [ActorAttribute.Structure],
            [MarkerBuilding, Overlook], size: new Vector2Int(1, 1)),
        // 2×2 high ground whose own buff gives every unit on top +1 ranged armour, +1 vision and +1 ranged distance (like
        // the Bastion's Battlement)
        new(Keep, "Keep", "", StructureStats(40, 2), FactionId.Uee, [ActorAttribute.Structure],
            [MarkerBuilding, Garrison], size: new Vector2Int(2, 2)),
        // 1×3 high ground whose middle is a locked path through and up (like the Gate): its side comes onto it from the
        // low ground; an enemy unit alone on it (come down from walls next to it) opens it for everyone, until its side
        // alone locks it again
        new(Gatehouse, "Gatehouse", "", StructureStats(30, 2), FactionId.Uee, [ActorAttribute.Structure],
            [MarkerBuilding, Gateway], size: new Vector2Int(1, 3)),
        // Creates current within 2 of it, for its side, and gives essence (like the UEE's cores)
        new(Dynamo, "Dynamo", "", StructureStats(20, 6), FactionId.Uee, [ActorAttribute.Structure], [Generate],
            size: new Vector2Int(2, 2)),
        // Raised only on current, which it passes on farther, within 3 of it, while it comes to it, and which it depends
        // on itself; gives back a shield to everyone of its side within 3 as each planning phase starts; both reach 5 once
        // its player has the research (like the Power Pole)
        new(Mast, "Mast", "", StructureStats(5, 4), FactionId.Uee, [ActorAttribute.Structure],
            [MastBuilding, Conduct, Depend, Recharge, Rewire], size: new Vector2Int(1, 1)),
        // Depends on current: without it, at each action phase's start it loses 3 health, past its shields, and its
        // abilities until the current is back (like the UEE's structures); with it, an income and
        // armour, switched at once (like the Collector's and the Extractor's)
        new(Kiln, "Kiln", "", [..StructureStats(10, 4), new CombatStat(6, true, StatType.Shields)], FactionId.Uee,
            [ActorAttribute.Structure], [MastBuilding, Depend, Stoke, Pulse], size: new Vector2Int(1, 1)),
        // Gives the units of its side around it, on both levels, 2 movement in each action phase, and with current a point
        // of morale (like the Temple)
        new(Chapel, "Chapel", "", StructureStats(20, 4), FactionId.Uee, [ActorAttribute.Structure],
            [MastBuilding, Depend, Procession], size: new Vector2Int(1, 1)),
        // Depends on current and trains units inside it, as its action (like the Military Base and the Factory)
        new(Barracks, "Barracks", "", StructureStats(20, 4), FactionId.Uee, [ActorAttribute.Structure],
            [MastBuilding, Depend, Muster], size: new Vector2Int(3, 2),
            walkableAreas: [new Area(new Vector2Int(1, 0), new Vector2Int(2, 2))]),
        // Depends on current and researches (like the Armoury)
        new(Academy, "Academy", "", StructureStats(20, 4), FactionId.Uee, [ActorAttribute.Structure],
            [MastBuilding, Depend, Ponder], size: new Vector2Int(1, 1)),
        // A key structure like the core, creating current as the dynamo: its overhaul, paid over turns, turns it into its
        // prime, which goes on with what it was raising, gives a research and has more to use (like the UEE's Battery Core)
        new(Reactor, "Reactor", "", StructureStats(20, 6), FactionId.Uee, [ActorAttribute.Structure],
            [Overhaul, Bastion, Generate, Raise], size: new Vector2Int(2, 2)),
        new(ReactorPrime, "Reactor Prime", "", StructureStats(40, 6), FactionId.Uee, [ActorAttribute.Structure],
            [Bastion, Generate, Raise, Barrage, Insulate], size: new Vector2Int(2, 2))
    ];

    private static IEnumerable<Data.Doodad> Doodads() =>
    [
        // One puddle per tile; muddies every unit in it
        new(Puddle, "Puddle", "", onCollisionEffect: new EffectId("test-puddle-search"),
            collisionFilters: [new SpecificFlag(FilterFlag.Unit)], onlyOneCanExist: true),
        // Stands on its tile like a unit (allies pass, nobody stops on it); the hauler drags it, and it stands for the
        // hauler when aimed at or damaged
        new(Cart, "Cart", "", canBeAttacked: true, occupiesSpace: true, onlyOneCanExist: true),
        // The cart's 2×2 kind, hitched to the ox and leaving embers like the cart
        new(Wagon, "Wagon", "", size: 2, canBeAttacked: true, occupiesSpace: true, onlyOneCanExist: true),
        // Left by the cart on every tile it moves off (like Pyre's flames): hurts the units that come onto or over it or
        // start an action on it (the cart too, judged as its hauler), never when it appears; one ember per tile
        new(Ember, "Ember", "", onCollisionEffect: new EffectId("test-ember-search"),
            collisionFilters: [new SpecificFlag(FilterFlag.Unit)], onlyOneCanExist: true),
        // On the tile the bombard marked: seen by its player and their allies, blasting everything on the tile, on both
        // levels, with the attack the bombard had when it marked it
        new(BlastZone, "Blast Zone", "", statsCopiedFromSource: true, alliesCanStack: true),
        new(Ping, "Ping", "", size: 3, statsCopiedFromSource: true, alliesCanStack: true),
        // As large as who entrenched: protects its side within 2 of it, on both levels, until who entrenched starts its next
        // action or is gone (like the Vessel's Fortification)
        new(Bulwark, "Bulwark", "", periodicEffect: new EffectId("test-bulwark-search"), sizeCopiedFromSource: true,
            alliesCanStack: true),
        // The enemy unit's it is made of, standing in as it: as large, with its stats, hurting it by half of what it takes, for
        // two action phases or as long as that unit lives; destroyed before, it bursts around that unit (like the Omen's
        // Rendition)
        new(Image, "Image", "", canBeAttacked: true, occupiesSpace: true, statsCopiedFromSource: true,
            sizeCopiedFromSource: true),
        // One echo of each team per tile, seen only by its side, in the fog
        new(Echo, "Echo", "")
    ];

    #endregion

    #region Abilities

    private static IEnumerable<Data.Ability> Abilities() =>
    [
        new Data.Build(Construct, "Construct", "", new Circle(2), false,
        [
            new Selection<EntityId>(Mine, cost: [new Payment(Material, 4), new Payment(Essence, 80)]),
            new Selection<EntityId>(Hall, cost: [new Payment(Material, 10), new Payment(Essence, 30)]),
            new Selection<EntityId>(Tower, cost: [new Payment(Material, 8), new Payment(Essence, 30)],
                researchNeeded: [Masonry]),
            new Selection<EntityId>(Shrine, cost: [new Payment(Material, 5), new Payment(Essence, 20)],
                grayOutIfAlreadyExists: true),
            new Selection<EntityId>(Marker, cost: [new Payment(Material, 1)]),
            new Selection<EntityId>(Palisade, cost: [new Payment(Material, 1)])
        ], casterConsumesAction: true, canHelp: true, helpEfficiency: 0.5f),
        new Data.Build(Assemble, "Assemble", "", new AttackReach(AttackType.Melee), false,
        [
            new Selection<EntityId>(Rig, cost: [new Payment(Material, 2), new Payment(Essence, 120)]),
            new Selection<EntityId>(Turret, cost: [new Payment(Material, 1), new Payment(Essence, 30)])
        ], casterConsumesAction: true, canHelp: true, helpEfficiency: 1f),
        // Before the builds (abilities work in the content's order), so that theirs are still on their way to the reactor
        // when it is replaced
        new Data.Instant(Overhaul, TurnPhase.Planning, "Overhaul", "",
            [new EffectId("test-overhaul-research"), new EffectId("test-overhaul-create")],
            cost: [new Payment(Material, 4), new Payment(Essence, 130)]),
        new Data.Build(Raise, "Raise", "", new MapShape(), false,
        [
            new Selection<EntityId>(Rampart, cost: [new Payment(Material, 1)]),
            new Selection<EntityId>(Steps, cost: [new Payment(Material, 1)]),
            new Selection<EntityId>(Belfry, cost: [new Payment(Material, 1)]),
            new Selection<EntityId>(Keep, cost: [new Payment(Material, 1)]),
            new Selection<EntityId>(Gatehouse, cost: [new Payment(Material, 1)]),
            new Selection<EntityId>(Mast, cost: [new Payment(Material, 1), new Payment(Essence, 5)]),
            new Selection<EntityId>(Kiln, cost: [new Payment(Material, 1), new Payment(Essence, 5)]),
            new Selection<EntityId>(Barracks, cost: [new Payment(Material, 1), new Payment(Essence, 5)]),
            new Selection<EntityId>(Academy, cost: [new Payment(Material, 1), new Payment(Essence, 5)]),
            new Selection<EntityId>(Chapel, cost: [new Payment(Material, 1), new Payment(Essence, 200)])
        ]),
        // A structure's production: no action, no helping (like a core building), a fighter at once, an archer over turns
        new Data.Build(Train, "Train", "", new MapShape(), true,
        [
            new Selection<EntityId>(Fighter, cost: [new Payment(Material, 6), new Payment(Weapons, 1)]),
            new Selection<EntityId>(Archer, cost: [new Payment(Material, 2), new Payment(Essence, 60)]),
            new Selection<EntityId>(Brute, cost: [new Payment(Material, 4)])
        ]),
        new Data.Build(Muster, "Muster", "", new MapShape(), true,
        [
            new Selection<EntityId>(Archer, cost: [new Payment(Material, 2), new Payment(Essence, 100)]),
            new Selection<EntityId>(Brute, cost: [new Payment(Material, 4), new Payment(Essence, 100)]),
            new Selection<EntityId>(Mechanic, cost: [new Payment(Material, 2), new Payment(Essence, 100)])
        ], casterConsumesAction: true),
        new Data.Research(Ponder, "Ponder", "",
        [
            new Selection<ResearchId>(Masonry, cost: [new Payment(Material, 3), new Payment(Essence, 100)],
                grayOutIfAlreadyExists: true),
            new Selection<ResearchId>(Rope, cost: [new Payment(Material, 2), new Payment(Essence, 50)],
                grayOutIfAlreadyExists: true)
        ]),
        new Data.Research(Study, "Study", "",
        [
            new Selection<ResearchId>(Sharpening, cost: [new Payment(Material, 5)], grayOutIfAlreadyExists: true),
            new Selection<ResearchId>(Masonry, cost: [new Payment(Essence, 30)], grayOutIfAlreadyExists: true),
            new Selection<ResearchId>(Rope, cost: [new Payment(Material, 2)], grayOutIfAlreadyExists: true),
            new Selection<ResearchId>(Smoke, cost: [new Payment(Material, 2)], grayOutIfAlreadyExists: true),
            new Selection<ResearchId>(Brood, cost: [new Payment(Material, 2)], grayOutIfAlreadyExists: true),
            new Selection<ResearchId>(Piercing, cost: [new Payment(Material, 2)], grayOutIfAlreadyExists: true),
            new Selection<ResearchId>(Medicine, cost: [new Payment(Material, 2)], grayOutIfAlreadyExists: true),
            new Selection<ResearchId>(Wiring, cost: [new Payment(Material, 2)], grayOutIfAlreadyExists: true)
        ]),
        new Data.Instant(Rally, TurnPhase.Planning, "Rally", "", [new EffectId("test-rally-apply")],
            cooldown: EndsAt.EndOf.Second.ActionPhase),
        new Data.Instant(Focus, TurnPhase.Planning, "Focus", "", [new EffectId("test-rally-apply")],
            cost: [new Payment(Essence, 10)]),
        // An extra attack from birth, for the first action phases (like Doubleshot, which keeps it)
        new Data.Passive(Frenzy, "Frenzy", "", onBirthEffects: [new EffectId("test-frenzy-apply")]),
        new Data.Passive(Venom, "Venom", "", onHitEffects: [new EffectId("test-venom-damage"),
            new EffectId("test-venom-apply")], onHitAttackTypes: [AttackType.Melee]),
        new Data.Target(Smite, TurnPhase.Planning, "Smite", "", new Circle(30), [new EffectId("test-smite")]),
        new Data.Target(Strike, TurnPhase.Action, "Strike", "", new Circle(5), [new EffectId("test-strike")],
            researchNeeded: [Sharpening]),
        new Data.Target(Drain, TurnPhase.Action, "Drain", "", new Circle(4),
            [new EffectId("test-drain"), new EffectId("test-cripple-apply")]),
        new Data.Target(Pierce, TurnPhase.Action, "Pierce", "", new Circle(4),
            [new EffectId("test-pierce"), new EffectId("test-bound-apply")]),
        new Data.Instant(Brace, TurnPhase.Planning, "Brace", "", [new EffectId("test-ward-apply")]),
        new Data.Target(Quake, TurnPhase.Action, "Quake", "", new Circle(4), [new EffectId("test-quake-search")]),
        // Aimed at the tiles along each side of its user, whatever its size (the ram's 3×3, the brute's 2×2), no corners
        new Data.Target(Shove, TurnPhase.Action, "Shove", "", new SideLines(1, 0), [new EffectId("test-shove-search")],
            allowedAfterMoving: true),
        new Data.Target(Shockwave, TurnPhase.Action, "Shockwave", "", new Circle(5),
            [new EffectId("test-shockwave-search")]),
        new Data.Instant(Blast, TurnPhase.Action, "Blast", "", [new EffectId("test-blast-search")]),
        new Data.Instant(Scorch, TurnPhase.Action, "Scorch", "", [new EffectId("test-scorch-search")]),
        new Data.Target(Goad, TurnPhase.Planning, "Goad", "", new Circle(6), [new EffectId("test-goad-apply")]),
        new Data.Target(Tend, TurnPhase.Planning, "Tend", "", new Circle(30), [new EffectId("test-mend")],
            loops: true),
        new Data.Passive(Guard, "Guard", "", periodicSearchEffect: new EffectId("test-guard-search")),
        new Data.Target(Conjure, TurnPhase.Action, "Conjure", "", new Circle(9, 0),
            [new EffectId("test-conjured-apply")], pointAreaAfterTarget: new Circle(2, 0)),
        new Data.Instant(Entrench, TurnPhase.Action, "Entrench", "", [new EffectId("test-entrench-create")]),
        new Data.Passive(Aegis, "Aegis", "", periodicSearchEffect: new EffectId("test-aegis-search")),
        new Data.Passive(Formation, "Formation", "", periodicSearchEffect: new EffectId("test-formation-search")),
        new Data.Passive(Reemerge, "Reemerge", "", onBirthEffects: [new EffectId("test-reemerging-apply")],
            cannotBeDisabled: true),
        new Data.Passive(Fuse, "Fuse", "", onHitEffects: [new EffectId("test-fuse-destroy")],
            onHitAttackTypes: [AttackType.Melee], onBirthEffects: [new EffectId("test-fused-apply")], cannotBeDisabled: true),
        new Data.Passive(Spot, "Spot", "", onHitEffects: [new EffectId("test-spotted-apply")],
            onHitAttackTypes: [AttackType.Ranged]),
        new Data.Passive(Lookout, "Lookout", "", onBirthEffects: [new EffectId("test-watchful-apply")]),
        new Data.Target(Inspire, TurnPhase.Action, "Inspire", "", new Circle(1), [new EffectId("test-inspired-apply")]),
        new Data.Passive(Aid, "Aid", "", researchNeeded: [Medicine],
            periodicSearchEffect: new EffectId("test-aid-search")),
        new Data.Passive(Shells, "Shells", "", onBirthEffects: [new EffectId("test-shells-apply")]),
        new Data.Instant(Rearm, TurnPhase.Action, "Rearm", "", [new EffectId("test-rearming-apply")]),
        new Data.Passive(Shrapnel, "Shrapnel", "", researchNeeded: [Piercing],
            onBirthEffects: [new EffectId("test-shrapnel-apply")]),
        new Data.Toggle(Rot, TurnPhase.Planning, "Rot", "Start rotting", [new EffectId("test-rotting-apply")],
            [new EffectId("test-rotting-remove")], deactivationDescription: "Stop rotting"),
        new Data.Toggle(Fury, TurnPhase.Planning, "Fury", "Get furious", [new EffectId("test-furious-apply")],
            [new EffectId("test-furious-end")], cooldown: EndsAt.EndOf.Second.ActionPhase,
            cost: [new Payment(Material, 2)]),
        new Data.Passive(Spikes, "Spikes", "", periodicSearchEffect: new EffectId("test-spikes-search")),
        new Data.Instant(Pulse, TurnPhase.Planning, "Pulse", "",
            [new EffectId("test-pulse-far"), new EffectId("test-pulse-near")], cooldown: EndsAt.EndOf.Second.ActionPhase),
        new Data.Target(Reinforce, TurnPhase.Planning, "Reinforce", "", new Circle(30),
            [new EffectId("test-reinforce-apply")], loops: true),
        new Data.Target(Hush, TurnPhase.Action, "Hush", "", new Circle(30), [new EffectId("test-hex-apply")]),
        new Data.Target(Daze, TurnPhase.Action, "Daze", "", new Circle(30), [new EffectId("test-dazed-apply")]),
        new Data.Instant(Alight, TurnPhase.Planning, "Alight", "", [new EffectId("test-alighting-apply")]),
        new Data.Passive(Dread, "Dread", "", periodicSearchEffect: new EffectId("test-dread-search")),
        new Data.Target(Mend, TurnPhase.Action, "Mend", "", new Circle(3), [new EffectId("test-mend")]),
        new Data.Target(Hex, TurnPhase.Planning, "Hex", "", new Circle(5), [new EffectId("test-hex-apply")]),
        new Data.Instant(Tithe, TurnPhase.Planning, "Tithe", "", [new EffectId("test-tithe")]),
        new Data.Target(Plague, TurnPhase.Planning, "Plague", "", new Circle(5),
            [new EffectId("test-plague-apply")]),
        new Data.Passive(Champion, "Champion", "", onBirthEffects: [new EffectId("test-champion-apply")]),
        new Data.Passive(Stash, "Stash", "", onBirthEffects: [new EffectId("test-stash-apply")]),
        new Data.Passive(Haul, "Haul", "", onBirthEffects: [new EffectId("test-cart-create")]),
        new Data.Passive(Yoke, "Yoke", "", onBirthEffects: [new EffectId("test-wagon-create")]),
        new Data.Target(Hitch, TurnPhase.Planning, "Hitch", "", new Circle(1, 0), [new EffectId("test-hitch-apply")]),
        new Data.Passive(Bastion, "Bastion", "", onBirthEffects: [new EffectId("test-core-apply")]),
        new Data.Passive(Heights, "Heights", "",
            onBirthEffects: [new EffectId("test-heights-apply"), new EffectId("test-path-apply")]),
        new Data.Passive(Rise, "Rise", "",
            onBirthEffects: [new EffectId("test-mound-heights-apply"), new EffectId("test-mound-path-apply")]),
        new Data.Passive(Yield, "Yield", "", onBirthEffects: [new EffectId("test-mine-income-apply")]),
        new Data.Passive(Parapet, "Parapet", "", onBirthEffects: [new EffectId("test-parapet-apply")]),
        new Data.Passive(Stairway, "Stairway", "", onBirthEffects: [new EffectId("test-stairway-apply")]),
        new Data.Passive(Overlook, "Overlook", "", onBirthEffects: [new EffectId("test-overlook-apply")]),
        new Data.Passive(Garrison, "Garrison", "", onBirthEffects: [new EffectId("test-garrison-apply")]),
        new Data.Passive(Gateway, "Gateway", "", onBirthEffects: [new EffectId("test-gateway-apply")]),
        new Data.Passive(Devotion, "Devotion", "", onBirthEffects: [new EffectId("test-shrine-income-apply")]),
        // A targeted teleport onto adjacent unoccupied high ground, waiting until the end of the action phase
        new Data.Target(Vault, TurnPhase.Action, "Vault", "", new Circle(1, 0), [new EffectId("test-vault")],
            researchNeeded: [Rope]),
        // Creates a puddle on a low ground tile; it dries up at the end of the next action phase
        new Data.Target(Spill, TurnPhase.Action, "Spill", "", new Circle(4), [new EffectId("test-spill")]),
        // A research-gated passive: on birth with the research, or when the research comes after the birth
        new Data.Passive(Grapple, "Grapple", "", researchNeeded: [Rope],
            onBirthEffects: [new EffectId("test-grapple-apply")]),
        new Data.Passive(Wither, "Wither", "", onBirthEffects: [new EffectId("test-withering-apply")]),
        new Data.Target(Hatch, TurnPhase.Planning, "Hatch", "", new Circle(1, 0), [new EffectId("test-hatch-grub")],
            cooldown: EndsAt.EndOf.Next.ActionPhase),
        new Data.Target(HatchNow, TurnPhase.Action, "Hatch now", "", new Circle(1, 0),
            [new EffectId("test-hatch-brute")]),
        // A research-gated passive turning an ability into another, which takes its place (a target into a target, like
        // Leap of Hunger; a passive into a passive, like the Power Pole's improved grid)
        new Data.Passive(Fling, "Fling", "", researchNeeded: [Brood], onBirthEffects: [new EffectId("test-fling")]),
        new Data.Target(HatchFar, TurnPhase.Planning, "Hatch", "", new Circle(3, 0), [new EffectId("test-hatch-grub")],
            cooldown: EndsAt.EndOf.Next.ActionPhase),
        new Data.Passive(Awe, "Awe", "", researchNeeded: [Brood], onBirthEffects: [new EffectId("test-awe")]),
        new Data.Passive(Latch, "Latch", "", onHitEffects: [new EffectId("test-latch-apply")],
            onHitAttackTypes: [AttackType.Melee]),
        new Data.Instant(Fade, TurnPhase.Planning, "Fade", "", [new EffectId("test-fade-apply")]),
        new Data.Passive(Shelf, "Shelf", "", onBirthEffects: [new EffectId("test-shelf-apply")]),
        new Data.Instant(Barter, TurnPhase.Planning, "Barter", "", [new EffectId("test-barter-apply")],
            cost: [new Payment(Weapons, 2)]),
        new Data.Instant(Haggle, TurnPhase.Planning, "Haggle", "", [new EffectId("test-haggle-apply")],
            cost: [new Payment(Material, 3)]),
        new Data.Passive(DreadWide, "Dread", "", periodicSearchEffect: new EffectId("test-dread-wide-search")),
        // Moving through units, research-gated like Grapple
        new Data.Passive(Phase, "Phase", "", researchNeeded: [Smoke], onBirthEffects: [new EffectId("test-phase-apply")]),
        new Data.Passive(HallBuilding, "", "", onBuildBehaviour: HallBuildable),
        new Data.Passive(TowerBuilding, "", "", onBuildBehaviour: TowerBuildable),
        new Data.Passive(MineBuilding, "", "", onBuildBehaviour: MineBuildable),
        new Data.Passive(ShrineBuilding, "", "", onBuildBehaviour: ShrineBuildable),
        new Data.Passive(MarkerBuilding, "", "", onBuildBehaviour: MarkerBuildable),
        new Data.Passive(MastBuilding, "", "", onBuildBehaviour: MastBuildable),
        new Data.Passive(Generate, "Generate", "", onBirthEffects: [new EffectId("test-generate")]),
        new Data.Passive(Conduct, "Conduct", "", onBirthEffects: [new EffectId("test-conduct")]),
        new Data.Passive(Depend, "Depend", "", onBirthEffects: [new EffectId("test-depend")]),
        new Data.Passive(Stoke, "Stoke", "", onBirthEffects: [new EffectId("test-stoke-cold")]),
        new Data.Passive(Recharge, "Recharge", "", periodicSearchEffect: new EffectId("test-recharge-search")),
        new Data.Passive(Rewire, "Rewire", "", researchNeeded: [Wiring],
            onBirthEffects: [new EffectId("test-rewire-conduct"), new EffectId("test-rewire-recharge")]),
        new Data.Passive(ConductFar, "Conduct Far", "",
            onBirthEffects: [new EffectId("test-conduct-far"), new EffectId("test-conduct-far-remove")]),
        new Data.Passive(RechargeFar, "Recharge Far", "", periodicSearchEffect: new EffectId("test-recharge-far-search")),
        new Data.Target(Barrage, TurnPhase.Planning, "Barrage", "", new Circle(8),
            [new EffectId("test-barrage"), new EffectId("test-barrage"), new EffectId("test-barrage")]),
        // A research given once, paid over turns (like Heightened Conductivity)
        new Data.Instant(Insulate, TurnPhase.Planning, "Insulate", "", [new EffectId("test-insulate")],
            cost: [new Payment(Material, 3), new Payment(Essence, 130)]),
        new Data.Passive(Procession, "Procession", "", periodicSearchEffect: new EffectId("test-procession-search"),
            onBirthEffects: [new EffectId("test-chapel-silent")]),
        new Data.Passive(RigAssembling, "", "", onBuildBehaviour: RigBuildable),
        new Data.Passive(TurretAssembling, "", "", onBuildBehaviour: TurretBuildable),
        new Data.Target(Man, TurnPhase.Action, "Man", "", new AttackReach(AttackType.Melee),
            [new EffectId("test-man-apply")]),
        new Data.Target(Fix, TurnPhase.Planning, "Fix", "", new AttackReach(AttackType.Melee),
            [new EffectId("test-fix-structure"), new EffectId("test-fix-machine"), new EffectId("test-fix-rider")]),
        new Data.Passive(RigMachine, "", "", onBirthEffects: [new EffectId("test-rig-machine-apply")]),
        new Data.Passive(TurretMachine, "", "", onBirthEffects: [new EffectId("test-turret-machine-apply")]),
        new Data.AttackOverride(TakeAim, "Take Aim", "", AttackType.Ranged, new AttackReach(AttackType.Ranged),
            [new EffectId("test-aim-damage"), new EffectId("test-aim-apply")]),
        new Data.AttackOverride(Lunge, "Lunge", "", AttackType.Melee, new Circle(2, 0),
            [new EffectId("test-lunge-damage")], fallbackToAttack: true, cooldown: EndsAt.EndOf.Second.ActionPhase),
        new Data.AttackOverride(Volley, "Volley", "", AttackType.Ranged, new AttackReach(AttackType.Ranged),
            [new EffectId("test-volley-damage")]),
        new Data.AttackOverride(Bombardment, "Bombardment", "", AttackType.Ranged, new AttackReach(AttackType.Ranged),
            [new EffectId("test-blast-zone-create")]),
        new Data.Target(Sound, TurnPhase.Action, "Sound", "", new Circle(8), [new EffectId("test-ping-create")]),
        new Data.Passive(Listen, "Listen", "", researchNeeded: [Medicine],
            periodicSearchEffect: new EffectId("test-listen-search")),
        // Units are produced (like the real units' shared "unit in production")
        new Data.Passive(InProduction, "", "", onBuildBehaviour: InProductionBuildable)
    ];

    private static FilterGroup OwnOrAllied() => new(Policy.Include, Quantifier.Any,
        [new SpecificFlag(FilterFlag.Player), new SpecificFlag(FilterFlag.Ally)]);

    private static IList<IFilterItem> Enemies =>
    [
        new SpecificFlag(FilterFlag.Enemy)
    ];

    /// <summary>The units and structures of every player.</summary>
    private static IList<IFilterItem> Anyone =>
    [
        new FilterGroup(Policy.Include, Quantifier.Any,
            [new SpecificFlag(FilterFlag.Player), new SpecificFlag(FilterFlag.Ally), new SpecificFlag(FilterFlag.Enemy)]),
        new FilterGroup(Policy.Include, Quantifier.Any,
            [new SpecificFlag(FilterFlag.Unit), new SpecificFlag(FilterFlag.Structure)])
    ];

    private static IList<IFilterItem> AnyoneButSelf =>
    [
        new FilterGroup(Policy.Include, Quantifier.Any,
            [new SpecificFlag(FilterFlag.Player), new SpecificFlag(FilterFlag.Ally), new SpecificFlag(FilterFlag.Enemy)]),
        new SpecificFlag(FilterFlag.Unit),
        new FilterGroup(Policy.Exclude, Quantifier.Any, [new SpecificFlag(FilterFlag.Self)])
    ];

    private static IEnumerable<Data.Effect> Effects() =>
    [
        new Data.Search(MoraleSearch, new MapShape(), SearchHeight.All,
            [new SpecificFlag(FilterFlag.Player), new SpecificFlag(FilterFlag.Unit)], effects: [MoraleApply],
            target: Location.Inherited),
        new Data.ApplyBehaviour(MoraleApply, [MoraleBuff], target: Location.Entity),
        new Data.ApplyBehaviour(new EffectId("test-rally-apply"), [RallyBuff], target: Location.Self,
            validators: [new Data.Validator([new BehaviourCondition(ConditionFlag.DoesNotExist, RallyBuff)])]),
        new Data.ApplyBehaviour(new EffectId("test-frenzy-apply"), [FrenzyAttack], target: Location.Self),
        new Data.Damage(new EffectId("test-venom-damage"), DamageType.Pure, new Data.Amount(1),
            target: Location.Entity),
        new Data.ApplyBehaviour(new EffectId("test-venom-apply"), [Poison], target: Location.Entity),
        // The spotter's mark goes on the enemy units it hits; consumed, it hurts the marked unit, dealt by the spotter
        new Data.ApplyBehaviour(new EffectId("test-spotted-apply"), [Spotted], target: Location.Entity,
            filters: [new SpecificFlag(FilterFlag.Enemy), new SpecificFlag(FilterFlag.Unit)]),
        new Data.Damage(new EffectId("test-spotted-damage"), DamageType.Melee, new Data.Amount(3),
            target: Location.Self),
        new Data.Destroy(new EffectId("test-smite"), target: Location.Entity),
        new Data.Damage(new EffectId("test-strike"), DamageType.Ranged, new Data.Amount(3),
            bonusTo: ActorAttribute.Armoured, bonusAmount: new Data.Amount(2), target: Location.Entity,
            filters: Enemies),
        new Data.Damage(new EffectId("test-drain"), DamageType.Pure,
            new Data.Amount(0, 0.5f, AmountMultiplyOfFlag.MissingHealth, Location.Entity), target: Location.Entity,
            filters: Enemies),
        new Data.Damage(new EffectId("test-pierce"), DamageType.CurrentRanged, new Data.Amount(1),
            target: Location.Entity, filters: Enemies),
        new Data.ApplyBehaviour(new EffectId("test-ward-apply"), [Ward], target: Location.Self),
        new Data.Search(new EffectId("test-dread-search"), new Circle(3), SearchHeight.HighestPossible,
            AnyoneButSelf,
            [SearchTriggerFlag.AppliedOnEnter, SearchTriggerFlag.AppliedOnSourceAction,
                SearchTriggerFlag.AppliedOnPlanningPhaseStart, SearchTriggerFlag.AppliedOnActionPhaseStart,
                SearchTriggerFlag.RemovedOnExit],
            [new EffectId("test-dread-apply")], Location.Self),
        new Data.ApplyBehaviour(new EffectId("test-dread-apply"), [Dreaded]),
        new Data.Search(new EffectId("test-dread-wide-search"), new Circle(5), SearchHeight.HighestPossible,
            AnyoneButSelf,
            [SearchTriggerFlag.AppliedOnEnter, SearchTriggerFlag.AppliedOnSourceAction,
                SearchTriggerFlag.AppliedOnPlanningPhaseStart, SearchTriggerFlag.AppliedOnActionPhaseStart,
                SearchTriggerFlag.RemovedOnExit],
            [new EffectId("test-dread-apply")], Location.Self),
        new Data.ModifyAbility(new EffectId("test-fling"), Hatch, HatchFar),
        new Data.ModifyAbility(new EffectId("test-awe"), Dread, DreadWide),
        new Data.Heal(new EffectId("test-mend"), StatType.Health, new Data.Amount(4), target: Location.Entity),
        new Data.ApplyBehaviour(new EffectId("test-hex-apply"), [Hexed], target: Location.Entity, filters: Enemies),
        new Data.Search(new EffectId("test-pulse-far"), new Circle(4, 1), SearchHeight.All, AnyoneButSelf,
            effects: [new EffectId("test-pulse-heal-far")], target: Location.Origin),
        new Data.Heal(new EffectId("test-pulse-heal-far"), StatType.Health, new Data.Amount(2)),
        new Data.Search(new EffectId("test-pulse-near"), new Circle(1, 0), SearchHeight.All, AnyoneButSelf,
            effects: [new EffectId("test-pulse-heal-near"), new EffectId("test-weakened-apply")],
            target: Location.Origin),
        new Data.Heal(new EffectId("test-pulse-heal-near"), StatType.Health, new Data.Amount(4)),
        new Data.ApplyBehaviour(new EffectId("test-weakened-apply"), [Weakened]),
        new Data.Search(new EffectId("test-guard-search"),
            new Custom([new Area(new Vector2Int(-1, -1), new Vector2Int(2, 3))]), SearchHeight.OnlyLowGround,
            AnyoneButSelf,
            [SearchTriggerFlag.AppliedOnEnter, SearchTriggerFlag.AppliedOnActionPhaseStart, SearchTriggerFlag.RemovedOnExit],
            [new EffectId("test-guarded-apply")], Location.Self),
        new Data.ApplyBehaviour(new EffectId("test-guarded-apply"), [Guarded]),
        new Data.ApplyBehaviour(new EffectId("test-conjured-apply"), [Conjured], target: Location.Entity,
            filters: Enemies),
        new Data.CreateEntity(new EffectId("test-image-create"), Image, [ImageHurt, ImageBurst, ImageFading],
            behaviourOwner: Location.Self, target: Location.Point),
        new Data.Destroy(new EffectId("test-image-fade"), target: Location.Self, blocksBehaviours: true),
        new Data.Search(new EffectId("test-image-burst-search"), new Circle(1), SearchHeight.All,
            [new FilterGroup(Policy.Include, Quantifier.Any, [new SpecificFlag(FilterFlag.Player),
                new SpecificFlag(FilterFlag.Ally)]), new SpecificFlag(FilterFlag.Unit),
                new FilterGroup(Policy.Exclude, Quantifier.Any, [new SpecificFlag(FilterFlag.Source)])],
            effects: [new EffectId("test-image-burst-damage"), new EffectId("test-shaken-apply")], target: Location.Source),
        new Data.Damage(new EffectId("test-image-burst-damage"), DamageType.Melee, new Data.Amount(3), areaOfEffect: true),
        new Data.ApplyBehaviour(new EffectId("test-shaken-apply"), [Shaken]),
        new Data.CreateEntity(new EffectId("test-entrench-create"), Bulwark, [Entrenching]),
        new Data.Destroy(new EffectId("test-bulwark-destroy"), target: Location.Self),
        new Data.Search(new EffectId("test-bulwark-search"), new Circle(2), SearchHeight.All,
            [new FilterGroup(Policy.Include, Quantifier.Any, [new SpecificFlag(FilterFlag.Player),
                new SpecificFlag(FilterFlag.Ally)]), new SpecificFlag(FilterFlag.Unit)],
            [SearchTriggerFlag.AppliedOnEnter, SearchTriggerFlag.RemovedOnExit],
            [new EffectId("test-entrenched-apply")], Location.Self),
        new Data.ApplyBehaviour(new EffectId("test-entrenched-apply"), [Entrenched], target: Location.Entity),
        new Data.Search(new EffectId("test-aegis-search"), new Circle(2), SearchHeight.All,
            [new FilterGroup(Policy.Include, Quantifier.Any, [new SpecificFlag(FilterFlag.Player),
                new SpecificFlag(FilterFlag.Ally)]), new SpecificFlag(FilterFlag.Unit),
                new FilterGroup(Policy.Exclude, Quantifier.Any, [new SpecificFlag(FilterFlag.Self)])],
            [SearchTriggerFlag.AppliedOnEnter, SearchTriggerFlag.AppliedOnPlanningPhaseStart,
                SearchTriggerFlag.AppliedOnActionPhaseStart, SearchTriggerFlag.RemovedOnExit],
            [new EffectId("test-shielded-apply")], Location.Self),
        new Data.ApplyBehaviour(new EffectId("test-shielded-apply"), [Shielded], target: Location.Entity,
            behaviourOwner: Location.Origin),
        // The hoplites of its player and allies next to it, never itself, at the highest level of each tile
        new Data.Search(new EffectId("test-formation-search"), new Circle(1), SearchHeight.HighestPossible,
            [new FilterGroup(Policy.Include, Quantifier.Any, [new SpecificFlag(FilterFlag.Player),
                new SpecificFlag(FilterFlag.Ally)]), new SpecificEntity(Hoplite),
                new FilterGroup(Policy.Exclude, Quantifier.Any, [new SpecificFlag(FilterFlag.Self)])],
            [SearchTriggerFlag.AppliedOnEnter, SearchTriggerFlag.AppliedOnEveryAction,
                SearchTriggerFlag.AppliedOnPlanningPhaseStart, SearchTriggerFlag.RemovedOnExit],
            [new EffectId("test-in-formation-apply")], Location.Self),
        new Data.ApplyBehaviour(new EffectId("test-in-formation-apply"), [InFormation]),
        new Data.ApplyBehaviour(new EffectId("test-reemerging-apply"), [Reemerging], target: Location.Self),
        new Data.ApplyBehaviour(new EffectId("test-watchful-apply"), [Watchful], target: Location.Self),
        // The units of its player and allies next to it, never itself, on both levels, at each planning phase's start
        new Data.Search(new EffectId("test-aid-search"), new Circle(1), SearchHeight.All,
            [new FilterGroup(Policy.Include, Quantifier.Any, [new SpecificFlag(FilterFlag.Player),
                new SpecificFlag(FilterFlag.Ally)]), new SpecificFlag(FilterFlag.Unit),
                new FilterGroup(Policy.Exclude, Quantifier.Any, [new SpecificFlag(FilterFlag.Self)])],
            [SearchTriggerFlag.AppliedOnPlanningPhaseStart], [new EffectId("test-aid-heal")], Location.Self),
        new Data.Heal(new EffectId("test-aid-heal"), StatType.Health, new Data.Amount(1)),
        // Whoever applied the behaviour, if next to its owner (the search's self in a trigger), corners included, on
        // both levels
        new Data.Search(new EffectId("test-inspired-source-search"), new Circle(1), SearchHeight.All,
            [new SpecificFlag(FilterFlag.Source)], target: Location.Self, usedForValidator: true),
        // On the entity aimed at: a ranged unit of the captain's player or an ally
        new Data.ApplyBehaviour(new EffectId("test-inspired-apply"), [Inspired], target: Location.Entity,
            filters: [new FilterGroup(Policy.Include, Quantifier.Any, [new SpecificFlag(FilterFlag.Player),
                new SpecificFlag(FilterFlag.Ally)]), new SpecificFlag(FilterFlag.Unit),
                new SpecificCombatAttribute(ActorAttribute.Ranged)]),
        // On the initiator by default: the hoplite reemerges on the rider's tile, or next to it when that is taken
        new Data.CreateEntity(new EffectId("test-reemerge-create"), Hoplite, fallbackDistance: 1),
        new Data.ApplyBehaviour(new EffectId("test-fused-apply"), [Fused], target: Location.Self),
        new Data.ApplyBehaviour(new EffectId("test-dazed-apply"), [Dazed], target: Location.Entity, filters: Enemies),
        new Data.ApplyBehaviour(new EffectId("test-alighting-apply"), [AlightingWait, Alighting], target: Location.Self),
        // A hoplite takes the rider's place (the rider leaves without dying: it doesn't reemerge)
        new Data.CreateEntity(new EffectId("test-alight-create"), Hoplite, replaces: true),
        new Data.Destroy(new EffectId("test-fuse-destroy"), target: Location.Origin),
        // High ground's collision search: every unit on it, of every player (like the shared high ground search)
        new Data.Search(new EffectId("test-elevated-search"), new Circle(0), SearchHeight.OnlyHighGround,
            [new FilterGroup(Policy.Include, Quantifier.Any, [new SpecificFlag(FilterFlag.Player),
                new SpecificFlag(FilterFlag.Ally), new SpecificFlag(FilterFlag.Enemy)]), new SpecificFlag(FilterFlag.Unit)],
            [SearchTriggerFlag.AppliedOnEnter, SearchTriggerFlag.RemovedOnExit], [new EffectId("test-elevated-apply")],
            Location.Self),
        new Data.ApplyBehaviour(new EffectId("test-elevated-apply"), [Elevated]),
        new Data.ApplyBehaviour(new EffectId("test-rotting-apply"), [Rotting], target: Location.Self),
        new Data.RemoveBehaviour(new EffectId("test-rotting-remove"), [Rotting], target: Location.Self),
        new Data.Damage(new EffectId("test-rotting-damage"), DamageType.Pure, new Data.Amount(4), target: Location.Self),
        new Data.ApplyBehaviour(new EffectId("test-furious-apply"), [Furious], target: Location.Self),
        new Data.RemoveBehaviour(new EffectId("test-furious-end"), [Furious], target: Location.Self, treatAsDeath: true),
        new Data.ApplyBehaviour(new EffectId("test-bound-apply-self"), [Bound], target: Location.Self),
        new Data.Search(new EffectId("test-spikes-search"),
            new Custom([new Area(new Vector2Int(1, -1), new Vector2Int(2, 3))]), SearchHeight.OnlyLowGround,
            AnyoneButSelf, [SearchTriggerFlag.AppliedOnActionPhaseStart], [new EffectId("test-spikes-damage")],
            Location.Self),
        new Data.Damage(new EffectId("test-spikes-damage"), DamageType.Pure, new Data.Amount(2), areaOfEffect: true),
        new Data.ApplyBehaviour(new EffectId("test-reinforce-apply"), [Reinforced], target: Location.Entity),
        new Data.ApplyBehaviour(new EffectId("test-cripple-apply"), [Crippled], target: Location.Entity, filters: Enemies),
        new Data.ModifyPlayer(new EffectId("test-tithe"), Location.Self,
            resourceModifications: [new ResourceModification(5, Material)]),
        new Data.ApplyBehaviour(new EffectId("test-plague-apply"), [Plagued], target: Location.Entity),
        new Data.Damage(new EffectId("test-plague-damage"), DamageType.Pure, new Data.Amount(1)),
        new Data.Search(new EffectId("test-plague-spread"), new Circle(1, 0), SearchHeight.All, AnyoneButSelf,
            effects: [new EffectId("test-plague-apply-spread")], target: Location.Self),
        // Spread by an area: a lingering effect of an area (like the disease's spread)
        new Data.ApplyBehaviour(new EffectId("test-plague-apply-spread"), [Plagued], areaOfEffect: true),
        new Data.Search(new EffectId("test-blast-search"), new Circle(1, 0), SearchHeight.All, AnyoneButSelf,
            effects: [new EffectId("test-blast-damage")], target: Location.Self),
        new Data.Damage(new EffectId("test-blast-damage"), DamageType.Pure, new Data.Amount(3), areaOfEffect: true),
        new Data.ApplyBehaviour(new EffectId("test-shells-apply"), [ShellsAmmunition], target: Location.Self),
        // The grenadier's splash: every unit of any player on the target's tiles or next to them, both levels
        new Data.Search(new EffectId("test-shells-search"), new Circle(1, -1), SearchHeight.All, AnyoneButSelf,
            effects: [new EffectId("test-shells-damage")], target: Location.Entity),
        new Data.Damage(new EffectId("test-shells-damage"), DamageType.OverrideRanged, areaOfEffect: true),
        // Reloading takes the action; an action-phase instant executes as its action ends, so the shells are back then
        new Data.ApplyBehaviour(new EffectId("test-rearming-apply"), [Rearmed], target: Location.Self),
        new Data.Reload(new EffectId("test-rearm"), ShellsAmmunition, target: Location.Self),
        new Data.ApplyBehaviour(new EffectId("test-shrapnel-apply"), [ShrapnelBuff], target: Location.Self),
        new Data.Search(new EffectId("test-scorch-search"), new Circle(1, 0), SearchHeight.All, Enemies,
            effects: [new EffectId("test-blast-damage")], target: Location.Self),
        // The units along the user's side facing the targeted tile, low ground only: its melee damage, then pushed a
        // tile away from it, 2 melee more when something stops them
        new Data.Search(new EffectId("test-shove-search"), new Line(1, 0), SearchHeight.OnlyLowGround,
            [new SpecificFlag(FilterFlag.Unit)],
            effects: [new EffectId("test-shove-damage"), new EffectId("test-shove-force")], target: Location.Point),
        new Data.Damage(new EffectId("test-shove-damage"), DamageType.OverrideMelee, areaOfEffect: true),
        new Data.Force(new EffectId("test-shove-force"), Location.Origin, 1, [new EffectId("test-shove-crash")]),
        new Data.Damage(new EffectId("test-shove-crash"), DamageType.Melee, new Data.Amount(2), areaOfEffect: true),
        // The enemy units around the targeted tile, pushed a tile away from it (diagonally from its corners)
        new Data.Search(new EffectId("test-shockwave-search"), new Circle(1), SearchHeight.OnlyLowGround,
            [new SpecificFlag(FilterFlag.Enemy), new SpecificFlag(FilterFlag.Unit)],
            effects: [new EffectId("test-shockwave-force")], target: Location.Point),
        new Data.Force(new EffectId("test-shockwave-force"), Location.Point, 1, [new EffectId("test-shove-crash")]),
        // An area hurting everything around the targeted tile, doodads too
        new Data.Search(new EffectId("test-quake-search"), new Circle(1), SearchHeight.All, [],
            effects: [new EffectId("test-blast-damage")], target: Location.Point),
        new Data.ApplyBehaviour(new EffectId("test-champion-apply"), [ChampionBuff], target: Location.Self),
        new Data.ModifyPlayer(new EffectId("test-lose"), Location.Self,
            modifyFlags: [PlayerModificationFlag.GameLost]),
        new Data.ApplyBehaviour(new EffectId("test-stash-apply"), [StashIncome], target: Location.Self),
        new Data.ApplyBehaviour(new EffectId("test-shelf-apply"), [ShelfIncome], target: Location.Self),
        new Data.ApplyBehaviour(new EffectId("test-barter-apply"), [BarterIncome, Bartering], target: Location.Self),
        new Data.ApplyBehaviour(new EffectId("test-haggle-apply"), [HaggleIncome, Bartering], target: Location.Self),
        new Data.ApplyBehaviour(new EffectId("test-core-apply"), [CoreBuff, CoreIncome], target: Location.Self),
        new Data.ApplyBehaviour(new EffectId("test-generate"), [Generating, CoreIncome], target: Location.Self),
        new Data.ApplyBehaviour(new EffectId("test-conduct"), [Conducting], target: Location.Self),
        new Data.ApplyBehaviour(new EffectId("test-depend"), [Depending], target: Location.Self),
        new Data.ApplyBehaviour(new EffectId("test-starve"), [Starved], target: Location.Self),
        new Data.Damage(new EffectId("test-starve-damage"), DamageType.Pure, new Data.Amount(3), ignoresShield: true),
        new Data.ApplyBehaviour(new EffectId("test-stoke-cold"), [StokeCold], target: Location.Self),
        new Data.ApplyBehaviour(new EffectId("test-stoke-hot"), [StokeIncome, StokeArmour], target: Location.Self),
        new Data.ModifyResearch(new EffectId("test-overhaul-research"), [Masonry]),
        new Data.CreateEntity(new EffectId("test-overhaul-create"), ReactorPrime, initialEntityBehaviours: [Generating],
            replaces: true, takesOverWork: true),
        new Data.Damage(new EffectId("test-barrage"), DamageType.Ranged, new Data.Amount(3), target: Location.Entity,
            filters: Enemies),
        new Data.ModifyResearch(new EffectId("test-insulate"), [Wiring], validators: [new Data.Validator([
            new ResearchCondition(ConditionFlag.DoesNotExist, Wiring, Location.Self)])]),
        new Data.Search(new EffectId("test-recharge-search"), new Circle(3), SearchHeight.All, [OwnOrAllied()],
            [SearchTriggerFlag.AppliedOnPlanningPhaseStart], [new EffectId("test-recharge")], Location.Self),
        new Data.Search(new EffectId("test-recharge-far-search"), new Circle(5), SearchHeight.All, [OwnOrAllied()],
            [SearchTriggerFlag.AppliedOnPlanningPhaseStart], [new EffectId("test-recharge")], Location.Self),
        new Data.ApplyBehaviour(new EffectId("test-recharge"), [Recharged], target: Location.Entity),
        new Data.ModifyAbility(new EffectId("test-rewire-conduct"), Conduct, ConductFar),
        new Data.ModifyAbility(new EffectId("test-rewire-recharge"), Recharge, RechargeFar),
        new Data.ApplyBehaviour(new EffectId("test-conduct-far"), [ConductingFar], target: Location.Self),
        new Data.RemoveBehaviour(new EffectId("test-conduct-far-remove"), [Conducting], target: Location.Self),
        new Data.Search(new EffectId("test-procession-search"), new Circle(3), SearchHeight.All,
            [OwnOrAllied(), new SpecificFlag(FilterFlag.Unit)], [SearchTriggerFlag.AppliedOnActionPhaseStart],
            [new EffectId("test-procession-apply")], Location.Self),
        new Data.ApplyBehaviour(new EffectId("test-procession-apply"), [ProcessionBuff], target: Location.Entity),
        new Data.ApplyBehaviour(new EffectId("test-chapel-silent"), [ChapelSilent], target: Location.Self),
        new Data.ApplyBehaviour(new EffectId("test-chapel-morale"), [ChapelMorale], target: Location.Self),
        new Data.ApplyBehaviour(new EffectId("test-heights-apply"), [TowerHighGround], target: Location.Self),
        new Data.ApplyBehaviour(new EffectId("test-path-apply"), [TowerAscendable], target: Location.Self),
        new Data.ApplyBehaviour(new EffectId("test-mound-heights-apply"), [MoundHighGround], target: Location.Self),
        new Data.ApplyBehaviour(new EffectId("test-mound-path-apply"), [MoundAscendable], target: Location.Self),
        new Data.ApplyBehaviour(new EffectId("test-parapet-apply"), [RampartHighGround], target: Location.Self),
        new Data.ApplyBehaviour(new EffectId("test-stairway-apply"), [StepsAscendable], target: Location.Self),
        new Data.ApplyBehaviour(new EffectId("test-overlook-apply"), [BelfryHighGround], target: Location.Self),
        new Data.ApplyBehaviour(new EffectId("test-garrison-apply"), [KeepHighGround], target: Location.Self),
        new Data.ApplyBehaviour(new EffectId("test-gateway-apply"), [GatehouseHighGround, GatehouseAscendable],
            target: Location.Self),
        // A tower's own collision searches: every unit on it, of every player, gets its buff
        new Data.Search(new EffectId("test-overlook-search"), new Circle(0), SearchHeight.OnlyHighGround,
            [new FilterGroup(Policy.Include, Quantifier.Any, [new SpecificFlag(FilterFlag.Player),
                new SpecificFlag(FilterFlag.Ally), new SpecificFlag(FilterFlag.Enemy)]), new SpecificFlag(FilterFlag.Unit)],
            [SearchTriggerFlag.AppliedOnEnter, SearchTriggerFlag.RemovedOnExit], [new EffectId("test-overlooking-apply")],
            Location.Self),
        new Data.ApplyBehaviour(new EffectId("test-overlooking-apply"), [Overlooking]),
        new Data.Search(new EffectId("test-garrison-search"), new Circle(0), SearchHeight.OnlyHighGround,
            [new FilterGroup(Policy.Include, Quantifier.Any, [new SpecificFlag(FilterFlag.Player),
                new SpecificFlag(FilterFlag.Ally), new SpecificFlag(FilterFlag.Enemy)]), new SpecificFlag(FilterFlag.Unit)],
            [SearchTriggerFlag.AppliedOnEnter, SearchTriggerFlag.RemovedOnExit], [new EffectId("test-garrisoned-apply")],
            Location.Self),
        new Data.ApplyBehaviour(new EffectId("test-garrisoned-apply"), [Garrisoned]),
        new Data.ApplyBehaviour(new EffectId("test-mine-income-apply"), [MineIncome], target: Location.Self),
        new Data.ApplyBehaviour(new EffectId("test-shrine-income-apply"), [ShrineIncome], target: Location.Self),
        new Data.ApplyBehaviour(new EffectId("test-bound-apply"), [Bound], target: Location.Entity),
        new Data.ApplyBehaviour(new EffectId("test-greedy-apply"), [Greedy], target: Location.Self),
        new Data.ApplyBehaviour(new EffectId("test-grapple-apply"), [Grappling], target: Location.Self),
        new Data.ApplyBehaviour(new EffectId("test-phase-apply"), [Phasing], target: Location.Self),
        new Data.Teleport(new EffectId("test-vault"), Vaulting,
        [
            new Data.Validator([new Condition(ConditionFlag.TargetIsHighGround)]),
            new Data.Validator([new Condition(ConditionFlag.TargetIsUnoccupied)])
        ]),
        new Data.CreateEntity(new EffectId("test-spill"), Puddle, [PuddleSettling],
            validators: [new Data.Validator([new Condition(ConditionFlag.TargetIsLowGround)])], target: Location.Point),
        new Data.Destroy(new EffectId("test-puddle-dry"), target: Location.Self),
        new Data.ApplyBehaviour(new EffectId("test-withering-apply"), [Withering], target: Location.Self),
        new Data.CreateEntity(new EffectId("test-hatch-grub"), Grub, target: Location.Point),
        new Data.CreateEntity(new EffectId("test-hatch-brute"), Brute, target: Location.Point),
        new Data.ApplyBehaviour(new EffectId("test-decay-apply"), [Decaying], target: Location.Self),
        // The tether, then the buff on the seized unit, applied or refused together: not on a unit seized or seizing, not by
        // a seized leech
        new Data.ApplyBehaviour(new EffectId("test-latch-apply"), [LeechTether, Latched], target: Location.Entity,
            filters: [new SpecificFlag(FilterFlag.Enemy), new SpecificFlag(FilterFlag.Unit)],
            validators:
            [
                new Data.Validator([new BehaviourCondition(ConditionFlag.DoesNotExist, LeechTether)]),
                new Data.Validator([new BehaviourCondition(ConditionFlag.DoesNotExist, Latching)]),
                new Data.Validator([new BehaviourCondition(ConditionFlag.DoesNotExist, Latched, Location.Self)])
            ]),
        // From the seized unit's buff: the leech, who started the chain
        new Data.ApplyBehaviour(new EffectId("test-latching-apply"), [Latching], target: Location.Origin),
        new Data.ApplyBehaviour(new EffectId("test-fade-apply"), [Faded], target: Location.Self),
        new Data.ApplyBehaviour(new EffectId("test-goad-apply"), [Goaded], target: Location.Entity),
        new Data.Damage(new EffectId("test-decay-damage"), DamageType.Pure, new Data.Amount(1)),
        // On the initiator by default: the cart is created on the hauler's tile
        new Data.CreateEntity(new EffectId("test-cart-create"), Cart, [CartTether, CartFate, CartTrail]),
        new Data.ApplyBehaviour(new EffectId("test-hitch-apply"), [Hitched], target: Location.Entity,
            filters: [new SpecificFlag(FilterFlag.Player), new SpecificFlag(FilterFlag.Unit)]),
        // Around the ox's centre: the wagon covers the ox
        new Data.CreateEntity(new EffectId("test-wagon-create"), Wagon, [CartTether, CartFate, CartTrail]),
        new Data.CreateEntity(new EffectId("test-ember-create"), Ember, [EmberFading], target: Location.Point),
        new Data.Search(new EffectId("test-ember-search"), new Circle(0), SearchHeight.All,
            [new SpecificFlag(FilterFlag.Unit)],
            [SearchTriggerFlag.AppliedOnEnter, SearchTriggerFlag.AppliedOnActionStart],
            [new EffectId("test-ember-damage")], Location.Self),
        new Data.Damage(new EffectId("test-ember-damage"), DamageType.Pure, new Data.Amount(2), areaOfEffect: true),
        new Data.Destroy(new EffectId("test-ember-destroy"), target: Location.Self),
        new Data.Destroy(new EffectId("test-cart-destroy"), target: Location.Self),
        new Data.Search(new EffectId("test-puddle-search"), new Circle(0), SearchHeight.OnlyLowGround, [],
            [SearchTriggerFlag.AppliedOnEnter, SearchTriggerFlag.AppliedOnLanding,
                SearchTriggerFlag.AppliedOnEveryAction], [new EffectId("test-muddy")], Location.Self),
        // The puddle's lingering effect on whom it reaches (like the goo's contamination)
        new Data.ApplyBehaviour(new EffectId("test-muddy"), [Muddied], areaOfEffect: true),
        new Data.Damage(new EffectId("test-mud-damage"), DamageType.Pure, new Data.Amount(1)),
        // A machine is born counting its crew and unmanned; the crew complete, it is no longer unmanned
        new Data.ApplyBehaviour(new EffectId("test-rig-machine-apply"), [RigCrew, RigUnmanned], target: Location.Self),
        new Data.RemoveBehaviour(new EffectId("test-rig-machine-wake"), [RigUnmanned], target: Location.Self),
        new Data.ApplyBehaviour(new EffectId("test-turret-machine-apply"), [TurretCrew, TurretUnmanned],
            target: Location.Self),
        new Data.RemoveBehaviour(new EffectId("test-turret-machine-wake"), [TurretUnmanned], target: Location.Self),
        // Hits only a target it aimed at before, itself
        new Data.Damage(new EffectId("test-aim-damage"), DamageType.OverrideRanged, target: Location.Entity,
            filters: Enemies,
            validators:
            [
                new Data.Validator([new BehaviourCondition(ConditionFlag.Exists, AimedAt,
                    behaviourOwner: Location.Origin)])
            ]),
        new Data.ApplyBehaviour(new EffectId("test-aim-apply"), [AimedAt], target: Location.Entity, filters: Enemies,
            behaviourOwner: Location.Origin),
        new Data.Damage(new EffectId("test-lunge-damage"), DamageType.Pure, new Data.Amount(5), target: Location.Entity,
            filters: Enemies),
        new Data.Damage(new EffectId("test-volley-damage"), DamageType.Pure, new Data.Amount(1),
            target: Location.Entity, filters: Enemies),
        new Data.CreateEntity(new EffectId("test-blast-zone-create"), BlastZone, [BlastComing], target: Location.Point),
        new Data.ApplyBehaviour(new EffectId("test-loading-apply"), [Loading], target: Location.Origin),
        new Data.RemoveBehaviour(new EffectId("test-loading-remove"), [Loading], target: Location.Origin),
        new Data.Search(new EffectId("test-blast-zone-search"), new Circle(0), SearchHeight.All, Anyone,
            effects: [new EffectId("test-blast-zone-damage")], target: Location.Self),
        new Data.Damage(new EffectId("test-blast-zone-damage"), DamageType.OverrideRanged, areaOfEffect: true),
        new Data.Destroy(new EffectId("test-blast-zone-destroy"), blocksBehaviours: true),
        new Data.CreateEntity(new EffectId("test-ping-create"), Ping, [Pinging], target: Location.Point),
        new Data.Destroy(new EffectId("test-sounded-destroy"), target: Location.Self),
        new Data.Search(new EffectId("test-listen-search"), new Circle(8, 0), SearchHeight.All,
            [new SpecificFlag(FilterFlag.Enemy), new SpecificFlag(FilterFlag.Unit)],
            [SearchTriggerFlag.AppliedOnPlanningPhaseStart], [new EffectId("test-echo-create")], Location.Self),
        new Data.CreateEntity(new EffectId("test-echo-create"), Echo, [Echoing], target: Location.Entity),
        new Data.ApplyBehaviour(new EffectId("test-man-apply"), [Manning], target: Location.Entity,
            filters: [OwnOrAllied(), new SpecificFlag(FilterFlag.Unit)],
            validators:
            [
                new Data.Validator([new Condition(ConditionFlag.TargetIsCompleted)]),
                new Data.Validator([new BehaviourCondition(ConditionFlag.Exists, RigUnmanned),
                    new BehaviourCondition(ConditionFlag.Exists, TurretUnmanned)])
            ]),
        new Data.ModifyCounter(new EffectId("test-man-count"), [RigCrew, TurretCrew], Change.AddCurrent, 1,
            target: Location.Self),
        new Data.Destroy(new EffectId("test-man-leave"), target: Location.Origin, ignoreOnDeath: true),
        new Data.ApplyBehaviour(new EffectId("test-fix-structure"), [Fixed], target: Location.Entity,
            filters: [OwnOrAllied(), new SpecificFlag(FilterFlag.Structure)],
            validators: [new Data.Validator([new Condition(ConditionFlag.TargetDoesNotHaveFullHealth)])]),
        new Data.ApplyBehaviour(new EffectId("test-fix-machine"), [Fixed], target: Location.Entity,
            filters: [OwnOrAllied(), new FilterGroup(Policy.Include, Quantifier.Any,
                [new SpecificEntity(Rig), new SpecificEntity(Turret)])],
            validators: [new Data.Validator([new Condition(ConditionFlag.TargetDoesNotHaveFullHealth)])]),
        new Data.ApplyBehaviour(new EffectId("test-fix-rider"), [Hastened], target: Location.Entity,
            filters: [OwnOrAllied(), new SpecificEntity(Rider)],
            validators: [new Data.Validator([new BehaviourCondition(ConditionFlag.Exists, AlightingWait)])]),
        new Data.ApplyBehaviour(new EffectId("test-fix-self"), [Fixing], target: Location.Origin),
        // High ground behaviours refer to this shared search by default (their collision effect): units on high
        // ground get the high ground buff
        new Data.Search(EffectId.Shared.HighGroundSearch, new Circle(0), SearchHeight.OnlyHighGround,
            [new FilterGroup(Policy.Include, Quantifier.Any,
                [new SpecificFlag(FilterFlag.Player), new SpecificFlag(FilterFlag.Ally), new SpecificFlag(FilterFlag.Enemy)]),
                new SpecificFlag(FilterFlag.Unit)],
            [SearchTriggerFlag.AppliedOnEnter, SearchTriggerFlag.RemovedOnExit],
            [EffectId.Shared.HighGroundApplyBehaviour], Location.Self),
        new Data.ApplyBehaviour(EffectId.Shared.HighGroundApplyBehaviour, [BehaviourId.Shared.HighGroundBuff])
    ];

    #endregion

    #region Behaviours

    /// <summary>The steps' path, the top step first (unturned): the top step leads up onto the high ground next to
    /// it.</summary>
    public static IList<Area> StepsPath =>
        [new Area(new Vector2Int(0, 0), Vector2Int.One), new Area(new Vector2Int(1, 0), Vector2Int.One)];

    private static Data.Validator OnLowGroundUnoccupied() => new([new Condition(ConditionFlag.TargetIsLowGround)]);

    private static Data.Validator NotOnMountains() => new([new TileCondition(ConditionFlag.DoesNotExist, TileId.Mountains)]);

    private static IEnumerable<Data.Behaviour> Behaviours() =>
    [
        new Data.Buildable(BehaviourId.Shared.StartingEntityBuildable, "", "",
        [
            new Data.Validator([new Condition(ConditionFlag.TargetIsUnoccupied)]), OnLowGroundUnoccupied()
        ]),
        // High ground: +1 ranged distance and +1 vision
        new Data.Buff(BehaviourId.Shared.HighGroundBuff, "High ground", "",
            initialModifications:
            [
                new AttackModification(Change.AddMax, 1, AttackType.Ranged, AttackAttribute.MaxDistance),
                new StatModification(Change.AddMax, 1, StatType.Vision)
            ],
            endsAt: EndsAt.Death, canStack: false, canResetDuration: false, alignment: Alignment.Positive,
            restoreChangesOnEnd: true),
        // Faith-like: +1 initiative until the next planning phase, stacking, resetting
        new Data.Buff(MoraleBuff, "Morale", "",
            initialModifications: [new StatModification(Change.AddMax, 1, StatType.Initiative)],
            endsAt: EndsAt.StartOf.Next.Planning, canStack: true, canResetDuration: true,
            alignment: Alignment.Positive, restoreChangesOnEnd: true),
        // Timed buff (phase duration, stat change, final effect)
        new Data.Buff(RallyBuff, "Rallied", "",
            initialModifications: [new AttackModification(Change.AddMax, 2, AttackType.Melee,
                AttackAttribute.MaxAmount)],
            finalEffects: [new EffectId("test-greedy-apply")],
            endsAt: EndsAt.EndOf.Next.ActionPhase, canStack: false, canResetDuration: false,
            alignment: Alignment.Positive, restoreChangesOnEnd: true),
        new Data.ExtraAttack(FrenzyAttack, "Frenzy", "", [AttackType.Melee], EndsAt.EndOf.Second.ActionPhase),
        // Stackable debuff
        new Data.Buff(Poison, "Poisoned", "",
            initialModifications: [new StatModification(Change.SubtractMax, 1, StatType.Movement)],
            endsAt: EndsAt.StartOf.Second.Planning, canStack: true, canResetDuration: false,
            alignment: Alignment.Negative, restoreChangesOnEnd: true),
        // Damage interception
        new Data.InterceptDamage(Ward, "Ward", "", EndsAt.Death, numberOfInterceptions: 2,
            interceptedDamageTypes: [DamageType.Melee, DamageType.Ranged], amountDealtInstead: new Data.Amount(1)),
        // Non-stackable debuff resetting its duration (action duration)
        new Data.Buff(Dreaded, "Dreaded", "",
            initialModifications: [new AttackModification(Change.SubtractMax, 2, AttackType.Melee,
                AttackAttribute.MaxAmount)],
            endsAt: EndsAt.EndOf.Next.Action, canStack: false, canResetDuration: true,
            alignment: Alignment.Negative, removeOnConditionsMet: false, restoreChangesOnEnd: true),
        // Flags: silence and no healing
        // Action-based duration: until the end of its owner's action (like Quickdraw's Cripple; counts only the
        // owner's action ends)
        new Data.Buff(Crippled, "Crippled", "",
            initialModifications: [new StatModification(Change.SubtractMax, 1, StatType.Movement)],
            endsAt: EndsAt.EndOf.This.Action, canStack: false, canResetDuration: true,
            alignment: Alignment.Negative, restoreChangesOnEnd: true),
        new Data.Buff(Hexed, "Hexed", "",
            modificationFlags: [EntityModificationFlag.AbilitiesDisabled, EntityModificationFlag.CannotBeHealed],
            endsAt: EndsAt.EndOf.Next.ActionPhase, canStack: false, canResetDuration: true,
            alignment: Alignment.Negative),
        // Trigger at a phase start: damages and spreads
        new Data.Buff(Plagued, "Plagued", "", endsAt: EndsAt.StartOf.Third.Planning, canStack: false,
            canResetDuration: false, alignment: Alignment.Negative,
            triggers: [new Trigger(Event.EntityStartedActionPhase)],
            conditionalEffects: [new EffectId("test-plague-damage"), new EffectId("test-plague-spread")]),
        // Renews itself at each action phase's start, hurting its owner each time (taken off, it neither hurts nor renews)
        new Data.Buff(Rotting, "Rotting", "", finalEffects: [new EffectId("test-rotting-damage"),
                new EffectId("test-rotting-apply")], endsAt: EndsAt.StartOf.Next.ActionPhase, canStack: false,
            canResetDuration: true, alignment: Alignment.Negative),
        // Lasts until death; ended (as if its duration ran out) it binds its owner (its final effect)
        new Data.Buff(Furious, "Furious", "",
            initialModifications: [new StatModification(Change.AddMax, 1, StatType.Movement)],
            finalEffects: [new EffectId("test-bound-apply-self")], endsAt: EndsAt.Death, canStack: false,
            alignment: Alignment.Positive, restoreChangesOnEnd: true),
        // On high ground: +1 vision and +1 ranged attack distance, until it leaves it (like the High Ground Buff)
        new Data.Buff(Elevated, "Elevated", "",
            initialModifications:
            [
                new AttackModification(Change.AddMax, 1, AttackType.Ranged, AttackAttribute.MaxDistance),
                new StatModification(Change.AddMax, 1, StatType.Vision)
            ],
            canStack: false, canResetDuration: false, alignment: Alignment.Positive, restoreChangesOnEnd: true),
        // Raised ranged armour while in formation, from each planning phase to the end of that turn's action phase,
        // renewed after every action (not stacking)
        new Data.Buff(InFormation, "In Formation", "",
            initialModifications: [new StatModification(Change.AddMax, 2, StatType.RangedArmour)],
            endsAt: EndsAt.EndOf.This.ActionPhase, canStack: false, canResetDuration: true,
            alignment: Alignment.Positive, restoreChangesOnEnd: true),
        // +3 vision until death (given back if it is taken off before)
        new Data.Buff(Watchful, "Watchful", "",
            initialModifications: [new StatModification(Change.AddMax, 3, StatType.Vision)],
            endsAt: EndsAt.Death, canStack: false, alignment: Alignment.Positive, restoreChangesOnEnd: true),
        // +1 ranged attack distance until the end of its owner's next action, lost (given back) once a game event
        // leaves whoever applied it out of its search (next to its owner, corners included, on both levels)
        new Data.Buff(Inspired, "Inspired", "",
            initialModifications:
                [new AttackModification(Change.AddMax, 1, AttackType.Ranged, AttackAttribute.MaxDistance)],
            endsAt: EndsAt.EndOf.This.Action, canStack: false, alignment: Alignment.Positive,
            triggers: [new Trigger(Event.GameEventApplied, [new ResultValidator(
                new EffectId("test-inspired-source-search"), [new Condition(ConditionFlag.NoActorTargetsFound)])])],
            removeOnConditionsMet: true,
            restoreChangesOnEnd: true),
        // Lasts until death: then a hoplite reemerges on its tile (nothing when its death blocks on-death behaviours)
        new Data.Buff(Reemerging, "Reemerging", "", finalEffects: [new EffectId("test-reemerge-create")],
            endsAt: EndsAt.Death, canStack: false, canResetDuration: false, alignment: Alignment.Positive),
        // Marked until the end of the next action phase (renewed by another mark): an attack aimed at it by a unit of
        // another kind than the one that marked it, from its enemies, consumes the mark for extra damage
        new Data.Buff(Spotted, "Spotted", "", endsAt: EndsAt.EndOf.Next.ActionPhase, canStack: false,
            canResetDuration: true, alignment: Alignment.Negative,
            triggers: [new Trigger(Event.EntityIsAttacked, [new Data.Validator(
                [new Condition(ConditionFlag.TargetIsDifferentTypeThanOrigin)],
                [new SpecificFlag(FilterFlag.Enemy), new SpecificFlag(FilterFlag.Unit)])])],
            removeOnConditionsMet: true, conditionalEffects: [new EffectId("test-spotted-damage")]),
        // Fully disabled (no ability, attack or move of its own, the action phase sat out) until the end of the next
        // action phase
        new Data.Buff(Dazed, "Dazed", "", modificationFlags: [EntityModificationFlag.FullyDisabled],
            endsAt: EndsAt.EndOf.Next.ActionPhase, canStack: false, canResetDuration: true,
            alignment: Alignment.Negative),
        // The alighting rider's wait: when it completes (at the third planning phase's start), it turns
        new Data.Wait(AlightingWait, "Alighting", "", EndsAt.StartOf.Third.Planning, Alit),
        // The grenadier's two shells: one a ranged attack, both back on a reload
        new Data.Ammunition(ShellsAmmunition, "Shells", "", maxAmmunitionAmount: 2,
            ammunitionAttackTypes: [AttackType.Ranged], ammunitionAmountLostOnHit: 1,
            onHitEffects: [new EffectId("test-shells-search")], ammunitionRecoveredOnReload: 2),
        new Data.Buff(Rearmed, "Rearmed", "", initialEffects: [new EffectId("test-rearm")], endsAt: EndsAt.Instant),
        // The grenadier's armour-piercing ranged attacks, for good (applied to the attack's base value, as Piercing
        // Blast's)
        new Data.Buff(ShrapnelBuff, "Shrapnel", "",
            initialModifications: [new AttackModification(AttackType.Ranged, [AttackModificationFlag.IgnoreArmour])],
            endsAt: EndsAt.Death),
        // Fully disabled for as long as the wait lasts, however it ends
        new Data.Buff(Alighting, "Alighting", "", modificationFlags: [EntityModificationFlag.FullyDisabled],
            endsAt: EndsAt.Death, canStack: false, canResetDuration: false, alignment: Alignment.Neutral,
            triggers: [new Trigger(Event.EntityBehaviourEnded, [new Data.Validator([new BehaviourCondition(
                ConditionFlag.DoesNotExist, AlightingWait, behaviourOwner: Location.Self)])])],
            removeOnConditionsMet: true),
        new Data.Buff(Alit, "Alit", "", initialEffects: [new EffectId("test-alight-create")], endsAt: EndsAt.Instant),
        // Lasts until death: then it blasts every unit next to it
        new Data.Buff(Fused, "Fused", "", finalEffects: [new EffectId("test-blast-search")], endsAt: EndsAt.Death,
            canStack: false, canResetDuration: false, alignment: Alignment.Neutral),
        // Raised ranged armour while in an aura (removed on leaving it)
        new Data.Buff(Guarded, "Guarded", "",
            initialModifications: [new StatModification(Change.AddMax, 2, StatType.RangedArmour)],
            endsAt: EndsAt.Death, canStack: false, canResetDuration: false, alignment: Alignment.Positive,
            restoreChangesOnEnd: true),
        // Lowers maximums (vision, melee armour) for its owner's next two actions when applied in the planning phase
        // (the end of the action going on counts as the first), reset when applied again
        new Data.Buff(Weakened, "Weakened", "",
            initialModifications: [new StatModification(Change.SubtractMax, 1, StatType.Vision),
                new StatModification(Change.SubtractMax, 1, StatType.MeleeArmour)],
            endsAt: EndsAt.EndOf.Next.Action, canStack: false, canResetDuration: true,
            alignment: Alignment.Negative, restoreChangesOnEnd: true),
        // Triggers: ends without its final change when its origin is interrupted or destroyed
        new Data.Buff(Reinforced, "Reinforced", "",
            finalModifications: [new StatModification(Change.AddMax, 1, StatType.Health)],
            endsAt: EndsAt.StartOf.Next.Planning, canStack: true, canResetDuration: false,
            triggers: [new Trigger(Event.OriginIsInterrupted), new Trigger(Event.OriginIsDestroyed)],
            removeOnConditionsMet: true),
        // Trigger: ends when its origin is destroyed
        new Data.Buff(Bound, "Bound", "", endsAt: EndsAt.Death, canStack: false,
            triggers: [new Trigger(Event.OriginIsDestroyed)], removeOnConditionsMet: true),
        // Trigger: ends when its player's stockpile was updated
        new Data.Buff(Greedy, "Greedy", "", endsAt: EndsAt.Death, canStack: false,
            triggers: [new Trigger(Event.PlayerResourcesStockpileUpdated)], removeOnConditionsMet: true),
        // Death durations with a final effect: losing the game
        new Data.Buff(ChampionBuff, "Champion", "", finalEffects: [new EffectId("test-lose")]),
        new Data.Buff(CoreBuff, "Core", "", finalEffects: [new EffectId("test-lose")]),
        // Incomes: storage, with a cost and diminishing return, and a faction resource
        new Data.Income(StashIncome, "Stash", "", [new ResourceModification(20, Storage),
            new ResourceModification(30, Essence)]),
        new Data.Income(CoreIncome, "Wellspring", "", [new ResourceModification(30, Essence)]),
        new Data.Income(MineIncome, "Mine", "", [new ResourceModification(2, Weapons)], diminishingReturn: 1,
            cost: [new Payment(Material, 2)]),
        new Data.Income(ShrineIncome, "Shrine", "", [new ResourceModification(1, Morale)]),
        // An exchange's output: given once, waiting for storage; the exchange's buff ends once no output is left
        new Data.Income(ShelfIncome, "Shelf", "", [new ResourceModification(4, Storage)]),
        new Data.Income(BarterIncome, "Barter", "", [new ResourceModification(5, Material)],
            waitForAvailableStorage: true, payouts: 1),
        new Data.Income(HaggleIncome, "Haggle", "", [new ResourceModification(1, Weapons)],
            waitForAvailableStorage: true, payouts: 1),
        new Data.Buff(Bartering, "Bartering", "", modificationFlags: [EntityModificationFlag.PlanningAbilitiesDisabled],
            endsAt: EndsAt.Death, canStack: false,
            triggers:
            [
                new Trigger(Event.EntityBehaviourEnded,
                [
                    new Validator([new BehaviourCondition(ConditionFlag.DoesNotExist, BarterIncome, Location.Self)]),
                    new Validator([new BehaviourCondition(ConditionFlag.DoesNotExist, HaggleIncome, Location.Self)])
                ])
            ], removeOnConditionsMet: true),
        // High ground, with an ascendable path closing for enemies
        new Data.HighGround(TowerHighGround, "Heights", "",
            [new Area(new Vector2Int(0, 0), new Vector2Int(2, 2))], [new EffectId("test-elevated-search")]),
        new Data.Ascendable(TowerAscendable, "Path", "",
            [new Area(new Vector2Int(0, 2), new Vector2Int(1, 1))],
            closingEnabled: true),
        // High ground, with an ascendable path from the walkable side that never closes
        new Data.HighGround(MoundHighGround, "Mound", "",
            [new Area(new Vector2Int(0, 0), new Vector2Int(2, 3))], [new EffectId("test-elevated-search")]),
        new Data.Ascendable(MoundAscendable, "Slope", "",
            [new Area(new Vector2Int(1, 1), new Vector2Int(1, 1))],
            closingEnabled: false),
        // The rampart's high ground, with the shared high ground search (its default)
        new Data.HighGround(RampartHighGround, "Parapet", "", [new Area(Vector2Int.Zero, Vector2Int.One)]),
        new Data.Ascendable(StepsAscendable, "Stairway", "", StepsPath, closingEnabled: false),
        new Data.HighGround(BelfryHighGround, "Overlook", "", [new Area(Vector2Int.Zero, Vector2Int.One)],
            [new EffectId("test-overlook-search")]),
        new Data.HighGround(KeepHighGround, "Garrison", "", [new Area(Vector2Int.Zero, new Vector2Int(2, 2))],
            [new EffectId("test-garrison-search")]),
        new Data.HighGround(GatehouseHighGround, "Gatehouse", "", [new Area(Vector2Int.Zero, new Vector2Int(1, 3))]),
        new Data.Ascendable(GatehouseAscendable, "Gateway", "", [new Area(new Vector2Int(0, 1), Vector2Int.One)],
            closingEnabled: true),
        // On a belfry: +2 vision, +1 ranged distance and +1 ranged damage (a unit without a ranged attack gets the vision)
        new Data.Buff(Overlooking, "Overlooking", "",
            initialModifications:
            [
                new AttackModification(Change.AddMax, 1, AttackType.Ranged, AttackAttribute.MaxAmount),
                new AttackModification(Change.AddMax, 1, AttackType.Ranged, AttackAttribute.MaxDistance),
                new StatModification(Change.AddMax, 2, StatType.Vision)
            ],
            canStack: false, canResetDuration: false, alignment: Alignment.Positive, restoreChangesOnEnd: true),
        // On a keep: +1 ranged armour, +1 vision and +1 ranged distance
        new Data.Buff(Garrisoned, "Garrisoned", "",
            initialModifications:
            [
                new StatModification(Change.AddMax, 1, StatType.RangedArmour),
                new AttackModification(Change.AddMax, 1, AttackType.Ranged, AttackAttribute.MaxDistance),
                new StatModification(Change.AddMax, 1, StatType.Vision)
            ],
            canStack: false, canResetDuration: false, alignment: Alignment.Positive, restoreChangesOnEnd: true),
        // Climbing down from high ground where no path leads, at 1 extra movement per tile (√2 diagonally)
        new Data.Buff(Grappling, "Grappling", "", initialModifications: [new ClimbingModification(null, 1)],
            endsAt: EndsAt.Death, canStack: false, canResetDuration: false, alignment: Alignment.Positive),
        new Data.Buff(Phasing, "Phasing", "", modificationFlags: [EntityModificationFlag.MovesThroughEnemyUnits],
            endsAt: EndsAt.Death, canStack: false, canResetDuration: false, alignment: Alignment.Positive),
        // The cart follows the one whose passive created it (the chain's origin), on a leash of 1
        new Data.Tether(CartTether, "Hitched", "", source: Location.Origin, extendsSelection: true, sharedDamage: true,
            maximumLeashRange: 1, sharesAreaOfEffect: AreaOfEffectSharing.WhenMissed),
        // The seized unit is tied to the leech who seized it, on a leash of 0, the leech coming onto it
        new Data.Tether(LeechTether, "Seized", "", source: Location.Inherited, sharedDamage: true, maximumLeashRange: 0,
            joining: Location.Source, sharesAreaOfEffect: AreaOfEffectSharing.WhenMissed),
        // On the seized unit and on the leech: nobody passes them, until the other dies (like Paralysing Grasp's buffs).
        // The seized unit attacks any team, doesn't move and uses no planning-phase or action-phase ability; the leech
        // doesn't attack, uses no ability and moves with the seized unit's maximum movement, given back at the end
        new Data.Buff(Latched, "Latched onto", "", modificationFlags:
            [
                EntityModificationFlag.BlocksEveryone, EntityModificationFlag.CanAttackAnyTeam,
                EntityModificationFlag.MovementDisabled, EntityModificationFlag.PlanningAbilitiesDisabled,
                EntityModificationFlag.MustExecuteAttack
            ],
            initialEffects: [new EffectId("test-latching-apply")], endsAt: EndsAt.Death, canStack: false,
            alignment: Alignment.Negative, triggers: [new Trigger(Event.OriginIsDestroyed)], removeOnConditionsMet: true),
        new Data.Buff(Latching, "Latching", "", modificationFlags:
            [
                EntityModificationFlag.BlocksEveryone, EntityModificationFlag.AbilitiesDisabled,
                EntityModificationFlag.CannotAttack
            ],
            initialModifications: [new StatCopyModification(Change.SetMax, Location.Source, 0, StatType.Movement)],
            endsAt: EndsAt.Death, canStack: false, alignment: Alignment.Positive,
            triggers: [new Trigger(Event.SourceIsDestroyed)], removeOnConditionsMet: true, restoreChangesOnEnd: true),
        // Until the action phase ends, the unit must attack in its action (like the possessed unit, but free to move)
        new Data.Buff(Goaded, "Goaded", "", modificationFlags: [EntityModificationFlag.MustExecuteAttack],
            endsAt: EndsAt.EndOf.This.ActionPhase, canStack: false, alignment: Alignment.Negative),
        // Every unit passes through it
        new Data.Buff(Faded, "Faded", "", modificationFlags: [EntityModificationFlag.BlocksNobody], endsAt: EndsAt.Death,
            canStack: false, alignment: Alignment.Positive),
        // The hitched unit follows the drover who hitched it (the chain's origin), on a leash of 1, still its own actor
        new Data.Tether(Hitched, "Hitched to a drover", "", source: Location.Origin, maximumLeashRange: 1),
        // The cart goes with the hauler: from the cart's point of view, the hauler (who created it) is its source
        new Data.Buff(CartFate, "Hitched for good", "", endsAt: EndsAt.Death, canStack: false,
            triggers: [new Trigger(Event.SourceIsDestroyed)], conditionalEffects: [new EffectId("test-cart-destroy")]),
        // An ember on every tile the cart leaves
        new Data.Buff(CartTrail, "Trail", "", endsAt: EndsAt.Death, canStack: false,
            triggers: [new Trigger(Event.EntityLeftTile)], conditionalEffects: [new EffectId("test-ember-create")]),
        // Gone at the start of the hauler's next action (the ember doesn't act: the closest actor in its chain does)
        // or when the hauler, who started the chain, is destroyed
        new Data.Buff(EmberFading, "Fading", "", endsAt: EndsAt.StartOf.Next.Action, canStack: false,
            finalEffects: [new EffectId("test-ember-destroy")], triggers: [new Trigger(Event.OriginIsDestroyed)],
            conditionalEffects: [new EffectId("test-ember-destroy")]),
        // The vault's wait: the scout arrives when it completes
        new Data.Wait(Vaulting, "Vaulting", "", EndsAt.EndOf.This.ActionPhase),
        // The puddle grows at the end of the action phase it was spilled in and dries up at the end of the next one
        new Data.Wait(PuddleSettling, "Settling", "", EndsAt.EndOf.This.ActionPhase, PuddleSettled),
        new Data.Buff(PuddleSettled, "Settled", "", initialModifications: [new SizeModification(Change.SetMax, 3)],
            finalEffects: [new EffectId("test-puddle-dry")], endsAt: EndsAt.EndOf.This.ActionPhase),
        // Sticks to a unit until the end of its next action: it sees and reaches less, and is hurt when that action
        // starts
        new Data.Buff(Muddied, "Muddied", "",
            initialModifications:
            [
                new StatModification(Change.SubtractMax, 3, StatType.Vision),
                new AttackModification(Change.SubtractMax, 3, AttackType.Melee, AttackAttribute.MaxDistance),
                new AttackModification(Change.SubtractMax, 3, AttackType.Ranged, AttackAttribute.MaxDistance)
            ],
            endsAt: EndsAt.EndOf.This.Action, canStack: false, canResetDuration: false,
            alignment: Alignment.Negative, triggers: [new Trigger(Event.EntityStartedAction)],
            conditionalEffects: [new EffectId("test-mud-damage")], restoreChangesOnEnd: true),
        // The grub's decay: each time the withering ends (at the end of its owner's action) it adds a decay and renews
        // itself; each decay hurts when it starts and renews itself when it ends, so the hurt grows by 1 each action.
        // Both stack: a buff renewed by its own final effect is added while the old one still ends
        new Data.Buff(Withering, "Withering", "",
            finalEffects: [new EffectId("test-decay-apply"), new EffectId("test-withering-apply")],
            endsAt: EndsAt.EndOf.This.Action, canStack: true, canResetDuration: false, alignment: Alignment.Negative),
        new Data.Buff(Decaying, "Decaying", "", initialEffects: [new EffectId("test-decay-damage")],
            finalEffects: [new EffectId("test-decay-apply")],
            endsAt: EndsAt.EndOf.This.Action, canStack: true, canResetDuration: false, alignment: Alignment.Negative),
        // Placement validators and helper limits
        new Data.Buildable(HallBuildable, "", "", [OnLowGroundUnoccupied(), NotOnMountains(),
            new Data.Validator([new Condition(ConditionFlag.TargetIsUnoccupied)])]),
        new Data.Buildable(TowerBuildable, "", "", [OnLowGroundUnoccupied(), NotOnMountains(),
            new Data.Validator([new Condition(ConditionFlag.TargetIsUnoccupied)])]),
        new Data.Buildable(MineBuildable, "", "",
        [
            OnLowGroundUnoccupied(), new Data.Validator([new Condition(ConditionFlag.TargetIsUnoccupied)]),
            new Data.Validator([new TileCondition(ConditionFlag.Exists, TileId.Scraps)]), NotOnMountains()
        ], maximumHelpers: 2),
        new Data.Buildable(ShrineBuildable, "", "", [OnLowGroundUnoccupied(), NotOnMountains(),
            new Data.Validator([new Condition(ConditionFlag.TargetIsUnoccupied)])]),
        new Data.Buildable(MarkerBuildable, "", "", [OnLowGroundUnoccupied(), NotOnMountains(),
            new Data.Validator([new Condition(ConditionFlag.TargetIsUnoccupied)])]),
        new Data.Buildable(MastBuildable, "", "", [OnLowGroundUnoccupied(), NotOnMountains(),
            new Data.Validator([new Condition(ConditionFlag.TargetIsUnoccupied)]),
            new Data.Validator([new MaskCondition(ConditionFlag.Exists, Current)])]),
        new Data.MaskProvider(Generating, "Generating", "", Current, new Circle(2, 0)),
        new Data.MaskProvider(Conducting, "Conducting", "", Current, new Circle(3, 0), relays: true),
        new Data.Buff(Depending, "Depending", "", endsAt: EndsAt.Death, canStack: false,
            triggers: [new Trigger(Event.EntityStartedActionPhase, [WithoutCurrent()])],
            conditionalEffects: [new EffectId("test-starve-damage"), new EffectId("test-starve")]),
        new Data.Buff(Starved, "Starved", "", modificationFlags: [EntityModificationFlag.AbilitiesDisabled],
            endsAt: EndsAt.Death, canStack: false, alignment: Alignment.Negative,
            triggers: [new Trigger(Event.GameEventApplied, [WithCurrent()])], removeOnConditionsMet: true,
            restoreChangesOnEnd: true),
        new Data.MaskProvider(ConductingFar, "Conducting Far", "", Current, new Circle(5, 0), relays: true),
        new Data.Buff(Recharged, "Recharged", "",
            initialModifications: [new StatModification(Change.AddCurrent, 1, StatType.Shields)],
            endsAt: EndsAt.Instant, canStack: false),
        new Data.Buff(ProcessionBuff, "Procession", "",
            initialModifications: [new StatModification(Change.AddMax, 2, StatType.Movement),
                new StatModification(Change.AddCurrent, 2, StatType.Movement)],
            endsAt: EndsAt.EndOf.This.ActionPhase, canStack: false, canResetDuration: true,
            alignment: Alignment.Positive, restoreChangesOnEnd: true),
        new Data.Buff(ChapelSilent, "Silent", "", endsAt: EndsAt.Death, canStack: false,
            triggers: [new Trigger(Event.GameEventApplied, [WithCurrent()])], removeOnConditionsMet: true,
            conditionalEffects: [new EffectId("test-chapel-morale")]),
        new Data.Income(ChapelMorale, "Morale", "", [new ResourceModification(1, Morale)],
            triggers: [new Trigger(Event.GameEventApplied, [WithoutCurrent()])], removeOnConditionsMet: true,
            conditionalEffects: [new EffectId("test-chapel-silent")]),
        new Data.Buff(Conjured, "Conjured", "", initialEffects: [new EffectId("test-image-create")], endsAt: EndsAt.Instant,
            canStack: true),
        new Data.InterceptDamage(ImageHurt, "Image Hurt", "", EndsAt.Death, shareWith: Location.Source,
            amountShared: new Data.Amount(0, 0.5f), damageTypeShared: DamageType.Pure, ownerAllowed: true),
        new Data.Buff(ImageBurst, "Image Burst", "", finalEffects: [new EffectId("test-image-burst-search")],
            endsAt: EndsAt.Death, canStack: false),
        new Data.Buff(ImageFading, "Image Fading", "", finalEffects: [new EffectId("test-image-fade")],
            endsAt: EndsAt.EndOf.Next.ActionPhase, canStack: false, triggers: [new Trigger(Event.SourceIsDestroyed)],
            removeOnConditionsMet: true, conditionalEffects: [new EffectId("test-image-fade")]),
        new Data.Buff(Shaken, "Shaken", "",
            initialModifications: [new StatModification(Change.MultiplyMax, 0.5f, StatType.Movement)],
            endsAt: EndsAt.EndOf.This.Action, canStack: false, canResetDuration: true, alignment: Alignment.Negative,
            restoreChangesOnEnd: true),
        new Data.Buff(Entrenching, "Entrenching", "", finalEffects: [new EffectId("test-bulwark-destroy")],
            endsAt: EndsAt.StartOf.Next.Action, canStack: false, triggers: [new Trigger(Event.OriginIsDestroyed)],
            removeOnConditionsMet: true, conditionalEffects: [new EffectId("test-bulwark-destroy")]),
        new Data.Buff(Entrenched, "Entrenched", "",
            initialModifications: [new StatModification(Change.AddMax, 3, StatType.MeleeArmour),
                new StatModification(Change.AddMax, 3, StatType.RangedArmour)],
            endsAt: EndsAt.Death, canStack: false, alignment: Alignment.Positive, restoreChangesOnEnd: true),
        // Half of the damage goes to each warden covering the unit, the hit itself halved once
        new Data.InterceptDamage(Shielded, "Shielded", "", EndsAt.Death,
            interceptedDamageTypes: [DamageType.Melee, DamageType.Ranged], shareWith: Location.Origin,
            amountShared: new Data.Amount(0, 0.5f), reduceByTheSharedAmount: true, reduceOnceForAllOwners: true,
            ownerAllowed: true),
        new Data.Buff(StokeCold, "Cold", "", endsAt: EndsAt.Death, canStack: false,
            triggers: [new Trigger(Event.GameEventApplied, [WithCurrent()])], removeOnConditionsMet: true,
            conditionalEffects: [new EffectId("test-stoke-hot")]),
        new Data.Income(StokeIncome, "Hot", "", [new ResourceModification(2, Material)],
            triggers: [new Trigger(Event.GameEventApplied, [WithoutCurrent()])], removeOnConditionsMet: true,
            conditionalEffects: [new EffectId("test-stoke-cold")]),
        new Data.Buff(StokeArmour, "Hot", "",
            initialModifications: [new StatModification(Change.AddMax, 2, StatType.MeleeArmour)],
            endsAt: EndsAt.Death, canStack: false,
            triggers: [new Trigger(Event.GameEventApplied, [WithoutCurrent()])], removeOnConditionsMet: true,
            restoreChangesOnEnd: true),
        // On a machine manned: its crew counts one more, then who manned it leaves
        new Data.Buff(Manning, "", "", initialEffects: [new EffectId("test-man-count")],
            finalEffects: [new EffectId("test-man-leave")], endsAt: EndsAt.Instant),
        // Being fixed until the next planning phase's start, unless who fixes it is interrupted or destroyed: then it
        // gains health, or its alighting takes one turn less
        new Data.Buff(Fixed, "Fixed", "", initialEffects: [new EffectId("test-fix-self")],
            finalModifications: [new StatModification(Change.AddCurrent, 2, StatType.Health)],
            endsAt: EndsAt.StartOf.Next.Planning, canStack: true, canResetDuration: false,
            triggers: [new Trigger(Event.OriginIsInterrupted), new Trigger(Event.OriginIsDestroyed)],
            removeOnConditionsMet: true),
        new Data.Buff(Hastened, "Hastened", "", initialEffects: [new EffectId("test-fix-self")],
            finalModifications: [new DurationModification(Change.SubtractCurrent, 1, AlightingWait)],
            endsAt: EndsAt.StartOf.Next.Planning, canStack: true, canResetDuration: false,
            triggers: [new Trigger(Event.OriginIsInterrupted), new Trigger(Event.OriginIsDestroyed)],
            removeOnConditionsMet: true),
        new Data.Wait(Fixing, "Fixing", "", EndsAt.StartOf.Next.Planning),
        new Data.Counter(RigCrew, "Crew", "", maxAmount: 2, triggerAmount: 2,
            triggeredEffects: [new EffectId("test-rig-machine-wake")]),
        new Data.Buff(RigUnmanned, "Unmanned", "", modificationFlags: [EntityModificationFlag.FullyDisabled],
            endsAt: EndsAt.Death, canStack: false, alignment: Alignment.Negative),
        new Data.Counter(TurretCrew, "Crew", "", maxAmount: 1, triggerAmount: 1,
            triggeredEffects: [new EffectId("test-turret-machine-wake")]),
        new Data.Buff(TurretUnmanned, "Unmanned", "", modificationFlags: [EntityModificationFlag.FullyDisabled],
            endsAt: EndsAt.Death, canStack: false, alignment: Alignment.Negative),
        // The blast is called off when the bombard is interrupted or destroyed; it can neither attack nor move until then
        // (applied as its action ends, after that end was counted: "this action" is its next one)
        new Data.Buff(BlastComing, "Blast Coming", "",
            modificationFlags: [EntityModificationFlag.ProvidesVisionToOriginAllies],
            initialModifications: [new StatModification(Change.SetMax, 0, StatType.Vision)],
            initialEffects: [new EffectId("test-loading-apply")],
            finalEffects: [new EffectId("test-blast-zone-search"), new EffectId("test-blast-zone-destroy")],
            endsAt: EndsAt.EndOf.This.Action, canStack: false, alignment: Alignment.Neutral,
            triggers: [new Trigger(Event.OriginIsInterrupted), new Trigger(Event.OriginIsDestroyed)],
            removeOnConditionsMet: true,
            conditionalEffects: [new EffectId("test-loading-remove"), new EffectId("test-blast-zone-destroy")]),
        new Data.Buff(Pinging, "Pinging", "",
            modificationFlags: [EntityModificationFlag.ProvidesVisionToOriginPlayer],
            initialModifications: [new StatModification(Change.SetMax, 0, StatType.Vision)],
            finalEffects: [new EffectId("test-sounded-destroy")], endsAt: EndsAt.EndOf.This.Planning),
        new Data.Buff(Echoing, "Echoing", "",
            modificationFlags: [EntityModificationFlag.OnlyVisibleToAllies, EntityModificationFlag.OnlyVisibleInFogOfWar],
            finalEffects: [new EffectId("test-sounded-destroy")], endsAt: EndsAt.StartOf.Next.Planning),
        new Data.Buff(Loading, "Loading", "",
            modificationFlags: [EntityModificationFlag.CannotAttack, EntityModificationFlag.MovementDisabled],
            endsAt: EndsAt.EndOf.This.Action, canStack: false),
        new Data.Buff(AimedAt, "Aimed At", "", endsAt: EndsAt.EndOf.Next.ActionPhase, canStack: false,
            canResetDuration: true, alignment: Alignment.Negative,
            triggers:
            [
                new Trigger(Event.GameEventApplied, [new Data.Validator([new AttackDistanceCondition(
                    ConditionFlag.DoesNotExist, AttackType.Ranged, Location.Origin)])]),
                new Trigger(Event.OriginIsDestroyed)
            ],
            removeOnConditionsMet: true, ownerAllowed: true),
        new Data.Buildable(RigBuildable, "", "", [OnLowGroundUnoccupied(), NotOnMountains(),
            new Data.Validator([new Condition(ConditionFlag.TargetIsUnoccupied)])], maximumHelpers: 3),
        new Data.Buildable(TurretBuildable, "", "",
            [new Data.Validator([new EntityCondition(ConditionFlag.Exists, Belfry),
                new EntityCondition(ConditionFlag.Exists, Keep)])], maximumHelpers: 1),
        new Data.Buildable(InProductionBuildable, "", "",
        [
            OnLowGroundUnoccupied(),
            new Data.Validator([new TileCondition(ConditionFlag.DoesNotExist, TileId.Mountains)])
        ], maximumHelpers: 1)
    ];

    #endregion

    private static Data.Validator WithCurrent() => new([new MaskCondition(ConditionFlag.Exists, Current)]);

    private static Data.Validator WithoutCurrent() => new([new MaskCondition(ConditionFlag.DoesNotExist, Current)]);

    #region Factions and content

    /// <summary>The starting setup a game can choose instead of the factions' first one.</summary>
    public static readonly StartingSetupId OtherSetup = new("test-other-setup");

    private static IList<StartingSetup> Setups(StartingSetup first, IList<EntityId> others, params Payment[] resources)
        => [first, new StartingSetup(OtherSetup, "Other", "", others, resources)];

    private static readonly Faction FactionA = new(FactionId.Revelators, "Faction A", "",
        [Material, Essence, Storage, Weapons],
        Setups(TestBlueprints.Start([Leader, Builder, Fighter], new Payment(Material, 17), new Payment(Weapons, 4))[0],
            [Leader, Fighter, Fighter], new Payment(Material, 5)));

    private static readonly Faction FactionB = new(FactionId.Uee, "Faction B", "", [Material, Essence, Morale],
        Setups(TestBlueprints.Start([Core, Builder, Fighter], new Payment(Material, 17))[0], [Core, Archer],
            new Payment(Material, 6)));

    /// <summary>The whole blueprint; factions start as described above unless other starting entities are given.</summary>
    /// <param name="startingEntities">Both factions' starting entities instead of the default ones.</param>
    /// <param name="factionBStartingEntities">Faction B's own, if they differ from faction A's.</param>
    public static Blueprint Content(IList<EntityId>? startingEntities = null,
        IList<EntityId>? factionBStartingEntities = null) => new TestContent()
        .With(Resources().ToArray())
        .With(new Data.Tile(TileId.Scraps, nameof(TileId.Scraps), "", Terrain.Scraps, 1f),
            new Data.Tile(TileId.Celestium, nameof(TileId.Celestium), "", Terrain.Celestium, 1f))
        .With(Units().ToArray())
        .With(Structures().ToArray())
        .With(Doodads().ToArray())
        .With(Abilities().ToArray())
        .With(Effects().ToArray())
        .With(Behaviours().ToArray())
        .With(new Mask(Current))
        .With(new ResearchDefinition(Sharpening, "Sharpening", "", FactionId.Uee),
            new ResearchDefinition(Masonry, "Masonry", "", FactionId.Uee),
            new ResearchDefinition(Rope, "Rope", "", FactionId.Uee),
            new ResearchDefinition(Smoke, "Smoke", "", FactionId.Uee),
            new ResearchDefinition(Brood, "Brood", "", FactionId.Uee),
            new ResearchDefinition(Piercing, "Piercing", "", FactionId.Uee),
            new ResearchDefinition(Medicine, "Medicine", "", FactionId.Uee),
            new ResearchDefinition(Wiring, "Wiring", "", FactionId.Uee))
        .With(startingEntities is null
            ? [FactionA, FactionB]
            : [Starting(FactionA, startingEntities), 
                Starting(FactionB, factionBStartingEntities ?? startingEntities)])
        .Build();

    private static Faction Starting(Faction faction, IList<EntityId> startingEntities) => new(faction.Id,
        faction.DisplayName, faction.Description, faction.AvailableResources,
        TestBlueprints.Start(startingEntities, faction.GetStartingSetup(null).BonusResources.ToArray()));

    /// <summary>A session of the two test players (faction A, faction B) on the standard map.</summary>
    /// <param name="startingEntities">Both factions' starting entities instead of the default ones.</param>
    /// <param name="factionBStartingEntities">Faction B's own, if they differ from faction A's.</param>
    public static LowAgeRunner.ScenarioBuilder Scenario(IList<EntityId>? startingEntities = null,
        IList<EntityId>? factionBStartingEntities = null)
        => new LowAgeRunner.ScenarioBuilder(Content(startingEntities, factionBStartingEntities))
            .WithPlayers(CoreTestData.Revelators, CoreTestData.Uee)
            .WithOptions(new GameOptions(UseLineOfSight: false, ResearchEnabled: true));

    #endregion
}
