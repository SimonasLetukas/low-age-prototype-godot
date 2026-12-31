using LowAgeCommon;

namespace LowAgeData.Collections
{
    public static class StructuresCollection
    {
        public static List<Structure> Get()
        {
            return new List<Structure>
            {
                new Structure(
                    id: StructureId.Citadel,
                    displayName: nameof(StructureId.Citadel).CamelCaseToWords(),
                    description: $"{nameof(StructureId.Citadel).CamelCaseToWords()} promotes new units, provides the " +
                                 "first Population and storage for Weapons, and can be climbed and used as high " +
                                 "ground.",
                    statistics: new List<Stat>
                    {
                        new CombatStat(maxAmount: 5, hasCurrent: false, combatType: StatType.Vision, minAmount: 1)
                    },
                    originalFaction: FactionId.Revelators,
                    actorAttributes: new List<ActorAttribute>(),
                    abilities: new List<AbilityId>
                    {
                        AbilityId.Shared.PassiveIncome,
                        AbilityId.Citadel.ExecutiveStash,
                        AbilityId.Citadel.Ascendable,
                        AbilityId.Citadel.HighGround,
                        AbilityId.Citadel.PromoteGoons
                    },
                    size: new Vector2Int(x: 4, y: 3),
                    centerPoint: new Vector2Int(x: 1, y: 1),
                    destructible: false,
                    walkableAreas: new List<Area>
                    {
                        new Area(
                            start: new Vector2Int(x: 2, y: 0),
                            size: new Vector2Int(x: 2, y: 3))
                    }),
                
                new Structure(
                    id: StructureId.Hut,
                    displayName: nameof(StructureId.Hut).CamelCaseToWords(),
                    description: $"{nameof(StructureId.Hut).CamelCaseToWords()} brings Scraps income and should be " +
                                 $"built on top of Scraps resources.",
                    statistics: new List<Stat>
                    {
                        new CombatStat(maxAmount: 50, hasCurrent: true, combatType: StatType.Health),
                        new CombatStat(maxAmount: 1, hasCurrent: false, combatType: StatType.MeleeArmour),
                        new CombatStat(maxAmount: 20, hasCurrent: false, combatType: StatType.RangedArmour),
                        new CombatStat(maxAmount: 4, hasCurrent: false, combatType: StatType.Vision, minAmount: 1)
                    },
                    originalFaction: FactionId.Revelators,
                    actorAttributes: new List<ActorAttribute>
                    {
                        ActorAttribute.Light,
                        ActorAttribute.Structure
                    },
                    abilities: new List<AbilityId>
                    {
                        AbilityId.Hut.Building,
                        AbilityId.Shared.ScrapsIncome
                    },
                    size: new Vector2Int(x: 2, y: 2)),
                
                new Structure(
                    id: StructureId.Obelisk,
                    displayName: nameof(StructureId.Obelisk).CamelCaseToWords(),
                    description: $"{nameof(StructureId.Obelisk).CamelCaseToWords()} provides Celestium income and " +
                                 "should be built on top of Celestium resources.",
                    statistics: new List<Stat>
                    {
                        new CombatStat(maxAmount: 60, hasCurrent: true, combatType: StatType.Health),
                        new CombatStat(maxAmount: 3, hasCurrent: false, combatType: StatType.MeleeArmour),
                        new CombatStat(maxAmount: 20, hasCurrent: false, combatType: StatType.RangedArmour),
                        new CombatStat(maxAmount: 4, hasCurrent: false, combatType: StatType.Vision, minAmount: 1)
                    },
                    originalFaction: FactionId.Revelators,
                    actorAttributes: new List<ActorAttribute>
                    {
                        ActorAttribute.Armoured,
                        ActorAttribute.Structure
                    },
                    abilities: new List<AbilityId>
                    {
                        AbilityId.Obelisk.Building,
                        AbilityId.Shared.CelestiumIncome,
                        AbilityId.Obelisk.CelestiumDischarge
                    },
                    size: new Vector2Int(x: 2, y: 2)),
                
                new Structure(
                    id: StructureId.Shack,
                    displayName: nameof(StructureId.Shack).CamelCaseToWords(),
                    description: $"{nameof(StructureId.Shack).CamelCaseToWords()} houses Population needed for new " +
                                 $"unit production.",
                    statistics: new List<Stat>
                    {
                        new CombatStat(maxAmount: 35, hasCurrent: true, combatType: StatType.Health),
                        new CombatStat(maxAmount: 2, hasCurrent: false, combatType: StatType.MeleeArmour),
                        new CombatStat(maxAmount: 15, hasCurrent: false, combatType: StatType.RangedArmour),
                        new CombatStat(maxAmount: 4, hasCurrent: false, combatType: StatType.Vision, minAmount: 1)
                    },
                    originalFaction: FactionId.Revelators,
                    actorAttributes: new List<ActorAttribute>
                    {
                        ActorAttribute.Light,
                        ActorAttribute.Structure
                    },
                    abilities: new List<AbilityId>
                    {
                        AbilityId.Shared.Revelators.BuildingStructure,
                        AbilityId.Shack.Accommodation,
                        AbilityId.Shack.ExchangeForRangedWeapon,
                        AbilityId.Shack.ExchangeForSpecialWeapon,
                        AbilityId.Shack.ExchangeForMeleeWeapons
                    },
                    size: new Vector2Int(x: 1, y: 1)),
                
                new Structure(
                    id: StructureId.Smith,
                    displayName: nameof(StructureId.Smith).CamelCaseToWords(),
                    description: $"{nameof(StructureId.Smith).CamelCaseToWords()} works on Melee Weapon production.",
                    statistics: new List<Stat>
                    {
                        new CombatStat(maxAmount: 75, hasCurrent: true, combatType: StatType.Health),
                        new CombatStat(maxAmount: 1, hasCurrent: false, combatType: StatType.MeleeArmour),
                        new CombatStat(maxAmount: 20, hasCurrent: false, combatType: StatType.RangedArmour),
                        new CombatStat(maxAmount: 4, hasCurrent: false, combatType: StatType.Vision, minAmount: 1)
                    },
                    originalFaction: FactionId.Revelators,
                    actorAttributes: new List<ActorAttribute>
                    {
                        ActorAttribute.Armoured,
                        ActorAttribute.Structure
                    },
                    abilities: new List<AbilityId>
                    {
                        AbilityId.Shared.Revelators.BuildingStructure,
                        AbilityId.Smith.MeleeWeaponProduction,
                    },
                    size: new Vector2Int(x: 1, y: 2)),
                
                new Structure(
                    id: StructureId.Fletcher,
                    displayName: nameof(StructureId.Fletcher).CamelCaseToWords(),
                    description: $"{nameof(StructureId.Fletcher).CamelCaseToWords()} works on Ranged Weapon production.",
                    statistics: new List<Stat>
                    {
                        new CombatStat(maxAmount: 80, hasCurrent: true, combatType: StatType.Health),
                        new CombatStat(maxAmount: 1, hasCurrent: false, combatType: StatType.MeleeArmour),
                        new CombatStat(maxAmount: 20, hasCurrent: false, combatType: StatType.RangedArmour),
                        new CombatStat(maxAmount: 4, hasCurrent: false, combatType: StatType.Vision, minAmount: 1)
                    },
                    originalFaction: FactionId.Revelators,
                    actorAttributes: new List<ActorAttribute>
                    {
                        ActorAttribute.Armoured,
                        ActorAttribute.Structure
                    },
                    abilities: new List<AbilityId>
                    {
                        AbilityId.Shared.Revelators.BuildingStructure,
                        AbilityId.Fletcher.RangedWeaponProduction,
                    },
                    size: new Vector2Int(x: 2, y: 2)),
                
                new Structure(
                    id: StructureId.Alchemy,
                    displayName: nameof(StructureId.Alchemy).CamelCaseToWords(),
                    description: $"{nameof(StructureId.Alchemy).CamelCaseToWords()} works on Special Weapon production.",
                    statistics: new List<Stat>
                    {
                        new CombatStat(maxAmount: 90, hasCurrent: true, combatType: StatType.Health),
                        new CombatStat(maxAmount: 1, hasCurrent: false, combatType: StatType.MeleeArmour),
                        new CombatStat(maxAmount: 20, hasCurrent: false, combatType: StatType.RangedArmour),
                        new CombatStat(maxAmount: 4, hasCurrent: false, combatType: StatType.Vision, minAmount: 1)
                    },
                    originalFaction: FactionId.Revelators,
                    actorAttributes: new List<ActorAttribute>
                    {
                        ActorAttribute.Armoured,
                        ActorAttribute.Structure
                    },
                    abilities: new List<AbilityId>
                    {
                        AbilityId.Shared.Revelators.BuildingStructure,
                        AbilityId.Alchemy.SpecialWeaponProduction,
                    },
                    size: new Vector2Int(x: 2, y: 3)),
                
                new Structure(
                    id: StructureId.Depot,
                    displayName: nameof(StructureId.Depot).CamelCaseToWords(),
                    description: $"{nameof(StructureId.Depot).CamelCaseToWords()} provides storage to all Weapons.",
                    statistics: new List<Stat>
                    {
                        new CombatStat(maxAmount: 65, hasCurrent: true, combatType: StatType.Health),
                        new CombatStat(maxAmount: 0, hasCurrent: false, combatType: StatType.MeleeArmour),
                        new CombatStat(maxAmount: 20, hasCurrent: false, combatType: StatType.RangedArmour),
                        new CombatStat(maxAmount: 4, hasCurrent: false, combatType: StatType.Vision, minAmount: 1)
                    },
                    originalFaction: FactionId.Revelators,
                    actorAttributes: new List<ActorAttribute>
                    {
                        ActorAttribute.Armoured,
                        ActorAttribute.Structure
                    },
                    abilities: new List<AbilityId>
                    {
                        AbilityId.Shared.Revelators.BuildingStructure,
                        AbilityId.Depot.WeaponStorage,
                    },
                    size: new Vector2Int(x: 2, y: 2)),
                
                new Structure(
                    id: StructureId.Workshop,
                    displayName: nameof(StructureId.Workshop).CamelCaseToWords(),
                    description: $"{nameof(StructureId.Workshop).CamelCaseToWords()} can be used to research various " +
                                 $"upgrades.",
                    statistics: new List<Stat>
                    {
                        new CombatStat(maxAmount: 55, hasCurrent: true, combatType: StatType.Health),
                        new CombatStat(maxAmount: 2, hasCurrent: false, combatType: StatType.MeleeArmour),
                        new CombatStat(maxAmount: 20, hasCurrent: false, combatType: StatType.RangedArmour),
                        new CombatStat(maxAmount: 4, hasCurrent: false, combatType: StatType.Vision, minAmount: 1)
                    },
                    originalFaction: FactionId.Revelators,
                    actorAttributes: new List<ActorAttribute>
                    {
                        ActorAttribute.Armoured,
                        ActorAttribute.Structure
                    },
                    abilities: new List<AbilityId>
                    {
                        AbilityId.Shared.Revelators.BuildingStructure,
                        AbilityId.Workshop.Research
                    },
                    size: new Vector2Int(x: 2, y: 2)),
                
                new Structure(
                    id: StructureId.Outpost,
                    displayName: nameof(StructureId.Outpost).CamelCaseToWords(),
                    description: $"{nameof(StructureId.Outpost).CamelCaseToWords()} can be climbed and used as a tower.",
                    statistics: new List<Stat>
                    {
                        new CombatStat(maxAmount: 90, hasCurrent: true, combatType: StatType.Health),
                        new CombatStat(maxAmount: 1, hasCurrent: false, combatType: StatType.MeleeArmour),
                        new CombatStat(maxAmount: 20, hasCurrent: false, combatType: StatType.RangedArmour),
                        new CombatStat(maxAmount: 4, hasCurrent: false, combatType: StatType.Vision, minAmount: 1)
                    },
                    originalFaction: FactionId.Revelators,
                    actorAttributes: new List<ActorAttribute>
                    {
                        ActorAttribute.Armoured,
                        ActorAttribute.Structure
                    },
                    abilities: new List<AbilityId>
                    {
                        AbilityId.Shared.Revelators.BuildingStructure,
                        AbilityId.Outpost.Ascendable,
                        AbilityId.Outpost.HighGround
                    },
                    size: new Vector2Int(x: 1, y: 1)),
                
                // Decided: its sides are the user's drawing (its two custom areas: each end's column and the one beyond it, three
                // rows, none in both), turning with it.
                new Structure(
                    id: StructureId.Barricade,
                    displayName: nameof(StructureId.Barricade).CamelCaseToWords(),
                    description: $"{nameof(StructureId.Barricade).CamelCaseToWords()} helps to defend against ranged " +
                                 $"attacks and acts as an obstacle for melee units.",
                    statistics: new List<Stat>
                    {
                        new CombatStat(maxAmount: 65, hasCurrent: true, combatType: StatType.Health),
                        new CombatStat(maxAmount: 0, hasCurrent: false, combatType: StatType.MeleeArmour),
                        new CombatStat(maxAmount: 20, hasCurrent: false, combatType: StatType.RangedArmour),
                        new CombatStat(maxAmount: 4, hasCurrent: false, combatType: StatType.Vision, minAmount: 1)
                    },
                    originalFaction: FactionId.Revelators,
                    actorAttributes: new List<ActorAttribute>
                    {
                        ActorAttribute.Light,
                        ActorAttribute.Structure
                    },
                    abilities: new List<AbilityId>
                    {
                        AbilityId.Shared.Revelators.BuildingStructure,
                        AbilityId.Barricade.ProtectiveShield,
                        AbilityId.Barricade.Caltrops,
                        AbilityId.Barricade.Decompose
                    },
                    size: new Vector2Int(x: 2, y: 1)),
                
                new Structure(
                    id: StructureId.BatteryCore,
                    displayName: nameof(StructureId.BatteryCore).CamelCaseToWords(),
                    description: $"{nameof(StructureId.BatteryCore).CamelCaseToWords()} provides Power, a small " +
                                 "income and the construction of other structures. UEE loses when it is destroyed.",
                    statistics: new List<Stat>
                    {
                        new CombatStat(maxAmount: 100, hasCurrent: true, combatType: StatType.Health),
                        new CombatStat(maxAmount: 0, hasCurrent: true, combatType: StatType.Shields),
                        new CombatStat(maxAmount: 1, hasCurrent: false, combatType: StatType.MeleeArmour),
                        new CombatStat(maxAmount: 20, hasCurrent: false, combatType: StatType.RangedArmour),
                        new CombatStat(maxAmount: 15, hasCurrent: false, combatType: StatType.Vision, minAmount: 1)
                    },
                    originalFaction: FactionId.Uee,
                    actorAttributes: new List<ActorAttribute>
                    {
                        ActorAttribute.Armoured,
                        ActorAttribute.Mechanical,
                        ActorAttribute.Structure
                    },
                    abilities: new List<AbilityId>
                    {
                        AbilityId.Shared.Uee.PowerGenerator,
                        AbilityId.Shared.PassiveIncome,
                        AbilityId.BatteryCore.PowerGrid,
                        AbilityId.Shared.Uee.Build,
                        AbilityId.BatteryCore.FusionCoreUpgrade
                    },
                    size: new Vector2Int(x: 3, y: 3)),
                
                new Structure(
                    id: StructureId.FusionCore,
                    displayName: nameof(StructureId.FusionCore).CamelCaseToWords(),
                    description: $"{nameof(StructureId.FusionCore).CamelCaseToWords()} provides Power farther away, " +
                                 "attacks nearby enemies and unlocks new units and structures.",
                    statistics: new List<Stat>
                    {
                        new CombatStat(maxAmount: 100, hasCurrent: true, combatType: StatType.Health),
                        new CombatStat(maxAmount: 25, hasCurrent: true, combatType: StatType.Shields),
                        new CombatStat(maxAmount: 1, hasCurrent: false, combatType: StatType.MeleeArmour),
                        new CombatStat(maxAmount: 20, hasCurrent: false, combatType: StatType.RangedArmour),
                        new CombatStat(maxAmount: 15, hasCurrent: false, combatType: StatType.Vision, minAmount: 1)
                    },
                    originalFaction: FactionId.Uee,
                    actorAttributes: new List<ActorAttribute>
                    {
                        ActorAttribute.Armoured,
                        ActorAttribute.Mechanical,
                        ActorAttribute.Structure
                    },
                    abilities: new List<AbilityId>
                    {
                        AbilityId.Shared.Uee.PowerGenerator,
                        AbilityId.Shared.PassiveIncome,
                        AbilityId.FusionCore.PowerGrid,
                        AbilityId.Shared.Uee.Build,
                        AbilityId.FusionCore.DefenceProtocol,
                        AbilityId.FusionCore.CelestiumCoreUpgrade
                    },
                    size: new Vector2Int(x: 3, y: 3)),
                
                new Structure(
                    id: StructureId.CelestiumCore,
                    displayName: nameof(StructureId.CelestiumCore).CamelCaseToWords(),
                    description: $"{nameof(StructureId.CelestiumCore).CamelCaseToWords()} provides Power the " +
                                 "farthest, attacks nearby enemies harder and unlocks the most advanced units and " +
                                 "structures.",
                    statistics: new List<Stat>
                    {
                        new CombatStat(maxAmount: 100, hasCurrent: true, combatType: StatType.Health),
                        new CombatStat(maxAmount: 50, hasCurrent: true, combatType: StatType.Shields),
                        new CombatStat(maxAmount: 1, hasCurrent: false, combatType: StatType.MeleeArmour),
                        new CombatStat(maxAmount: 20, hasCurrent: false, combatType: StatType.RangedArmour),
                        new CombatStat(maxAmount: 15, hasCurrent: false, combatType: StatType.Vision, minAmount: 1)
                    },
                    originalFaction: FactionId.Uee,
                    actorAttributes: new List<ActorAttribute>
                    {
                        ActorAttribute.Armoured,
                        ActorAttribute.Mechanical,
                        ActorAttribute.Structure
                    },
                    abilities: new List<AbilityId>
                    {
                        AbilityId.Shared.Uee.PowerGenerator,
                        AbilityId.Shared.PassiveIncome,
                        AbilityId.CelestiumCore.PowerGrid,
                        AbilityId.Shared.Uee.Build,
                        AbilityId.CelestiumCore.DefenceProtocol,
                        AbilityId.CelestiumCore.HeightenedConductivity
                    },
                    size: new Vector2Int(x: 3, y: 3)),
                
                new Structure(
                    id: StructureId.Collector,
                    displayName: nameof(StructureId.Collector).CamelCaseToWords(),
                    description: $"{nameof(StructureId.Collector).CamelCaseToWords()} brings Scraps income, which " +
                                 "increases when connected to Power, and should be built on top of Scraps resources.",
                    statistics: new List<Stat>
                    {
                        new CombatStat(maxAmount: 40, hasCurrent: true, combatType: StatType.Health),
                        new CombatStat(maxAmount: 30, hasCurrent: true, combatType: StatType.Shields),
                        new CombatStat(maxAmount: 1, hasCurrent: false, combatType: StatType.MeleeArmour),
                        new CombatStat(maxAmount: 20, hasCurrent: false, combatType: StatType.RangedArmour),
                        new CombatStat(maxAmount: 4, hasCurrent: false, combatType: StatType.Vision, minAmount: 1)
                    },
                    originalFaction: FactionId.Uee,
                    actorAttributes: new List<ActorAttribute>
                    {
                        ActorAttribute.Armoured,
                        ActorAttribute.Mechanical,
                        ActorAttribute.Structure
                    },
                    abilities: new List<AbilityId>
                    {
                        AbilityId.Collector.Building,
                        AbilityId.Collector.ScrapsIncome,
                        AbilityId.Collector.DirectTransitSystem
                    },
                    size: new Vector2Int(x: 2, y: 2)),
                
                new Structure(
                    id: StructureId.Extractor,
                    displayName: nameof(StructureId.Extractor).CamelCaseToWords(),
                    description: $"{nameof(StructureId.Extractor).CamelCaseToWords()} provides Celestium income, " +
                                 "becomes sturdier when connected to Power, and should be built on top of Celestium " +
                                 "resources.",
                    statistics: new List<Stat>
                    {
                        new CombatStat(maxAmount: 70, hasCurrent: true, combatType: StatType.Health),
                        new CombatStat(maxAmount: 15, hasCurrent: true, combatType: StatType.Shields),
                        new CombatStat(maxAmount: 1, hasCurrent: false, combatType: StatType.MeleeArmour),
                        new CombatStat(maxAmount: 20, hasCurrent: false, combatType: StatType.RangedArmour),
                        new CombatStat(maxAmount: 4, hasCurrent: false, combatType: StatType.Vision, minAmount: 1)
                    },
                    originalFaction: FactionId.Uee,
                    actorAttributes: new List<ActorAttribute>
                    {
                        ActorAttribute.Armoured,
                        ActorAttribute.Mechanical,
                        ActorAttribute.Structure
                    },
                    abilities: new List<AbilityId>
                    {
                        AbilityId.Extractor.Building,
                        AbilityId.Shared.CelestiumIncome,
                        AbilityId.Extractor.ReinforcedInfrastructure
                    },
                    size: new Vector2Int(x: 2, y: 2)),
                
                new Structure(
                    id: StructureId.PowerPole,
                    displayName: nameof(StructureId.PowerPole).CamelCaseToWords(),
                    description: $"{nameof(StructureId.PowerPole).CamelCaseToWords()} carries Power farther away " +
                                 "from the core and restores Shields of nearby units and structures.",
                    statistics: new List<Stat>
                    {
                        new CombatStat(maxAmount: 6, hasCurrent: true, combatType: StatType.Health),
                        new CombatStat(maxAmount: 60, hasCurrent: true, combatType: StatType.Shields),
                        new CombatStat(maxAmount: 0, hasCurrent: false, combatType: StatType.MeleeArmour),
                        new CombatStat(maxAmount: 20, hasCurrent: false, combatType: StatType.RangedArmour),
                        new CombatStat(maxAmount: 4, hasCurrent: false, combatType: StatType.Vision, minAmount: 1)
                    },
                    originalFaction: FactionId.Uee,
                    actorAttributes: new List<ActorAttribute>
                    {
                        ActorAttribute.Armoured,
                        ActorAttribute.Mechanical,
                        ActorAttribute.Structure
                    },
                    abilities: new List<AbilityId>
                    {
                        AbilityId.Shared.Uee.BuildingStructure,
                        AbilityId.Shared.Uee.PowerDependency,
                        AbilityId.PowerPole.PowerGrid,
                        AbilityId.PowerPole.ExcessDistribution,
                        AbilityId.PowerPole.ImprovedPowerGrid
                    },
                    size: new Vector2Int(x: 1, y: 1)),
                
                new Structure(
                    id: StructureId.Temple,
                    displayName: nameof(StructureId.Temple).CamelCaseToWords(),
                    description: $"{nameof(StructureId.Temple).CamelCaseToWords()} provides Faith, which increases " +
                                 "initiative, and helps nearby units to move farther.",
                    statistics: new List<Stat>
                    {
                        new CombatStat(maxAmount: 35, hasCurrent: true, combatType: StatType.Health),
                        new CombatStat(maxAmount: 10, hasCurrent: true, combatType: StatType.Shields),
                        new CombatStat(maxAmount: 0, hasCurrent: false, combatType: StatType.MeleeArmour),
                        new CombatStat(maxAmount: 20, hasCurrent: false, combatType: StatType.RangedArmour),
                        new CombatStat(maxAmount: 4, hasCurrent: false, combatType: StatType.Vision, minAmount: 1)
                    },
                    originalFaction: FactionId.Uee,
                    actorAttributes: new List<ActorAttribute>
                    {
                        ActorAttribute.Armoured,
                        ActorAttribute.Mechanical,
                        ActorAttribute.Structure
                    },
                    abilities: new List<AbilityId>
                    {
                        AbilityId.Shared.Uee.BuildingStructure,
                        AbilityId.Shared.Uee.PowerDependency,
                        AbilityId.Temple.KeepingTheFaith
                    },
                    size: new Vector2Int(x: 1, y: 2)),
                
                new Structure(
                    id: StructureId.MilitaryBase,
                    displayName: nameof(StructureId.MilitaryBase).CamelCaseToWords(),
                    description: $"{nameof(StructureId.MilitaryBase).CamelCaseToWords()} trains infantry units.",
                    statistics: new List<Stat>
                    {
                        new CombatStat(maxAmount: 80, hasCurrent: true, combatType: StatType.Health),
                        new CombatStat(maxAmount: 15, hasCurrent: true, combatType: StatType.Shields),
                        new CombatStat(maxAmount: 1, hasCurrent: false, combatType: StatType.MeleeArmour),
                        new CombatStat(maxAmount: 20, hasCurrent: false, combatType: StatType.RangedArmour),
                        new CombatStat(maxAmount: 4, hasCurrent: false, combatType: StatType.Vision, minAmount: 1)
                    },
                    originalFaction: FactionId.Uee,
                    actorAttributes: new List<ActorAttribute>
                    {
                        ActorAttribute.Armoured,
                        ActorAttribute.Mechanical,
                        ActorAttribute.Structure
                    },
                    abilities: new List<AbilityId>
                    {
                        AbilityId.Shared.Uee.BuildingStructure,
                        AbilityId.Shared.Uee.PowerDependency,
                        AbilityId.MilitaryBase.Train
                    },
                    size: new Vector2Int(x: 3, y: 1),
                    walkableAreas: new List<Area>
                    {
                        new Area(
                            start: new Vector2Int(x: 2, y: 0),
                            size: new Vector2Int(x: 1, y: 1))
                    }),
                
                new Structure(
                    id: StructureId.Factory,
                    displayName: nameof(StructureId.Factory).CamelCaseToWords(),
                    description: $"{nameof(StructureId.Factory).CamelCaseToWords()} trains Engineers and produces " +
                                 "Vessels.",
                    statistics: new List<Stat>
                    {
                        new CombatStat(maxAmount: 95, hasCurrent: true, combatType: StatType.Health),
                        new CombatStat(maxAmount: 20, hasCurrent: true, combatType: StatType.Shields),
                        new CombatStat(maxAmount: 1, hasCurrent: false, combatType: StatType.MeleeArmour),
                        new CombatStat(maxAmount: 20, hasCurrent: false, combatType: StatType.RangedArmour),
                        new CombatStat(maxAmount: 4, hasCurrent: false, combatType: StatType.Vision, minAmount: 1)
                    },
                    originalFaction: FactionId.Uee,
                    actorAttributes: new List<ActorAttribute>
                    {
                        ActorAttribute.Armoured,
                        ActorAttribute.Mechanical,
                        ActorAttribute.Structure
                    },
                    abilities: new List<AbilityId>
                    {
                        AbilityId.Shared.Uee.BuildingStructure,
                        AbilityId.Shared.Uee.PowerDependency,
                        AbilityId.Factory.Train
                    },
                    size: new Vector2Int(x: 5, y: 2),
                    walkableAreas: new List<Area>
                    {
                        new Area(
                            start: new Vector2Int(x: 3, y: 0),
                            size: new Vector2Int(x: 2, y: 2))
                    }),
                
                new Structure(
                    id: StructureId.Laboratory,
                    displayName: nameof(StructureId.Laboratory).CamelCaseToWords(),
                    description: $"{nameof(StructureId.Laboratory).CamelCaseToWords()} works on the creation of Omens.",
                    statistics: new List<Stat>
                    {
                        new CombatStat(maxAmount: 110, hasCurrent: true, combatType: StatType.Health),
                        new CombatStat(maxAmount: 30, hasCurrent: true, combatType: StatType.Shields),
                        new CombatStat(maxAmount: 1, hasCurrent: false, combatType: StatType.MeleeArmour),
                        new CombatStat(maxAmount: 20, hasCurrent: false, combatType: StatType.RangedArmour),
                        new CombatStat(maxAmount: 4, hasCurrent: false, combatType: StatType.Vision, minAmount: 1)
                    },
                    originalFaction: FactionId.Uee,
                    actorAttributes: new List<ActorAttribute>
                    {
                        ActorAttribute.Armoured,
                        ActorAttribute.Mechanical,
                        ActorAttribute.Structure
                    },
                    abilities: new List<AbilityId>
                    {
                        AbilityId.Shared.Uee.BuildingStructure,
                        AbilityId.Shared.Uee.PowerDependency,
                        AbilityId.Laboratory.Train
                    },
                    size: new Vector2Int(x: 3, y: 3),
                    walkableAreas: new List<Area>
                    {
                        new Area(
                            start: new Vector2Int(x: 2, y: 1),
                            size: new Vector2Int(x: 1, y: 1))
                    }),
                
                new Structure(
                    id: StructureId.Armoury,
                    displayName: nameof(StructureId.Armoury).CamelCaseToWords(),
                    description: $"{nameof(StructureId.Armoury).CamelCaseToWords()} can be used to research various " +
                                 "upgrades.",
                    statistics: new List<Stat>
                    {
                        new CombatStat(maxAmount: 65, hasCurrent: true, combatType: StatType.Health),
                        new CombatStat(maxAmount: 25, hasCurrent: true, combatType: StatType.Shields),
                        new CombatStat(maxAmount: 1, hasCurrent: false, combatType: StatType.MeleeArmour),
                        new CombatStat(maxAmount: 20, hasCurrent: false, combatType: StatType.RangedArmour),
                        new CombatStat(maxAmount: 4, hasCurrent: false, combatType: StatType.Vision, minAmount: 1)
                    },
                    originalFaction: FactionId.Uee,
                    actorAttributes: new List<ActorAttribute>
                    {
                        ActorAttribute.Armoured,
                        ActorAttribute.Mechanical,
                        ActorAttribute.Structure
                    },
                    abilities: new List<AbilityId>
                    {
                        AbilityId.Shared.Uee.BuildingStructure,
                        AbilityId.Shared.Uee.PowerDependency,
                        AbilityId.Armoury.Research
                    },
                    size: new Vector2Int(x: 1, y: 2)),
                
                new Structure(
                    id: StructureId.Wall,
                    displayName: nameof(StructureId.Wall).CamelCaseToWords(),
                    description: $"{nameof(StructureId.Wall).CamelCaseToWords()} acts as an obstacle and provides " +
                                 "high ground to units on top, reached from Stairs or Gate.",
                    statistics: new List<Stat>
                    {
                        new CombatStat(maxAmount: 100, hasCurrent: true, combatType: StatType.Health),
                        new CombatStat(maxAmount: 10, hasCurrent: true, combatType: StatType.Shields),
                        new CombatStat(maxAmount: 4, hasCurrent: false, combatType: StatType.MeleeArmour),
                        new CombatStat(maxAmount: 20, hasCurrent: false, combatType: StatType.RangedArmour),
                        new CombatStat(maxAmount: 4, hasCurrent: false, combatType: StatType.Vision, minAmount: 1)
                    },
                    originalFaction: FactionId.Uee,
                    actorAttributes: new List<ActorAttribute>
                    {
                        ActorAttribute.Armoured,
                        ActorAttribute.Mechanical,
                        ActorAttribute.Structure
                    },
                    abilities: new List<AbilityId>
                    {
                        AbilityId.Wall.Building,
                        AbilityId.Shared.Uee.PowerDependency,
                        AbilityId.Wall.HighGround
                    },
                    size: new Vector2Int(x: 1, y: 1)),
                
                new Structure(
                    id: StructureId.Stairs,
                    displayName: nameof(StructureId.Stairs).CamelCaseToWords(),
                    description: $"{nameof(StructureId.Stairs).CamelCaseToWords()} can be climbed to reach Walls and " +
                                 "other high ground.",
                    statistics: new List<Stat>
                    {
                        new CombatStat(maxAmount: 60, hasCurrent: true, combatType: StatType.Health),
                        new CombatStat(maxAmount: 10, hasCurrent: true, combatType: StatType.Shields),
                        new CombatStat(maxAmount: 2, hasCurrent: false, combatType: StatType.MeleeArmour),
                        new CombatStat(maxAmount: 20, hasCurrent: false, combatType: StatType.RangedArmour),
                        new CombatStat(maxAmount: 4, hasCurrent: false, combatType: StatType.Vision, minAmount: 1)
                    },
                    originalFaction: FactionId.Uee,
                    actorAttributes: new List<ActorAttribute>
                    {
                        ActorAttribute.Armoured,
                        ActorAttribute.Mechanical,
                        ActorAttribute.Structure
                    },
                    abilities: new List<AbilityId>
                    {
                        AbilityId.Shared.Uee.BuildingStructure,
                        AbilityId.Shared.Uee.PowerDependency,
                        AbilityId.Stairs.Ascendable
                    },
                    size: new Vector2Int(x: 2, y: 1)),
                
                new Structure(
                    id: StructureId.Gate,
                    displayName: nameof(StructureId.Gate).CamelCaseToWords(),
                    description: $"{nameof(StructureId.Gate).CamelCaseToWords()} lets friendly units pass through " +
                                 "and climb to high ground, and keeps enemies out until they capture it.",
                    statistics: new List<Stat>
                    {
                        new CombatStat(maxAmount: 300, hasCurrent: true, combatType: StatType.Health),
                        new CombatStat(maxAmount: 10, hasCurrent: true, combatType: StatType.Shields),
                        new CombatStat(maxAmount: 2, hasCurrent: false, combatType: StatType.MeleeArmour),
                        new CombatStat(maxAmount: 20, hasCurrent: false, combatType: StatType.RangedArmour),
                        new CombatStat(maxAmount: 4, hasCurrent: false, combatType: StatType.Vision, minAmount: 1)
                    },
                    originalFaction: FactionId.Uee,
                    actorAttributes: new List<ActorAttribute>
                    {
                        ActorAttribute.Armoured,
                        ActorAttribute.Mechanical,
                        ActorAttribute.Structure
                    },
                    abilities: new List<AbilityId>
                    {
                        AbilityId.Shared.Uee.BuildingStructure,
                        AbilityId.Shared.Uee.PowerDependency,
                        AbilityId.Gate.HighGround,
                        AbilityId.Gate.Ascendable,
                        AbilityId.Gate.Entrance
                    },
                    size: new Vector2Int(x: 1, y: 4)),
                
                new Structure(
                    id: StructureId.Watchtower,
                    displayName: nameof(StructureId.Watchtower).CamelCaseToWords(),
                    description: $"{nameof(StructureId.Watchtower).CamelCaseToWords()} provides high ground with far " +
                                 "vision and stronger ranged attacks to a unit on top, or holds a Ballista.",
                    statistics: new List<Stat>
                    {
                        new CombatStat(maxAmount: 95, hasCurrent: true, combatType: StatType.Health),
                        new CombatStat(maxAmount: 0, hasCurrent: true, combatType: StatType.Shields),
                        new CombatStat(maxAmount: 2, hasCurrent: false, combatType: StatType.MeleeArmour),
                        new CombatStat(maxAmount: 20, hasCurrent: false, combatType: StatType.RangedArmour),
                        new CombatStat(maxAmount: 4, hasCurrent: false, combatType: StatType.Vision, minAmount: 1)
                    },
                    originalFaction: FactionId.Uee,
                    actorAttributes: new List<ActorAttribute>
                    {
                        ActorAttribute.Armoured,
                        ActorAttribute.Mechanical,
                        ActorAttribute.Structure
                    },
                    abilities: new List<AbilityId>
                    {
                        AbilityId.Shared.Uee.BuildingStructure,
                        AbilityId.Shared.Uee.PowerDependency,
                        AbilityId.Watchtower.VantagePoint,
                    },
                    size: new Vector2Int(x: 1, y: 1)),
                
                new Structure(
                    id: StructureId.Bastion,
                    displayName: nameof(StructureId.Bastion).CamelCaseToWords(),
                    description: $"{nameof(StructureId.Bastion).CamelCaseToWords()} is the strongest fortification, " +
                                 "which protects units on top from ranged attacks and can hold Ballistas.",
                    statistics: new List<Stat>
                    {
                        new CombatStat(maxAmount: 550, hasCurrent: true, combatType: StatType.Health),
                        new CombatStat(maxAmount: 0, hasCurrent: true, combatType: StatType.Shields),
                        new CombatStat(maxAmount: 3, hasCurrent: false, combatType: StatType.MeleeArmour),
                        new CombatStat(maxAmount: 20, hasCurrent: false, combatType: StatType.RangedArmour),
                        new CombatStat(maxAmount: 4, hasCurrent: false, combatType: StatType.Vision, minAmount: 1)
                    },
                    originalFaction: FactionId.Uee,
                    actorAttributes: new List<ActorAttribute>
                    {
                        ActorAttribute.Armoured,
                        ActorAttribute.Mechanical,
                        ActorAttribute.Structure
                    },
                    abilities: new List<AbilityId>
                    {
                        AbilityId.Shared.Uee.BuildingStructure,
                        AbilityId.Shared.Uee.PowerDependency,
                        AbilityId.Bastion.Battlement,
                    },
                    size: new Vector2Int(x: 2, y: 2)), 
            };
        }
    }
}