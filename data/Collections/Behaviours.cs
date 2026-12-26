using LowAgeCommon;

namespace LowAgeData.Collections
{
    public static class BehavioursCollection
    {
        public static List<Behaviour> Get()
        {
            return new List<Behaviour>
            {
                #region Shared

                new Buff(
                    id: BehaviourId.Shared.HighGroundBuff,
                    displayName: nameof(BehaviourId.Shared.HighGroundBuff).CamelCaseToWords(),
                    description: "Unit is on high ground and has +1 vision range and +1 Distance for " +
                                 "ranged attacks.",
                    initialModifications: new List<Modification>
                    {
                        new AttackModification(
                            change: Change.AddMax,
                            amount: 1,
                            attackType: AttackType.Ranged,
                            attribute: AttackAttribute.MaxDistance),
                        new StatModification(
                            change: Change.AddMax,
                            amount: 1,
                            statType: StatType.Vision)
                    },
                    canStack: false,
                    canResetDuration: false,
                    alignment: Alignment.Positive,
                    restoreChangesOnEnd: true),

                new Income(
                    id: BehaviourId.Shared.PassiveIncomeIncome,
                    displayName: nameof(BehaviourId.Shared.PassiveIncomeIncome).CamelCaseToWords(),
                    description: "Provides 3 Scraps and 7 Celestium at the start of each planning phase.",
                    resources: new List<ResourceModification>
                    {
                        new ResourceModification(
                            amount: 3,
                            resource: ResourceId.Scraps),
                        new ResourceModification(
                            amount: 7,
                            resource: ResourceId.Celestium)
                    }),

                new Income(
                    id: BehaviourId.Shared.ScrapsIncomeIncome,
                    displayName: nameof(BehaviourId.Shared.ScrapsIncomeIncome).CamelCaseToWords(),
                    description: "At the start of each planning phase provides 5 Scraps.",
                    resources: new List<ResourceModification>
                    {
                        new ResourceModification(
                            amount: 5,
                            resource: ResourceId.Scraps)
                    }),

                new Income(
                    id: BehaviourId.Shared.CelestiumIncomeIncome,
                    displayName: nameof(BehaviourId.Shared.CelestiumIncomeIncome).CamelCaseToWords(),
                    description: "At the start of each planning phase provides 5 Celestium (-2 for each subsequent " +
                                 "construction, total minimum of 1).",
                    resources: new List<ResourceModification>
                    {
                        new ResourceModification(
                            amount: 5,
                            resource: ResourceId.Celestium)
                    },
                    diminishingReturn: 2),
                
                new Buildable(
                    id: BehaviourId.Shared.StartingEntityBuildable,
                    displayName: nameof(BehaviourId.Shared.StartingEntityBuildable).CamelCaseToWords(),
                    description: "Used for initializing entities. Do not remove.",
                    placementValidators: new List<Validator>
                    {
                        new Validator(conditions: new List<Condition>
                        {
                            new Condition(conditionFlag: ConditionFlag.TargetIsUnoccupied)
                        }),
                        new Validator(conditions: new List<Condition>
                        {
                            new Condition(conditionFlag: ConditionFlag.TargetIsLowGround)
                        }),
                        new Validator(conditions: new List<Condition>
                        {
                            new TileCondition(conditionFlag: ConditionFlag.DoesNotExist, conditionedTile: TileId.Mountains)
                        }),
                    },
                    maximumHelpers: 1),
                
                new Buildable(
                    id: BehaviourId.Shared.UnitInProductionBuildable,
                    displayName: nameof(BehaviourId.Shared.UnitInProductionBuildable).CamelCaseToWords(),
                    description: "This unit should be placed in the allowed placement area.",
                    placementValidators: new List<Validator>
                    {
                        new Validator(conditions: new List<Condition>
                        {
                            new Condition(conditionFlag: ConditionFlag.TargetIsLowGround)
                        }),
                        new Validator(conditions: new List<Condition>
                        {
                            new TileCondition(conditionFlag: ConditionFlag.DoesNotExist, conditionedTile: TileId.Mountains)
                        }),
                    },
                    maximumHelpers: 1),
                
                new Buildable(
                    id: BehaviourId.Shared.Revelators.BuildingStructureBuildable,
                    displayName: nameof(BehaviourId.Shared.Revelators.BuildingStructureBuildable).CamelCaseToWords(),
                    description: "This building can only be placed on the low ground and can be built by multiple " +
                                 "Slaves simultaneously. The placement can include a maximum of 2 marsh tiles.",
                    placementValidators: new List<Validator>
                    {
                        new Validator(conditions: new List<Condition>
                        {
                            new Condition(conditionFlag: ConditionFlag.TargetIsLowGround)
                        }),
                        new Validator(conditions: new List<Condition>
                        {
                            new Condition(conditionFlag: ConditionFlag.TargetIsUnoccupied)
                        }),
                        new Validator(conditions: new List<Condition>
                        {
                            new TileCondition(conditionFlag: ConditionFlag.DoesNotExist, conditionedTile: TileId.Mountains)
                        }),
                        new Validator(conditions: new List<Condition>
                        {
                            new TileCondition(conditionFlag: ConditionFlag.DoesNotExist, conditionedTile: TileId.Marsh, amountOfTilesRequired: 3)
                        }),
                    }),
                
                new Income(
                    id: BehaviourId.Shared.Revelators.PopulationCostIncome,
                    displayName: nameof(BehaviourId.Shared.Revelators.PopulationCostIncome).CamelCaseToWords(),
                    description: "This unit costs 1 population.",
                    resources: new List<ResourceModification>
                    {
                        new ResourceModification(
                            amount: -1, 
                            resource: ResourceId.Population)
                    },
                    instantUpdate: true,
                    alignment: Alignment.Neutral),

                // Decided: population is a balance, not a stock (the sum of its incomes every turn: shacks and the Citadel give, every
                // Revelators unit takes 1). A deficit makes the units take double damage from the next action phase's start for as
                // long as it lasts (this goes once the stockpile is updated with enough population, e.g. at a planning phase's
                // start), so also during planned actions.
                new InterceptDamage(
                    id: BehaviourId.Shared.Revelators.NoPopulationSpaceInterceptDamage,
                    displayName: nameof(BehaviourId.Shared.Revelators.NoPopulationSpaceInterceptDamage).CamelCaseToWords(),
                    description: "This unit receives double damage from all sources, because there's not enough " +
                                 "population space. Will be removed automatically when there is enough population " +
                                 "space again.",
                    endsAt: EndsAt.Death,
                    amountDealtInstead: new Amount(
                        flat: 0,
                        multiplier: 2),
                    alignment: Alignment.Negative,
                    triggers: new List<Trigger>
                    {
                        new Trigger(@event: Event.PlayerResourcesStockpileUpdated, validators: new List<Validator> 
                        {
                            new Validator(conditions: new List<Condition>
                            {
                                new ResourceCondition(
                                    conditionFlag: ConditionFlag.Exists,
                                    conditionedResource: ResourceId.Population,
                                    amountOfResourcesRequired: 0)
                            })
                        }) 
                    }),
                
                new Buildable(
                    id: BehaviourId.Shared.Uee.BuildingStructureBuildable,
                    displayName: nameof(BehaviourId.Shared.Uee.BuildingStructureBuildable).CamelCaseToWords(),
                    description: "This building can only be placed on the low ground tiles with Power. Cannot be " +
                                 "placed on marsh tiles.",
                    placementValidators: new List<Validator>
                    {
                        new Validator(conditions: new List<Condition>
                        {
                            new Condition(conditionFlag: ConditionFlag.TargetIsLowGround)
                        }),
                        new Validator(conditions: new List<Condition>
                        {
                            new Condition(conditionFlag: ConditionFlag.TargetIsUnoccupied)
                        }),
                        new Validator(conditions: new List<Condition>
                        {
                            new TileCondition(conditionFlag: ConditionFlag.DoesNotExist, conditionedTile: TileId.Mountains)
                        }),
                        new Validator(conditions: new List<Condition>
                        {
                            new TileCondition(conditionFlag: ConditionFlag.DoesNotExist, conditionedTile: TileId.Marsh)
                        }),
                        new Validator(conditions: new List<Condition>
                        {
                            new MaskCondition(
                                conditionFlag: ConditionFlag.Exists, 
                                conditionedMask: MaskId.Power)
                        }),
                    }),
                
                new Buff(
                    id: BehaviourId.Shared.Uee.PowerGeneratorBuff,
                    displayName: nameof(BehaviourId.Shared.Uee.PowerGeneratorBuff).CamelCaseToWords(),
                    description: "UEE faction loses when this structure is destroyed.",
                    finalEffects: new List<EffectId>
                    {
                        EffectId.Shared.Uee.PowerGeneratorModifyPlayer
                    }),
                
                new Buff(
                    id: BehaviourId.Shared.Uee.PowerDependencyBuff,
                    displayName: nameof(BehaviourId.Shared.Uee.PowerDependencyBuff).CamelCaseToWords(),
                    description: "If this unit is not connected to Power, all abilities get disabled and it loses 5 " +
                                 "Health at the start of its action or action phase.",
                    endsAt: EndsAt.Death,
                    canStack: false,
                    canResetDuration: false,
                    alignment: Alignment.Neutral,
                    triggers: new List<Trigger>
                    {
                        new Trigger(@event: Event.EntityStartedActionPhase, validators: new List<Validator>
                        {
                            new Validator(conditions: new List<Condition>
                            {
                                new MaskCondition(
                                    conditionFlag: ConditionFlag.DoesNotExist, 
                                    conditionedMask: MaskId.Power)
                            })
                        }), 
                        // OR
                        new Trigger(@event: Event.EntityStartedAction, validators: new List<Validator>
                        {
                            new Validator(conditions: new List<Condition>
                            {
                                new MaskCondition(
                                    conditionFlag: ConditionFlag.DoesNotExist, 
                                    conditionedMask: MaskId.Power)
                            })
                        })
                    },
                    removeOnConditionsMet: true, // this buff will get recreated after PowerDependencyBuffInactive ends
                    conditionalEffects: new List<EffectId>
                    {
                        EffectId.Shared.Uee.PowerDependencyDamage,
                        EffectId.Shared.Uee.PowerDependencyApplyBehaviourDisable,
                        EffectId.Shared.Uee.PowerDependencyApplyBehaviourInactive
                    }),

                new Buff(
                    id: BehaviourId.Shared.Uee.PowerDependencyBuffDisable,
                    displayName: nameof(BehaviourId.Shared.Uee.PowerDependencyBuffDisable).CamelCaseToWords(),
                    description: "All abilities are disabled because Power is not supplied.",
                    modificationFlags: new List<EntityModificationFlag>
                    {
                        EntityModificationFlag.AbilitiesDisabled
                    },
                    endsAt: EndsAt.StartOf.Next.ActionPhase,
                    canStack: false,
                    canResetDuration: true,
                    alignment: Alignment.Negative,
                    triggers: new List<Trigger>
                    {
                        new Trigger(@event: Event.EntityMaskChanged, validators: new List<Validator>
                        {
                            new Validator(conditions: new List<Condition>
                            {
                                new MaskCondition(
                                    conditionFlag: ConditionFlag.Exists, 
                                    conditionedMask: MaskId.Power)
                            })
                        })
                    },
                    removeOnConditionsMet: true,
                    restoreChangesOnEnd: true),
                
                new Buff( // needed so that damage is not applied twice per action phase when there is no power
                    id: BehaviourId.Shared.Uee.PowerDependencyBuffInactive,
                    displayName: nameof(BehaviourId.Shared.Uee.PowerDependencyBuffInactive).CamelCaseToWords(),
                    description: "If this unit is not connected to Power, all abilities get disabled and it loses 5 " +
                                 "Health at the start of its action or action phase.",
                    finalEffects: new List<EffectId>
                    {
                        EffectId.Shared.Uee.PowerDependencyApplyBehaviour
                    },
                    endsAt: EndsAt.StartOf.Next.Planning,
                    canStack: false,
                    canResetDuration: false,
                    alignment: Alignment.Neutral,
                    triggers: new List<Trigger>
                    {
                        new Trigger(@event: Event.EntityMaskChanged, validators: new List<Validator>
                        {
                            new Validator(conditions: new List<Condition>
                            {
                                new MaskCondition(
                                    conditionFlag: ConditionFlag.Exists, 
                                    conditionedMask: MaskId.Power)
                            })
                        })
                    },
                    removeOnConditionsMet: true,
                    conditionalEffects: new List<EffectId>
                    {
                        EffectId.Shared.Uee.PowerDependencyApplyBehaviour
                    }),
                
                new Buff(
                    id: BehaviourId.Shared.Uee.PositiveFaithBuff,
                    displayName: nameof(BehaviourId.Shared.Uee.PositiveFaithBuff).CamelCaseToWords(),
                    description: "This unit has increased Initiative because of the positive Faith.",
                    initialModifications: new List<Modification>
                    {
                        new StatModification(change: Change.AddMax, amount: 1, statType: StatType.Initiative),
                    },
                    endsAt: EndsAt.StartOf.Next.Planning,
                    canStack: true,
                    canResetDuration: true,
                    alignment: Alignment.Positive,
                    restoreChangesOnEnd: true),
                
                #endregion

                #region Structures

                new Income(
                    id: BehaviourId.Citadel.ExecutiveStashIncome,
                    displayName: nameof(BehaviourId.Citadel.ExecutiveStashIncome).CamelCaseToWords(),
                    description: "Provides 4 Population and 4 spaces of storage for Weapons.",
                    resources: new List<ResourceModification>
                    {
                        new ResourceModification(
                            amount: 4,
                            resource: ResourceId.Population),
                        new ResourceModification(
                            amount: 4,
                            resource: ResourceId.WeaponStorage)
                    }),

                new Ascendable(
                    id: BehaviourId.Citadel.AscendableAscendable,
                    displayName: nameof(BehaviourId.Citadel.AscendableAscendable).CamelCaseToWords(),
                    description: "Can be navigated through to go up to high ground.",
                    path: new List<Area>
                    {
                        new Area(
                                start: new Vector2Int(x: 1, y: 1), 
                                size: new Vector2Int(x: 1, y: 1)),
                    },
                    closingEnabled: false),

                new HighGround(
                    id: BehaviourId.Citadel.HighGroundHighGround,
                    displayName: nameof(BehaviourId.Citadel.HighGroundHighGround).CamelCaseToWords(),
                    description: "Provides an area of high ground to other units, who all gain +1 vision range and " +
                                 "+1 Distance for their ranged attacks.",
                    highGroundAreas: new List<Area>
                    {
                        new Area(
                                start: new Vector2Int(x: 0, y: 0), 
                                size: new Vector2Int(x: 2, y: 3)),
                    }),

                new Buff(
                    id: BehaviourId.Obelisk.CelestiumDischargeBuffNegative,
                    displayName: nameof(BehaviourId.Obelisk.CelestiumDischargeBuffNegative).CamelCaseToWords(),
                    description: "This unit has its vision, Melee and Range Armour all reduced by 3 for 3 actions.",
                    initialModifications: new List<Modification>
                    {
                        new StatModification(
                            change: Change.SubtractMax,
                            amount: 3,
                            statType: StatType.Vision),
                        new StatModification(
                            change: Change.SubtractMax,
                            amount: 3,
                            statType: StatType.MeleeArmour),
                        new StatModification(
                            change: Change.SubtractMax,
                            amount: 3,
                            statType: StatType.RangedArmour)
                    },
                    endsAt: EndsAt.EndOf.Second.Action,
                    canStack: false,
                    canResetDuration: true,
                    alignment: Alignment.Negative,
                    restoreChangesOnEnd: true),

                new Income(
                    id: BehaviourId.Shack.AccommodationIncome,
                    displayName: nameof(BehaviourId.Shack.AccommodationIncome).CamelCaseToWords(),
                    description: "Provides 2 Population.",
                    resources: new List<ResourceModification>
                    {
                        new ResourceModification(
                            amount: 2,
                            resource: ResourceId.Population)
                    }),

                new Income(
                    id: BehaviourId.Shack.ExchangeForRangedWeaponIncome,
                    displayName: nameof(BehaviourId.Shack.ExchangeForRangedWeaponIncome).CamelCaseToWords(),
                    description: "The Ranged Weapon arrives at the start of the next planning phase, or " +
                                 "waits until there is a free Weapon space.",
                    resources: new List<ResourceModification>
                    {
                        new ResourceModification(
                            amount: 1,
                            resource: ResourceId.RangedWeapon)
                    },
                    waitForAvailableStorage: true,
                    payouts: 1),

                new Income(
                    id: BehaviourId.Shack.ExchangeForSpecialWeaponIncome,
                    displayName: nameof(BehaviourId.Shack.ExchangeForSpecialWeaponIncome).CamelCaseToWords(),
                    description: "The Special Weapon arrives at the start of the next planning phase, or " +
                                 "waits until there is a free Weapon space.",
                    resources: new List<ResourceModification>
                    {
                        new ResourceModification(
                            amount: 1,
                            resource: ResourceId.SpecialWeapon)
                    },
                    waitForAvailableStorage: true,
                    payouts: 1),

                new Income(
                    id: BehaviourId.Shack.ExchangeForMeleeWeaponsIncome,
                    displayName: nameof(BehaviourId.Shack.ExchangeForMeleeWeaponsIncome).CamelCaseToWords(),
                    description: "The 2 Melee Weapons arrive at the start of the next planning phase, or " +
                                 "wait until there is a free Weapon space.",
                    resources: new List<ResourceModification>
                    {
                        new ResourceModification(
                            amount: 2,
                            resource: ResourceId.MeleeWeapon)
                    },
                    waitForAvailableStorage: true,
                    payouts: 1),

                new Buff(
                    id: BehaviourId.Shack.ExchangingBuff,
                    displayName: nameof(BehaviourId.Shack.ExchangingBuff).CamelCaseToWords(),
                    description: "This Shack is exchanging weapons: no other exchange can be queued until the new " +
                                 "weapons arrive.",
                    modificationFlags: new List<EntityModificationFlag>
                    {
                        EntityModificationFlag.PlanningAbilitiesDisabled
                    },
                    endsAt: EndsAt.Death,
                    canStack: false,
                    canResetDuration: false,
                    alignment: Alignment.Neutral,
                    triggers: new List<Trigger>
                    {
                        new Trigger(@event: Event.EntityBehaviourEnded, validators: new List<Validator>
                        {
                            new Validator(conditions: new List<Condition>
                            {
                                new BehaviourCondition(
                                    conditionFlag: ConditionFlag.DoesNotExist,
                                    conditionedBehaviour: BehaviourId.Shack.ExchangeForRangedWeaponIncome,
                                    behaviourOwner: Location.Self)
                            }),
                            new Validator(conditions: new List<Condition>
                            {
                                new BehaviourCondition(
                                    conditionFlag: ConditionFlag.DoesNotExist,
                                    conditionedBehaviour: BehaviourId.Shack.ExchangeForSpecialWeaponIncome,
                                    behaviourOwner: Location.Self)
                            }),
                            new Validator(conditions: new List<Condition>
                            {
                                new BehaviourCondition(
                                    conditionFlag: ConditionFlag.DoesNotExist,
                                    conditionedBehaviour: BehaviourId.Shack.ExchangeForMeleeWeaponsIncome,
                                    behaviourOwner: Location.Self)
                            })
                        })
                    },
                    removeOnConditionsMet: true),

                new Income(
                    id: BehaviourId.Smith.MeleeWeaponProductionIncome,
                    displayName: nameof(BehaviourId.Smith.MeleeWeaponProductionIncome).CamelCaseToWords(),
                    description: "Every 20 Celestium generates a Melee Weapon and either stores it to an empty " +
                                 "Weapon space or waits until there is a free space available. ",
                    resources: new List<ResourceModification>
                    {
                        new ResourceModification(
                            amount: 1,
                            resource: ResourceId.MeleeWeapon)
                    },
                    cost: new List<Payment>
                    {
                        new Payment(resource: ResourceId.Celestium,
                            amount: 20)
                    },
                    overflowPayment: true,
                    waitForAvailableStorage: true),

                new Income(
                    id: BehaviourId.Fletcher.RangedWeaponProductionIncome,
                    displayName: nameof(BehaviourId.Fletcher.RangedWeaponProductionIncome).CamelCaseToWords(),
                    description: "Every 25 Celestium generates a Ranged Weapon and either stores it to an empty " +
                                 "Weapon space or waits until there is a free space available. ",
                    resources: new List<ResourceModification>
                    {
                        new ResourceModification(
                            amount: 1,
                            resource: ResourceId.RangedWeapon)
                    },
                    cost: new List<Payment>
                    {
                        new Payment(resource: ResourceId.Celestium,
                            amount: 25)
                    },
                    overflowPayment: true,
                    waitForAvailableStorage: true),

                new Income(
                    id: BehaviourId.Alchemy.SpecialWeaponProductionIncome,
                    displayName: nameof(BehaviourId.Alchemy.SpecialWeaponProductionIncome).CamelCaseToWords(),
                    description: "Every 30 Celestium generates a Special Weapon and either stores it to an empty " +
                                 "Weapon space or waits until there is a free space available. ",
                    resources: new List<ResourceModification>
                    {
                        new ResourceModification(
                            amount: 1,
                            resource: ResourceId.SpecialWeapon)
                    },
                    cost: new List<Payment>
                    {
                        new Payment(resource: ResourceId.Celestium,
                            amount: 30)
                    },
                    overflowPayment: true,
                    waitForAvailableStorage: true),

                new Income(
                    id: BehaviourId.Depot.WeaponStorageIncome,
                    displayName: nameof(BehaviourId.Depot.WeaponStorageIncome).CamelCaseToWords(),
                    description: "Provides 4 spaces of storage for Weapons.",
                    resources: new List<ResourceModification>
                    {
                        new ResourceModification(
                            amount: 4,
                            resource: ResourceId.WeaponStorage)
                    },
                    instantUpdate: true),
                
                new Ascendable(
                    id: BehaviourId.Outpost.AscendableAscendable,
                    displayName: nameof(BehaviourId.Outpost.AscendableAscendable).CamelCaseToWords(),
                    description: "Can be navigated through to go up to high ground.",
                    path: new List<Area>
                    {
                        new Area(
                                start: new Vector2Int(x: 0, y: 0), 
                                size: new Vector2Int(x: 1, y: 1)),
                    },
                    closingEnabled: true),

                new HighGround(
                    id: BehaviourId.Outpost.HighGroundHighGround,
                    displayName: nameof(BehaviourId.Outpost.HighGroundHighGround).CamelCaseToWords(),
                    description: "Provides an area of high ground to other units, who all gain +1 vision range and " +
                                 "+1 Distance for their ranged attacks.",
                    highGroundAreas: new List<Area>
                    {
                        new Area(
                                start: new Vector2Int(x: 0, y: 0), 
                                size: new Vector2Int(x: 1, y: 1)),
                    }),
                
                new Buff(
                    id: BehaviourId.Barricade.ProtectiveShieldBuff,
                    displayName: nameof(BehaviourId.Barricade.ProtectiveShieldBuff).CamelCaseToWords(),
                    description: "Range Armour for this unit is increased by 2 because of a nearby Barricade's shield.",
                    initialModifications: new List<Modification>
                    {
                        new StatModification(
                            change: Change.AddMax,
                            amount: 2,
                            statType: StatType.RangedArmour)
                    },
                    endsAt: EndsAt.Death,
                    canStack: false,
                    canResetDuration: false,
                    alignment: Alignment.Positive,
                    removeOnConditionsMet: false,
                    restoreChangesOnEnd: true),
                
                new Buff(
                    id: BehaviourId.Barricade.DecomposeBuff,
                    displayName: nameof(BehaviourId.Barricade.DecomposeBuff).CamelCaseToWords(),
                    description: "This Barricade is decomposing and will receive 15 Pure Damage at the start of " +
                                 "each action phase.",
                    finalEffects: new List<EffectId>
                    {
                        EffectId.Barricade.DecomposeDamage,
                        EffectId.Barricade.DecomposeApplyBehaviour
                    },
                    endsAt: EndsAt.StartOf.Next.ActionPhase,
                    canStack: false,
                    canResetDuration: true,
                    alignment: Alignment.Negative),

                new MaskProvider(
                    id: BehaviourId.BatteryCore.PowerGridMaskProvider,
                    displayName: nameof(BehaviourId.BatteryCore.PowerGridMaskProvider).CamelCaseToWords(),
                    description: "Provides Power in 4 Distance.",
                    maskCreated: MaskId.Power, 
                    maskShape: new Circle(radius: 4, ignoreRadius: 0)),
                
                new Buildable(
                    id: BehaviourId.Collector.BuildingBuildable,
                    displayName: nameof(BehaviourId.Collector.BuildingBuildable).CamelCaseToWords(),
                    description: "This building can only be placed on the low ground Scraps tiles.", 
                    placementValidators: new List<Validator>
                    {
                        new Validator(conditions: new List<Condition>
                        {
                            new Condition(conditionFlag: ConditionFlag.TargetIsLowGround)
                        }),
                        new Validator(conditions: new List<Condition>
                        {
                            new Condition(conditionFlag: ConditionFlag.TargetIsUnoccupied)
                        }),
                        new Validator(conditions: new List<Condition>
                        {
                            new TileCondition(conditionFlag: ConditionFlag.DoesNotExist, conditionedTile: TileId.Mountains)
                        }),
                        new Validator(conditions: new List<Condition>
                        {
                            new TileCondition(
                                conditionFlag: ConditionFlag.Exists,
                                conditionedTile: TileId.Scraps,
                                amountOfTilesRequired: 2)
                        })
                    }),

                new Buildable(
                    id: BehaviourId.Extractor.BuildingBuildable,
                    displayName: nameof(BehaviourId.Extractor.BuildingBuildable).CamelCaseToWords(),
                    description: "This building can only be placed on the low ground Celestium tiles.",
                    placementValidators: new List<Validator>
                    {
                        new Validator(conditions: new List<Condition>
                        {
                            new Condition(conditionFlag: ConditionFlag.TargetIsLowGround)
                        }),
                        new Validator(conditions: new List<Condition>
                        {
                            new Condition(conditionFlag: ConditionFlag.TargetIsUnoccupied)
                        }),
                        new Validator(conditions: new List<Condition>
                        {
                            new TileCondition(conditionFlag: ConditionFlag.DoesNotExist, conditionedTile: TileId.Mountains)
                        }),
                        new Validator(conditions: new List<Condition>
                        {
                            new TileCondition(
                                conditionFlag: ConditionFlag.Exists,
                                conditionedTile: TileId.Celestium,
                                amountOfTilesRequired: 2)
                        })
                    }),

                new Buildable(
                    id: BehaviourId.Wall.BuildingBuildable,
                    displayName: nameof(BehaviourId.Wall.BuildingBuildable).CamelCaseToWords(),
                    description: "This building can only be placed on the low ground tiles with Power.",
                    placementValidators: new List<Validator>
                    {
                        new Validator(conditions: new List<Condition>
                        {
                            new Condition(conditionFlag: ConditionFlag.TargetIsLowGround)
                        }),
                        new Validator(conditions: new List<Condition>
                        {
                            new Condition(conditionFlag: ConditionFlag.TargetIsUnoccupied)
                        }),
                        new Validator(conditions: new List<Condition>
                        {
                            new TileCondition(conditionFlag: ConditionFlag.DoesNotExist, conditionedTile: TileId.Mountains)
                        }),
                        new Validator(conditions: new List<Condition>
                        {
                            new MaskCondition(
                                conditionFlag: ConditionFlag.Exists, 
                                conditionedMask: MaskId.Power)
                        }),
                    },
                    canBeDragged: true),
                
                new Buff(
                    id: BehaviourId.BatteryCore.FusionCoreUpgradeBuff,
                    displayName: nameof(BehaviourId.BatteryCore.FusionCoreUpgradeBuff).CamelCaseToWords(),
                    description: "",
                    initialEffects: new List<EffectId>
                    {
                        EffectId.BatteryCore.FusionCoreUpgradeCreateEntity,
                        EffectId.BatteryCore.FusionCoreUpgradeModifyResearch
                    },
                    finalEffects: new List<EffectId>
                    {
                        EffectId.BatteryCore.FusionCoreUpgradeDestroy
                    },
                    endsAt: EndsAt.Instant),
                
                new MaskProvider(
                    id: BehaviourId.FusionCore.PowerGridMaskProvider,
                    displayName: nameof(BehaviourId.FusionCore.PowerGridMaskProvider).CamelCaseToWords(),
                    description: "Provides Power in 6 Distance.",
                    maskCreated: MaskId.Power, 
                    maskShape: new Circle(radius: 6, ignoreRadius: 0)),
                
                new Buff(
                    id: BehaviourId.FusionCore.CelestiumCoreUpgradeBuff,
                    displayName: nameof(BehaviourId.FusionCore.CelestiumCoreUpgradeBuff).CamelCaseToWords(),
                    description: "",
                    initialEffects: new List<EffectId>
                    {
                        EffectId.FusionCore.CelestiumCoreUpgradeCreateEntity,
                        EffectId.FusionCore.CelestiumCoreUpgradeModifyResearch
                    },
                    finalEffects: new List<EffectId>
                    {
                        EffectId.FusionCore.CelestiumCoreUpgradeDestroy
                    },
                    endsAt: EndsAt.Instant),
                
                new MaskProvider(
                    id: BehaviourId.CelestiumCore.PowerGridMaskProvider,
                    displayName: nameof(BehaviourId.CelestiumCore.PowerGridMaskProvider).CamelCaseToWords(),
                    description: "Provides Power in 8 Distance.",
                    maskCreated: MaskId.Power, 
                    maskShape: new Circle(radius: 8, ignoreRadius: 0)),
                
                new Buff(
                    id: BehaviourId.Collector.DirectTransitSystemInactiveBuff,
                    displayName: nameof(BehaviourId.Collector.DirectTransitSystemInactiveBuff).CamelCaseToWords(),
                    description: "Will provide +2 Scraps at the start of each planning phase when connected to Power.",
                    endsAt: EndsAt.Death,
                    canStack: false,
                    canResetDuration: false,
                    alignment: Alignment.Neutral,
                    triggers: new List<Trigger>
                    {
                        new Trigger(@event: Event.EntityStartedActionPhase, validators: new List<Validator>
                        {
                            new Validator(conditions: new List<Condition>
                            {
                                new MaskCondition(
                                    conditionFlag: ConditionFlag.Exists, 
                                    conditionedMask: MaskId.Power)
                            })
                        }), 
                    },
                    removeOnConditionsMet: true,
                    conditionalEffects: new List<EffectId>
                    {
                        EffectId.Collector.DirectTransitSystemApplyBehaviourActive
                    },
                    restoreChangesOnEnd: false),
                
                new Income(
                    id: BehaviourId.Collector.DirectTransitSystemActiveIncome,
                    displayName: nameof(BehaviourId.Collector.DirectTransitSystemActiveIncome).CamelCaseToWords(),
                    description: "Provides +2 Scraps at the start of each planning phase because it's connected to " +
                                 "Power.",
                    resources: new List<ResourceModification>
                    {
                        new ResourceModification(
                            amount: 2,
                            resource: ResourceId.Scraps),
                    },
                    triggers: new List<Trigger>
                    {
                        new Trigger(@event: Event.EntityStartedActionPhase, validators: new List<Validator>
                        {
                            new Validator(conditions: new List<Condition>
                            {
                                new MaskCondition(
                                    conditionFlag: ConditionFlag.DoesNotExist, 
                                    conditionedMask: MaskId.Power)
                            })
                        }), 
                    },
                    removeOnConditionsMet: true,
                    conditionalEffects: new List<EffectId>
                    {
                        EffectId.Collector.DirectTransitSystemApplyBehaviourInactive
                    }),
                
                new Buff(
                    id: BehaviourId.Extractor.ReinforcedInfrastructureInactiveBuff,
                    displayName: nameof(BehaviourId.Extractor.ReinforcedInfrastructureInactiveBuff).CamelCaseToWords(),
                    description: "Will gain additional 3 Melee Armour if connected to Power.",
                    endsAt: EndsAt.Death,
                    canStack: false,
                    canResetDuration: false,
                    alignment: Alignment.Neutral,
                    triggers: new List<Trigger>
                    {
                        new Trigger(@event: Event.EntityStartedActionPhase, validators: new List<Validator>
                        {
                            new Validator(conditions: new List<Condition>
                            {
                                new MaskCondition(
                                    conditionFlag: ConditionFlag.Exists, 
                                    conditionedMask: MaskId.Power)
                            })
                        }), 
                    },
                    removeOnConditionsMet: true,
                    conditionalEffects: new List<EffectId>
                    {
                        EffectId.Extractor.ReinforcedInfrastructureApplyBehaviourActive
                    },
                    restoreChangesOnEnd: false),
                
                new Buff(
                    id: BehaviourId.Extractor.ReinforcedInfrastructureActiveBuff,
                    displayName: nameof(BehaviourId.Extractor.ReinforcedInfrastructureActiveBuff).CamelCaseToWords(),
                    description: "Gains additional 3 Melee Armour because it's connected to Power.",
                    initialModifications: new List<Modification>
                    {
                        new StatModification(
                            change: Change.AddMax,
                            amount: 3,
                            statType: StatType.MeleeArmour)
                    },
                    endsAt: EndsAt.Death,
                    canStack: false,
                    canResetDuration: false,
                    alignment: Alignment.Positive,
                    triggers: new List<Trigger>
                    {
                        new Trigger(@event: Event.EntityStartedActionPhase, validators: new List<Validator>
                        {
                            new Validator(conditions: new List<Condition>
                            {
                                new MaskCondition(
                                    conditionFlag: ConditionFlag.DoesNotExist, 
                                    conditionedMask: MaskId.Power)
                            })
                        }), 
                    },
                    removeOnConditionsMet: true,
                    conditionalEffects: new List<EffectId>
                    {
                        EffectId.Extractor.ReinforcedInfrastructureApplyBehaviourInactive
                    },
                    restoreChangesOnEnd: true),
                
                new MaskProvider(
                    id: BehaviourId.PowerPole.PowerGridMaskProvider,
                    displayName: nameof(BehaviourId.PowerPole.PowerGridMaskProvider).CamelCaseToWords(),
                    description: "Provides Power in 4 Distance.",
                    maskCreated: MaskId.Power, 
                    maskShape: new Circle(radius: 4, ignoreRadius: 0)),
                
                new Buff(
                    id: BehaviourId.PowerPole.ExcessDistributionBuff,
                    displayName: nameof(BehaviourId.PowerPole.ExcessDistributionBuff).CamelCaseToWords(),
                    description: "",
                    initialModifications: new List<Modification>
                    {
                        new StatModification(
                            change: Change.AddCurrent, 
                            amount: 1, 
                            statType: StatType.Shields)
                    },
                    endsAt: EndsAt.Instant,
                    canStack: false,
                    canResetDuration: false,
                    restoreChangesOnEnd: false),
                
                new MaskProvider(
                    id: BehaviourId.PowerPole.PowerGridImprovedMaskProvider,
                    displayName: nameof(BehaviourId.PowerPole.PowerGridImprovedMaskProvider).CamelCaseToWords(),
                    description: "Provides Power in 6 Distance.",
                    maskCreated: MaskId.Power, 
                    maskShape: new Circle(radius: 6, ignoreRadius: 0)),
                
                new Buff(
                    id: BehaviourId.Temple.KeepingTheFaithBuff,
                    displayName: nameof(BehaviourId.Temple.KeepingTheFaithBuff).CamelCaseToWords(),
                    description: "This unit has +2 Movement because of a nearby Temple.",
                    initialModifications: new List<Modification>
                    {
                        new StatModification(change: Change.AddMax, amount: 2, statType: StatType.Movement)
                    },
                    endsAt: EndsAt.EndOf.This.ActionPhase,
                    canStack: false,
                    canResetDuration: true,
                    alignment: Alignment.Positive,
                    removeOnConditionsMet: true),
                
                new Income(
                    id: BehaviourId.Temple.KeepingTheFaithIncome,
                    displayName: nameof(BehaviourId.Temple.KeepingTheFaithIncome).CamelCaseToWords(),
                    description: "Provides 1 Faith. Each point of Faith increases the Initiative of all of this " +
                                 "player units.",
                    resources: new List<ResourceModification>
                    {
                        new ResourceModification(amount: 1, resource: ResourceId.Faith)
                    }),
                
                new HighGround(
                    id: BehaviourId.Wall.HighGroundHighGround,
                    displayName: nameof(BehaviourId.Wall.HighGroundHighGround).CamelCaseToWords(),
                    description: "Provides an area of high ground to other units, who all gain +1 vision range and " +
                                 "+1 Distance for their ranged attacks.",
                    highGroundAreas: new List<Area>
                    {
                        new Area(
                                start: new Vector2Int(x: 0, y: 0), 
                                size: new Vector2Int(x: 1, y: 1)),
                    }),
                
                new Ascendable(
                    id: BehaviourId.Stairs.AscendableAscendable,
                    displayName: nameof(BehaviourId.Stairs.AscendableAscendable).CamelCaseToWords(),
                    description: "Can be navigated through to go up to high ground.",
                    path: new List<Area>
                    {
                        new Area(
                                start: new Vector2Int(x: 0, y: 0), 
                                size: new Vector2Int(x: 1, y: 1)), 
                        new Area(
                                start: new Vector2Int(x: 1, y: 0), 
                                size: new Vector2Int(x: 1, y: 1)),
                    },
                    closingEnabled: false),
                
                new HighGround(
                    id: BehaviourId.Gate.HighGroundHighGround,
                    displayName: nameof(BehaviourId.Gate.HighGroundHighGround).CamelCaseToWords(),
                    description: "Provides an area of high ground to other units, who all gain +1 vision range and " +
                                 "+1 Distance for their ranged attacks.",
                    highGroundAreas: new List<Area>
                    {
                        new Area(
                                start: new Vector2Int(x: 0, y: 0), 
                                size: new Vector2Int(x: 1, y: 4)),
                    }),
                
                new Ascendable(
                    id: BehaviourId.Gate.AscendableAscendable,
                    displayName: nameof(BehaviourId.Gate.AscendableAscendable).CamelCaseToWords(),
                    description: "Can be navigated through to go up to high ground.",
                    path: new List<Area>
                    {
                        new Area(
                                start: new Vector2Int(x: 0, y: 1), 
                                size: new Vector2Int(x: 1, y: 2)),
                    },
                    closingEnabled: true),
                
                new MovementBlock(
                    id: BehaviourId.Gate.EntranceMovementBlock,
                    displayName: nameof(BehaviourId.Gate.EntranceMovementBlock).CamelCaseToWords(),
                    description: "Allows movement through for friendly units and blocks it for enemy units.",
                    blockedAreas: new List<Area>
                    {
                        new Area(start: new Vector2Int(x: 0, y: 1),
                            size: new Vector2Int(x: 1, y: 2)),
                    },
                    filters: new List<IFilterItem>
                    {
                        new SpecificFlag(value: FilterFlag.Enemy),
                        new SpecificFlag(value: FilterFlag.Unit)
                    }),
                
                new HighGround(
                    id: BehaviourId.Watchtower.VantagePointHighGround,
                    displayName: nameof(BehaviourId.Watchtower.VantagePointHighGround).CamelCaseToWords(),
                    description: "Provides an area of high ground to other units, who all gain +2 vision range, " +
                                 "+1 Distance and +1 Range Damage for their ranged attacks.",
                    highGroundAreas: new List<Area>
                    {
                        new Area(size: new Vector2Int(x: 1, y: 1))
                    },
                    onCollisionSearchEffects: new List<EffectId>
                    {
                        EffectId.Watchtower.VantagePointSearch
                    }),
                
                new Buff(
                    id: BehaviourId.Watchtower.VantagePointBuff,
                    displayName: nameof(BehaviourId.Watchtower.VantagePointBuff).CamelCaseToWords(),
                    description: "Unit is on a Watchtower and has +2 vision range, +1 Distance and +1 Range " +
                                 "Damage for ranged attacks.",
                    initialModifications: new List<Modification>
                    {
                        new AttackModification(
                            change: Change.AddMax,
                            amount: 1,
                            attackType: AttackType.Ranged,
                            attribute: AttackAttribute.MaxAmount),
                        new AttackModification(
                            change: Change.AddMax,
                            amount: 1,
                            attackType: AttackType.Ranged,
                            attribute: AttackAttribute.MaxDistance),
                        new StatModification(
                            change: Change.AddMax,
                            amount: 2,
                            statType: StatType.Vision)
                    },
                    canStack: false,
                    canResetDuration: false,
                    alignment: Alignment.Positive,
                    restoreChangesOnEnd: true),
                
                new HighGround(
                    id: BehaviourId.Bastion.BattlementHighGround,
                    displayName: nameof(BehaviourId.Bastion.BattlementHighGround).CamelCaseToWords(),
                    description: "Provides an area of high ground to other units, who all gain +1 Range Armour, " +
                                 "+1 vision range and +1 Distance for their ranged attacks.",
                    highGroundAreas: new List<Area>
                    {
                        new Area(size: new Vector2Int(x: 2, y: 2))
                    },
                    onCollisionSearchEffects: new List<EffectId>
                    {
                        EffectId.Bastion.BattlementSearch
                    }),
                
                new Buff(
                    id: BehaviourId.Bastion.BattlementBuff,
                    displayName: nameof(BehaviourId.Bastion.BattlementBuff).CamelCaseToWords(),
                    description: "Unit is on a Bastion and has +1 Range Armour in addition to the default high " +
                                 "ground bonus: +1 vision range and +1 Distance for the ranged attacks.",
                    initialModifications: new List<Modification>
                    {
                        new StatModification(
                            change: Change.AddMax,
                            amount: 1,
                            statType: StatType.RangedArmour),
                        new AttackModification(
                            change: Change.AddMax,
                            amount: 1,
                            attackType: AttackType.Ranged,
                            attribute: AttackAttribute.MaxAmount),
                        new StatModification(
                            change: Change.AddMax,
                            amount: 1,
                            statType: StatType.Vision)
                    },
                    canStack: false,
                    canResetDuration: false,
                    alignment: Alignment.Positive,
                    restoreChangesOnEnd: true),

                #endregion

                #region Units

                new Buff(
                    id: BehaviourId.Leader.AllForOneBuff,
                    displayName: nameof(BehaviourId.Leader.AllForOneBuff).CamelCaseToWords(),
                    description: "Revelators faction loses when this unit dies.",
                    finalEffects: new List<EffectId>
                    {
                        EffectId.Leader.AllForOneModifyPlayer
                    }),

                new Buff(
                    id: BehaviourId.Leader.MenacingPresenceBuff,
                    displayName: nameof(BehaviourId.Leader.MenacingPresenceBuff).CamelCaseToWords(),
                    description: "Melee and Range Damage for this unit is reduced by 2 because of a nearby Leader.",
                    initialModifications: new List<Modification>
                    {
                        new AttackModification(
                            change: Change.SubtractMax,
                            amount: 2,
                            attackType: AttackType.Melee,
                            attribute: AttackAttribute.MaxAmount),
                        new AttackModification(
                            change: Change.SubtractMax,
                            amount: 2,
                            attackType: AttackType.Ranged,
                            attribute: AttackAttribute.MaxAmount)
                    },
                    endsAt: EndsAt.EndOf.Next.Action,
                    canStack: false,
                    canResetDuration: true,
                    alignment: Alignment.Negative,
                    removeOnConditionsMet: false,
                    restoreChangesOnEnd: true),

                new Buff(
                    id: BehaviourId.Leader.OneForAllObeliskBuff,
                    displayName: nameof(BehaviourId.Leader.OneForAllObeliskBuff).CamelCaseToWords(),
                    description: "Leader recently has sapped this Obelisk for health.",
                    initialEffects: new List<EffectId>
                    {
                        EffectId.Leader.OneForAllSearch
                    },
                    endsAt: EndsAt.StartOf.Tenth.Planning,
                    canStack: false,
                    canResetDuration: false,
                    alignment: Alignment.Negative),

                new Buildable(
                    id: BehaviourId.Hut.BuildingBuildable,
                    displayName: nameof(BehaviourId.Hut.BuildingBuildable).CamelCaseToWords(),
                    description: "This building can only be placed on the low ground Scraps tiles, and can be built " +
                                 "by multiple Slaves simultaneously.",
                    placementValidators: new List<Validator>
                    {
                        new Validator(conditions: new List<Condition>
                        {
                            new Condition(conditionFlag: ConditionFlag.TargetIsLowGround)
                        }),
                        new Validator(conditions: new List<Condition>
                        {
                            new Condition(conditionFlag: ConditionFlag.TargetIsUnoccupied)
                        }),
                        new Validator(conditions: new List<Condition>
                        {
                            new TileCondition(conditionFlag: ConditionFlag.DoesNotExist, conditionedTile: TileId.Mountains)
                        }),
                        new Validator(conditions: new List<Condition>
                        {
                            new TileCondition(
                                conditionFlag: ConditionFlag.Exists,
                                conditionedTile: TileId.Scraps,
                                amountOfTilesRequired: 2)
                        })
                    }),

                new Buildable(
                    id: BehaviourId.Obelisk.BuildingBuildable,
                    displayName: nameof(BehaviourId.Obelisk.BuildingBuildable).CamelCaseToWords(),
                    description: "This building can only be placed on the low ground Celestium tiles, and can be " +
                                 "built by multiple Slaves simultaneously.",
                    placementValidators: new List<Validator>
                    {
                        new Validator(conditions: new List<Condition>
                        {
                            new Condition(conditionFlag: ConditionFlag.TargetIsLowGround)
                        }),
                        new Validator(conditions: new List<Condition>
                        {
                            new Condition(conditionFlag: ConditionFlag.TargetIsUnoccupied)
                        }),
                        new Validator(conditions: new List<Condition>
                        {
                            new TileCondition(conditionFlag: ConditionFlag.DoesNotExist, conditionedTile: TileId.Mountains)
                        }),
                        new Validator(conditions: new List<Condition>
                        {
                            new TileCondition(
                                conditionFlag: ConditionFlag.Exists,
                                conditionedTile: TileId.Celestium,
                                amountOfTilesRequired: 2)
                        })
                    }),

                new Buff(
                    id: BehaviourId.Slave.RepairStructureBuff,
                    displayName: nameof(BehaviourId.Slave.RepairStructureBuff).CamelCaseToWords(),
                    description: "This structure will be repaired by +1 Health at the start of the planning phase.",
                    finalModifications: new List<Modification>
                    {
                        new StatModification(
                            change: Change.AddCurrent,
                            amount: 1,
                            statType: StatType.Health)
                    },
                    endsAt: EndsAt.StartOf.Next.Planning,
                    canStack: true,
                    canResetDuration: false,
                    alignment: Alignment.Positive,
                    triggers: new List<Trigger>
                    {
                        new Trigger(@event: Event.OriginIsInterrupted),
                        new Trigger(@event: Event.OriginIsDestroyed)
                    },
                    removeOnConditionsMet: true),

                new Buff(
                    id: BehaviourId.Slave.ManualLabourBuff,
                    displayName: nameof(BehaviourId.Slave.ManualLabourBuff).CamelCaseToWords(),
                    description: "Slave is working on this Hut to provide +2 Scraps.",
                    finalEffects: new List<EffectId>
                    {
                        EffectId.Slave.ManualLabourModifyPlayer
                    },
                    endsAt: EndsAt.EndOf.This.ActionPhase,
                    canStack: false,
                    canResetDuration: false,
                    alignment: Alignment.Positive,
                    triggers: new List<Trigger>
                    {
                        new Trigger(@event: Event.OriginIsDestroyed)
                    },
                    removeOnConditionsMet: true),

                new ExtraAttack(
                    id: BehaviourId.Quickdraw.DoubleshotExtraAttack,
                    displayName: nameof(BehaviourId.Quickdraw.DoubleshotExtraAttack).CamelCaseToWords(),
                    description: "Ranged attacks twice.",
                    attackTypes: new List<AttackType>
                    {
                        AttackType.Ranged
                    }),

                new Buff(
                    id: BehaviourId.Quickdraw.CrippleBuff,
                    displayName: nameof(BehaviourId.Quickdraw.CrippleBuff).CamelCaseToWords(),
                    description:
                    "This unit has only 60% of their maximum Movement (rounded down) and cannot receive healing " +
                    "from any sources until the end of its action.",
                    modificationFlags: new List<EntityModificationFlag>
                    {
                        EntityModificationFlag.CannotBeHealed
                    },
                    initialModifications: new List<Modification>
                    {
                        new StatModification(
                            change: Change.MultiplyMax,
                            amount: 0.6f,
                            statType: StatType.Movement)
                    },
                    endsAt: EndsAt.EndOf.This.Action,
                    canStack: false,
                    canResetDuration: true,
                    alignment: Alignment.Negative,
                    restoreChangesOnEnd: true),

                new Buff(
                    id: BehaviourId.Gorger.FanaticDetonationBuff,
                    displayName: nameof(BehaviourId.Gorger.FanaticDetonationBuff).CamelCaseToWords(),
                    description:
                    "Upon getting killed or executing a melee attack Gorger explodes dealing its Melee Damage " +
                    "to all friendly and enemy units in 1 Distance.",
                    finalEffects: new List<EffectId>
                    {
                        EffectId.Gorger.FanaticDetonationSearch
                    }),
                
                new Buff(
                    id: BehaviourId.Gorger.DiseaseBuff,
                    displayName: nameof(BehaviourId.Gorger.DiseaseBuff).CamelCaseToWords(),
                    description:
                    "This unit is infected by disease which halves the initiative and deals 1 Pure Damage at the " +
                    "end of next action phase. The disease is spread to all adjacent non-mechanical units without " +
                    "a disease at the start of the planning phase.",
                    initialModifications: new List<Modification>
                    {
                        new StatModification(
                            change: Change.MultiplyMax, 
                            amount: 0.5f,
                            statType: StatType.Initiative)
                    },
                    finalEffects: new List<EffectId>
                    {
                        EffectId.Gorger.DiseaseDamage
                    },
                    endsAt: EndsAt.EndOf.Next.ActionPhase,
                    canStack: false,
                    canResetDuration: false,
                    alignment: Alignment.Negative,
                    triggers: new List<Trigger>
                    {
                        new Trigger(@event: Event.EntityStartedPlanningPhase)
                    },
                    removeOnConditionsMet: false,
                    conditionalEffects: new List<EffectId>
                    {
                        EffectId.Gorger.DiseaseSearch
                    },
                    restoreChangesOnEnd: true),

                new Buff(
                    id: BehaviourId.Camou.SilentAssassinBuff,
                    displayName: nameof(BehaviourId.Camou.SilentAssassinBuff).CamelCaseToWords(),
                    description: "This unit is silenced (use of any abilities is disabled).",
                    modificationFlags: new List<EntityModificationFlag>
                    {
                        EntityModificationFlag.AbilitiesDisabled
                    },
                    endsAt: EndsAt.EndOf.Second.Action,
                    canStack: false,
                    canResetDuration: true,
                    alignment: Alignment.Negative,
                    restoreChangesOnEnd: true),

                new Wait(
                    id: BehaviourId.Camou.InfiltrationWait,
                    displayName: nameof(BehaviourId.Camou.InfiltrationWait).CamelCaseToWords(),
                    description:
                    "Camou will complete climbing on an adjacent high ground space at the end of this action phase.",
                    endsAt: EndsAt.EndOf.This.ActionPhase),

                new Buff(
                    id: BehaviourId.Camou.InfiltrationBuff,
                    displayName: nameof(BehaviourId.Camou.InfiltrationBuff).CamelCaseToWords(),
                    description: "Camou can move down from high ground at the additional cost of 1 Movement.",
                    modificationFlags: null,
                    initialModifications: new List<Modification>
                    {
                        new ClimbingModification(upCost: null, downCost: 1)
                    },
                    initialEffects: null,
                    finalModifications: null,
                    finalEffects: null,
                    endsAt: EndsAt.Death,
                    canStack: false,
                    canResetDuration: false,
                    alignment: Alignment.Positive),

                new Wait(
                    id: BehaviourId.Shaman.WondrousGooFeatureWait,
                    displayName: nameof(BehaviourId.Shaman.WondrousGooFeatureWait).CamelCaseToWords(),
                    description: "Effect area will expand at the end of this action phase.",
                    endsAt: EndsAt.EndOf.This.ActionPhase,
                    nextBehaviour: BehaviourId.Shaman.WondrousGooFeatureBuff),

                new Buff(
                    id: BehaviourId.Shaman.WondrousGooFeatureBuff,
                    displayName: nameof(BehaviourId.Shaman.WondrousGooFeatureBuff).CamelCaseToWords(),
                    description: "Effect area will disappear at the end of this action phase.",
                    modificationFlags: null,
                    initialModifications: new List<Modification>
                    {
                        new SizeModification(
                            change: Change.SetMax,
                            amount: 3)
                    },
                    initialEffects: null,
                    finalModifications: null,
                    finalEffects: new List<EffectId>
                    {
                        EffectId.Shaman.WondrousGooDestroy
                    },
                    endsAt: EndsAt.EndOf.This.ActionPhase),

                new Buff(
                    id: BehaviourId.Shaman.WondrousGooBuff,
                    displayName: nameof(BehaviourId.Shaman.WondrousGooBuff).CamelCaseToWords(),
                    description: "Unit has its Vision and attack Distance reduced by 4 (up to a minimum) " +
                                 "until the end of its next action and receives 3 Pure Damage at the start of it.",
                    modificationFlags: null,
                    initialModifications: new List<Modification>
                    {
                        new StatModification(
                            change: Change.SubtractMax,
                            amount: 4,
                            statType: StatType.Vision),
                        new AttackModification(
                            change: Change.SubtractMax,
                            amount: 4,
                            attackType: AttackType.Melee,
                            attribute: AttackAttribute.MaxDistance),
                        new AttackModification(
                            change: Change.SubtractMax,
                            amount: 4,
                            attackType: AttackType.Ranged,
                            attribute: AttackAttribute.MaxDistance)
                    },
                    initialEffects: null,
                    finalModifications: null,
                    finalEffects: null,
                    endsAt: EndsAt.EndOf.This.Action,
                    canStack: false,
                    canResetDuration: false,
                    alignment: Alignment.Negative,
                    triggers: new List<Trigger>
                    {
                        new Trigger(@event: Event.EntityStartedAction)
                    },
                    removeOnConditionsMet: false,
                    conditionalEffects: new List<EffectId>
                    {
                        EffectId.Shaman.WondrousGooDamage
                    },
                    restoreChangesOnEnd: true),

                new Tether(
                    id: BehaviourId.Pyre.CargoTether,
                    displayName: nameof(BehaviourId.Pyre.CargoTether).CamelCaseToWords(),
                    description: "The cargo follows Pyre.",
                    source: Location.Origin,
                    extendsSelection: true,
                    sharedDamage: true,
                    maximumLeashRange: 1,
                    calculatedForSourcePathfinding: true,
                    sharesAreaOfEffect: AreaOfEffectSharing.WhenMissed),

                new Buff(
                    id: BehaviourId.Pyre.CargoWallOfFlamesBuff,
                    displayName: nameof(BehaviourId.Pyre.CargoWallOfFlamesBuff).CamelCaseToWords(),
                    description:
                    "The cargo leaves a path of flames when moved, which stay until the start of the next " +
                    "Pyre's action or until Pyre's death. Any unit, Pyre included, which moves onto or over the " +
                    "flames or starts its action on them receives 5 Melee Damage.",
                    canStack: false,
                    canResetDuration: false,
                    triggers: new List<Trigger>
                    {
                        new Trigger(@event: Event.EntityLeftTile)
                    },
                    removeOnConditionsMet: false,
                    conditionalEffects: new List<EffectId>
                    {
                        EffectId.Pyre.WallOfFlamesCreateEntity
                    }),

                new Buff(
                    id: BehaviourId.Pyre.CargoDestroyBuff,
                    displayName: nameof(BehaviourId.Pyre.CargoDestroyBuff).CamelCaseToWords(),
                    description: "The cargo is destroyed together with Pyre.",
                    endsAt: EndsAt.Death,
                    canStack: false,
                    canResetDuration: false,
                    alignment: Alignment.Neutral,
                    triggers: new List<Trigger>
                    {
                        new Trigger(@event: Event.SourceIsDestroyed)
                    },
                    conditionalEffects: new List<EffectId>
                    {
                        EffectId.Pyre.CargoDestroy
                    }),

                new Buff(
                    id: BehaviourId.Pyre.WallOfFlamesBuff,
                    displayName: nameof(BehaviourId.Pyre.WallOfFlamesBuff).CamelCaseToWords(),
                    description: "Burns until the start of the next Pyre's action or until Pyre's death.",
                    finalEffects: new List<EffectId>
                    {
                        EffectId.Pyre.WallOfFlamesDestroy
                    },
                    endsAt: EndsAt.StartOf.Next.Action,
                    canStack: false,
                    canResetDuration: false,
                    alignment: Alignment.Negative,
                    triggers: new List<Trigger>
                    {
                        new Trigger(@event: Event.OriginIsDestroyed)
                    },
                    removeOnConditionsMet: true,
                    conditionalEffects: new List<EffectId>
                    {
                        EffectId.Pyre.WallOfFlamesDestroy
                    }),

                new Buff(
                    id: BehaviourId.Pyre.PhantomMenaceBuff,
                    displayName: nameof(BehaviourId.Pyre.PhantomMenaceBuff).CamelCaseToWords(),
                    description: "Pyre can move through enemy units (but not buildings).",
                    modificationFlags: new List<EntityModificationFlag>
                    {
                        EntityModificationFlag.MovesThroughEnemyUnits
                    }),

                new Buff(
                    id: BehaviourId.Roach.DegradingCarapaceBuff,
                    displayName: nameof(BehaviourId.Roach.DegradingCarapaceBuff).CamelCaseToWords(),
                    description: "Increases periodic damage by 1 at the end of each action.",
                    modificationFlags: null,
                    initialModifications: null,
                    initialEffects: null,
                    finalModifications: null,
                    finalEffects: new List<EffectId>
                    {
                        EffectId.Roach.DegradingCarapacePeriodicApplyBehaviour,
                        EffectId.Roach.DegradingCarapaceApplyBehaviour
                    },
                    endsAt: EndsAt.EndOf.This.Action,
                    canStack: true,
                    canResetDuration: false,
                    alignment: Alignment.Negative),

                new Buff(
                    id: BehaviourId.Roach.DegradingCarapacePeriodicDamageBuff,
                    displayName: nameof(BehaviourId.Roach.DegradingCarapacePeriodicDamageBuff).CamelCaseToWords(),
                    description: "This unit will continue to receive 1 damage at the end of each of its actions.",
                    modificationFlags: null,
                    initialModifications: null,
                    initialEffects: new List<EffectId>
                    {
                        EffectId.Roach.DegradingCarapaceSelfDamage
                    },
                    finalModifications: null,
                    finalEffects: new List<EffectId>
                    {
                        EffectId.Roach.DegradingCarapacePeriodicApplyBehaviour
                    },
                    endsAt: EndsAt.EndOf.This.Action,
                    canStack: true,
                    canResetDuration: false,
                    alignment: Alignment.Negative),

                new Tether(
                    id: BehaviourId.Parasite.ParalysingGraspTether,
                    displayName: nameof(BehaviourId.Parasite.ParalysingGraspTether).CamelCaseToWords(),
                    description:
                    "This unit is possessed by Parasite. On Parasite's turn, it moves both units using the movement " +
                    "speed that the possessed unit has. Any damage either of them receives is also done to the other; " +
                    "an area hitting both hurts each only once.",
                    source: Location.Inherited,
                    extendsSelection: false,
                    sharedDamage: true,
                    maximumLeashRange: 0,
                    calculatedForSourcePathfinding: true,
                    joining: Location.Source,
                    sharesAreaOfEffect: AreaOfEffectSharing.WhenMissed),

                new Buff(
                    id: BehaviourId.Parasite.ParalysingGraspBuff,
                    displayName: nameof(BehaviourId.Parasite.ParalysingGraspBuff).CamelCaseToWords(),
                    description:
                    "This unit is possessed by Parasite: it cannot move or use abilities. On its turn, it must attack " +
                    "(melee or ranged) a unit in range, friendly or enemy, otherwise its turn is skipped.",
                    modificationFlags: new List<EntityModificationFlag>
                    {
                        EntityModificationFlag.CanAttackAnyTeam,
                        EntityModificationFlag.MovementDisabled,
                        EntityModificationFlag.PlanningAbilitiesDisabled,
                        EntityModificationFlag.MustExecuteAttack,
                        EntityModificationFlag.BlocksEveryone
                    },
                    initialModifications: null,
                    initialEffects: new List<EffectId>
                    {
                        EffectId.Parasite.ParalysingGraspApplySelfBehaviour
                    },
                    finalModifications: null,
                    finalEffects: null,
                    endsAt: null,
                    canStack: null,
                    canResetDuration: null,
                    alignment: Alignment.Negative,
                    triggers: new List<Trigger>
                    {
                        new Trigger(@event: Event.OriginIsDestroyed)
                    },
                    removeOnConditionsMet: true,
                    conditionalEffects: null,
                    restoreChangesOnEnd: true),

                new Buff(
                    id: BehaviourId.Parasite.ParalysingGraspSelfBuff,
                    displayName: nameof(BehaviourId.Parasite.ParalysingGraspSelfBuff).CamelCaseToWords(),
                    description:
                    "Parasite has possessed the unit it clings to, gaining its movement speed and the ability to move " +
                    "both units on Parasite's turn. It cannot attack or use abilities.",
                    modificationFlags: new List<EntityModificationFlag>
                    {
                        EntityModificationFlag.AbilitiesDisabled,
                        EntityModificationFlag.CannotAttack,
                        EntityModificationFlag.BlocksEveryone
                    },
                    initialModifications: new List<Modification>
                    {
                        new StatCopyModification(
                            change: Change.SetMax,
                            copyFrom: Location.Source,
                            additionalAmount: 0,
                            statType: StatType.Movement)
                    },
                    initialEffects: null,
                    finalModifications: null,
                    finalEffects: null,
                    endsAt: null,
                    canStack: false,
                    canResetDuration: false,
                    alignment: Alignment.Positive,
                    triggers: new List<Trigger>
                    {
                        new Trigger(@event: Event.SourceIsDestroyed)
                    },
                    removeOnConditionsMet: true,
                    conditionalEffects: null,
                    restoreChangesOnEnd: true),

                new Buff(
                    id: BehaviourId.Horrior.ExpertFormationBuff,
                    displayName: nameof(BehaviourId.Horrior.ExpertFormationBuff).CamelCaseToWords(),
                    description:
                    "Ranged Armour for this unit is increased by 2 because it is in formation with an adjacent Horrior.",
                    modificationFlags: null,
                    initialModifications: new List<Modification>
                    {
                        new StatModification(
                            change: Change.AddMax,
                            amount: 2,
                            statType: StatType.RangedArmour)
                    },
                    initialEffects: null,
                    finalModifications: null,
                    finalEffects: null,
                    endsAt: EndsAt.EndOf.This.ActionPhase,
                    canStack: false,
                    canResetDuration: true,
                    alignment: Alignment.Positive,
                    triggers: null,
                    removeOnConditionsMet: false,
                    conditionalEffects: null,
                    restoreChangesOnEnd: true),

                new Wait(
                    id: BehaviourId.Horrior.MountWait,
                    displayName: nameof(BehaviourId.Horrior.MountWait).CamelCaseToWords(),
                    description: "This unit is mounting up to transform into Surfer.",
                    endsAt: EndsAt.StartOf.Fourth.Planning,
                    nextBehaviour: BehaviourId.Horrior.MountBuff),

                new Buff(
                    id: BehaviourId.Horrior.MountingBuff,
                    displayName: nameof(BehaviourId.Horrior.MountingBuff).CamelCaseToWords(),
                    description: "This unit is mounting: it can't act and its passive abilities are disabled until it " +
                                 "transforms into Surfer.",
                    modificationFlags: new List<EntityModificationFlag>
                    {
                        EntityModificationFlag.FullyDisabled
                    },
                    endsAt: EndsAt.Death,
                    canStack: false,
                    canResetDuration: false,
                    alignment: Alignment.Neutral,
                    triggers: new List<Trigger>
                    {
                        new Trigger(@event: Event.EntityBehaviourEnded, validators: new List<Validator>
                        {
                            new Validator(conditions: new List<Condition>
                            {
                                new BehaviourCondition(
                                    conditionFlag: ConditionFlag.DoesNotExist,
                                    conditionedBehaviour: BehaviourId.Horrior.MountWait,
                                    behaviourOwner: Location.Self)
                            })
                        })
                    },
                    removeOnConditionsMet: true),

                new Buff(
                    id: BehaviourId.Horrior.MountBuff,
                    displayName: nameof(BehaviourId.Horrior.MountBuff).CamelCaseToWords(),
                    description: "This unit transforms into Surfer, which takes its place.",
                    modificationFlags: null,
                    initialModifications: null,
                    initialEffects: new List<EffectId>
                    {
                        EffectId.Horrior.MountCreateEntity
                    },
                    finalModifications: null,
                    finalEffects: null,
                    endsAt: EndsAt.Instant),

                new Buff(
                    id: BehaviourId.Marksman.CriticalMarkBuff,
                    displayName: nameof(BehaviourId.Marksman.CriticalMarkBuff).CamelCaseToWords(),
                    description: "Marksman has marked this target until the end of the next action phase. The mark " +
                                 "is consumed dealing 5 Melee Damage, when a non-Marksman ally of Marksman attacks " +
                                 "this unit.",
                    modificationFlags: null,
                    initialModifications: null,
                    initialEffects: null,
                    finalModifications: null,
                    finalEffects: null,
                    endsAt: EndsAt.EndOf.Next.ActionPhase,
                    canStack: false,
                    canResetDuration: true,
                    alignment: Alignment.Negative,
                    triggers: new List<Trigger>
                    {
                        new Trigger(@event: Event.EntityIsAttacked, validators: new List<Validator>
                        {
                            new Validator(
                                conditions: new List<Condition>
                                {
                                    new Condition(conditionFlag: ConditionFlag.TargetIsDifferentTypeThanOrigin)
                                },
                                filters: new List<IFilterItem>
                                {
                                    new SpecificFlag(value: FilterFlag.Enemy),
                                    new SpecificFlag(value: FilterFlag.Unit)
                                })
                        })
                    },
                    removeOnConditionsMet: true,
                    conditionalEffects: new List<EffectId>
                    {
                        EffectId.Marksman.CriticalMarkDamage
                    },
                    restoreChangesOnEnd: false),

                new Buff(
                    id: BehaviourId.Surfer.DismountBuff,
                    displayName: nameof(BehaviourId.Surfer.DismountBuff).CamelCaseToWords(),
                    description: "Upon death, reemerges as Horrior.",
                    modificationFlags: null,
                    initialModifications: null,
                    initialEffects: null,
                    finalModifications: null,
                    finalEffects: new List<EffectId>
                    {
                        EffectId.Surfer.DismountCreateEntity
                    },
                    endsAt: EndsAt.Death,
                    canStack: false,
                    canResetDuration: false,
                    alignment: Alignment.Positive),

                new Ammunition(
                    id: BehaviourId.Mortar.DeadlyAmmunitionAmmunition,
                    displayName: nameof(BehaviourId.Mortar.DeadlyAmmunitionAmmunition).CamelCaseToWords(),
                    description: "Each ranged attack consumes 1 ammo out of 2 total. Cannot range attack when out " +
                                 "of ammo. Each ranged attack deals full Ranged Damage to all adjacent units around " +
                                 "the target.",
                    maxAmmunitionAmount: 2,
                    ammunitionAttackTypes: new List<AttackType>
                    {
                        AttackType.Ranged
                    },
                    ammunitionAmountLostOnHit: 1,
                    onHitEffects: new List<EffectId>
                    {
                        EffectId.Mortar.DeadlyAmmunitionSearch
                    },
                    ammunitionRecoveredOnReload: 2),

                new Buff(
                    id: BehaviourId.Mortar.ReloadBuff,
                    displayName: nameof(BehaviourId.Mortar.ReloadBuff).CamelCaseToWords(),
                    description: "",
                    modificationFlags: null,
                    initialModifications: null,
                    initialEffects: new List<EffectId>
                    {
                        EffectId.Mortar.ReloadReload
                    },
                    finalModifications: null,
                    finalEffects: null,
                    endsAt: EndsAt.Instant),

                new Buff(
                    id: BehaviourId.Mortar.PiercingBlastBuff,
                    displayName: nameof(BehaviourId.Mortar.PiercingBlastBuff).CamelCaseToWords(),
                    description: "Ranged Armour from the main target is ignored when attacking with Deadly Ammunition.",
                    modificationFlags: null,
                    initialModifications: new List<Modification>
                    {
                        new AttackModification(
                            attackType: AttackType.Ranged,
                            modificationFlags: new List<AttackModificationFlag>
                            {
                                AttackModificationFlag.IgnoreArmour
                            })
                    },
                    initialEffects: null,
                    finalModifications: null,
                    finalEffects: null,
                    endsAt: EndsAt.Death,
                    canStack: null,
                    canResetDuration: null,
                    alignment: Alignment.Positive),

                new Buff(
                    id: BehaviourId.Hawk.TacticalGogglesBuff,
                    displayName: nameof(BehaviourId.Hawk.TacticalGogglesBuff).CamelCaseToWords(),
                    description: "Gains +3 Vision range.",
                    modificationFlags: null,
                    initialModifications: new List<Modification>
                    {
                        new StatModification(change: Change.AddMax, amount: 3, statType: StatType.Vision)
                    },
                    initialEffects: null,
                    finalModifications: null,
                    finalEffects: null,
                    endsAt: EndsAt.Death,
                    canStack: false,
                    canResetDuration: null,
                    alignment: Alignment.Positive),

                new Buff(
                    id: BehaviourId.Hawk.LeadershipBuff,
                    displayName: nameof(BehaviourId.Hawk.LeadershipBuff).CamelCaseToWords(),
                    description: "Gains +1 Distance range from nearby Hawk. Bonus will be lost at the end of " +
                                 "the next action or if Hawk is not adjacent anymore.",
                    modificationFlags: null,
                    initialModifications: new List<Modification>
                    {
                        new AttackModification(
                            change: Change.AddMax,
                            amount: 1,
                            attackType: AttackType.Ranged,
                            attribute: AttackAttribute.MaxDistance)
                    },
                    initialEffects: null,
                    finalModifications: null,
                    finalEffects: null,
                    endsAt: EndsAt.EndOf.This.Action,
                    canStack: false,
                    canResetDuration: null,
                    alignment: Alignment.Positive,
                    triggers: new List<Trigger>
                    {
                        new Trigger(@event: Event.GameEventApplied, validators: new List<Validator>
                        {
                            new ResultValidator(
                                searchEffect: EffectId.Hawk.LeadershipSourceSearch,
                                conditions: new List<Condition>
                                {
                                    new Condition(conditionFlag: ConditionFlag.NoActorTargetsFound)
                                })
                        })
                    },
                    removeOnConditionsMet: true,
                    conditionalEffects: null,
                    restoreChangesOnEnd: true),

                new Buff(
                    id: BehaviourId.Hawk.HealthKitBuff,
                    displayName: nameof(BehaviourId.Hawk.HealthKitBuff).CamelCaseToWords(),
                    description:
                    "Restores 1 Health to all adjacent friendly units at the start of each planning phase.",
                    modificationFlags: null,
                    initialModifications: null,
                    initialEffects: null,
                    finalModifications: null,
                    finalEffects: new List<EffectId>
                    {
                        EffectId.Hawk.HealthKitSearch,
                        EffectId.Hawk.HealthKitApplyBehaviour // Reapply the same buff to achieve periodic effect
                    },
                    endsAt: EndsAt.StartOf.Next.Planning,
                    canStack: true, // Only needed because final effects happen right before this behaviour is destroyed
                    canResetDuration: null,
                    alignment: Alignment.Positive),

                new Buff(
                    id: BehaviourId.Hawk.HealthKitHealBuff,
                    displayName: nameof(BehaviourId.Hawk.HealthKitHealBuff).CamelCaseToWords(),
                    description: "Heals for 1 Health.",
                    modificationFlags: null,
                    initialModifications: new List<Modification>
                    {
                        new StatModification(
                            change: Change.AddCurrent,
                            amount: 1,
                            statType: StatType.Health)
                    },
                    initialEffects: null,
                    finalModifications: null,
                    finalEffects: null,
                    endsAt: EndsAt.Instant,
                    canStack: false,
                    canResetDuration: false,
                    alignment: Alignment.Positive),

                new Buildable(
                    id: BehaviourId.Cannon.AssemblingBuildable,
                    displayName: nameof(BehaviourId.Cannon.AssemblingBuildable).CamelCaseToWords(),
                    description:
                    "This machine can only be placed on the low ground and can be assembled by a maximum of " +
                    "3 Engineers at once.",
                    placementValidators: new List<Validator>
                    {
                        new Validator(conditions: new List<Condition>
                        {
                            new Condition(conditionFlag: ConditionFlag.TargetIsLowGround)
                        }),
                        new Validator(conditions: new List<Condition>
                        {
                            new Condition(conditionFlag: ConditionFlag.TargetIsUnoccupied)
                        }),
                        new Validator(conditions: new List<Condition>
                        {
                            new TileCondition(conditionFlag: ConditionFlag.DoesNotExist, conditionedTile: TileId.Mountains)
                        }),
                    },
                    maximumHelpers: 3),

                new Buildable(
                    id: BehaviourId.Ballista.AssemblingBuildable,
                    displayName: nameof(BehaviourId.Ballista.AssemblingBuildable).CamelCaseToWords(),
                    description:
                    "This machine can only be placed on a Watchtower or Bastion and can be assembled by a maximum " +
                    "of 1 Engineer at once.",
                    placementValidators: new List<Validator>
                    {
                        new Validator(conditions: new List<Condition>
                        {
                            new EntityCondition(
                                conditionFlag: ConditionFlag.Exists,
                                conditionedEntity: StructureId.Watchtower), 
                            // OR
                            new EntityCondition(
                                conditionFlag: ConditionFlag.Exists,
                                conditionedEntity: StructureId.Bastion)
                        })
                    },
                    maximumHelpers: 1),

                new Buildable(
                    id: BehaviourId.Radar.AssemblingBuildable,
                    displayName: nameof(BehaviourId.Radar.AssemblingBuildable).CamelCaseToWords(),
                    description:
                    "This machine can only be placed on the low ground and can be assembled by a maximum of " +
                    "1 Engineer at once.",
                    placementValidators: new List<Validator>
                    {
                        new Validator(conditions: new List<Condition>
                        {
                            new Condition(conditionFlag: ConditionFlag.TargetIsLowGround)
                        }),
                        new Validator(conditions: new List<Condition>
                        {
                            new Condition(conditionFlag: ConditionFlag.TargetIsUnoccupied)
                        }),
                        new Validator(conditions: new List<Condition>
                        {
                            new TileCondition(conditionFlag: ConditionFlag.DoesNotExist, conditionedTile: TileId.Mountains)
                        }),
                    },
                    maximumHelpers: 1),

                new Buff(
                    id: BehaviourId.Engineer.OperateBuff,
                    displayName: nameof(BehaviourId.Engineer.OperateBuff).CamelCaseToWords(),
                    description: "",
                    modificationFlags: null,
                    initialModifications: null,
                    initialEffects: new List<EffectId>
                    {
                        EffectId.Engineer.OperateModifyCounter
                    },
                    finalModifications: null,
                    finalEffects: new List<EffectId>
                    {
                        EffectId.Engineer.OperateDestroy
                    },
                    endsAt: EndsAt.Instant),

                new Buff(
                    id: BehaviourId.Engineer.RepairStructureOrMachineBuff,
                    displayName: nameof(BehaviourId.Engineer.RepairStructureOrMachineBuff).CamelCaseToWords(),
                    description:
                    "This structure or machine will be repaired by +2 Health at the start of the planning phase.",
                    modificationFlags: null,
                    initialModifications: null,
                    initialEffects: new List<EffectId>
                    {
                        EffectId.Engineer.RepairApplyBehaviourSelf
                    },
                    finalModifications: new List<Modification>
                    {
                        new StatModification(
                            change: Change.AddCurrent,
                            amount: 1,
                            statType: StatType.Health)
                    },
                    finalEffects: null,
                    endsAt: EndsAt.StartOf.Next.Planning,
                    canStack: true,
                    canResetDuration: false,
                    alignment: Alignment.Positive,
                    triggers: new List<Trigger>
                    {
                        new Trigger(@event: Event.OriginIsInterrupted)
                    },
                    removeOnConditionsMet: true),

                new Buff(
                    id: BehaviourId.Engineer.RepairHorriorBuff,
                    displayName: nameof(BehaviourId.Engineer.RepairHorriorBuff).CamelCaseToWords(),
                    description:
                    "This Horrior will have their Mount duration reduced by one turn at the start of the " +
                    "planning phase.",
                    modificationFlags: null,
                    initialModifications: null,
                    initialEffects: new List<EffectId>
                    {
                        EffectId.Engineer.RepairApplyBehaviourSelf
                    },
                    finalModifications: new List<Modification>
                    {
                        new DurationModification(
                            change: Change.SubtractCurrent,
                            amount: 1f,
                            behaviourToModify: BehaviourId.Horrior.MountWait)
                    },
                    finalEffects: null,
                    endsAt: EndsAt.StartOf.Next.Planning,
                    canStack: true,
                    canResetDuration: false,
                    alignment: Alignment.Positive,
                    triggers: new List<Trigger>
                    {
                        new Trigger(@event: Event.OriginIsInterrupted)
                    },
                    removeOnConditionsMet: true),

                new Wait(
                    id: BehaviourId.Engineer.RepairWait,
                    displayName: nameof(BehaviourId.Engineer.RepairWait).CamelCaseToWords(),
                    description: "Currently repairing.",
                    endsAt: EndsAt.StartOf.Next.Planning),

                new Counter(
                    id: BehaviourId.Cannon.MachineCounter,
                    displayName: nameof(BehaviourId.Cannon.MachineCounter).CamelCaseToWords(),
                    description: "Needs 3 Engineers to operate this machine.",
                    maxAmount: 3,
                    triggerAmount: 3,
                    triggeredEffects: new List<EffectId>
                    {
                        EffectId.Cannon.MachineRemoveBehaviour
                    }),

                new Buff(
                    id: BehaviourId.Cannon.MachineBuff,
                    displayName: nameof(BehaviourId.Cannon.MachineBuff).CamelCaseToWords(),
                    description:
                    "This machine is disabled until it is fully operated by the required number of Engineers.",
                    modificationFlags: new List<EntityModificationFlag>
                    {
                        EntityModificationFlag.FullyDisabled
                    },
                    initialModifications: null,
                    initialEffects: null,
                    finalModifications: null,
                    finalEffects: null,
                    endsAt: EndsAt.Death,
                    canStack: false,
                    canResetDuration: null,
                    alignment: Alignment.Negative,
                    triggers: null,
                    removeOnConditionsMet: false,
                    conditionalEffects: null,
                    restoreChangesOnEnd: true),

                new Buff(
                    id: BehaviourId.Cannon.HeatUpDangerZoneBuff,
                    displayName: nameof(BehaviourId.Cannon.HeatUpDangerZoneBuff).CamelCaseToWords(),
                    description:
                    "This tile will receive massive damage on the next Cannon's turn. Until then, Cannon's " +
                    "owner has vision of this tile.",
                    modificationFlags: new List<EntityModificationFlag>
                    {
                        EntityModificationFlag.ProvidesVisionToOriginPlayer
                    },
                    initialModifications: new List<Modification>
                    {
                        new StatModification(change: Change.SetMax, amount: 1, statType: StatType.Vision)
                    },
                    initialEffects: new List<EffectId>
                    {
                        EffectId.Cannon.HeatUpApplyWaitBehaviour
                    },
                    finalModifications: null,
                    finalEffects: new List<EffectId>
                    {
                        EffectId.Cannon.HeatUpSearch,
                        EffectId.Cannon.HeatUpDestroy
                    },
                    endsAt: EndsAt.EndOf.Next.Action,
                    canStack: false,
                    canResetDuration: false,
                    alignment: Alignment.Positive,
                    triggers: new List<Trigger>
                    {
                        new Trigger(@event: Event.OriginIsInterrupted),
                        new Trigger(@event: Event.OriginIsDestroyed)
                    },
                    removeOnConditionsMet: true,
                    conditionalEffects: new List<EffectId>
                    {
                        EffectId.Cannon.MachineRemoveBehaviour,
                        EffectId.Cannon.HeatUpDestroy
                    },
                    restoreChangesOnEnd: true),

                new Wait(
                    id: BehaviourId.Cannon.HeatUpWait,
                    displayName: nameof(BehaviourId.Cannon.HeatUpWait).CamelCaseToWords(),
                    description: "This Cannon is heating up for a blast at the danger zone.",
                    endsAt: EndsAt.EndOf.Next.Action),

                new Counter(
                    id: BehaviourId.Ballista.MachineCounter,
                    displayName: nameof(BehaviourId.Ballista.MachineCounter).CamelCaseToWords(),
                    description: "Needs 1 Engineer to operate this machine.",
                    maxAmount: 3,
                    triggerAmount: 3,
                    triggeredEffects: new List<EffectId>
                    {
                        EffectId.Ballista.MachineRemoveBehaviour
                    }),

                new Buff(
                    id: BehaviourId.Ballista.MachineBuff,
                    displayName: nameof(BehaviourId.Ballista.MachineBuff).CamelCaseToWords(),
                    description:
                    "This machine is disabled until it is fully operated by the required number of Engineers.",
                    modificationFlags: new List<EntityModificationFlag>
                    {
                        EntityModificationFlag.FullyDisabled
                    },
                    initialModifications: null,
                    initialEffects: null,
                    finalModifications: null,
                    finalEffects: null,
                    endsAt: EndsAt.Death,
                    canStack: false,
                    canResetDuration: null,
                    alignment: Alignment.Negative,
                    triggers: null,
                    removeOnConditionsMet: false,
                    conditionalEffects: null,
                    restoreChangesOnEnd: true),

                new Buff(
                    id: BehaviourId.Ballista.AimBuff,
                    displayName: nameof(BehaviourId.Ballista.AimBuff).CamelCaseToWords(),
                    description:
                    "This unit is aimed by a Ballista, which allows it to shoot every turn as long as this " +
                    "unit remains in range.",
                    modificationFlags: null,
                    initialModifications: null,
                    initialEffects: null,
                    finalModifications: null,
                    finalEffects: null,
                    endsAt: EndsAt.EndOf.Next.ActionPhase,
                    canStack: false,
                    canResetDuration: true,
                    alignment: Alignment.Negative,
                    triggers: new List<Trigger>
                    {
                        new Trigger(@event: Event.EntityFinishedMoving, validators: new List<Validator>
                        {
                            new ResultValidator(
                                searchEffect: EffectId.Ballista.AimSearch,
                                conditions: new List<Condition>
                                {
                                    new Condition(conditionFlag: ConditionFlag.NoActorTargetsFound)
                                })
                        }),
                        new Trigger(@event: Event.OriginIsDestroyed)
                    },
                    removeOnConditionsMet: true,
                    conditionalEffects: null,
                    restoreChangesOnEnd: null,
                    ownerAllowed: true,
                    hasSameInstanceForAllOwners: false),

                new Counter(
                    id: BehaviourId.Radar.MachineCounter,
                    displayName: nameof(BehaviourId.Radar.MachineCounter).CamelCaseToWords(),
                    description: "Needs 1 Engineer to operate this machine.",
                    maxAmount: 3,
                    triggerAmount: 3,
                    triggeredEffects: new List<EffectId>
                    {
                        EffectId.Radar.MachineRemoveBehaviour
                    }),

                new Buff(
                    id: BehaviourId.Radar.MachineBuff,
                    displayName: nameof(BehaviourId.Radar.MachineBuff).CamelCaseToWords(),
                    description:
                    "This machine is disabled until it is fully operated by the required number of Engineers.", 
                    modificationFlags: new List<EntityModificationFlag>
                    {
                        EntityModificationFlag.FullyDisabled
                    },
                    initialModifications: null,
                    initialEffects: null,
                    finalModifications: null,
                    finalEffects: null,
                    endsAt: EndsAt.Death,
                    canStack: false,
                    canResetDuration: null,
                    alignment: Alignment.Negative,
                    triggers: null,
                    removeOnConditionsMet: false,
                    conditionalEffects: null,
                    restoreChangesOnEnd: true),

                new Buff(
                    id: BehaviourId.Radar.ResonatingSweepBuff,
                    displayName: nameof(BehaviourId.Radar.ResonatingSweepBuff).CamelCaseToWords(),
                    description: "Provides vision to the Radar's owner.",
                    modificationFlags: new List<EntityModificationFlag>
                    {
                        EntityModificationFlag.ProvidesVisionToOriginPlayer
                    },
                    initialModifications: new List<Modification>
                    {
                        new StatModification(change: Change.SetMax, amount: 1, statType: StatType.Vision)
                    },
                    initialEffects: null,
                    finalModifications: null,
                    finalEffects: new List<EffectId>
                    {
                        EffectId.Radar.ResonatingSweepDestroy
                    },
                    endsAt: EndsAt.StartOf.Next.Planning,
                    canStack: false,
                    canResetDuration: false,
                    alignment: Alignment.Positive),

                new Buff(
                    id: BehaviourId.Radar.RadioLocationBuff,
                    displayName: nameof(BehaviourId.Radar.RadioLocationBuff).CamelCaseToWords(),
                    description: "",
                    modificationFlags: null,
                    initialModifications: null,
                    initialEffects: new List<EffectId>
                    {
                        EffectId.Radar.RadioLocationSearchDestroy
                    },
                    finalModifications: null,
                    finalEffects: new List<EffectId>
                    {
                        EffectId.Radar.RadioLocationSearchCreate
                    },
                    endsAt: EndsAt.Instant,
                    canStack: false,
                    canResetDuration: false),

                new Buff(
                    id: BehaviourId.Radar.RadioLocationFeatureBuff,
                    displayName: nameof(BehaviourId.Radar.RadioLocationFeatureBuff).CamelCaseToWords(),
                    description: "This red dot is able to detect enemy units in the fog of war.",
                    modificationFlags: new List<EntityModificationFlag>
                    {
                        EntityModificationFlag.OnlyVisibleToAllies,
                        EntityModificationFlag.OnlyVisibleInFogOfWar
                    },
                    initialModifications: null,
                    initialEffects: null,
                    finalModifications: null,
                    finalEffects: new List<EffectId>
                    {
                        EffectId.Radar.RadioLocationDestroy
                    },
                    endsAt: EndsAt.EndOf.This.Planning),

                new Counter(
                    id: BehaviourId.Vessel.MachineCounter,
                    displayName: nameof(BehaviourId.Vessel.MachineCounter).CamelCaseToWords(),
                    description: "Needs 3 Engineers to operate this machine.",
                    maxAmount: 3,
                    triggerAmount: 3,
                    triggeredEffects: new List<EffectId>
                    {
                        EffectId.Vessel.MachineRemoveBehaviour
                    }),

                new Buff(
                    id: BehaviourId.Vessel.MachineBuff,
                    displayName: nameof(BehaviourId.Vessel.MachineBuff).CamelCaseToWords(),
                    description:
                    "This machine is disabled until it is fully operated by the required number of Engineers.",
                    modificationFlags: new List<EntityModificationFlag>
                    {
                        EntityModificationFlag.FullyDisabled
                    },
                    initialModifications: null,
                    initialEffects: null,
                    finalModifications: null,
                    finalEffects: null,
                    endsAt: EndsAt.Death,
                    canStack: false,
                    canResetDuration: null,
                    alignment: Alignment.Negative,
                    triggers: null,
                    removeOnConditionsMet: false,
                    conditionalEffects: null,
                    restoreChangesOnEnd: true),

                new InterceptDamage(
                    id: BehaviourId.Vessel.AbsorbentFieldInterceptDamage,
                    displayName: nameof(BehaviourId.Vessel.AbsorbentFieldInterceptDamage).CamelCaseToWords(),
                    description:
                    "The melee and ranged damage this unit receives is reduced by 50%, but this amount is " +
                    "also dealt to a nearby Vessel.",
                    endsAt: EndsAt.Death,
                    interceptedDamageTypes: new List<DamageType>
                    {
                        DamageType.Melee,
                        DamageType.Ranged
                    },
                    amountDealtInstead: null,
                    damageTypeDealtInstead: null,
                    shareWith: Location.Origin,
                    amountShared: new Amount(flat: 0, multiplier: 0.5f),
                    damageTypeShared: null,
                    reduceByTheSharedAmount: true,
                    ownerAllowed: true,
                    hasSameInstanceForAllOwners: false),

                new Buff(
                    id: BehaviourId.Vessel.FortifyDestroyBuff,
                    displayName: nameof(BehaviourId.Vessel.FortifyDestroyBuff).CamelCaseToWords(),
                    description: "Provides +3 Melee Armour and +3 Range Armour to all friendly units until the start " +
                                 "of Vessel's action.",
                    modificationFlags: null,
                    initialModifications: null,
                    initialEffects: null,
                    finalModifications: null,
                    finalEffects: new List<EffectId>
                    {
                        EffectId.Vessel.FortifyDestroy
                    },
                    endsAt: EndsAt.StartOf.Next.Action,
                    canStack: false,
                    canResetDuration: false,
                    alignment: Alignment.Positive),

                new Buff(
                    id: BehaviourId.Vessel.FortifyBuff,
                    displayName: nameof(BehaviourId.Vessel.FortifyBuff).CamelCaseToWords(),
                    description: "Has +3 Melee Armour and +3 Range Armour due to a nearby fortified Vessel",
                    modificationFlags: null,
                    initialModifications: new List<Modification>
                    {
                        new StatModification(
                            change: Change.AddMax,
                            amount: 3,
                            statType: StatType.MeleeArmour),
                        new StatModification(
                            change: Change.AddMax,
                            amount: 3,
                            statType: StatType.RangedArmour)
                    },
                    initialEffects: null,
                    finalModifications: null,
                    finalEffects: null,
                    endsAt: EndsAt.StartOf.Next.Action,
                    canStack: false,
                    canResetDuration: false,
                    alignment: Alignment.Positive,
                    restoreChangesOnEnd: true),

                new Buff(
                    id: BehaviourId.Omen.RenditionPlacementBuff,
                    displayName: nameof(BehaviourId.Omen.RenditionPlacementBuff).CamelCaseToWords(),
                    description: "This unit is about to have its rendition placed in a 3 Distance.",
                    modificationFlags: null,
                    initialModifications: null,
                    initialEffects: new List<EffectId>
                    {
                        EffectId.Omen.RenditionPlacementExecuteAbility
                    },
                    finalModifications: null,
                    finalEffects: null,
                    endsAt: EndsAt.Instant,
                    canStack: true,
                    canResetDuration: false,
                    alignment: Alignment.Negative),

                new InterceptDamage(
                    id: BehaviourId.Omen.RenditionInterceptDamage,
                    displayName: nameof(BehaviourId.Omen.RenditionPlacementBuff).CamelCaseToWords(),
                    description:
                    "50% of any damage dealt will be dealt as Pure Damage to the unit that was the target of " +
                    "this rendition.",
                    endsAt: EndsAt.Death,
                    interceptedDamageTypes: null,
                    amountDealtInstead: null,
                    damageTypeDealtInstead: null,
                    shareWith: Location.Source,
                    amountShared: new Amount(
                        flat: 0,
                        multiplier: 0.5f),
                    damageTypeShared: DamageType.Pure),

                new Buff(
                    id: BehaviourId.Omen.RenditionBuffTimer,
                    displayName: nameof(BehaviourId.Omen.RenditionBuffTimer).CamelCaseToWords(),
                    description: "The rendition stays for 2 action phases and disappears afterwards.",
                    modificationFlags: null,
                    initialModifications: null,
                    initialEffects: null,
                    finalModifications: null,
                    finalEffects: new List<EffectId>
                    {
                        EffectId.Omen.RenditionDestroy
                    },
                    endsAt: EndsAt.EndOf.Next.ActionPhase,
                    canStack: false,
                    canResetDuration: false,
                    alignment: Alignment.Negative,
                    triggers: new List<Trigger>
                    {
                        new Trigger(@event: Event.SourceIsDestroyed)
                    },
                    removeOnConditionsMet: true,
                    conditionalEffects: new List<EffectId>
                    {
                        EffectId.Omen.RenditionDestroy
                    }),

                new Buff(
                    id: BehaviourId.Omen.RenditionBuffDeath,
                    displayName: nameof(BehaviourId.Omen.RenditionBuffDeath).CamelCaseToWords(),
                    description: "The unit that was the target of this rendition will emit a blast if this rendition " +
                                 "is destroyed. This blast would deal 10 Melee Damage and slow all adjacent enemy units by 50% " +
                                 "until the end of their next action.",
                    modificationFlags: null,
                    initialModifications: null,
                    initialEffects: null,
                    finalModifications: null,
                    finalEffects: new List<EffectId>
                    {
                        EffectId.Omen.RenditionSearch
                    },
                    endsAt: EndsAt.Death,
                    canStack: false,
                    canResetDuration: false,
                    alignment: Alignment.Positive),

                new Buff(
                    id: BehaviourId.Omen.RenditionBuffDeath,
                    displayName: nameof(BehaviourId.Omen.RenditionBuffDeath).CamelCaseToWords(),
                    description: "This unit is slowed by 50% until the end of its next action.",
                    modificationFlags: null,
                    initialModifications: new List<Modification>
                    {
                        new StatModification(
                            change: Change.MultiplyMax,
                            amount: 0.5f,
                            statType: StatType.Movement)
                    },
                    initialEffects: null,
                    finalModifications: null,
                    finalEffects: null,
                    endsAt: EndsAt.EndOf.Next.Action,
                    canStack: false,
                    canResetDuration: true,
                    alignment: Alignment.Negative,
                    triggers: null,
                    removeOnConditionsMet: null,
                    conditionalEffects: null,
                    restoreChangesOnEnd: true)
                
                #endregion Units
            };
        }
    }
}