using LowAgeCommon;
using Research = LowAgeData.Research;

namespace LowAgeData.Collections
{
    public static class AbilitiesCollection
    {
        public static List<Ability> Get()
        {
            return new List<Ability>
            {
                #region Shared

                new Passive(
                    id: AbilityId.Shared.PassiveIncome,
                    displayName: nameof(AbilityId.Shared.PassiveIncome).CamelCaseToWords(),
                    description: "Provides 3 Scraps and 7 Celestium at the start of each planning phase.",
                    hasButton: true,
                    onBirthEffects: new List<EffectId>
                    {
                        EffectId.Shared.PassiveIncomeApplyBehaviour
                    },
                    cannotBeDisabled: true),

                new Passive(
                    id: AbilityId.Shared.ScrapsIncome,
                    displayName: nameof(AbilityId.Shared.ScrapsIncome).CamelCaseToWords(),
                    description: "At the start of each planning phase provides 5 Scraps.",
                    hasButton: true,
                    onBirthEffects: new List<EffectId>
                    {
                        EffectId.Shared.ScrapsIncomeApplyBehaviour
                    },
                    cannotBeDisabled: true),

                new Passive(
                    id: AbilityId.Shared.CelestiumIncome,
                    displayName: nameof(AbilityId.Shared.CelestiumIncome).CamelCaseToWords(),
                    description: "At the start of each planning phase provides 5 Celestium (-2 for each subsequent " +
                                 "construction, total minimum of 1).",
                    hasButton: true,
                    onBirthEffects: new List<EffectId>
                    {
                        EffectId.Shared.CelestiumIncomeApplyBehaviour
                    },
                    cannotBeDisabled: true),
                
                new Passive(
                    id: AbilityId.Shared.UnitInProduction,
                    displayName: nameof(AbilityId.Shared.UnitInProduction).CamelCaseToWords(),
                    description: "",
                    hasButton: false,
                    onBuildBehaviour: BehaviourId.Shared.UnitInProductionBuildable),
                
                new Passive(
                    id: AbilityId.Shared.Revelators.PopulationCost,
                    displayName: nameof(AbilityId.Shared.Revelators.PopulationCost).CamelCaseToWords(),
                    description: "",
                    hasButton: false,
                    onBirthEffects: new List<EffectId>
                    {
                        EffectId.Shared.Revelators.PopulationCostApplyBehaviour
                    },
                    cannotBeDisabled: true),
                
                new Passive(
                    id: AbilityId.Shared.Revelators.BuildingStructure,
                    displayName: nameof(AbilityId.Shared.Revelators.BuildingStructure).CamelCaseToWords(),
                    description: "",
                    hasButton: false,
                    onBuildBehaviour: BehaviourId.Shared.Revelators.BuildingStructureBuildable),
                
                new Passive(
                    id: AbilityId.Shared.Uee.BuildingStructure,
                    displayName: nameof(AbilityId.Shared.Uee.BuildingStructure).CamelCaseToWords(),
                    description: "",
                    hasButton: false,
                    onBuildBehaviour: BehaviourId.Shared.Uee.BuildingStructureBuildable),
                
                new Passive(
                    id: AbilityId.Shared.Uee.PowerGenerator,
                    displayName: nameof(AbilityId.Shared.Uee.PowerGenerator).CamelCaseToWords(),
                    description: "UEE faction loses if this structure is destroyed.",
                    hasButton: true,
                    onBirthEffects: new List<EffectId>
                    {
                        EffectId.Shared.Uee.PowerGeneratorApplyBehaviour
                    },
                    cannotBeDisabled: true),
                
                new Build(
                    id: AbilityId.Shared.Uee.Build,
                    displayName: nameof(AbilityId.Shared.Uee.Build).CamelCaseToWords(),
                    description: "Start building a UEE's structure in vision on a tile with Power. Collector and " +
                                 "Extractor can be built on tiles without Power.",
                    placementArea: new Map(),
                    useWalkableTilesAsPlacementArea: false,
                    selection: new List<Selection<EntityId>>
                    {
                        new Selection<EntityId>(name: StructureId.Collector, cost: new List<Payment>
                        {
                            new Payment(resource: ResourceId.Scraps, amount: 5),
                            new Payment(resource: ResourceId.Celestium, amount: 40)
                        }),
                        new Selection<EntityId>(name: StructureId.Extractor, cost: new List<Payment>
                        {
                            new Payment(resource: ResourceId.Scraps, amount: 12),
                            new Payment(resource: ResourceId.Celestium, amount: 30)
                        }),
                        new Selection<EntityId>(name: StructureId.PowerPole, cost: new List<Payment>
                        {
                            new Payment(resource: ResourceId.Scraps, amount: 15),
                            new Payment(resource: ResourceId.Celestium, amount: 38)
                        }),
                        new Selection<EntityId>(name: StructureId.Temple, cost: new List<Payment>
                        {
                            new Payment(resource: ResourceId.Scraps, amount: 25),
                            new Payment(resource: ResourceId.Celestium, amount: 40)
                        }),
                        new Selection<EntityId>(name: StructureId.MilitaryBase, cost: new List<Payment>
                        {
                            new Payment(resource: ResourceId.Scraps, amount: 14),
                            new Payment(resource: ResourceId.Celestium, amount: 50)
                        }),
                        new Selection<EntityId>(name: StructureId.Factory, cost: new List<Payment>
                        {
                            new Payment(resource: ResourceId.Scraps, amount: 22),
                            new Payment(resource: ResourceId.Celestium, amount: 63)
                        }, researchNeeded: new List<ResearchId> 
                        {
                            ResearchId.Uee.FusionCoreUpgrade
                        }),
                        new Selection<EntityId>(name: StructureId.Laboratory, cost: new List<Payment>
                        {
                            new Payment(resource: ResourceId.Scraps, amount: 30),
                            new Payment(resource: ResourceId.Celestium, amount: 76)
                        }, researchNeeded: new List<ResearchId> 
                        {
                            ResearchId.Uee.CelestiumCoreUpgrade
                        }),
                        new Selection<EntityId>(name: StructureId.Armoury, cost: new List<Payment>
                        {
                            new Payment(resource: ResourceId.Scraps, amount: 20),
                            new Payment(resource: ResourceId.Celestium, amount: 50)
                        }, researchNeeded: new List<ResearchId> 
                        {
                            ResearchId.Uee.FusionCoreUpgrade
                        }),
                        new Selection<EntityId>(name: StructureId.Wall, cost: new List<Payment>
                        {
                            new Payment(resource: ResourceId.Scraps, amount: 10),
                            new Payment(resource: ResourceId.Celestium, amount: 50)
                        }),
                        new Selection<EntityId>(name: StructureId.Stairs, cost: new List<Payment>
                        {
                            new Payment(resource: ResourceId.Scraps, amount: 10),
                            new Payment(resource: ResourceId.Celestium, amount: 50)
                        }),
                        new Selection<EntityId>(name: StructureId.Gate, cost: new List<Payment>
                        {
                            new Payment(resource: ResourceId.Scraps, amount: 25),
                            new Payment(resource: ResourceId.Celestium, amount: 80)
                        }),
                        new Selection<EntityId>(name: StructureId.Watchtower, cost: new List<Payment>
                        {
                            new Payment(resource: ResourceId.Scraps, amount: 15),
                            new Payment(resource: ResourceId.Celestium, amount: 70)
                        }),
                        new Selection<EntityId>(name: StructureId.Bastion, cost: new List<Payment>
                        {
                            new Payment(resource: ResourceId.Scraps, amount: 30),
                            new Payment(resource: ResourceId.Celestium, amount: 120)
                        }, researchNeeded: new List<ResearchId> 
                        {
                            ResearchId.Uee.CelestiumCoreUpgrade
                        }),
                    },
                    casterConsumesAction: false,
                    canHelp: false),
                
                new Passive(
                    id: AbilityId.Collector.Building,
                    displayName: nameof(AbilityId.Collector.Building).CamelCaseToWords(),
                    description: "",
                    hasButton: false,
                    onBuildBehaviour: BehaviourId.Collector.BuildingBuildable),
                
                new Passive(
                    id: AbilityId.Extractor.Building,
                    displayName: nameof(AbilityId.Extractor.Building).CamelCaseToWords(),
                    description: "",
                    hasButton: false,
                    onBuildBehaviour: BehaviourId.Extractor.BuildingBuildable),

                new Passive(
                    id: AbilityId.Wall.Building,
                    displayName: nameof(AbilityId.Wall.Building).CamelCaseToWords(),
                    description: "",
                    hasButton: false,
                    onBuildBehaviour: BehaviourId.Wall.BuildingBuildable),
                
                new Passive(
                    id: AbilityId.Shared.Uee.PowerDependency,
                    displayName: nameof(AbilityId.Shared.Uee.PowerDependency).CamelCaseToWords(),
                    description: "Loses 5 Health at the start of each action phase if not connected to Power, and " +
                                 "its abilities get disabled until Power is back, except those that cannot be.",
                    hasButton: true,
                    onBirthEffects: new List<EffectId>
                    {
                        EffectId.Shared.Uee.PowerDependencyApplyBehaviour
                    },
                    cannotBeDisabled: true),

                #endregion

                #region Structures

                new Passive(
                    id: AbilityId.Citadel.ExecutiveStash,
                    displayName: nameof(AbilityId.Citadel.ExecutiveStash).CamelCaseToWords(),
                    description: "Provides 7 Population and 4 spaces of storage for Weapons.",
                    hasButton: true,
                    onBirthEffects: new List<EffectId>
                    {
                        EffectId.Citadel.ExecutiveStashApplyBehaviour
                    },
                    cannotBeDisabled: true),

                new Passive(
                    id: AbilityId.Citadel.Ascendable,
                    displayName: nameof(AbilityId.Citadel.Ascendable).CamelCaseToWords(),
                    description: "Can be navigated through to go up to high ground.",
                    hasButton: true,
                    onBirthEffects: new List<EffectId>
                    {
                        EffectId.Citadel.AscendableApplyBehaviour
                    },
                    cannotBeDisabled: true),

                new Passive(
                    id: AbilityId.Citadel.HighGround,
                    displayName: nameof(AbilityId.Citadel.HighGround).CamelCaseToWords(),
                    description: "Provides an area of high ground to other units, who all gain +1 vision range and " +
                                 "+1 Distance for their ranged attacks.",
                    hasButton: true,
                    onBirthEffects: new List<EffectId>
                    {
                        EffectId.Citadel.HighGroundApplyBehaviour
                    },
                    cannotBeDisabled: true),

                new Build(
                    id: AbilityId.Citadel.PromoteGoons,
                    displayName: nameof(AbilityId.Citadel.PromoteGoons).CamelCaseToWords(),
                    description: "Promote a new Revelators goon from the remaining Population.",
                    placementArea: new Map(),
                    useWalkableTilesAsPlacementArea: true,
                    selection: new List<Selection<EntityId>>
                    {
                        new Selection<EntityId>(name: UnitId.Slave, cost: new List<Payment>
                        {
                            new Payment(resource: ResourceId.Scraps, amount: 4),
                            new Payment(resource: ResourceId.MeleeWeapon, amount: 1),
                            new Payment(resource: ResourceId.Population, amount: 1),
                            new Payment(resource: ResourceId.Celestium, amount: 1)
                        }),
                        new Selection<EntityId>(name: UnitId.Quickdraw, cost: new List<Payment>
                        {
                            new Payment(resource: ResourceId.Scraps, amount: 9),
                            new Payment(resource: ResourceId.RangedWeapon, amount: 2),
                            new Payment(resource: ResourceId.Population, amount: 1),
                            new Payment(resource: ResourceId.Celestium, amount: 1)
                        }),
                        new Selection<EntityId>(name: UnitId.Gorger, cost: new List<Payment>
                        {
                            new Payment(resource: ResourceId.Scraps, amount: 7),
                            new Payment(resource: ResourceId.MeleeWeapon, amount: 2),
                            new Payment(resource: ResourceId.Population, amount: 1),
                            new Payment(resource: ResourceId.Celestium, amount: 1)
                        }),
                        new Selection<EntityId>(name: UnitId.Camou, cost: new List<Payment>
                        {
                            new Payment(resource: ResourceId.Scraps, amount: 11),
                            new Payment(resource: ResourceId.MeleeWeapon, amount: 2),
                            new Payment(resource: ResourceId.SpecialWeapon, amount: 1),
                            new Payment(resource: ResourceId.Population, amount: 1),
                            new Payment(resource: ResourceId.Celestium, amount: 1)
                        }),
                        new Selection<EntityId>(name: UnitId.Shaman, cost: new List<Payment>
                        {
                            new Payment(resource: ResourceId.Scraps, amount: 10),
                            new Payment(resource: ResourceId.RangedWeapon, amount: 1),
                            new Payment(resource: ResourceId.SpecialWeapon, amount: 2),
                            new Payment(resource: ResourceId.Population, amount: 1),
                            new Payment(resource: ResourceId.Celestium, amount: 1)
                        }),
                        new Selection<EntityId>(name: UnitId.Pyre, cost: new List<Payment>
                        {
                            new Payment(resource: ResourceId.Scraps, amount: 15),
                            new Payment(resource: ResourceId.RangedWeapon, amount: 4),
                            new Payment(resource: ResourceId.Population, amount: 1),
                            new Payment(resource: ResourceId.Celestium, amount: 1)
                        }),
                        new Selection<EntityId>(name: UnitId.BigBadBull, cost: new List<Payment>
                        {
                            new Payment(resource: ResourceId.Scraps, amount: 16),
                            new Payment(resource: ResourceId.MeleeWeapon, amount: 4),
                            new Payment(resource: ResourceId.Population, amount: 1),
                            new Payment(resource: ResourceId.Celestium, amount: 1)
                        }),
                        new Selection<EntityId>(name: UnitId.Mummy, cost: new List<Payment>
                        {
                            new Payment(resource: ResourceId.Scraps, amount: 29),
                            new Payment(resource: ResourceId.SpecialWeapon, amount: 5),
                            new Payment(resource: ResourceId.Population, amount: 1),
                            new Payment(resource: ResourceId.Celestium, amount: 1)
                        }),
                        new Selection<EntityId>(name: UnitId.Parasite, cost: new List<Payment>
                        {
                            new Payment(resource: ResourceId.Scraps, amount: 21),
                            new Payment(resource: ResourceId.MeleeWeapon, amount: 2),
                            new Payment(resource: ResourceId.RangedWeapon, amount: 2),
                            new Payment(resource: ResourceId.SpecialWeapon, amount: 2),
                            new Payment(resource: ResourceId.Population, amount: 1),
                            new Payment(resource: ResourceId.Celestium, amount: 1)
                        }),
                    },
                    casterConsumesAction: false,
                    canHelp: false),

                // Decided: its heals are Heal effects, so a unit that can't be healed (crippled) isn't; every unit around is healed,
                // of any player ("all nearby units"), the adjacent ones more and weakened.
                new Instant(
                    id: AbilityId.Obelisk.CelestiumDischarge,
                    turnPhase: TurnPhase.Planning,
                    displayName: nameof(AbilityId.Obelisk.CelestiumDischarge).CamelCaseToWords(),
                    description: "Heals all nearby units in 5 Distance by 5 Health. Adjacent units are healed " +
                                 "by 15 Health instead and their vision, Melee and Ranged Armour are all reduced by " +
                                 "3 for 3 actions.",
                    effects: new List<EffectId>
                    {
                        EffectId.Obelisk.CelestiumDischargeSearchLong,
                        EffectId.Obelisk.CelestiumDischargeSearchShort
                    },
                    cooldown: EndsAt.EndOf.Fourth.ActionPhase),

                new Passive(
                    id: AbilityId.Shack.Accommodation,
                    displayName: nameof(AbilityId.Shack.Accommodation).CamelCaseToWords(),
                    description: "Provides 2 Population.",
                    hasButton: true,
                    onBirthEffects: new List<EffectId>
                    {
                        EffectId.Shack.AccommodationApplyBehaviour
                    },
                    cannotBeDisabled: true),

                // Decided (every exchange): the input is taken when it is queued and refunded only if cancelled in that planning
                // phase; the output comes at the next planning phase's start with the incomes, or waits for storage by the producers'
                // rule (the most valuable kind first, then the smallest provider); the Shack destroyed while it waits, nothing
                // arrives; silenced, it still arrives (silencing stops abilities, not what they started).
                new Instant(
                    id: AbilityId.Shack.ExchangeForRangedWeapon,
                    turnPhase: TurnPhase.Planning,
                    displayName: nameof(AbilityId.Shack.ExchangeForRangedWeapon).CamelCaseToWords(),
                    description: "Exchange 3 Melee Weapons for a Ranged Weapon. They are taken when the exchange is queued. " +
                                 "The Ranged Weapon arrives when the action phase ends, or once there is a free Weapon space. No " +
                                 "other exchange can be queued until then.",
                    effects: new List<EffectId>
                    {
                        EffectId.Shack.ExchangeForRangedWeaponApplyBehaviour
                    },
                    cost: new List<Payment>
                    {
                        new Payment(resource: ResourceId.MeleeWeapon, amount: 3)
                    }),

                new Instant(
                    id: AbilityId.Shack.ExchangeForSpecialWeapon,
                    turnPhase: TurnPhase.Planning,
                    displayName: nameof(AbilityId.Shack.ExchangeForSpecialWeapon).CamelCaseToWords(),
                    description: "Exchange 2 Ranged Weapons for a Special Weapon. They are taken when the exchange is queued. " +
                                 "The Special Weapon arrives when the action phase ends, or once there is a free Weapon space. No " +
                                 "other exchange can be queued until then.",
                    effects: new List<EffectId>
                    {
                        EffectId.Shack.ExchangeForSpecialWeaponApplyBehaviour
                    },
                    cost: new List<Payment>
                    {
                        new Payment(resource: ResourceId.RangedWeapon, amount: 2)
                    }),

                new Instant(
                    id: AbilityId.Shack.ExchangeForMeleeWeapons,
                    turnPhase: TurnPhase.Planning,
                    displayName: nameof(AbilityId.Shack.ExchangeForMeleeWeapons).CamelCaseToWords(),
                    description: "Exchange a Special Weapon for 2 Melee Weapons. It is taken when the exchange is queued. " +
                                 "The 2 Melee Weapons arrive when the action phase ends, or once there is a free Weapon space. No " +
                                 "other exchange can be queued until then.",
                    effects: new List<EffectId>
                    {
                        EffectId.Shack.ExchangeForMeleeWeaponsApplyBehaviour
                    },
                    cost: new List<Payment>
                    {
                        new Payment(resource: ResourceId.SpecialWeapon, amount: 1)
                    }),

                new Passive(
                    id: AbilityId.Smith.MeleeWeaponProduction,
                    displayName: nameof(AbilityId.Smith.MeleeWeaponProduction).CamelCaseToWords(),
                    description: "Every 20 Celestium generates a Melee Weapon and either stores it to an empty " +
                                 "Weapon space or waits until there is a free space available. ",
                    hasButton: true,
                    onBirthEffects: new List<EffectId>
                    {
                        EffectId.Smith.MeleeWeaponProductionApplyBehaviour
                    },
                    cannotBeDisabled: true),

                new Passive(
                    id: AbilityId.Fletcher.RangedWeaponProduction,
                    displayName: nameof(AbilityId.Fletcher.RangedWeaponProduction).CamelCaseToWords(),
                    description: "Every 25 Celestium generates a Ranged Weapon and either stores it to an empty " +
                                 "Weapon space or waits until there is a free space available. ",
                    hasButton: true,
                    onBirthEffects: new List<EffectId>
                    {
                        EffectId.Fletcher.RangedWeaponProductionApplyBehaviour
                    },
                    cannotBeDisabled: true),

                new Passive(
                    id: AbilityId.Alchemy.SpecialWeaponProduction,
                    displayName: nameof(AbilityId.Alchemy.SpecialWeaponProduction).CamelCaseToWords(),
                    description: "Every 30 Celestium generates a Special Weapon and either stores it to an empty " +
                                 "Weapon space or waits until there is a free space available. ",
                    hasButton: true,
                    onBirthEffects: new List<EffectId>
                    {
                        EffectId.Alchemy.SpecialWeaponProductionApplyBehaviour
                    },
                    cannotBeDisabled: true),

                new Passive(
                    id: AbilityId.Depot.WeaponStorage,
                    displayName: nameof(AbilityId.Depot.WeaponStorage).CamelCaseToWords(),
                    description: "Provides 4 spaces of storage for Weapons which are used for new unit production.",
                    hasButton: true,
                    onBirthEffects: new List<EffectId>
                    {
                        EffectId.Depot.WeaponStorageApplyBehaviour
                    },
                    cannotBeDisabled: true),

                new Research(
                    id: AbilityId.Workshop.Research,
                    displayName: nameof(AbilityId.Workshop.Research).CamelCaseToWords(),
                    description: "Open a selection of research available for Revelators to unlock.",
                    selection: new List<Selection<ResearchId>>
                    {
                        new Selection<ResearchId>(name: ResearchId.Revelators.PoisonedSlits,
                            description: $"Unlock {nameof(AbilityId.Quickdraw.Cripple).CamelCaseToWords()} ability for " +
                                         $"{nameof(UnitId.Quickdraw).CamelCaseToWords()}.",
                            cost: new List<Payment>
                            {
                                new Payment(resource: ResourceId.Scraps,
                                    amount: 5),
                                new Payment(resource: ResourceId.Celestium,
                                    amount: 50)
                            },
                            grayOutIfAlreadyExists: true),
                        new Selection<ResearchId>(name: ResearchId.Revelators.RadioactiveChyme,
                            description: $"Unlock {nameof(AbilityId.Gorger.Disease).CamelCaseToWords()} ability for " +
                                         $"{nameof(UnitId.Gorger).CamelCaseToWords()}.",
                            cost: new List<Payment>
                            {
                                new Payment(resource: ResourceId.Scraps,
                                    amount: 10),
                                new Payment(resource: ResourceId.Celestium,
                                    amount: 40)
                            },
                            grayOutIfAlreadyExists: true),
                        new Selection<ResearchId>(name: ResearchId.Revelators.SpikedRope,
                            description: $"Unlock {nameof(AbilityId.Camou.Infiltration).CamelCaseToWords()} ability for " +
                                         $"{nameof(UnitId.Camou).CamelCaseToWords()}.",
                            cost: new List<Payment>
                            {
                                new Payment(resource: ResourceId.Scraps,
                                    amount: 20),
                                new Payment(resource: ResourceId.Celestium,
                                    amount: 38)
                            },
                            grayOutIfAlreadyExists: true),
                        new Selection<ResearchId>(name: ResearchId.Revelators.QuestionableCargo,
                            description: $"Unlock {nameof(AbilityId.Pyre.PhantomMenace).CamelCaseToWords()} ability for " +
                                         $"{nameof(UnitId.Pyre).CamelCaseToWords()}.",
                            cost: new List<Payment>
                            {
                                new Payment(resource: ResourceId.Scraps,
                                    amount: 4),
                                new Payment(resource: ResourceId.Celestium,
                                    amount: 75)
                            },
                            grayOutIfAlreadyExists: true),
                        new Selection<ResearchId>(name: ResearchId.Revelators.HumanfleshRations,
                            description: $"Unlock {nameof(AbilityId.Mummy.LeapOfHunger).CamelCaseToWords()} ability for " +
                                         $"{nameof(UnitId.Mummy).CamelCaseToWords()}.",
                            cost: new List<Payment>
                            {
                                new Payment(resource: ResourceId.Scraps,
                                    amount: 15),
                                new Payment(resource: ResourceId.Celestium,
                                    amount: 70)
                            },
                            grayOutIfAlreadyExists: true),
                        new Selection<ResearchId>(name: ResearchId.Revelators.AdaptiveDigestion,
                            description: $"Unlock {nameof(AbilityId.Roach.CorrosiveSpit).CamelCaseToWords()} ability for " +
                                         $"{nameof(UnitId.Roach).CamelCaseToWords()}.",
                            cost: new List<Payment>
                            {
                                new Payment(resource: ResourceId.Scraps,
                                    amount: 15),
                                new Payment(resource: ResourceId.Celestium,
                                    amount: 60)
                            },
                            grayOutIfAlreadyExists: true),
                    },
                    casterConsumesAction: true),
                
                new Passive(
                    id: AbilityId.Outpost.Ascendable,
                    displayName: nameof(AbilityId.Outpost.Ascendable).CamelCaseToWords(),
                    description: "Can be navigated through to go up to high ground.",
                    hasButton: true,
                    onBirthEffects: new List<EffectId>
                    {
                        EffectId.Outpost.AscendableApplyBehaviour
                    },
                    cannotBeDisabled: true),

                new Passive(
                    id: AbilityId.Outpost.HighGround,
                    displayName: nameof(AbilityId.Outpost.HighGround).CamelCaseToWords(),
                    description: "Provides an area of high ground to other units, who all gain +1 vision range and " +
                                 "+1 Distance for their ranged attacks.",
                    hasButton: true,
                    onBirthEffects: new List<EffectId>
                    {
                        EffectId.Outpost.HighGroundApplyBehaviour
                    },
                    cannotBeDisabled: true),
                
                new Passive(
                    id: AbilityId.Barricade.ProtectiveShield,
                    displayName: nameof(AbilityId.Barricade.ProtectiveShield).CamelCaseToWords(),
                    description: "Every unit adjacent to the shield of this Barricade receives +2 Ranged Armour.",
                    hasButton: true,
                    periodicSearchEffect: EffectId.Barricade.ProtectiveShieldSearch),
                    
                new Passive(
                    id: AbilityId.Barricade.Caltrops,
                    displayName: nameof(AbilityId.Barricade.Caltrops).CamelCaseToWords(),
                    description: "Every unit adjacent to the spikes of this Barricade receives 5 Pure Damage at the " +
                                 "start of each action phase.",
                    hasButton: true,
                    periodicSearchEffect: EffectId.Barricade.CaltropsSearch),
                
                new Toggle(
                    id: AbilityId.Barricade.Decompose,
                    displayName: nameof(AbilityId.Barricade.Decompose).CamelCaseToWords(),
                    turnPhase: TurnPhase.Planning, 
                    activationDescription: "Toggle to start inflicting 15 Pure Damage to itself at the start of " +
                                           "each action phase.",
                    onActivatedEffects: new List<EffectId>
                    {
                        EffectId.Barricade.DecomposeApplyBehaviour
                    },
                    onDeactivatedEffects: new List<EffectId>
                    {
                        EffectId.Barricade.DecomposeRemoveBehaviour
                    },
                    deactivationDescription: "Toggle to stop inflicting 15 Pure Damage to itself at the start of " +
                                             "each action phase."),

                new Passive(
                    id: AbilityId.BatteryCore.PowerGrid,
                    displayName: nameof(AbilityId.BatteryCore.PowerGrid).CamelCaseToWords(),
                    description: "Provides Power in 4 Distance.",
                    hasButton: true,
                    onBirthEffects: new List<EffectId>
                    {
                        EffectId.BatteryCore.PowerGridApplyBehaviour
                    },
                    cannotBeDisabled: true),

                // Decided: an upgraded core is a new one, with full Health and Shields whatever the old one had lost
                // (so an upgrade also repairs), which goes on with what the old one was building; it never loses its
                // player the game.
                new Instant(
                    id: AbilityId.BatteryCore.FusionCoreUpgrade,
                    displayName: nameof(AbilityId.BatteryCore.FusionCoreUpgrade).CamelCaseToWords(),
                    turnPhase: TurnPhase.Planning,
                    description: "Upgrade this Battery Core to Fusion Core, which starts with full Health and " +
                                 "Shields.",
                    effects: new List<EffectId>
                    {
                        EffectId.BatteryCore.FusionCoreUpgradeModifyResearch,
                        EffectId.BatteryCore.FusionCoreUpgradeCreateEntity
                    },
                    cost: new List<Payment>
                    {
                        new Payment(resource: ResourceId.Scraps, amount: 10),
                        new Payment(resource: ResourceId.Celestium, amount: 50)
                    }),
                
                new Passive(
                    id: AbilityId.FusionCore.PowerGrid,
                    displayName: nameof(AbilityId.FusionCore.PowerGrid).CamelCaseToWords(),
                    description: "Provides Power in 6 Distance.",
                    hasButton: true,
                    onBirthEffects: new List<EffectId>
                    {
                        EffectId.FusionCore.PowerGridApplyBehaviour
                    },
                    cannotBeDisabled: true),
                
                new Target(
                    id: AbilityId.FusionCore.DefenceProtocol,
                    turnPhase: TurnPhase.Planning, 
                    displayName: nameof(AbilityId.FusionCore.DefenceProtocol).CamelCaseToWords(),
                    description: "Select an enemy unit in 6 Distance. At the start of the action phase the target " +
                                 "receives 3 ranged attacks, each dealing 3 Ranged Damage.",
                    targetArea: new Circle(radius: 6, ignoreRadius: 0),
                    effects: new List<EffectId>
                    {
                        EffectId.FusionCore.DefenceProtocolDamage,
                        EffectId.FusionCore.DefenceProtocolDamage,
                        EffectId.FusionCore.DefenceProtocolDamage
                    }),

                // Decided: as the Fusion Core Upgrade.
                new Instant(
                    id: AbilityId.FusionCore.CelestiumCoreUpgrade,
                    displayName: nameof(AbilityId.FusionCore.CelestiumCoreUpgrade).CamelCaseToWords(),
                    turnPhase: TurnPhase.Planning,
                    description: "Upgrade this Fusion Core to Celestium Core, which starts with full Health and " +
                                 "Shields.",
                    effects: new List<EffectId>
                    {
                        EffectId.FusionCore.CelestiumCoreUpgradeModifyResearch,
                        EffectId.FusionCore.CelestiumCoreUpgradeCreateEntity
                    },
                    cost: new List<Payment>
                    {
                        new Payment(resource: ResourceId.Scraps, amount: 30),
                        new Payment(resource: ResourceId.Celestium, amount: 100)
                    }),
                
                new Passive(
                    id: AbilityId.CelestiumCore.PowerGrid,
                    displayName: nameof(AbilityId.CelestiumCore.PowerGrid).CamelCaseToWords(),
                    description: "Provides Power in 8 Distance.",
                    hasButton: true,
                    onBirthEffects: new List<EffectId>
                    {
                        EffectId.CelestiumCore.PowerGridApplyBehaviour
                    },
                    cannotBeDisabled: true),
                
                new Target(
                    id: AbilityId.CelestiumCore.DefenceProtocol,
                    turnPhase: TurnPhase.Planning, 
                    displayName: nameof(AbilityId.CelestiumCore.DefenceProtocol).CamelCaseToWords(),
                    description: "Select an enemy unit in 8 Distance. At the start of the action phase the target " +
                                 "receives 4 ranged attacks, each dealing 4 Ranged Damage.",
                    targetArea: new Circle(radius: 8, ignoreRadius: 0),
                    effects: new List<EffectId>
                    {
                        EffectId.CelestiumCore.DefenceProtocolDamage,
                        EffectId.CelestiumCore.DefenceProtocolDamage,
                        EffectId.CelestiumCore.DefenceProtocolDamage,
                        EffectId.CelestiumCore.DefenceProtocolDamage
                    }),

                new Instant(
                    id: AbilityId.CelestiumCore.HeightenedConductivity,
                    displayName: nameof(AbilityId.CelestiumCore.HeightenedConductivity).CamelCaseToWords(),
                    turnPhase: TurnPhase.Planning,
                    description: $"Unlocks {nameof(AbilityId.PowerPole.ImprovedPowerGrid).CamelCaseToWords()} " +
                                 $"ability for {nameof(StructureId.PowerPole).CamelCaseToWords()}.",
                    effects: new List<EffectId>
                    {
                        EffectId.CelestiumCore.HeightenedConductivityModifyResearch
                    },
                    cost: new List<Payment>
                    {
                        new Payment(resource: ResourceId.Scraps, amount: 6),
                        new Payment(resource: ResourceId.Celestium, amount: 40)
                    }),
                
                new Passive(
                    id: AbilityId.Collector.ScrapsIncome,
                    displayName: nameof(AbilityId.Collector.ScrapsIncome).CamelCaseToWords(),
                    description: "At the start of each planning phase provides 4 Scraps.",
                    hasButton: true,
                    onBirthEffects: new List<EffectId>
                    {
                        EffectId.Collector.ScrapsIncomeApplyBehaviour
                    },
                    cannotBeDisabled: true),

                new Passive(
                    id: AbilityId.Collector.DirectTransitSystem,
                    displayName: nameof(AbilityId.Collector.DirectTransitSystem).CamelCaseToWords(),
                    description: "Provides +3 Scraps at the start of each planning phase if connected to Power.",
                    hasButton: true,
                    onBirthEffects: new List<EffectId>
                    {
                        EffectId.Collector.DirectTransitSystemApplyBehaviourInactive
                    }),
                
                new Passive(
                    id: AbilityId.Extractor.ReinforcedInfrastructure,
                    displayName: nameof(AbilityId.Extractor.ReinforcedInfrastructure).CamelCaseToWords(),
                    description: "Gains additional 3 Melee Armour if connected to Power.",
                    hasButton: true,
                    onBirthEffects: new List<EffectId>
                    {
                        EffectId.Extractor.ReinforcedInfrastructureApplyBehaviourInactive
                    }),
                
                new Passive(
                    id: AbilityId.PowerPole.PowerGrid,
                    displayName: nameof(AbilityId.PowerPole.PowerGrid).CamelCaseToWords(),
                    description: "Passes Power on in 4 Distance while connected to Power itself.",
                    hasButton: true,
                    onBirthEffects: new List<EffectId>
                    {
                        EffectId.PowerPole.PowerGridApplyBehaviour
                    }),
                
                // Decided: each pole in reach gives its own 1 Shield.
                new Passive(
                    id: AbilityId.PowerPole.ExcessDistribution,
                    displayName: nameof(AbilityId.PowerPole.ExcessDistribution).CamelCaseToWords(),
                    description: "Regenerates +1 Shields to units and structures in 4 Distance at the start of each " +
                                 "planning phase.",
                    hasButton: true,
                    periodicSearchEffect: EffectId.PowerPole.ExcessDistributionSearch
                    ),
                
                new Passive(
                    id: AbilityId.PowerPole.ImprovedPowerGrid,
                    displayName: nameof(AbilityId.PowerPole.ImprovedPowerGrid).CamelCaseToWords(),
                    description: "Distance of provided Power and shield regeneration is increased to 6.",
                    hasButton: true,
                    researchNeeded: new List<ResearchId>
                    {
                        ResearchId.Uee.HeightenedConductivity
                    },
                    onBirthEffects: new List<EffectId>
                    {
                        EffectId.PowerPole.ImprovedPowerGridModifyAbilityPowerGrid,
                        EffectId.PowerPole.ImprovedPowerGridModifyAbilityExcessDistribution
                    },
                    cannotBeDisabled: true),
                
                new Passive(
                    id: AbilityId.PowerPole.PowerGridImproved,
                    displayName: nameof(AbilityId.PowerPole.PowerGridImproved).CamelCaseToWords(),
                    description: "Passes Power on in 6 Distance while connected to Power itself.",
                    hasButton: true,
                    onBirthEffects: new List<EffectId>
                    {
                        // First the new grid, then the old one goes, so that nothing goes dark in between
                        EffectId.PowerPole.PowerGridImprovedApplyBehaviour,
                        EffectId.PowerPole.PowerGridImprovedRemoveBehaviour
                    }),
                
                new Passive(
                    id: AbilityId.PowerPole.ExcessDistributionImproved,
                    displayName: nameof(AbilityId.PowerPole.ExcessDistributionImproved).CamelCaseToWords(),
                    description: "Regenerates +1 Shields to units and structures in 6 Distance at the start of each " +
                                 "planning phase.",
                    hasButton: true,
                    periodicSearchEffect: EffectId.PowerPole.ExcessDistributionImprovedSearch),
                
                // Decided: several Temples' Movement doesn't add up, their Faith does; a Temple without Power gives no
                // Faith.
                new Passive(
                    id: AbilityId.Temple.KeepingTheFaith,
                    displayName: nameof(AbilityId.Temple.KeepingTheFaith).CamelCaseToWords(),
                    description: "Provides +2 Movement to friendly units in 6 Distance at the start of each action " +
                                 "phase until its end. Additionally provides +1 Faith if connected to Power. Each " +
                                 "point of Faith increases the Initiative of all owned units by 1.",
                    hasButton: true,
                    periodicSearchEffect: EffectId.Temple.KeepingTheFaithSearch,
                    onBirthEffects: new List<EffectId>
                    {
                        EffectId.Temple.KeepingTheFaithApplyBehaviourInactive
                    }),
                
                new Build(
                    id: AbilityId.MilitaryBase.Train,
                    displayName: nameof(AbilityId.MilitaryBase.Train).CamelCaseToWords(),
                    description: "Select a unit to be created at the specified location using Celestium for " +
                                 "production.",
                    placementArea: new Map(),
                    useWalkableTilesAsPlacementArea: true,
                    selection: new List<Selection<EntityId>>
                    {
                        new Selection<EntityId>(name: UnitId.Horrior, cost: new List<Payment>
                        {
                            new Payment(resource: ResourceId.Scraps, amount: 14),
                            new Payment(resource: ResourceId.Celestium, amount: 52)
                        }),
                        new Selection<EntityId>(name: UnitId.Surfer, cost: new List<Payment>
                        {
                            new Payment(resource: ResourceId.Scraps, amount: 20),
                            new Payment(resource: ResourceId.Celestium, amount: 52)
                        }, researchNeeded: new List<ResearchId> 
                        {
                            ResearchId.Uee.FusionCoreUpgrade
                        }),
                        new Selection<EntityId>(name: UnitId.Marksman, cost: new List<Payment>
                        {
                            new Payment(resource: ResourceId.Scraps, amount: 10),
                            new Payment(resource: ResourceId.Celestium, amount: 60)
                        }),
                        new Selection<EntityId>(name: UnitId.Mortar, cost: new List<Payment>
                        {
                            new Payment(resource: ResourceId.Scraps, amount: 16),
                            new Payment(resource: ResourceId.Celestium, amount: 100)
                        }, researchNeeded: new List<ResearchId> 
                        {
                            ResearchId.Uee.FusionCoreUpgrade
                        }),
                        new Selection<EntityId>(name: UnitId.Hawk, cost: new List<Payment>
                        {
                            new Payment(resource: ResourceId.Scraps, amount: 20),
                            new Payment(resource: ResourceId.Celestium, amount: 50)
                        }, researchNeeded: new List<ResearchId> 
                        {
                            ResearchId.Uee.CelestiumCoreUpgrade
                        })
                    },
                    casterConsumesAction: true,
                    canHelp: false),
                
                new Build(
                    id: AbilityId.Factory.Train,
                    displayName: nameof(AbilityId.Factory.Train).CamelCaseToWords(),
                    description: "Select a unit to be created at the specified location using Celestium for " +
                                 "production.",
                    placementArea: new Map(),
                    useWalkableTilesAsPlacementArea: true,
                    selection: new List<Selection<EntityId>>
                    {
                        new Selection<EntityId>(name: UnitId.Engineer, cost: new List<Payment>
                        {
                            new Payment(resource: ResourceId.Scraps, amount: 6),
                            new Payment(resource: ResourceId.Celestium, amount: 55)
                        }, researchNeeded: new List<ResearchId> 
                        {
                            ResearchId.Uee.FusionCoreUpgrade
                        }),
                        new Selection<EntityId>(name: UnitId.Vessel, cost: new List<Payment>
                        {
                            new Payment(resource: ResourceId.Scraps, amount: 22),
                            new Payment(resource: ResourceId.Celestium, amount: 99)
                        }, researchNeeded: new List<ResearchId> 
                        {
                            ResearchId.Uee.CelestiumCoreUpgrade
                        })
                    },
                    casterConsumesAction: true,
                    canHelp: false),
                
                new Build(
                    id: AbilityId.Laboratory.Train,
                    displayName: nameof(AbilityId.Laboratory.Train).CamelCaseToWords(),
                    description: "Select a unit to be created at the specified location using Celestium for " +
                                 "production.",
                    placementArea: new Map(),
                    useWalkableTilesAsPlacementArea: true,
                    selection: new List<Selection<EntityId>>
                    {
                        new Selection<EntityId>(name: UnitId.Omen, cost: new List<Payment>
                        {
                            new Payment(resource: ResourceId.Scraps, amount: 35),
                            new Payment(resource: ResourceId.Celestium, amount: 110)
                        }, researchNeeded: new List<ResearchId> 
                        {
                            ResearchId.Uee.CelestiumCoreUpgrade
                        })
                    }, 
                    casterConsumesAction: true,
                    canHelp: false),
                
                new Research(
                    id: AbilityId.Armoury.Research,
                    displayName: nameof(AbilityId.Armoury.Research).CamelCaseToWords(),
                    description: "Open a selection of research available for UEE to unlock.",
                    selection: new List<Selection<ResearchId>>
                    {
                        new Selection<ResearchId>(name: ResearchId.Uee.HoverboardReignition,
                            description: $"Unlock {nameof(AbilityId.Horrior.Mount).CamelCaseToWords()} ability for " +
                                         $"{nameof(UnitId.Horrior).CamelCaseToWords()}.",
                            cost: new List<Payment>
                            {
                                new Payment(resource: ResourceId.Scraps,
                                    amount: 6),
                                new Payment(resource: ResourceId.Celestium,
                                    amount: 70)
                            },
                            grayOutIfAlreadyExists: true,
                            researchNeeded: new List<ResearchId>
                            {
                                ResearchId.Uee.FusionCoreUpgrade
                            }),
                        new Selection<ResearchId>(name: ResearchId.Uee.MdPractice,
                            description: $"Unlock {nameof(AbilityId.Hawk.HealthKit).CamelCaseToWords()} ability for " +
                                         $"{nameof(UnitId.Hawk).CamelCaseToWords()}.",
                            cost: new List<Payment>
                            {
                                new Payment(resource: ResourceId.Scraps,
                                    amount: 12),
                                new Payment(resource: ResourceId.Celestium,
                                    amount: 40)
                            },
                            grayOutIfAlreadyExists: true,
                            researchNeeded: new List<ResearchId>
                            {
                                ResearchId.Uee.FusionCoreUpgrade
                            }),
                        new Selection<ResearchId>(name: ResearchId.Uee.CelestiumCoatedMaterials,
                            description: $"Unlock {nameof(AbilityId.Radar.RadioLocation).CamelCaseToWords()} ability for " +
                                         $"{nameof(UnitId.Radar).CamelCaseToWords()}.",
                            cost: new List<Payment>
                            {
                                new Payment(resource: ResourceId.Scraps,
                                    amount: 8),
                                new Payment(resource: ResourceId.Celestium,
                                    amount: 55)
                            },
                            grayOutIfAlreadyExists: true,
                            researchNeeded: new List<ResearchId>
                            {
                                ResearchId.Uee.FusionCoreUpgrade
                            }),
                        new Selection<ResearchId>(name: ResearchId.Uee.ExplosiveShrapnel,
                            description: $"Unlock {nameof(AbilityId.Mortar.PiercingBlast).CamelCaseToWords()} ability for " +
                                         $"{nameof(UnitId.Mortar).CamelCaseToWords()}.",
                            cost: new List<Payment>
                            {
                                new Payment(resource: ResourceId.Scraps,
                                    amount: 14),
                                new Payment(resource: ResourceId.Celestium,
                                    amount: 60)
                            },
                            grayOutIfAlreadyExists: true,
                            researchNeeded: new List<ResearchId>
                            {
                                ResearchId.Uee.CelestiumCoreUpgrade
                            }),
                        new Selection<ResearchId>(name: ResearchId.Uee.HardenedMatrix,
                            description: $"Unlock {nameof(AbilityId.Vessel.Fortify).CamelCaseToWords()} ability for " +
                                         $"{nameof(UnitId.Vessel).CamelCaseToWords()}.",
                            cost: new List<Payment>
                            {
                                new Payment(resource: ResourceId.Scraps,
                                    amount: 18),
                                new Payment(resource: ResourceId.Celestium,
                                    amount: 65)
                            },
                            grayOutIfAlreadyExists: true,
                            researchNeeded: new List<ResearchId>
                            {
                                ResearchId.Uee.CelestiumCoreUpgrade
                            }),
                    },
                    casterConsumesAction: true),
                
                new Passive(
                    id: AbilityId.Wall.HighGround,
                    displayName: nameof(AbilityId.Wall.HighGround).CamelCaseToWords(),
                    description: "Provides an area of high ground to other units, who all gain +1 vision range and " +
                                 "+1 Distance for their ranged attacks.",
                    hasButton: true,
                    onBirthEffects: new List<EffectId>
                    {
                        EffectId.Wall.HighGroundApplyBehaviour
                    },
                    cannotBeDisabled: true),
                
                new Passive(
                    id: AbilityId.Stairs.Ascendable,
                    displayName: nameof(AbilityId.Stairs.Ascendable).CamelCaseToWords(),
                    description: "Can be navigated through to go up to high ground.",
                    hasButton: true,
                    onBirthEffects: new List<EffectId>
                    {
                        EffectId.Stairs.AscendableApplyBehaviour
                    },
                    cannotBeDisabled: true),
                
                new Passive(
                    id: AbilityId.Gate.HighGround,
                    displayName: nameof(AbilityId.Gate.HighGround).CamelCaseToWords(),
                    description: "Provides an area of high ground to other units, who all gain +1 vision range and " +
                                 "+1 Distance for their ranged attacks.",
                    hasButton: true,
                    onBirthEffects: new List<EffectId>
                    {
                        EffectId.Gate.HighGroundApplyBehaviour
                    },
                    cannotBeDisabled: true),
                
                new Passive(
                    id: AbilityId.Gate.Ascendable,
                    displayName: nameof(AbilityId.Gate.Ascendable).CamelCaseToWords(),
                    description: "Its middle is a path through and up onto the Gate, locked at first: own and allied " +
                                 "units come onto it from the low ground, enemies only while it is open.",
                    hasButton: true,
                    onBirthEffects: new List<EffectId>
                    {
                        EffectId.Gate.AscendableApplyBehaviour
                    },
                    cannotBeDisabled: true),
                
                new Passive(
                    id: AbilityId.Gate.Entrance,
                    displayName: nameof(AbilityId.Gate.Entrance).CamelCaseToWords(),
                    description: "Opens for everyone when only enemy units stand on the Gate, and stays open until " +
                                 "only own or allied units stand on it.",
                    hasButton: true),
                
                new Passive(
                    id: AbilityId.Watchtower.VantagePoint,
                    displayName: nameof(AbilityId.Watchtower.VantagePoint).CamelCaseToWords(),
                    description: "Provides +2 vision range to all units on top, and +1 Distance and +1 Ranged " +
                                 "Damage to their ranged attacks.",
                    hasButton: true,
                    onBirthEffects: new List<EffectId>
                    {
                        EffectId.Watchtower.VantagePointApplyBehaviourHighGround
                    },
                    cannotBeDisabled: true),
                
                new Passive(
                    id: AbilityId.Bastion.Battlement,
                    displayName: nameof(AbilityId.Bastion.Battlement).CamelCaseToWords(),
                    description: "Provides +1 Ranged Armour, +1 vision range and +1 Distance to all units " +
                                 "on top.",
                    hasButton: true,
                    onBirthEffects: new List<EffectId>
                    {
                        EffectId.Bastion.BattlementApplyBehaviourHighGround
                    },
                    cannotBeDisabled: true),

                #endregion
                
                #region Units

                new Passive(
                    id: AbilityId.Leader.AllForOne,
                    displayName: nameof(AbilityId.Leader.AllForOne).CamelCaseToWords(),
                    description: "Revelators faction loses if Leader dies.",
                    hasButton: true,
                    onBirthEffects: new List<EffectId>
                    {
                        EffectId.Leader.AllForOneApplyBehaviour
                    },
                    cannotBeDisabled: true),

                new Passive(
                    id: AbilityId.Leader.MenacingPresence,
                    displayName: nameof(AbilityId.Leader.MenacingPresence).CamelCaseToWords(),
                    description: "All friendly and enemy units that enter 6 Distance around Leader " +
                                 "have their Melee Damage and Ranged Damage reduced by 2 (total minimum of 1).",
                    hasButton: true,
                    periodicSearchEffect: EffectId.Leader.MenacingPresenceSearch),

                new Target(
                    id: AbilityId.Leader.OneForAll,
                    turnPhase: TurnPhase.Planning,
                    displayName: nameof(AbilityId.Leader.OneForAll).CamelCaseToWords(),
                    description: "Select a nearby Obelisk and sap its energy to give all friendly units " +
                                 "+2 Health. This Obelisk cannot be sapped again for 10 turns.",
                    targetArea: new Circle(radius: 2, ignoreRadius: 0),
                    effects: new List<EffectId>
                    {
                        EffectId.Leader.OneForAllApplyBehaviourObelisk
                    }),

                new Build(
                    id: AbilityId.Slave.Build,
                    displayName: nameof(AbilityId.Slave.Build).CamelCaseToWords(),
                    description: "Start building a Revelators' structure on a nearby tile. Multiple Slaves " +
                                 "can build the structure, each additional one after the first provides half of the " +
                                 "Celestium production to the construction than the previous Slave.",
                    placementArea: new Circle(radius: 2, ignoreRadius: 0),
                    useWalkableTilesAsPlacementArea: false,
                    selection: new List<Selection<EntityId>>
                    {
                        new Selection<EntityId>(name: StructureId.Hut, cost: new List<Payment>
                        {
                            new Payment(resource: ResourceId.Scraps, amount: 5),
                            new Payment(resource: ResourceId.Celestium, amount: 40)
                        }),
                        new Selection<EntityId>(name: StructureId.Obelisk, cost: new List<Payment>
                        {
                            new Payment(resource: ResourceId.Scraps, amount: 12),
                            new Payment(resource: ResourceId.Celestium, amount: 30)
                        }),
                        new Selection<EntityId>(name: StructureId.Shack, cost: new List<Payment>
                        {
                            new Payment(resource: ResourceId.Scraps, amount: 15),
                            new Payment(resource: ResourceId.Celestium, amount: 40)
                        }),
                        new Selection<EntityId>(name: StructureId.Smith, cost: new List<Payment>
                        {
                            new Payment(resource: ResourceId.Scraps, amount: 11),
                            new Payment(resource: ResourceId.Celestium, amount: 50)
                        }),
                        new Selection<EntityId>(name: StructureId.Fletcher, cost: new List<Payment>
                        {
                            new Payment(resource: ResourceId.Scraps, amount: 17),
                            new Payment(resource: ResourceId.Celestium, amount: 75)
                        }),
                        new Selection<EntityId>(name: StructureId.Alchemy, cost: new List<Payment>
                        {
                            new Payment(resource: ResourceId.Scraps, amount: 23),
                            new Payment(resource: ResourceId.Celestium, amount: 100)
                        }),
                        new Selection<EntityId>(name: StructureId.Depot, cost: new List<Payment>
                        {
                            new Payment(resource: ResourceId.Scraps, amount: 20),
                            new Payment(resource: ResourceId.Celestium, amount: 65)
                        }),
                        new Selection<EntityId>(name: StructureId.Workshop, cost: new List<Payment>
                        {
                            new Payment(resource: ResourceId.Scraps, amount: 20),
                            new Payment(resource: ResourceId.Celestium, amount: 50)
                        }),
                        new Selection<EntityId>(name: StructureId.Outpost, cost: new List<Payment>
                        {
                            new Payment(resource: ResourceId.Scraps, amount: 18),
                            new Payment(resource: ResourceId.Celestium, amount: 45)
                        }),
                        new Selection<EntityId>(name: StructureId.Barricade, cost: new List<Payment>
                        {
                            new Payment(resource: ResourceId.Scraps, amount: 16),
                            new Payment(resource: ResourceId.Celestium, amount: 35)
                        }),
                    },
                    casterConsumesAction: true,
                    canHelp: true,
                    helpEfficiency: 0.5f),

                new Passive(
                    id: AbilityId.Hut.Building,
                    displayName: nameof(AbilityId.Hut.Building).CamelCaseToWords(),
                    description: "",
                    hasButton: false,
                    onBuildBehaviour: BehaviourId.Hut.BuildingBuildable),

                new Passive(
                    id: AbilityId.Obelisk.Building,
                    displayName: nameof(AbilityId.Obelisk.Building).CamelCaseToWords(),
                    description: "",
                    hasButton: false,
                    onBuildBehaviour: BehaviourId.Obelisk.BuildingBuildable),

                new Target(
                    id: AbilityId.Slave.Repair,
                    turnPhase: TurnPhase.Planning,
                    displayName: nameof(AbilityId.Slave.Repair).CamelCaseToWords(),
                    description: "Select a nearby structure. At the start of the next planning phase the selected " +
                                 "structure receives +1 Health. Multiple Slaves can stack their repairs. Repair can " +
                                 "be interrupted.",
                    targetArea: new Circle(radius: 2, ignoreRadius: 0),
                    effects: new List<EffectId>
                    {
                        EffectId.Slave.RepairApplyBehaviourStructure
                    },
                    loops: true),

                new Target(
                    id: AbilityId.Slave.ManualLabour,
                    turnPhase: TurnPhase.Planning,
                    displayName: nameof(AbilityId.Slave.ManualLabour).CamelCaseToWords(),
                    description: "Select a nearby Hut. At the end of the action phase receive +3 Scraps. Maximum " +
                                 "of one Slave per Hut.",
                    targetArea: new Circle(radius: 2, ignoreRadius: 0),
                    effects: new List<EffectId>
                    {
                        EffectId.Slave.ManualLabourApplyBehaviourHut
                    },
                    loops: true),

                new Passive(
                    id: AbilityId.Quickdraw.Doubleshot,
                    displayName: nameof(AbilityId.Quickdraw.Doubleshot).CamelCaseToWords(),
                    description: "Ranged attacks twice.",
                    hasButton: true,
                    onBirthEffects: new List<EffectId>
                    {
                        EffectId.Quickdraw.DoubleshotApplyBehaviour
                    },
                    cannotBeDisabled: true),

                new Passive(
                    id: AbilityId.Quickdraw.Cripple,
                    displayName: nameof(AbilityId.Quickdraw.Cripple).CamelCaseToWords(),
                    description: "Each ranged attack cripples the target until the end of their action. During " +
                                 "this time target has 60% of their maximum Movement (rounded down) and cannot receive healing " +
                                 "from any sources. Multiple attacks on a crippled target have no additional effects.",
                    hasButton: true,
                    researchNeeded: new List<ResearchId>
                    {
                        ResearchId.Revelators.PoisonedSlits
                    },
                    onHitEffects: new List<EffectId>
                    {
                        EffectId.Quickdraw.CrippleApplyBehaviour
                    },
                    onHitAttackTypes: new List<AttackType>
                    {
                        AttackType.Ranged
                    }),

                new Passive(
                    id: AbilityId.Gorger.FanaticDetonationPassive,
                    displayName: nameof(AbilityId.Gorger.FanaticDetonationPassive).CamelCaseToWords(),
                    description: "",
                    hasButton: false,
                    onHitEffects: new List<EffectId>
                    {
                        EffectId.Gorger.FanaticDetonationDestroy
                    },
                    onHitAttackTypes: new List<AttackType>
                    {
                        AttackType.Melee
                    },
                    onBirthEffects: new List<EffectId>
                    {
                        EffectId.Gorger.FanaticDetonationApplyBehaviourBuff
                    },
                    cannotBeDisabled: true),

                new Instant(
                    id: AbilityId.Gorger.FanaticDetonation,
                    turnPhase: TurnPhase.Action,
                    displayName: nameof(AbilityId.Gorger.FanaticDetonation).CamelCaseToWords(),
                    description: "Either as an action, or instead of attacking, or upon getting killed Gorger " +
                                 "detonates, dealing its Melee Damage to all friendly and enemy units in 1 Distance, " +
                                 "killing itself in the process. Detonating instead of attacking or upon getting killed " +
                                 "cannot be disabled.",
                    effects: new List<EffectId>
                    {
                        EffectId.Gorger.FanaticDetonationDestroy
                    },
                    allowedAfterMoving: true),
                
                new Passive(
                    id: AbilityId.Gorger.Disease,
                    displayName: nameof(AbilityId.Gorger.Disease).CamelCaseToWords(),
                    description: $"All non-mechanical units hit by {nameof(AbilityId.Gorger.FanaticDetonation).CamelCaseToWords()} " +
                                 $"are infected with disease. Infected units have their Initiative halved and take " +
                                 $"1 Pure Damage at the end of the next action phase. At the start of each planning " +
                                 $"phase, the disease spreads to adjacent non-mechanical units that are not already " +
                                 $"infected.",
                    hasButton: true,
                    researchNeeded: new List<ResearchId>
                    {
                        ResearchId.Revelators.RadioactiveChyme
                    }),

                new Passive(
                    id: AbilityId.Camou.SilentAssassin,
                    displayName: nameof(AbilityId.Camou.SilentAssassin).CamelCaseToWords(),
                    description: "Before the melee attack hits the target, it deals additional Melee Damage " +
                                 "equal to 50% (rounded down) of the target's missing Health and Shields if " +
                                 "there are no friendly units in 4 Distance around Camou. If the target " +
                                 "also has no allies within that Distance, it is silenced for its next 2 actions, " +
                                 "disabling abilities and passives.",
                    hasButton: true,
                    onHitEffects: new List<EffectId>
                    {
                        EffectId.Camou.SilentAssassinOnHitDamage,
                        EffectId.Camou.SilentAssassinOnHitSilence
                    },
                    onHitAttackTypes: new List<AttackType>
                    {
                        AttackType.Melee
                    }),

                new Target(
                    id: AbilityId.Camou.Infiltration,
                    turnPhase: TurnPhase.Action,
                    displayName: nameof(AbilityId.Camou.Infiltration).CamelCaseToWords(),
                    description: "Select an adjacent unoccupied high ground tile. This tile is considered " +
                                 "occupied until the end of the action phase at which point Camou moves to it. " +
                                 "Passively, Camou can move down directly from high ground at an additional cost " +
                                 "of 1 Movement, which cannot be disabled.",
                    targetArea: new Circle(radius: 1, ignoreRadius: 0),
                    effects: new List<EffectId>
                    {
                        EffectId.Camou.InfiltrationTeleport
                    },
                    researchNeeded: new List<ResearchId>
                    {
                        ResearchId.Revelators.SpikedRope
                    },
                    allowedAfterMoving: true),

                new Passive(
                    id: AbilityId.Camou.InfiltrationPassive,
                    displayName: nameof(AbilityId.Camou.InfiltrationPassive).CamelCaseToWords(),
                    description: "",
                    hasButton: false,
                    researchNeeded: new List<ResearchId>
                    {
                        ResearchId.Revelators.SpikedRope
                    },
                    onBirthEffects: new List<EffectId>
                    {
                        EffectId.Camou.InfiltrationApplyBehaviour
                    },
                    cannotBeDisabled: true),

                // Decided: a unit is contaminated while in the goo (it lands or grows on it, it enters or passes over it, or it
                // stands in it when an action ends), every unit, own and allied too; walking out mid-action doesn't help that action.
                // Low ground only: a throw at high ground is refused, units on high ground are never contaminated. No throw onto a
                // doodad, but growth may overlap; a unit in two goos is contaminated once (the debuff doesn't stack).
                new Target(
                    id: AbilityId.Shaman.WondrousGoo,
                    turnPhase: TurnPhase.Action,
                    displayName: nameof(AbilityId.Shaman.WondrousGoo).CamelCaseToWords(),
                    description: "Contaminates a low ground tile in 4 Distance. The contamination grows to 3x3 tiles at " +
                                 "the end of this action phase, to 5x5 at the end of the next one and disappears at the " +
                                 "end of the one after. Any unit in or passing through it, Shaman included, has its " +
                                 "Vision and attack Distance reduced by 4 (down to a minimum) until the end of its " +
                                 "next action and receives 3 Pure Damage at the start of it.",
                    targetArea: new Circle(radius: 4),
                    effects: new List<EffectId>
                    {
                        EffectId.Shaman.WondrousGooCreateEntity
                    },
                    cooldown: EndsAt.EndOf.Second.ActionPhase),

                // Decided: the cargo, on a leash of 1, stands for Pyre for all purposes and goes with it; Pyre may circle it and pass
                // it but never stops on it. A flame hurts Pyre too (once per flame, also through its cargo), never as it appears. The
                // tether is drawn as a line between them (the cargo's hook to Pyre's hand).
                new Passive(
                    id: AbilityId.Pyre.WallOfFlames,
                    displayName: nameof(AbilityId.Pyre.WallOfFlames).CamelCaseToWords(),
                    description: "Pyre drags its cargo, which follows a tile behind. The cargo leaves a path of " +
                                 "flames when moved, which stay until the start of the next Pyre's action or until " +
                                 "Pyre's death. Any unit, Pyre included, which moves onto or over the flames or starts " +
                                 "its action on them receives 5 Melee Damage.",
                    hasButton: true,
                    onBirthEffects: new List<EffectId>
                    {
                        EffectId.Pyre.CargoCreateEntity
                    },
                    cannotBeDisabled: true),

                new Passive(
                    id: AbilityId.Pyre.PhantomMenace,
                    displayName: nameof(AbilityId.Pyre.PhantomMenace).CamelCaseToWords(),
                    description: "Can move through enemy units (but not buildings).",
                    hasButton: true,
                    researchNeeded: new List<ResearchId>
                    {
                        ResearchId.Revelators.QuestionableCargo
                    },
                    onBirthEffects: new List<EffectId>
                    {
                        EffectId.Pyre.PhantomMenaceApplyBehaviour
                    },
                    cannotBeDisabled: true),

                // Decided: hits every unit next to the aimed side of the Bull, of any player, on low ground; what stands for a unit
                // (Pyre's cargo) is pushed like one; each damage effect hurts each actor once within one search, collision damage
                // included (the push itself: core Force).
                new Target(
                    id: AbilityId.BigBadBull.UnleashTheRage,
                    turnPhase: TurnPhase.Action,
                    displayName: nameof(AbilityId.BigBadBull.UnleashTheRage).CamelCaseToWords(),
                    description: "Select one of Big Bad Bull's four sides. Every unit next to that side suffers Bull's " +
                                 "Melee Damage and is pushed 2 tiles away. A unit that is stopped before that, because a " +
                                 "tile is occupied or impassable, receives 5 more Melee Damage.",
                    targetArea: new SideLines(length: 1, ignoreLength: 0),
                    effects: new List<EffectId>
                    {
                        EffectId.BigBadBull.UnleashTheRageSearch
                    },
                    cooldown: EndsAt.EndOf.Next.ActionPhase,
                    allowedAfterMoving: true), // Decided: it walks up and pushes

                // Decided: a planned action, so the Mummy sits out the action phase it spawns in and the Roach acts in it by its
                // initiative. A spawn planned in the planning phase Humanflesh Rations completes in still happens as the plain one;
                // the farther spawn (Leap of Hunger) takes its place when that action phase ends.
                new Target(
                    id: AbilityId.Mummy.SpawnRoach,
                    turnPhase: TurnPhase.Planning,
                    displayName: nameof(AbilityId.Mummy.SpawnRoach).CamelCaseToWords(),
                    description: "Select an adjacent tile in which Roach is created.",
                    targetArea: new Circle(radius: 1, ignoreRadius: 0),
                    effects: new List<EffectId>
                    {
                        EffectId.Mummy.SpawnRoachCreateEntity
                    },
                    researchNeeded: null,
                    cooldown: EndsAt.EndOf.Next.ActionPhase),

                new Passive(
                    id: AbilityId.Mummy.LeapOfHunger,
                    displayName: nameof(AbilityId.Mummy.LeapOfHunger).CamelCaseToWords(),
                    description: "Roach creation range is increased to 4 Distance.",
                    hasButton: true,
                    researchNeeded: new List<ResearchId>
                    {
                        ResearchId.Revelators.HumanfleshRations
                    },
                    onBirthEffects: new List<EffectId>
                    {
                        EffectId.Mummy.LeapOfHungerModifyAbility
                    },
                    cannotBeDisabled: true),

                new Target(
                    id: AbilityId.Mummy.SpawnRoachModified,
                    turnPhase: TurnPhase.Planning,
                    displayName: nameof(AbilityId.Mummy.SpawnRoach).CamelCaseToWords(),
                    description: "Select a tile in 4 Distance in which Roach is created.",
                    targetArea: new Circle(radius: 4, ignoreRadius: 0),
                    effects: new List<EffectId>
                    {
                        EffectId.Mummy.SpawnRoachCreateEntity
                    },
                    researchNeeded: null,
                    cooldown: EndsAt.EndOf.Next.ActionPhase),

                // Decided: at the end of each of its own actions it loses 1 health more than at the previous one (1, 2, 3...), pure
                // damage, so armour doesn't reduce it and an interception does (a population deficit doubles it): a Roach of 5 health
                // dies at the end of its third action.
                new Passive(
                    id: AbilityId.Roach.DegradingCarapace,
                    displayName: nameof(AbilityId.Roach.DegradingCarapace).CamelCaseToWords(),
                    description: "At the end of each action loses 1 Health more than the previous action.",
                    hasButton: true,
                    onBirthEffects: new List<EffectId>
                    {
                        EffectId.Roach.DegradingCarapaceApplyBehaviour
                    },
                    cannotBeDisabled: true),

                new Target(
                    id: AbilityId.Roach.CorrosiveSpit,
                    turnPhase: TurnPhase.Action,
                    displayName: nameof(AbilityId.Roach.CorrosiveSpit).CamelCaseToWords(),
                    description: "Perform a ranged attack in 4 Distance dealing 6 (+8 to mechanical) Ranged Damage.",
                    targetArea: new Circle(radius: 4, ignoreRadius: 0),
                    effects: new List<EffectId>
                    {
                        EffectId.Roach.CorrosiveSpitDamage
                    },
                    researchNeeded: new List<ResearchId>
                    {
                        ResearchId.Revelators.AdaptiveDigestion
                    },
                    cooldown: EndsAt.EndOf.Second.ActionPhase,
                    allowedAfterMoving: true),

                // Decided: its melee touch (1 damage: an attack never deals less than 1 after armour) seizes the enemy unit it is
                // aimed at, Pyre through its cargo too. The Parasite comes onto the seized unit's tile closest to where it stood,
                // spending nothing; the two are then one body no unit passes or stops on (BlocksEveryone on both buffs), and what the
                // host drags follows the pair. Never three on one tile: it refuses a target possessed or possessing, and a possessed
                // Parasite's touch. On its turn the Parasite only moves the pair, with the host's maximum movement as copied when the
                // grasp took hold. The host keeps its passives, uses no planning-phase ability, and in its action must attack a unit
                // of any team in its reach (never the Parasite on it), its action skipped when it has none. "Enemy to all players"
                // means only these rules: otherwise each stays its own player's. Neither lets go until the other dies; the survivor is
                // then free where it stands, its own look back. Shared damage: core DamageSharing.
                new Passive(
                    id: AbilityId.Parasite.ParalysingGrasp,
                    displayName: nameof(AbilityId.Parasite.ParalysingGrasp).CamelCaseToWords(),
                    description:
                    "Instead of attacking, Parasite leaps onto the target and attaches to it. Both units occupy the " +
                    "same space, block every unit's way and are considered enemy to all players. Parasite can only " +
                    "detach when the target is killed. All units who attack this combined unit do damage to both, and " +
                    "an area hurting either of them hurts both, once. On its turn, Parasite can only move the target, " +
                    "using target's Movement. The target cannot use abilities or move; on its turn, it must attack " +
                    "(melee or ranged) any friendly or enemy unit in range, otherwise its turn is skipped.",
                    hasButton: true,
                    onHitEffects: new List<EffectId>
                    {
                        EffectId.Parasite.ParalysingGraspApplyBehaviour
                    },
                    onHitAttackTypes: new List<AttackType>
                    {
                        AttackType.Melee
                    }),

                new Passive(
                    id: AbilityId.Horrior.ExpertFormation,
                    displayName: nameof(AbilityId.Horrior.ExpertFormation).CamelCaseToWords(),
                    description: "Gains +2 Ranged Armour if at least one other Horrior is adjacent.",
                    hasButton: true,
                    periodicSearchEffect: EffectId.Horrior.ExpertFormationSearch),

                new Instant(
                    id: AbilityId.Horrior.Mount,
                    turnPhase: TurnPhase.Planning,
                    displayName: nameof(AbilityId.Horrior.Mount).CamelCaseToWords(),
                    description:
                    "Spend 4 turns mounting, unable to act and with passive abilities disabled, then transform " +
                    "into Surfer at the start of the fifth planning phase.",
                    effects: new List<EffectId>
                    {
                        EffectId.Horrior.MountApplyBehaviour
                    },
                    researchNeeded: new List<ResearchId>
                    {
                        ResearchId.Uee.HoverboardReignition
                    }),

                new Passive(
                    id: AbilityId.Marksman.CriticalMark,
                    displayName: nameof(AbilityId.Marksman.CriticalMark).CamelCaseToWords(),
                    description:
                    "Each ranged attack marks the target unit. If a friendly non-Marksman unit attacks the marked " +
                    "target, the mark is consumed and the target receives 5 Melee Damage. The mark lasts until the end " +
                    "of the next action phase.",
                    hasButton: true,
                    researchNeeded: null,
                    onHitEffects: new List<EffectId>
                    {
                        EffectId.Marksman.CriticalMarkApplyBehaviour
                    },
                    onHitAttackTypes: new List<AttackType>
                    {
                        AttackType.Ranged
                    }),

                // Possessed, it still reemerges: the freed Parasite stands on its tile, so the Horrior appears next to it
                new Passive(
                    id: AbilityId.Surfer.Dismount,
                    displayName: nameof(AbilityId.Surfer.Dismount).CamelCaseToWords(),
                    description: "Upon death, reemerges as Horrior, on the closest free tile within 3 Distance.",
                    hasButton: true,
                    onBirthEffects: new List<EffectId>
                    {
                        EffectId.Surfer.DismountApplyBehaviour
                    },
                    cannotBeDisabled: true),

                new Passive(
                    id: AbilityId.Mortar.DeadlyAmmunition,
                    displayName: nameof(AbilityId.Mortar.DeadlyAmmunition).CamelCaseToWords(),
                    description:
                    "Each ranged attack consumes 1 ammo out of 2 total. Cannot range attack when out of ammo. " +
                    "Each ranged attack deals full Ranged Damage to all adjacent units around the target.",
                    hasButton: true,
                    onBirthEffects: new List<EffectId>
                    {
                        EffectId.Mortar.DeadlyAmmunitionApplyBehaviour
                    },
                    cannotBeDisabled: true),

                new Instant(
                    id: AbilityId.Mortar.Reload,
                    turnPhase: TurnPhase.Action,
                    displayName: nameof(AbilityId.Mortar.Reload).CamelCaseToWords(),
                    description: "Spend this action phase reloading to full ammo.",
                    effects: new List<EffectId>
                    {
                        EffectId.Mortar.ReloadApplyBehaviour
                    }),

                new Passive(
                    id: AbilityId.Mortar.PiercingBlast,
                    displayName: nameof(AbilityId.Mortar.PiercingBlast).CamelCaseToWords(),
                    description: "Ranged Armour from the main target is ignored when attacking with Deadly Ammunition.",
                    hasButton: true,
                    researchNeeded: new List<ResearchId>
                    {
                        ResearchId.Uee.ExplosiveShrapnel
                    },
                    onBirthEffects: new List<EffectId>
                    {
                        EffectId.Mortar.PiercingBlastApplyBehaviour
                    },
                    cannotBeDisabled: true),

                new Passive(
                    id: AbilityId.Hawk.TacticalGoggles,
                    displayName: nameof(AbilityId.Hawk.TacticalGoggles).CamelCaseToWords(),
                    description: "Gains +3 Vision range.",
                    hasButton: true,
                    onBirthEffects: new List<EffectId>
                    {
                        EffectId.Hawk.TacticalGogglesApplyBehaviour
                    },
                    cannotBeDisabled: true),

                new Target(
                    id: AbilityId.Hawk.Leadership,
                    turnPhase: TurnPhase.Action,
                    displayName: nameof(AbilityId.Hawk.Leadership).CamelCaseToWords(),
                    description: "Selected ranged adjacent friendly unit gains +1 Distance. The bonus is " +
                                 "lost at the end of the target's next action, or if the targeted unit is no longer adjacent.",
                    targetArea: new Circle(radius: 1, ignoreRadius: 0),
                    effects: new List<EffectId>
                    {
                        EffectId.Hawk.LeadershipApplyBehaviour
                    },
                    allowedAfterMoving: true),

                // Decided: its periodic search heals (a Heal) the own and allied units next to the Hawk on both levels, not the
                // Hawk itself: a unit that can't be healed isn't, each heal is in the event log, a silenced Hawk heals nobody and
                // its death heals nobody.
                new Passive(
                    id: AbilityId.Hawk.HealthKit,
                    displayName: nameof(AbilityId.Hawk.HealthKit).CamelCaseToWords(),
                    description:
                    "Restores 1 Health to all adjacent friendly units at the start of each planning phase.",
                    hasButton: true,
                    researchNeeded: new List<ResearchId>
                    {
                        ResearchId.Uee.MdPractice
                    },
                    periodicSearchEffect: EffectId.Hawk.HealthKitSearch),

                // Decided: on the tiles its melee attack reaches (by level and path), so it builds a Ballista onto a
                // tower from up next to it.
                new Build(
                    id: AbilityId.Engineer.AssembleMachine,
                    displayName: nameof(AbilityId.Engineer.AssembleMachine).CamelCaseToWords(),
                    description:
                    "Start building a Machine on a tile the Engineer's melee attack reaches. Multiple Engineers " +
                    "can build the Machine, up to a number needed to operate the Machine. Each Engineer provides " +
                    "current Celestium production to the construction.",
                    placementArea: new AttackReach(attackType: AttackType.Melee),
                    useWalkableTilesAsPlacementArea: false,
                    selection: new List<Selection<EntityId>>
                    {
                        new Selection<EntityId>(name: UnitId.Cannon, cost: new List<Payment>
                        {
                            new Payment(resource: ResourceId.Scraps, amount: 18),
                            new Payment(resource: ResourceId.Celestium, amount: 120)
                        }),
                        new Selection<EntityId>(name: UnitId.Ballista, cost: new List<Payment>
                        {
                            new Payment(resource: ResourceId.Scraps, amount: 7),
                            new Payment(resource: ResourceId.Celestium, amount: 106)
                        }),
                        new Selection<EntityId>(name: UnitId.Radar, cost: new List<Payment>
                        {
                            new Payment(resource: ResourceId.Scraps, amount: 15),
                            new Payment(resource: ResourceId.Celestium, amount: 84)
                        }),
                    },
                    casterConsumesAction: true,
                    canHelp: true,
                    helpEfficiency: 1f),

                new Passive(
                    id: AbilityId.Cannon.Assembling,
                    displayName: nameof(AbilityId.Cannon.Assembling).CamelCaseToWords(),
                    description: "",
                    hasButton: false,
                    onBuildBehaviour: BehaviourId.Cannon.AssemblingBuildable),

                new Passive(
                    id: AbilityId.Ballista.Assembling,
                    displayName: nameof(AbilityId.Ballista.Assembling).CamelCaseToWords(),
                    description: "",
                    hasButton: false,
                    onBuildBehaviour: BehaviourId.Ballista.AssemblingBuildable),

                new Passive(
                    id: AbilityId.Radar.Assembling,
                    displayName: nameof(AbilityId.Radar.Assembling).CamelCaseToWords(),
                    description: "",
                    hasButton: false,
                    onBuildBehaviour: BehaviourId.Radar.AssemblingBuildable),

                // Decided: on the tiles its melee attack reaches (as Assemble Machine).
                new Target(
                    id: AbilityId.Engineer.Operate,
                    turnPhase: TurnPhase.Action,
                    displayName: nameof(AbilityId.Engineer.Operate).CamelCaseToWords(),
                    description:
                    "Select an own or allied Machine the Engineer's melee attack reaches and start operating it, leaving " +
                    "the game, if the Machine is built and does not have the maximum number of operating Engineers already.",
                    targetArea: new AttackReach(attackType: AttackType.Melee),
                    effects: new List<EffectId>
                    {
                        EffectId.Engineer.OperateApplyBehaviour
                    },
                    allowedAfterMoving: true),

                // Decided: on the tiles its melee attack reaches (as Assemble Machine).
                new Target(
                    id: AbilityId.Engineer.Repair,
                    turnPhase: TurnPhase.Planning,
                    displayName: nameof(AbilityId.Engineer.Repair).CamelCaseToWords(),
                    description:
                    "Select an own or allied structure, Machine or mounting Horrior the Engineer's melee attack " +
                    "reaches. At the start of the next planning phase the selected structure or Machine receives +2 " +
                    "Health and selected Horrior's mounting time is decreased by 1 turn. Multiple Engineers can stack " +
                    "their repairs. Repair can be interrupted.",
                    targetArea: new AttackReach(attackType: AttackType.Melee),
                    effects: new List<EffectId>
                    {
                        EffectId.Engineer.RepairStructureApplyBehaviour,
                        EffectId.Engineer.RepairMachineApplyBehaviour,
                        EffectId.Engineer.RepairHorriorApplyBehaviour
                    }),

                new Passive(
                    id: AbilityId.Cannon.Machine,
                    displayName: nameof(AbilityId.Cannon.Machine).CamelCaseToWords(),
                    description: "Can be built and operated by Engineers only. The Machine is functional and can act " +
                                 "only if maximum number of 3 Engineers are operating it.",
                    hasButton: true,
                    onBirthEffects: new List<EffectId>
                    {
                        EffectId.Cannon.MachineApplyBehaviour
                    },
                    cannotBeDisabled: true),

                new AttackOverride(
                    id: AbilityId.Cannon.HeatUp,
                    displayName: nameof(AbilityId.Cannon.HeatUp).CamelCaseToWords(),
                    description:
                    "Instead of a regular ranged attack, select any tile in Distance. This tile is " +
                    "revealed for allies and highlighted as dangerous for enemies. Instead of the next Cannon's " +
                    "action, the attack is triggered which deals massive Ranged Damage.",
                    attackType: AttackType.Ranged,
                    targetArea: new AttackReach(attackType: AttackType.Ranged),
                    effects: new List<EffectId>
                    {
                        EffectId.Cannon.HeatUpCreateEntity
                    },
                    fallbackToAttack: false),

                new Passive(
                    id: AbilityId.Ballista.Machine,
                    displayName: nameof(AbilityId.Ballista.Machine).CamelCaseToWords(),
                    description: "Can be built and operated by Engineers only. The Machine is functional and can act " +
                                 "only if maximum number of 1 Engineer is operating it.",
                    hasButton: true,
                    onBirthEffects: new List<EffectId>
                    {
                        EffectId.Ballista.MachineApplyBehaviour
                    },
                    cannotBeDisabled: true),

                new Passive(
                    id: AbilityId.Ballista.AddOn,
                    displayName: nameof(AbilityId.Ballista.AddOn).CamelCaseToWords(),
                    description: "Can only be built on a Watchtower or Bastion.",
                    hasButton: true
                    ),

                new AttackOverride(
                    id: AbilityId.Ballista.Aim,
                    displayName: nameof(AbilityId.Ballista.Aim).CamelCaseToWords(),
                    description: "Spends 1 action aiming, when attacking a new target. A dotted line to the target " +
                                 "indicates aiming. The target can stop this process if it moves out of Ballista's Attack " +
                                 "Distance. Once aimed, same target can be attacked each action.",
                    attackType: AttackType.Ranged,
                    targetArea: new AttackReach(attackType: AttackType.Ranged),
                    effects: new List<EffectId>
                    {
                        EffectId.Ballista.AimDamage,
                        EffectId.Ballista.AimApplyBehaviour
                    },
                    fallbackToAttack: false),

                new Passive(
                    id: AbilityId.Radar.Machine,
                    displayName: nameof(AbilityId.Radar.Machine).CamelCaseToWords(),
                    description: "Can be built and operated by Engineers only. The Machine is functional and can act " +
                                 "only if maximum number of 1 Engineer is operating it.",
                    hasButton: true,
                    onBirthEffects: new List<EffectId>
                    {
                        EffectId.Radar.MachineApplyBehaviour
                    },
                    cannotBeDisabled: true),

                new Target(
                    id: AbilityId.Radar.ResonatingSweep,
                    turnPhase: TurnPhase.Action,
                    displayName: nameof(AbilityId.Radar.ResonatingSweep).CamelCaseToWords(),
                    description:
                    "Selected tile in 15 Distance and all adjacent tiles are revealed until the end " +
                    "of the next planning phase.",
                    targetArea: new Circle(radius: 15),
                    effects: new List<EffectId>
                    {
                        EffectId.Radar.ResonatingSweepCreateEntity
                    }),

                new Passive(
                    id: AbilityId.Radar.RadioLocation,
                    displayName: nameof(AbilityId.Radar.RadioLocation).CamelCaseToWords(),
                    description: "Enemy units in 15 Distance are shown as red dots in the fog of war, updated at the " +
                                 "start of each planning phase.",
                    hasButton: true,
                    periodicSearchEffect: EffectId.Radar.RadioLocationSearch,
                    researchNeeded: new List<ResearchId>
                    {
                        ResearchId.Uee.CelestiumCoatedMaterials
                    }),

                new Passive(
                    id: AbilityId.Vessel.Machine,
                    displayName: nameof(AbilityId.Vessel.Machine).CamelCaseToWords(),
                    description: "Can be operated by Engineers only (after it is built from Factory). The Machine is " +
                                 "functional and can act only if maximum number of 3 Engineers are operating it.",
                    hasButton: true,
                    onBirthEffects: new List<EffectId>
                    {
                        EffectId.Vessel.MachineApplyBehaviour
                    },
                    cannotBeDisabled: true),

                new Passive(
                    id: AbilityId.Vessel.AbsorbentField,
                    displayName: nameof(AbilityId.Vessel.AbsorbentField).CamelCaseToWords(),
                    description:
                    "Reduces Melee and Ranged Damage done to other friendly units in 3 Distance by 50% and takes the " +
                    "reduced amount instead. Several Vessels covering a unit reduce the damage only once, but each of " +
                    "them takes the reduced amount.",
                    hasButton: true,
                    periodicSearchEffect: EffectId.Vessel.AbsorbentFieldSearch),

                // Decided: the fortification stays where the Vessel fortified, until the start of its next action or
                // its destruction; two of them don't add up.
                new Instant(
                    id: AbilityId.Vessel.Fortify,
                    turnPhase: TurnPhase.Action,
                    displayName: nameof(AbilityId.Vessel.Fortify).CamelCaseToWords(),
                    description: "Provide +3 Melee Armour and +3 Ranged Armour to all friendly units in 3 Distance, " +
                                 "Vessel included, until the start of Vessel's next action. Does not stack.",
                    effects: new List<EffectId>
                    {
                        EffectId.Vessel.FortifyCreateEntity,
                    },
                    researchNeeded: new List<ResearchId>
                    {
                        ResearchId.Uee.HardenedMatrix
                    },
                    cooldown: EndsAt.EndOf.Second.ActionPhase),

                // Decided: the blast hits the units of the target's side next to the target, not the target itself; the
                // share is half of a hit as it comes in, before the rendition's armour; one gone by its time or with
                // its target gives no blast.
                new Target(
                    id: AbilityId.Omen.Rendition,
                    turnPhase: TurnPhase.Action,
                    displayName: nameof(AbilityId.Omen.Rendition).CamelCaseToWords(),
                    description: "Place a ghostly rendition of a selected enemy unit in 7 Distance to an unoccupied space in " +
                                 "3 Distance from it. The rendition has the size and all current stats of the selected " +
                                 "unit, provides vision to its owner, cannot act, can be attacked and stays for 2 action " +
                                 "phases or until the selected unit is dead. 50% of all damage done to the rendition is " +
                                 "done as Pure Damage to the selected unit. If the rendition is destroyed before " +
                                 "disappearing, the selected unit emits a blast which deals 10 Melee Damage to all " +
                                 "adjacent enemies and slows them by 50% until the end of their next action.",
                    targetArea: new Circle(radius: 7, ignoreRadius: 0),
                    pointAreaAfterTarget: new Circle(radius: 3, ignoreRadius: 0),
                    effects: new List<EffectId>
                    {
                        EffectId.Omen.RenditionPlacementApplyBehaviour
                    },
                    cooldown: EndsAt.EndOf.Second.ActionPhase,
                    allowedAfterMoving: true)
                
                #endregion
            };
        }
    }
}