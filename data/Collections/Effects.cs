using LowAgeCommon;

namespace LowAgeData.Collections
{
    public static class EffectsCollection
    {
        public static List<Effect> Get()
        {
            return new List<Effect>
            {
                #region Shared

                new Search(
                    id: EffectId.Shared.HighGroundSearch,
                    shape: new Circle(radius: 0),
                    height: SearchHeight.OnlyHighGround,
                    filters: new List<IFilterItem>
                    {
                        new FilterGroup(
                            policy: Policy.Include, 
                            quantifier: Quantifier.Any, 
                            filters: new List<IFilterItem>
                            {
                                new SpecificFlag(value: FilterFlag.Player),
                                new SpecificFlag(value: FilterFlag.Ally),
                                new SpecificFlag(value: FilterFlag.Enemy)
                            }),
                        new SpecificFlag(value: FilterFlag.Unit)
                    },
                    triggerFlags: new List<SearchTriggerFlag>
                    {
                        SearchTriggerFlag.AppliedOnEnter,
                        SearchTriggerFlag.RemovedOnExit
                    },
                    effects: new List<EffectId>
                    {
                        EffectId.Shared.HighGroundApplyBehaviour
                    },
                    target: Location.Self),

                new ApplyBehaviour(
                    id: EffectId.Shared.HighGroundApplyBehaviour,
                    behavioursToApply: new List<BehaviourId>
                    {
                        BehaviourId.Shared.HighGroundBuff
                    }),

                new ApplyBehaviour(
                    id: EffectId.Shared.PassiveIncomeApplyBehaviour,
                    behavioursToApply: new List<BehaviourId>
                    {
                        BehaviourId.Shared.PassiveIncomeIncome
                    },
                    target: Location.Self),

                new ApplyBehaviour(
                    id: EffectId.Shared.ScrapsIncomeApplyBehaviour,
                    behavioursToApply: new List<BehaviourId>
                    {
                        BehaviourId.Shared.ScrapsIncomeIncome
                    },
                    target: Location.Self),

                new ApplyBehaviour(
                    id: EffectId.Shared.CelestiumIncomeApplyBehaviour,
                    behavioursToApply: new List<BehaviourId>
                    {
                        BehaviourId.Shared.CelestiumIncomeIncome
                    },
                    target: Location.Self),
                
                new ApplyBehaviour(
                    id: EffectId.Shared.Revelators.PopulationCostApplyBehaviour,
                    behavioursToApply: new List<BehaviourId>
                    {
                        BehaviourId.Shared.Revelators.PopulationCostIncome
                    },
                    target: Location.Self),

                new Search(
                    id: EffectId.Shared.Revelators.NoPopulationSpaceSearch,
                    shape: new Map(),
                    height: SearchHeight.All,
                    filters: new List<IFilterItem>
                    {
                        new SpecificFlag(value: FilterFlag.Player),
                        new SpecificFlag(value: FilterFlag.Unit)
                    },
                    effects: new List<EffectId>
                    {
                        EffectId.Shared.Revelators.NoPopulationSpaceApplyBehaviour
                    },
                    target: Location.Inherited),

                new ApplyBehaviour(
                    id: EffectId.Shared.Revelators.NoPopulationSpaceApplyBehaviour,
                    behavioursToApply: new List<BehaviourId>
                    {
                        BehaviourId.Shared.Revelators.NoPopulationSpaceInterceptDamage
                    }),
                
                new ApplyBehaviour(
                    id: EffectId.Shared.Uee.PowerGeneratorApplyBehaviour,
                    behavioursToApply: new List<BehaviourId>
                    {
                        BehaviourId.Shared.Uee.PowerGeneratorBuff
                    },
                    target: Location.Self),

                new ModifyPlayer(
                    id: EffectId.Shared.Uee.PowerGeneratorModifyPlayer,
                    target: Location.Self,
                    modifyFlags: new List<PlayerModificationFlag>
                    {
                        PlayerModificationFlag.GameLost
                    }),
                
                new ApplyBehaviour(
                    id: EffectId.Shared.Uee.PowerDependencyApplyBehaviour,
                    behavioursToApply: new List<BehaviourId>
                    {
                        BehaviourId.Shared.Uee.PowerDependencyBuff
                    },
                    target: Location.Self),

                new Damage(
                    id: EffectId.Shared.Uee.PowerDependencyDamage,
                    damageType: DamageType.Pure,
                    amount: new Amount(flat: 5),
                    ignoresShield: true),

                new ApplyBehaviour(
                    id: EffectId.Shared.Uee.PowerDependencyApplyBehaviourDisable,
                    behavioursToApply: new List<BehaviourId>
                    {
                        BehaviourId.Shared.Uee.PowerDependencyBuffDisable
                    },
                    target: Location.Self),
                
                new Search(
                    id: EffectId.Shared.Uee.PositiveFaithSearch,
                    shape: new Map(),
                    height: SearchHeight.All,
                    filters: new List<IFilterItem>
                    {
                        new SpecificFlag(value: FilterFlag.Player),
                        new SpecificFlag(value: FilterFlag.Unit)
                    },
                    effects: new List<EffectId>
                    {
                        EffectId.Shared.Uee.PositiveFaithApplyBehaviour
                    },
                    target: Location.Inherited),
                
                new ApplyBehaviour(
                    id: EffectId.Shared.Uee.PositiveFaithApplyBehaviour,
                    behavioursToApply: new List<BehaviourId>
                    {
                        BehaviourId.Shared.Uee.PositiveFaithBuff
                    },
                    target: Location.Entity),

                #endregion

                #region Structures

                new ApplyBehaviour(
                    id: EffectId.Citadel.ExecutiveStashApplyBehaviour,
                    behavioursToApply: new List<BehaviourId>
                    {
                        BehaviourId.Citadel.ExecutiveStashIncome
                    },
                    target: Location.Self),

                new ApplyBehaviour(
                    id: EffectId.Citadel.AscendableApplyBehaviour,
                    behavioursToApply: new List<BehaviourId>
                    {
                        BehaviourId.Citadel.AscendableAscendable
                    },
                    target: Location.Self),

                new ApplyBehaviour(
                    id: EffectId.Citadel.HighGroundApplyBehaviour,
                    behavioursToApply: new List<BehaviourId>
                    {
                        BehaviourId.Citadel.HighGroundHighGround
                    },
                    target: Location.Self),

                new Search(
                    id: EffectId.Obelisk.CelestiumDischargeSearchLong,
                    shape: new Circle(radius: 5, ignoreRadius: 1),
                    height: SearchHeight.All,
                    filters: new List<IFilterItem>
                    {
                        new FilterGroup(
                            policy: Policy.Include, 
                            quantifier: Quantifier.Any, 
                            filters: new List<IFilterItem>
                            {
                                new SpecificFlag(value: FilterFlag.Player),
                                new SpecificFlag(value: FilterFlag.Ally),
                                new SpecificFlag(value: FilterFlag.Enemy)
                            }),
                        new SpecificFlag(value: FilterFlag.Unit)
                    },
                    effects: new List<EffectId>
                    {
                        EffectId.Obelisk.CelestiumDischargeHealLong
                    },
                    target: Location.Origin),

                new Heal(
                    id: EffectId.Obelisk.CelestiumDischargeHealLong,
                    statType: StatType.Health,
                    amount: new Amount(5)),

                new ApplyBehaviour(
                    id: EffectId.Obelisk.CelestiumDischargeApplyBehaviourNegative,
                    behavioursToApply: new List<BehaviourId>
                    {
                        BehaviourId.Obelisk.CelestiumDischargeBuffNegative
                    }),

                new Search(
                    id: EffectId.Obelisk.CelestiumDischargeSearchShort,
                    shape: new Circle(radius: 1, ignoreRadius: 0),
                    height: SearchHeight.All,
                    filters: new List<IFilterItem>
                    {
                        new FilterGroup(
                            policy: Policy.Include, 
                            quantifier: Quantifier.Any, 
                            filters: new List<IFilterItem>
                            {
                                new SpecificFlag(value: FilterFlag.Player),
                                new SpecificFlag(value: FilterFlag.Ally),
                                new SpecificFlag(value: FilterFlag.Enemy)
                            }),
                        new SpecificFlag(value: FilterFlag.Unit)
                    },
                    effects: new List<EffectId>
                    {
                        EffectId.Obelisk.CelestiumDischargeHealShort,
                        EffectId.Obelisk.CelestiumDischargeApplyBehaviourNegative
                    },
                    target: Location.Origin),

                new Heal(
                    id: EffectId.Obelisk.CelestiumDischargeHealShort,
                    statType: StatType.Health,
                    amount: new Amount(15)),

                new ApplyBehaviour(
                    id: EffectId.Shack.AccommodationApplyBehaviour,
                    behavioursToApply: new List<BehaviourId>
                    {
                        BehaviourId.Shack.AccommodationIncome
                    }),

                new ApplyBehaviour(
                    id: EffectId.Shack.ExchangeForRangedWeaponApplyBehaviour,
                    behavioursToApply: new List<BehaviourId>
                    {
                        BehaviourId.Shack.ExchangeForRangedWeaponIncome,
                        BehaviourId.Shack.ExchangingBuff
                    },
                    target: Location.Self),

                new ApplyBehaviour(
                    id: EffectId.Shack.ExchangeForSpecialWeaponApplyBehaviour,
                    behavioursToApply: new List<BehaviourId>
                    {
                        BehaviourId.Shack.ExchangeForSpecialWeaponIncome,
                        BehaviourId.Shack.ExchangingBuff
                    },
                    target: Location.Self),

                new ApplyBehaviour(
                    id: EffectId.Shack.ExchangeForMeleeWeaponsApplyBehaviour,
                    behavioursToApply: new List<BehaviourId>
                    {
                        BehaviourId.Shack.ExchangeForMeleeWeaponsIncome,
                        BehaviourId.Shack.ExchangingBuff
                    },
                    target: Location.Self),

                new ApplyBehaviour(
                    id: EffectId.Smith.MeleeWeaponProductionApplyBehaviour,
                    behavioursToApply: new List<BehaviourId>
                    {
                        BehaviourId.Smith.MeleeWeaponProductionIncome
                    }),

                new ApplyBehaviour(
                    id: EffectId.Fletcher.RangedWeaponProductionApplyBehaviour,
                    behavioursToApply: new List<BehaviourId>
                    {
                        BehaviourId.Fletcher.RangedWeaponProductionIncome
                    }),

                new ApplyBehaviour(
                    id: EffectId.Alchemy.SpecialWeaponProductionApplyBehaviour,
                    behavioursToApply: new List<BehaviourId>
                    {
                        BehaviourId.Alchemy.SpecialWeaponProductionIncome
                    }),

                new ApplyBehaviour(
                    id: EffectId.Depot.WeaponStorageApplyBehaviour,
                    behavioursToApply: new List<BehaviourId>
                    {
                        BehaviourId.Depot.WeaponStorageIncome
                    }),
                
                new ApplyBehaviour(
                    id: EffectId.Outpost.AscendableApplyBehaviour,
                    behavioursToApply: new List<BehaviourId>
                    {
                        BehaviourId.Outpost.AscendableAscendable
                    },
                    target: Location.Self),

                new ApplyBehaviour(
                    id: EffectId.Outpost.HighGroundApplyBehaviour,
                    behavioursToApply: new List<BehaviourId>
                    {
                        BehaviourId.Outpost.HighGroundHighGround
                    },
                    target: Location.Self),
                
                new Search(
                    id: EffectId.Barricade.ProtectiveShieldSearch,
                    shape: new Custom(areas: new List<Area>
                    {
                        new Area(start: new Vector2Int(x: -1, y: -1), 
                            size: new Vector2Int(x: 2, y: 3))
                    }),
                    height: SearchHeight.OnlyLowGround,
                    filters: new List<IFilterItem>
                    {
                        new FilterGroup(
                            policy: Policy.Include, 
                            quantifier: Quantifier.Any, 
                            filters: new List<IFilterItem>
                            {
                                new SpecificFlag(value: FilterFlag.Player),
                                new SpecificFlag(value: FilterFlag.Ally),
                                new SpecificFlag(value: FilterFlag.Enemy)
                            }),
                        new SpecificFlag(value: FilterFlag.Unit)
                    },
                    triggerFlags: new List<SearchTriggerFlag> 
                    { 
                        SearchTriggerFlag.AppliedOnEnter, 
                        SearchTriggerFlag.AppliedOnActionPhaseStart, 
                        SearchTriggerFlag.RemovedOnExit 
                    },
                    effects: new List<EffectId>
                    {
                        EffectId.Barricade.ProtectiveShieldApplyBehaviour
                    },
                    target: Location.Self),
                
                new ApplyBehaviour(
                    id: EffectId.Barricade.ProtectiveShieldApplyBehaviour,
                    behavioursToApply: new List<BehaviourId>
                    {
                        BehaviourId.Barricade.ProtectiveShieldBuff
                    }),
                
                new Search(
                    id: EffectId.Barricade.CaltropsSearch,
                    shape: new Custom(areas: new List<Area>
                    {
                        new Area(start: new Vector2Int(x: 1, y: -1), 
                            size: new Vector2Int(x: 2, y: 3))
                    }),
                    height: SearchHeight.OnlyLowGround,
                    filters: new List<IFilterItem>
                    {
                        new FilterGroup(
                            policy: Policy.Include, 
                            quantifier: Quantifier.Any, 
                            filters: new List<IFilterItem>
                            {
                                new SpecificFlag(value: FilterFlag.Player),
                                new SpecificFlag(value: FilterFlag.Ally),
                                new SpecificFlag(value: FilterFlag.Enemy)
                            }),
                        new SpecificFlag(value: FilterFlag.Unit)
                    },
                    triggerFlags: new List<SearchTriggerFlag>
                    {
                        SearchTriggerFlag.AppliedOnActionPhaseStart,
                    },
                    effects: new List<EffectId>
                    {
                        EffectId.Barricade.CaltropsDamage
                    },
                    target: Location.Self),
                
                new Damage(
                    id: EffectId.Barricade.CaltropsDamage,
                    damageType: DamageType.Pure,
                    amount: new Amount(flat: 5),
                    areaOfEffect: true),
                
                new ApplyBehaviour(
                    id: EffectId.Barricade.DecomposeApplyBehaviour,
                    behavioursToApply: new List<BehaviourId>
                    {
                        BehaviourId.Barricade.DecomposeBuff
                    },
                    target: Location.Self),
                
                new RemoveBehaviour(
                    id: EffectId.Barricade.DecomposeRemoveBehaviour,
                    behavioursToRemove: new List<BehaviourId>
                    {
                        BehaviourId.Barricade.DecomposeBuff
                    },
                    target: Location.Self),
                
                new Damage(
                    id: EffectId.Barricade.DecomposeDamage,
                    damageType: DamageType.Pure,
                    amount: new Amount(flat: 15),
                    target: Location.Self),

                new ApplyBehaviour(
                    id: EffectId.BatteryCore.PowerGridApplyBehaviour,
                    behavioursToApply: new List<BehaviourId>
                    {
                        BehaviourId.BatteryCore.PowerGridMaskProvider
                    },
                    target: Location.Self),
                
                // The new core provides its Power as it comes, not only once born, so that nothing goes dark in between
                new CreateEntity(
                    id: EffectId.BatteryCore.FusionCoreUpgradeCreateEntity,
                    entityToCreate: StructureId.FusionCore,
                    initialEntityBehaviours: new List<BehaviourId>
                    {
                        BehaviourId.FusionCore.PowerGridMaskProvider
                    },
                    replaces: true,
                    takesOverWork: true),
                
                new ModifyResearch(
                    id: EffectId.BatteryCore.FusionCoreUpgradeModifyResearch,
                    researchToAdd: new List<ResearchId>
                    {
                        ResearchId.Uee.FusionCoreUpgrade
                    }),
                
                new ApplyBehaviour(
                    id: EffectId.FusionCore.PowerGridApplyBehaviour,
                    behavioursToApply: new List<BehaviourId>
                    {
                        BehaviourId.FusionCore.PowerGridMaskProvider
                    },
                    target: Location.Self),
                
                new Damage(
                    id: EffectId.FusionCore.DefenceProtocolDamage,
                    damageType: DamageType.Ranged,
                    amount: new Amount(flat: 3),
                    target: Location.Entity,
                    filters: new List<IFilterItem>
                    {
                        new SpecificFlag(value: FilterFlag.Enemy),
                        new SpecificFlag(value: FilterFlag.Unit)
                    }),

                // The new core provides its Power as it comes, not only once born, so that nothing goes dark in between
                new CreateEntity(
                    id: EffectId.FusionCore.CelestiumCoreUpgradeCreateEntity,
                    entityToCreate: StructureId.CelestiumCore,
                    initialEntityBehaviours: new List<BehaviourId>
                    {
                        BehaviourId.CelestiumCore.PowerGridMaskProvider
                    },
                    replaces: true,
                    takesOverWork: true),
                
                new ModifyResearch(
                    id: EffectId.FusionCore.CelestiumCoreUpgradeModifyResearch,
                    researchToAdd: new List<ResearchId>
                    {
                        ResearchId.Uee.CelestiumCoreUpgrade
                    }),
                
                new ApplyBehaviour(
                    id: EffectId.CelestiumCore.PowerGridApplyBehaviour,
                    behavioursToApply: new List<BehaviourId>
                    {
                        BehaviourId.CelestiumCore.PowerGridMaskProvider
                    },
                    target: Location.Self),
                
                new Damage(
                    id: EffectId.CelestiumCore.DefenceProtocolDamage,
                    damageType: DamageType.Ranged,
                    amount: new Amount(flat: 4),
                    target: Location.Entity,
                    filters: new List<IFilterItem>
                    {
                        new SpecificFlag(value: FilterFlag.Enemy),
                        new SpecificFlag(value: FilterFlag.Unit)
                    }),
                
                new ModifyResearch(
                    id: EffectId.CelestiumCore.HeightenedConductivityModifyResearch,
                    researchToAdd: new List<ResearchId>
                    {
                        ResearchId.Uee.HeightenedConductivity
                    },
                    validators: new List<Validator>
                    {
                        new Validator(conditions: new List<Condition>
                        {
                            new ResearchCondition(
                                conditionFlag: ConditionFlag.DoesNotExist,
                                conditionedResearchId: ResearchId.Uee.HeightenedConductivity,
                                researchOwner: Location.Self)
                        })
                    }),
                
                new ApplyBehaviour(
                    id: EffectId.Collector.ScrapsIncomeApplyBehaviour,
                    behavioursToApply: new List<BehaviourId>
                    {
                        BehaviourId.Collector.ScrapsIncomeIncome
                    },
                    target: Location.Self),

                new ApplyBehaviour(
                    id: EffectId.Collector.DirectTransitSystemApplyBehaviourInactive,
                    behavioursToApply: new List<BehaviourId>
                    {
                        BehaviourId.Collector.DirectTransitSystemInactiveBuff
                    },
                    target: Location.Self),
                
                new ApplyBehaviour(
                    id: EffectId.Collector.DirectTransitSystemApplyBehaviourActive,
                    behavioursToApply: new List<BehaviourId>
                    {
                        BehaviourId.Collector.DirectTransitSystemActiveIncome
                    },
                    target: Location.Self),
                
                new ApplyBehaviour(
                    id: EffectId.Extractor.ReinforcedInfrastructureApplyBehaviourInactive,
                    behavioursToApply: new List<BehaviourId>
                    {
                        BehaviourId.Extractor.ReinforcedInfrastructureInactiveBuff
                    },
                    target: Location.Self),
                
                new ApplyBehaviour(
                    id: EffectId.Extractor.ReinforcedInfrastructureApplyBehaviourActive,
                    behavioursToApply: new List<BehaviourId>
                    {
                        BehaviourId.Extractor.ReinforcedInfrastructureActiveBuff
                    },
                    target: Location.Self),

                new ApplyBehaviour(
                    id: EffectId.PowerPole.PowerGridApplyBehaviour,
                    behavioursToApply: new List<BehaviourId>
                    {
                        BehaviourId.PowerPole.PowerGridMaskProvider
                    },
                    target: Location.Self),
                
                new Search(
                    id: EffectId.PowerPole.ExcessDistributionSearch,
                    shape: new Circle(radius: 4),
                    height: SearchHeight.All,
                    filters: new List<IFilterItem>
                    {
                        new FilterGroup(
                            policy: Policy.Include, 
                            quantifier: Quantifier.Any, 
                            filters: new List<IFilterItem>
                            {
                                new SpecificFlag(value: FilterFlag.Player),
                                new SpecificFlag(value: FilterFlag.Ally),
                            }),
                        new FilterGroup(
                            policy: Policy.Include, 
                            quantifier: Quantifier.Any, 
                            filters: new List<IFilterItem>
                            {
                                new SpecificFlag(value: FilterFlag.Unit),
                                new SpecificFlag(value: FilterFlag.Structure)
                            }),
                        new SpecificFaction(value: FactionId.Uee)
                    },
                    triggerFlags: new List<SearchTriggerFlag>
                    {
                        SearchTriggerFlag.AppliedOnPlanningPhaseStart
                    },
                    effects: new List<EffectId>
                    {
                        EffectId.PowerPole.ExcessDistributionApplyBehaviour
                    },
                    target: Location.Self),
                
                new ApplyBehaviour(
                    id: EffectId.PowerPole.ExcessDistributionApplyBehaviour,
                    behavioursToApply: new List<BehaviourId>
                    {
                        BehaviourId.PowerPole.ExcessDistributionBuff
                    },
                    target: Location.Entity),
                
                new ModifyAbility(
                    id: EffectId.PowerPole.ImprovedPowerGridModifyAbilityPowerGrid,
                    abilityToModify: AbilityId.PowerPole.PowerGrid,
                    modifiedAbility: AbilityId.PowerPole.PowerGridImproved),
                
                new ModifyAbility(
                    id: EffectId.PowerPole.ImprovedPowerGridModifyAbilityExcessDistribution,
                    abilityToModify: AbilityId.PowerPole.ExcessDistribution,
                    modifiedAbility: AbilityId.PowerPole.ExcessDistributionImproved),
                
                new ApplyBehaviour(
                    id: EffectId.PowerPole.PowerGridImprovedApplyBehaviour,
                    behavioursToApply: new List<BehaviourId>
                    {
                        BehaviourId.PowerPole.PowerGridImprovedMaskProvider
                    },
                    target: Location.Self),
                
                new RemoveBehaviour(
                    id: EffectId.PowerPole.PowerGridImprovedRemoveBehaviour,
                    behavioursToRemove: new List<BehaviourId>
                    {
                        BehaviourId.PowerPole.PowerGridMaskProvider
                    },
                    target: Location.Self),
                
                new Search(
                    id: EffectId.PowerPole.ExcessDistributionImprovedSearch,
                    shape: new Circle(radius: 6),
                    height: SearchHeight.All,
                    filters: new List<IFilterItem>
                    {
                        new FilterGroup(
                            policy: Policy.Include, 
                            quantifier: Quantifier.Any, 
                            filters: new List<IFilterItem>
                            {
                                new SpecificFlag(value: FilterFlag.Player),
                                new SpecificFlag(value: FilterFlag.Ally),
                            }),
                        new FilterGroup(
                            policy: Policy.Include, 
                            quantifier: Quantifier.Any, 
                            filters: new List<IFilterItem>
                            {
                                new SpecificFlag(value: FilterFlag.Unit),
                                new SpecificFlag(value: FilterFlag.Structure)
                            }),
                        new SpecificFaction(value: FactionId.Uee)
                    },
                    triggerFlags: new List<SearchTriggerFlag>
                    {
                        SearchTriggerFlag.AppliedOnPlanningPhaseStart
                    },
                    effects: new List<EffectId>
                    {
                        EffectId.PowerPole.ExcessDistributionApplyBehaviour
                    },
                    target: Location.Self),
                
                new Search(
                    id: EffectId.Temple.KeepingTheFaithSearch,
                    shape: new Circle(radius: 6),
                    height: SearchHeight.All,
                    filters: new List<IFilterItem>
                    {
                        new FilterGroup(
                            policy: Policy.Include, 
                            quantifier: Quantifier.Any, 
                            filters: new List<IFilterItem>
                            {
                                new SpecificFlag(value: FilterFlag.Player),
                                new SpecificFlag(value: FilterFlag.Ally)
                            }),
                        new SpecificFlag(value: FilterFlag.Unit)
                    },
                    triggerFlags: new List<SearchTriggerFlag>
                    {
                        SearchTriggerFlag.AppliedOnActionPhaseStart
                    },
                    effects: new List<EffectId>
                    {
                        EffectId.Temple.KeepingTheFaithApplyBehaviourBuff
                    },
                    target: Location.Self),
                
                new ApplyBehaviour(
                    id: EffectId.Temple.KeepingTheFaithApplyBehaviourBuff,
                    behavioursToApply: new List<BehaviourId>
                    {
                        BehaviourId.Temple.KeepingTheFaithBuff
                    },
                    target: Location.Entity),
                
                new ApplyBehaviour(
                    id: EffectId.Temple.KeepingTheFaithApplyBehaviourInactive,
                    behavioursToApply: new List<BehaviourId>
                    {
                        BehaviourId.Temple.KeepingTheFaithInactiveBuff
                    },
                    target: Location.Self),
                
                new ApplyBehaviour(
                    id: EffectId.Temple.KeepingTheFaithApplyBehaviourIncome,
                    behavioursToApply: new List<BehaviourId>
                    {
                        BehaviourId.Temple.KeepingTheFaithIncome
                    },
                    target: Location.Self),
                
                new ApplyBehaviour(
                    id: EffectId.Wall.HighGroundApplyBehaviour,
                    behavioursToApply: new List<BehaviourId>
                    {
                        BehaviourId.Wall.HighGroundHighGround
                    },
                    target: Location.Self),
                
                new ApplyBehaviour(
                    id: EffectId.Stairs.AscendableApplyBehaviour,
                    behavioursToApply: new List<BehaviourId>
                    {
                        BehaviourId.Stairs.AscendableAscendable
                    },
                    target: Location.Self), 
                
                new ApplyBehaviour(
                    id: EffectId.Gate.HighGroundApplyBehaviour,
                    behavioursToApply: new List<BehaviourId>
                    {
                        BehaviourId.Gate.HighGroundHighGround
                    },
                    target: Location.Self),
                
                new ApplyBehaviour(
                    id: EffectId.Gate.AscendableApplyBehaviour,
                    behavioursToApply: new List<BehaviourId>
                    {
                        BehaviourId.Gate.AscendableAscendable
                    },
                    target: Location.Self), 
                
                new ApplyBehaviour(
                    id: EffectId.Watchtower.VantagePointApplyBehaviourHighGround,
                    behavioursToApply: new List<BehaviourId>
                    {
                        BehaviourId.Watchtower.VantagePointHighGround
                    },
                    target: Location.Self),
                
                new Search(
                    id: EffectId.Watchtower.VantagePointSearch,
                    shape: new Circle(radius: 0),
                    height: SearchHeight.OnlyHighGround,
                    filters: new List<IFilterItem>
                    {
                        new FilterGroup(
                            policy: Policy.Include, 
                            quantifier: Quantifier.Any, 
                            filters: new List<IFilterItem>
                            {
                                new SpecificFlag(value: FilterFlag.Player),
                                new SpecificFlag(value: FilterFlag.Ally),
                                new SpecificFlag(value: FilterFlag.Enemy)
                            }),
                        new SpecificFlag(value: FilterFlag.Unit)
                    },
                    triggerFlags: new List<SearchTriggerFlag>
                    {
                        SearchTriggerFlag.AppliedOnEnter,
                        SearchTriggerFlag.RemovedOnExit
                    },
                    effects: new List<EffectId>
                    {
                        EffectId.Watchtower.VantagePointApplyBehaviourBuff
                    },
                    target: Location.Self),

                new ApplyBehaviour(
                    id: EffectId.Watchtower.VantagePointApplyBehaviourBuff,
                    behavioursToApply: new List<BehaviourId>
                    {
                        BehaviourId.Watchtower.VantagePointBuff
                    }), 
                
                new ApplyBehaviour(
                    id: EffectId.Bastion.BattlementApplyBehaviourHighGround,
                    behavioursToApply: new List<BehaviourId>
                    {
                        BehaviourId.Bastion.BattlementHighGround
                    },
                    target: Location.Self),
                
                new Search(
                    id: EffectId.Bastion.BattlementSearch,
                    shape: new Circle(radius: 0),
                    height: SearchHeight.OnlyHighGround,
                    filters: new List<IFilterItem>
                    {
                        new FilterGroup(
                            policy: Policy.Include, 
                            quantifier: Quantifier.Any, 
                            filters: new List<IFilterItem>
                            {
                                new SpecificFlag(value: FilterFlag.Player),
                                new SpecificFlag(value: FilterFlag.Ally),
                                new SpecificFlag(value: FilterFlag.Enemy)
                            }),
                        new SpecificFlag(value: FilterFlag.Unit)
                    },
                    triggerFlags: new List<SearchTriggerFlag>
                    {
                        SearchTriggerFlag.AppliedOnEnter,
                        SearchTriggerFlag.RemovedOnExit
                    },
                    effects: new List<EffectId>
                    {
                        EffectId.Bastion.BattlementApplyBehaviourBuff
                    },
                    target: Location.Self),
                
                new ApplyBehaviour(
                    id: EffectId.Bastion.BattlementApplyBehaviourBuff,
                    behavioursToApply: new List<BehaviourId>
                    {
                        BehaviourId.Bastion.BattlementBuff
                    }), 
                
                #endregion

                #region Units

                new ApplyBehaviour(
                    id: EffectId.Leader.AllForOneApplyBehaviour,
                    behavioursToApply: new List<BehaviourId>
                    {
                        BehaviourId.Leader.AllForOneBuff
                    },
                    target: Location.Self),

                new ModifyPlayer(
                    id: EffectId.Leader.AllForOneModifyPlayer,
                    target: Location.Self,
                    modifyFlags: new List<PlayerModificationFlag>
                    {
                        PlayerModificationFlag.GameLost
                    }),

                new Search(
                    id: EffectId.Leader.MenacingPresenceSearch,
                    shape: new Circle(radius: 6),
                    height: SearchHeight.HighestPossible,
                    filters: new List<IFilterItem>
                    {
                        new FilterGroup(
                            policy: Policy.Include, 
                            quantifier: Quantifier.Any, 
                            filters: new List<IFilterItem>
                            {
                                new SpecificFlag(value: FilterFlag.Player),
                                new SpecificFlag(value: FilterFlag.Ally),
                                new SpecificFlag(value: FilterFlag.Enemy)
                            }),
                        new SpecificFlag(value: FilterFlag.Unit),
                        new FilterGroup(
                            policy: Policy.Exclude,
                            quantifier: Quantifier.Any,
                            filters: new List<IFilterItem>
                            {
                                new SpecificFlag(value: FilterFlag.Self)
                            })
                    },
                    triggerFlags: new List<SearchTriggerFlag>
                    {
                        SearchTriggerFlag.AppliedOnEnter,
                        SearchTriggerFlag.AppliedOnSourceAction,
                        SearchTriggerFlag.AppliedOnPlanningPhaseStart,
                        SearchTriggerFlag.AppliedOnActionPhaseStart,
                        SearchTriggerFlag.RemovedOnExit
                    },
                    effects: new List<EffectId>
                    {
                        EffectId.Leader.MenacingPresenceApplyBehaviour
                    },
                    target: Location.Self),

                new ApplyBehaviour(
                    id: EffectId.Leader.MenacingPresenceApplyBehaviour,
                    behavioursToApply: new List<BehaviourId>
                    {
                        BehaviourId.Leader.MenacingPresenceBuff
                    }),

                new ApplyBehaviour(
                    id: EffectId.Leader.OneForAllApplyBehaviourObelisk,
                    behavioursToApply: new List<BehaviourId>
                    {
                        BehaviourId.Leader.OneForAllObeliskBuff
                    },
                    target: Location.Entity,
                    filters: new List<IFilterItem>
                    {
                        new FilterGroup(
                            policy: Policy.Include, 
                            quantifier: Quantifier.Any, 
                            filters: new List<IFilterItem>
                            {
                                new SpecificFlag(value: FilterFlag.Player),
                                new SpecificFlag(value: FilterFlag.Ally),
                            }),
                        new SpecificEntity(value: StructureId.Obelisk)
                    },
                    validators: new List<Validator>
                    {
                        new Validator(conditions: new List<Condition>
                        {
                            new BehaviourCondition(
                                conditionFlag: ConditionFlag.DoesNotExist,
                                conditionedBehaviour: BehaviourId.Leader.OneForAllObeliskBuff)
                        }), // AND
                        new Validator(conditions: new List<Condition>
                        {
                            new Condition(
                                conditionFlag: ConditionFlag.TargetIsCompleted)
                        })
                    }),

                new Search(
                    id: EffectId.Leader.OneForAllSearch,
                    shape: new Map(),
                    height: SearchHeight.HighestPossible,
                    filters: new List<IFilterItem>
                    {
                        new FilterGroup(
                            policy: Policy.Include, 
                            quantifier: Quantifier.Any, 
                            filters: new List<IFilterItem>
                            {
                                new SpecificFlag(value: FilterFlag.Player),
                                new SpecificFlag(value: FilterFlag.Ally),
                            }),
                        new SpecificFlag(value: FilterFlag.Unit)
                    },
                    effects: new List<EffectId>
                    {
                        EffectId.Leader.OneForAllHeal
                    },
                    target: Location.Self),

                new Heal(
                    id: EffectId.Leader.OneForAllHeal,
                    statType: StatType.Health, 
                    amount: new Amount(2)),

                new ApplyBehaviour(
                    id: EffectId.Slave.RepairApplyBehaviourStructure,
                    behavioursToApply: new List<BehaviourId>
                    {
                        BehaviourId.Slave.RepairStructureBuff
                    },
                    target: Location.Entity,
                    filters: new List<IFilterItem>
                    {
                        new FilterGroup(
                            policy: Policy.Include, 
                            quantifier: Quantifier.Any, 
                            filters: new List<IFilterItem>
                            {
                                new SpecificFlag(value: FilterFlag.Player),
                                new SpecificFlag(value: FilterFlag.Ally),
                            }),
                        new SpecificFlag(value: FilterFlag.Structure)
                    },
                    validators: new List<Validator>
                    {
                        new Validator(conditions: new List<Condition>
                        {
                            new Condition(conditionFlag: ConditionFlag.TargetDoesNotHaveFullHealth)
                        })
                    }),

                new ApplyBehaviour(
                    id: EffectId.Slave.ManualLabourApplyBehaviourHut,
                    behavioursToApply: new List<BehaviourId>
                    {
                        BehaviourId.Slave.ManualLabourBuff
                    },
                    target: Location.Entity,
                    filters: new List<IFilterItem>
                    {
                        new FilterGroup(
                            policy: Policy.Include, 
                            quantifier: Quantifier.Any, 
                            filters: new List<IFilterItem>
                            {
                                new SpecificFlag(value: FilterFlag.Player),
                                new SpecificFlag(value: FilterFlag.Ally),
                            }),
                        new SpecificEntity(value: StructureId.Hut)
                    },
                    validators: new List<Validator>
                    {
                        new Validator(conditions: new List<Condition>
                        {
                            new BehaviourCondition(
                                conditionFlag: ConditionFlag.DoesNotExist,
                                conditionedBehaviour: BehaviourId.Slave.ManualLabourBuff)
                        }), // AND
                        new Validator(conditions: new List<Condition>
                        {
                            new Condition(
                                conditionFlag: ConditionFlag.TargetIsCompleted)
                        }), // AND
                        new Validator(conditions: new List<Condition>
                        {
                            new TargetedAbilityCondition(
                                conditionFlag: ConditionFlag.DoesNotExist, 
                                targetedBy: AbilityId.Slave.ManualLabour)
                        })
                    }),

                new ModifyPlayer(
                    id: EffectId.Slave.ManualLabourModifyPlayer,
                    target: Location.Self,
                    resourceModifications: new List<ResourceModification>
                    {
                        new ResourceModification(
                            amount: 3,
                            resource: ResourceId.Scraps)
                    }),

                new ApplyBehaviour(
                    id: EffectId.Quickdraw.DoubleshotApplyBehaviour,
                    behavioursToApply: new List<BehaviourId>
                    {
                        BehaviourId.Quickdraw.DoubleshotExtraAttack
                    },
                    target: Location.Self),

                new ApplyBehaviour(
                    id: EffectId.Quickdraw.CrippleApplyBehaviour,
                    behavioursToApply: new List<BehaviourId>
                    {
                        BehaviourId.Quickdraw.CrippleBuff
                    },
                    target: Location.Entity,
                    filters: new List<IFilterItem>
                    {
                        new SpecificFlag(value: FilterFlag.Unit)
                    }),

                new ApplyBehaviour(
                    id: EffectId.Gorger.FanaticDetonationApplyBehaviourBuff,
                    behavioursToApply: new List<BehaviourId>
                    {
                        BehaviourId.Gorger.FanaticDetonationBuff
                    },
                    target: Location.Self),

                new Destroy(
                    id: EffectId.Gorger.FanaticDetonationDestroy,
                    target: Location.Origin),

                new Search(
                    id: EffectId.Gorger.FanaticDetonationSearch,
                    shape: new Circle(radius: 1),
                    height: SearchHeight.All,
                    filters: new List<IFilterItem>
                    {
                        new FilterGroup(
                            policy: Policy.Include, 
                            quantifier: Quantifier.Any, 
                            filters: new List<IFilterItem>
                            {
                                new SpecificFlag(value: FilterFlag.Player),
                                new SpecificFlag(value: FilterFlag.Ally),
                                new SpecificFlag(value: FilterFlag.Enemy),
                            }),
                        new FilterGroup(
                            policy: Policy.Include, 
                            quantifier: Quantifier.Any, 
                            filters: new List<IFilterItem>
                            {
                                new SpecificFlag(value: FilterFlag.Unit),
                                new SpecificFlag(value: FilterFlag.Structure),
                            }),
                        new FilterGroup(
                            policy: Policy.Exclude, 
                            quantifier: Quantifier.Any, 
                            filters: new List<IFilterItem>
                            {
                                new SpecificFlag(value: FilterFlag.Self),
                            }),
                    },
                    effects: new List<EffectId>
                    {
                        EffectId.Gorger.FanaticDetonationDamage,
                        EffectId.Gorger.DiseaseApplyBehaviour
                    },
                    target: Location.Self),

                new Damage(
                    id: EffectId.Gorger.FanaticDetonationDamage,
                    damageType: DamageType.OverrideMelee,
                    areaOfEffect: true),
                
                new ApplyBehaviour(
                    id: EffectId.Gorger.DiseaseApplyBehaviour,
                    behavioursToApply: new List<BehaviourId>
                    {
                        BehaviourId.Gorger.DiseaseBuff
                    },
                    target: Location.Entity,
                    filters: new List<IFilterItem>
                    {
                        new FilterGroup(
                            policy: Policy.Include, 
                            quantifier: Quantifier.Any, 
                            filters: new List<IFilterItem>
                            {
                                new SpecificFlag(value: FilterFlag.Player),
                                new SpecificFlag(value: FilterFlag.Ally),
                                new SpecificFlag(value: FilterFlag.Enemy),
                            }),
                        new FilterGroup(
                            policy: Policy.Include, 
                            quantifier: Quantifier.Any, 
                            filters: new List<IFilterItem>
                            {
                                new SpecificFlag(value: FilterFlag.Unit),
                            }),
                        new FilterGroup(
                            policy: Policy.Exclude,
                            quantifier: Quantifier.Any,
                            filters: new List<IFilterItem>
                            {
                                new SpecificCombatAttribute(ActorAttribute.Mechanical)
                            })
                    },
                    validators: new List<Validator>
                    {
                        new Validator(conditions: new List<Condition>
                        {
                            new ResearchCondition(
                                conditionFlag: ConditionFlag.Exists, 
                                conditionedResearchId: ResearchId.Revelators.RadioactiveChyme,
                                researchOwner: Location.Origin)
                        }),
                        new Validator(conditions: new List<Condition>
                        {
                            new BehaviourCondition(
                                conditionFlag: ConditionFlag.DoesNotExist, 
                                conditionedBehaviour: BehaviourId.Gorger.DiseaseBuff)
                        })
                    }),
                
                new Search(
                    id: EffectId.Gorger.DiseaseSearch,
                    shape: new Circle(radius: 1, ignoreRadius: 0),
                    height: SearchHeight.HighestPossible, 
                    filters: new List<IFilterItem>
                    {
                        new FilterGroup(
                            policy: Policy.Include, 
                            quantifier: Quantifier.Any, 
                            filters: new List<IFilterItem>
                            {
                                new SpecificFlag(value: FilterFlag.Player),
                                new SpecificFlag(value: FilterFlag.Ally),
                                new SpecificFlag(value: FilterFlag.Enemy),
                            }),
                        new FilterGroup(
                            policy: Policy.Include, 
                            quantifier: Quantifier.Any, 
                            filters: new List<IFilterItem>
                            {
                                new SpecificFlag(value: FilterFlag.Unit),
                            }),
                        new FilterGroup(
                            policy: Policy.Exclude,
                            quantifier: Quantifier.Any,
                            filters: new List<IFilterItem>
                            {
                                new SpecificCombatAttribute(ActorAttribute.Mechanical)
                            })
                    },
                    effects: new List<EffectId>
                    {
                        EffectId.Gorger.DiseaseApplyBehaviour
                    },
                    target: Location.Self),
                
                new Damage(
                    id: EffectId.Gorger.DiseaseDamage,
                    damageType: DamageType.Pure,
                    amount: new Amount(flat: 1),
                    target: Location.Self),

                new Damage(
                    id: EffectId.Camou.SilentAssassinOnHitDamage,
                    damageType: DamageType.Melee,
                    amount: new Amount(
                        flat: 0,
                        multiplier: 0.5f,
                        multiplierOf: AmountMultiplyOfFlag.MissingVitals,
                        multiplyTarget: Location.Entity),
                    validators: new List<Validator>
                    {
                        new ResultValidator(
                            searchEffect: EffectId.Camou.SilentAssassinSearchFriendly,
                            conditions: new List<Condition>
                            {
                                new Condition(conditionFlag: ConditionFlag.NoActorTargetsFound)
                            })
                    }),

                new ApplyBehaviour(
                    id: EffectId.Camou.SilentAssassinOnHitSilence,
                    behavioursToApply: new List<BehaviourId>
                    {
                        BehaviourId.Camou.SilentAssassinBuff
                    },
                    target: Location.Entity,
                    filters: new List<IFilterItem>
                    {
                        new SpecificFlag(value: FilterFlag.Enemy),
                        new SpecificFlag(value: FilterFlag.Unit)
                    },
                    validators: new List<Validator>
                    {
                        new ResultValidator(
                            searchEffect: EffectId.Camou.SilentAssassinSearchFriendly,
                            conditions: new List<Condition>
                            {
                                new Condition(conditionFlag: ConditionFlag.NoActorTargetsFound)
                            }),

                        new ResultValidator(
                            searchEffect: EffectId.Camou.SilentAssassinSearchEnemy,
                            conditions: new List<Condition>
                            {
                                new Condition(conditionFlag: ConditionFlag.NoActorTargetsFound)
                            })
                    }),

                new Search(
                    id: EffectId.Camou.SilentAssassinSearchFriendly,
                    shape: new Circle(radius: 4, ignoreRadius: 0),
                    height: SearchHeight.HighestPossible,
                    filters: new List<IFilterItem>
                    {
                        new FilterGroup(
                            policy: Policy.Include, 
                            quantifier: Quantifier.Any, 
                            filters: new List<IFilterItem>
                            {
                                new SpecificFlag(value: FilterFlag.Player),
                                new SpecificFlag(value: FilterFlag.Ally),
                            }),
                        new SpecificFlag(value: FilterFlag.Unit)
                    },
                    target: Location.Origin,
                    usedForValidator: true),

                new Search(
                    id: EffectId.Camou.SilentAssassinSearchEnemy,
                    shape: new Circle(radius: 4, ignoreRadius: 0),
                    height: SearchHeight.HighestPossible,
                    filters: new List<IFilterItem>
                    {
                        new SpecificFlag(value: FilterFlag.Enemy),
                        new SpecificFlag(value: FilterFlag.Unit)
                    },
                    target: Location.Entity,
                    usedForValidator: true),

                new Teleport(
                    id: EffectId.Camou.InfiltrationTeleport,
                    waitBefore: BehaviourId.Camou.InfiltrationWait,
                    validators: new List<Validator>
                    {
                        new Validator(conditions: new List<Condition>
                        {
                            new Condition(conditionFlag: ConditionFlag.TargetIsHighGround)
                        }),
                        new Validator(conditions: new List<Condition>
                        {
                            new Condition(conditionFlag: ConditionFlag.TargetIsUnoccupied)
                        })
                    }),

                new ApplyBehaviour(
                    id: EffectId.Camou.InfiltrationApplyBehaviour,
                    behavioursToApply: new List<BehaviourId>
                    {
                        BehaviourId.Camou.InfiltrationBuff
                    },
                    target: Location.Self),

                new CreateEntity(
                    id: EffectId.Shaman.WondrousGooCreateEntity,
                    entityToCreate: DoodadId.ShamanWondrousGoo,
                    initialEntityBehaviours: new List<BehaviourId>
                    {
                        BehaviourId.Shaman.WondrousGooFeatureWait
                    },
                    validators: new List<Validator>
                    {
                        new Validator(conditions: new List<Condition>
                        {
                            new Condition(conditionFlag: ConditionFlag.TargetIsLowGround)
                        })
                    },
                    target: Location.Point),

                new Search(
                    id: EffectId.Shaman.WondrousGooSearch,
                    shape: new Circle(radius: 0),
                    height: SearchHeight.OnlyLowGround,
                    filters: new List<IFilterItem>
                    {
                        new FilterGroup(
                            policy: Policy.Include, 
                            quantifier: Quantifier.Any, 
                            filters: new List<IFilterItem>
                            {
                                new SpecificFlag(value: FilterFlag.Player),
                                new SpecificFlag(value: FilterFlag.Ally),
                                new SpecificFlag(value: FilterFlag.Enemy)
                            }),
                        new SpecificFlag(value: FilterFlag.Unit)
                    },
                    triggerFlags: new List<SearchTriggerFlag>
                    {
                        SearchTriggerFlag.AppliedOnEveryAction,
                        SearchTriggerFlag.AppliedOnEnter,
                        SearchTriggerFlag.AppliedOnLanding
                    },
                    effects: new List<EffectId>
                    {
                        EffectId.Shaman.WondrousGooApplyBehaviour
                    },
                    target: Location.Self),

                new ApplyBehaviour(
                    id: EffectId.Shaman.WondrousGooApplyBehaviour,
                    behavioursToApply: new List<BehaviourId>
                    {
                        BehaviourId.Shaman.WondrousGooBuff
                    },
                    areaOfEffect: true),

                new ApplyBehaviour(
                    id: EffectId.Shaman.WondrousGooSpread,
                    behavioursToApply: new List<BehaviourId>
                    {
                        BehaviourId.Shaman.WondrousGooFeatureSpreadBuff
                    },
                    target: Location.Self),

                new Destroy(
                    id: EffectId.Shaman.WondrousGooDestroy),

                new Damage(
                    id: EffectId.Shaman.WondrousGooDamage,
                    damageType: DamageType.Pure,
                    amount: new Amount(flat: 3)),

                new CreateEntity(
                    id: EffectId.Pyre.CargoCreateEntity,
                    entityToCreate: DoodadId.PyreCargo,
                    initialEntityBehaviours: new List<BehaviourId>
                    {
                        BehaviourId.Pyre.CargoTether,
                        BehaviourId.Pyre.CargoWallOfFlamesBuff,
                        BehaviourId.Pyre.CargoDestroyBuff
                    }),

                new Destroy(
                    id: EffectId.Pyre.CargoDestroy,
                    target: Location.Self),

                new CreateEntity(
                    id: EffectId.Pyre.WallOfFlamesCreateEntity,
                    entityToCreate: DoodadId.PyreFlames,
                    initialEntityBehaviours: new List<BehaviourId>
                    {
                        BehaviourId.Pyre.WallOfFlamesBuff
                    },
                    target: Location.Point),

                new Destroy(
                    id: EffectId.Pyre.WallOfFlamesDestroy),

                // Units only: Pyre's cargo is judged as Pyre, so its damage is done to Pyre
                new Search(
                    id: EffectId.Pyre.WallOfFlamesSearch,
                    shape: new Circle(radius: 0),
                    height: SearchHeight.All,
                    filters: new List<IFilterItem>
                    {
                        new SpecificFlag(value: FilterFlag.Unit)
                    },
                    triggerFlags: new List<SearchTriggerFlag>
                    {
                        SearchTriggerFlag.AppliedOnEnter,
                        SearchTriggerFlag.AppliedOnActionStart
                    },
                    effects: new List<EffectId>
                    {
                        EffectId.Pyre.WallOfFlamesDamage
                    },
                    target: Location.Self),

                new Damage(
                    id: EffectId.Pyre.WallOfFlamesDamage,
                    damageType: DamageType.Melee,
                    amount: new Amount(flat: 5),
                    areaOfEffect: true),

                new ApplyBehaviour(
                    id: EffectId.Pyre.PhantomMenaceApplyBehaviour,
                    behavioursToApply: new List<BehaviourId>
                    {
                        BehaviourId.Pyre.PhantomMenaceBuff
                    },
                    target: Location.Self),

                new Search(
                    id: EffectId.BigBadBull.UnleashTheRageSearch,
                    shape: new Line(length: 1, ignoreLength: 0),
                    height: SearchHeight.OnlyLowGround,
                    filters: new List<IFilterItem>
                    {
                        new FilterGroup(
                            policy: Policy.Include, 
                            quantifier: Quantifier.Any, 
                            filters: new List<IFilterItem>
                            {
                                new SpecificFlag(value: FilterFlag.Player),
                                new SpecificFlag(value: FilterFlag.Ally),
                                new SpecificFlag(value: FilterFlag.Enemy)
                            }),
                        new SpecificFlag(value: FilterFlag.Unit)
                    },
                    effects: new List<EffectId>
                    {
                        EffectId.BigBadBull.UnleashTheRageDamage,
                        EffectId.BigBadBull.UnleashTheRageForce
                    },
                    target: Location.Point),

                new Damage(
                    id: EffectId.BigBadBull.UnleashTheRageDamage,
                    damageType: DamageType.OverrideMelee,
                    areaOfEffect: true),

                new Force(
                    id: EffectId.BigBadBull.UnleashTheRageForce,
                    @from: Location.Origin,
                    amount: 2,
                    onCollisionEffects: new List<EffectId>
                    {
                        EffectId.BigBadBull.UnleashTheRageForceDamage
                    }),

                new Damage(
                    id: EffectId.BigBadBull.UnleashTheRageForceDamage,
                    damageType: DamageType.Melee,
                    amount: new Amount(flat: 5),
                    areaOfEffect: true),

                new CreateEntity(
                    id: EffectId.Mummy.SpawnRoachCreateEntity,
                    entityToCreate: UnitId.Roach,
                    target: Location.Point),

                new ModifyAbility(
                    id: EffectId.Mummy.LeapOfHungerModifyAbility,
                    abilityToModify: AbilityId.Mummy.SpawnRoach,
                    modifiedAbility: AbilityId.Mummy.SpawnRoachModified),

                new ApplyBehaviour(
                    id: EffectId.Roach.DegradingCarapaceApplyBehaviour,
                    behavioursToApply: new List<BehaviourId>
                    {
                        BehaviourId.Roach.DegradingCarapaceBuff
                    },
                    target: Location.Self),

                new ApplyBehaviour(
                    id: EffectId.Roach.DegradingCarapacePeriodicApplyBehaviour,
                    behavioursToApply: new List<BehaviourId>
                    {
                        BehaviourId.Roach.DegradingCarapacePeriodicDamageBuff
                    },
                    target: Location.Self),

                new Damage(
                    id: EffectId.Roach.DegradingCarapaceSelfDamage,
                    damageType: DamageType.Pure,
                    amount: new Amount(flat: 1)),

                new Damage(
                    id: EffectId.Roach.CorrosiveSpitDamage,
                    damageType: DamageType.Ranged,
                    amount: new Amount(flat: 6),
                    bonusTo: ActorAttribute.Mechanical,
                    bonusAmount: new Amount(flat: 8),
                    target: Location.Entity,
                    filters: new List<IFilterItem>
                    {
                        new FilterGroup(
                            policy: Policy.Include, 
                            quantifier: Quantifier.Any, 
                            filters: new List<IFilterItem>
                            {
                                new SpecificFlag(value: FilterFlag.Structure),
                                new SpecificFlag(value: FilterFlag.Unit),
                            }),
                        new SpecificFlag(value: FilterFlag.Enemy)
                    }),

                new ApplyBehaviour(
                    id: EffectId.Parasite.ParalysingGraspApplyBehaviour,
                    behavioursToApply: new List<BehaviourId>
                    {
                        BehaviourId.Parasite.ParalysingGraspTether,
                        BehaviourId.Parasite.ParalysingGraspBuff
                    },
                    target: Location.Entity,
                    filters: new List<IFilterItem>
                    {
                        new SpecificFlag(value: FilterFlag.Enemy),
                        new SpecificFlag(value: FilterFlag.Unit)
                    },
                    behaviourOwner: null,
                    validators: new List<Validator>
                    {
                        new Validator(conditions: new List<Condition>
                        {
                            new BehaviourCondition(
                                conditionFlag: ConditionFlag.DoesNotExist,
                                conditionedBehaviour: BehaviourId.Parasite.ParalysingGraspTether)
                        }),
                        new Validator(conditions: new List<Condition>
                        {
                            new BehaviourCondition(
                                conditionFlag: ConditionFlag.DoesNotExist,
                                conditionedBehaviour: BehaviourId.Parasite.ParalysingGraspSelfBuff)
                        }),
                        new Validator(conditions: new List<Condition>
                        {
                            new BehaviourCondition(
                                conditionFlag: ConditionFlag.DoesNotExist,
                                conditionedBehaviour: BehaviourId.Parasite.ParalysingGraspBuff,
                                behaviourOwner: Location.Self)
                        })
                    }),

                new ApplyBehaviour(
                    id: EffectId.Parasite.ParalysingGraspApplySelfBehaviour,
                    behavioursToApply: new List<BehaviourId>
                    {
                        BehaviourId.Parasite.ParalysingGraspSelfBuff
                    },
                    target: Location.Source,
                    filters: new List<IFilterItem>
                    {
                        new SpecificFlag(value: FilterFlag.Unit)
                    },
                    behaviourOwner: null,
                    validators: new List<Validator>
                    {
                        new Validator(conditions: new List<Condition>
                        {
                            new BehaviourCondition(
                                conditionFlag: ConditionFlag.DoesNotExist,
                                conditionedBehaviour: BehaviourId.Parasite.ParalysingGraspSelfBuff)
                        })
                    }),

                new Search(
                    id: EffectId.Horrior.ExpertFormationSearch,
                    shape: new Circle(radius: 1),
                    height: SearchHeight.HighestPossible,
                    filters: new List<IFilterItem>
                    {
                        new FilterGroup(
                            policy: Policy.Include, 
                            quantifier: Quantifier.Any, 
                            filters: new List<IFilterItem>
                            {
                                new SpecificFlag(value: FilterFlag.Player),
                                new SpecificFlag(value: FilterFlag.Ally),
                            }),
                        new SpecificEntity(value: UnitId.Horrior),
                        new FilterGroup(
                            policy: Policy.Exclude,
                            quantifier: Quantifier.Any,
                            filters: new List<IFilterItem>
                            {
                                new SpecificFlag(value: FilterFlag.Self)
                            })
                    },
                    triggerFlags: new List<SearchTriggerFlag>
                    {
                        SearchTriggerFlag.AppliedOnEnter,
                        SearchTriggerFlag.AppliedOnEveryAction,
                        SearchTriggerFlag.AppliedOnPlanningPhaseStart,
                        SearchTriggerFlag.RemovedOnExit,
                    },
                    effects: new List<EffectId>
                    {
                        EffectId.Horrior.ExpertFormationApplyBehaviour
                    },
                    target: Location.Self),

                new ApplyBehaviour(
                    id: EffectId.Horrior.ExpertFormationApplyBehaviour,
                    behavioursToApply: new List<BehaviourId>
                    {
                        BehaviourId.Horrior.ExpertFormationBuff
                    }),

                new ApplyBehaviour(
                    id: EffectId.Horrior.MountApplyBehaviour,
                    behavioursToApply: new List<BehaviourId>
                    {
                        BehaviourId.Horrior.MountWait,
                        BehaviourId.Horrior.MountingBuff
                    },
                    target: Location.Self),

                new CreateEntity(
                    id: EffectId.Horrior.MountCreateEntity,
                    entityToCreate: UnitId.Surfer,
                    replaces: true),

                new ApplyBehaviour(
                    id: EffectId.Marksman.CriticalMarkApplyBehaviour,
                    behavioursToApply: new List<BehaviourId>
                    {
                        BehaviourId.Marksman.CriticalMarkBuff
                    },
                    target: Location.Entity,
                    filters: new List<IFilterItem>
                    {
                        new SpecificFlag(value: FilterFlag.Enemy),
                        new SpecificFlag(value: FilterFlag.Unit)
                    }),

                new Damage(
                    id: EffectId.Marksman.CriticalMarkDamage,
                    damageType: DamageType.Melee,
                    amount: new Amount(flat: 5),
                    bonusTo: null,
                    bonusAmount: null,
                    target: Location.Self),

                new ApplyBehaviour(
                    id: EffectId.Surfer.DismountApplyBehaviour,
                    behavioursToApply: new List<BehaviourId>
                    {
                        BehaviourId.Surfer.DismountBuff
                    },
                    target: Location.Self),

                new CreateEntity(
                    id: EffectId.Surfer.DismountCreateEntity,
                    entityToCreate: UnitId.Horrior,
                    fallbackDistance: 3),

                new ApplyBehaviour(
                    id: EffectId.Mortar.DeadlyAmmunitionApplyBehaviour,
                    behavioursToApply: new List<BehaviourId>
                    {
                        BehaviourId.Mortar.DeadlyAmmunitionAmmunition
                    },
                    target: Location.Self),

                new Search(
                    id: EffectId.Mortar.DeadlyAmmunitionSearch,
                    shape: new Circle(radius: 1, ignoreRadius: -1),
                    height: SearchHeight.All,
                    filters: new List<IFilterItem>
                    {
                        new FilterGroup(
                            policy: Policy.Include, 
                            quantifier: Quantifier.Any, 
                            filters: new List<IFilterItem>
                            {
                                new SpecificFlag(value: FilterFlag.Player),
                                new SpecificFlag(value: FilterFlag.Ally),
                                new SpecificFlag(value: FilterFlag.Enemy)
                            }),
                        new SpecificFlag(value: FilterFlag.Unit),
                        new FilterGroup(
                            policy: Policy.Exclude,
                            quantifier: Quantifier.Any,
                            filters: new List<IFilterItem>
                            {
                                new SpecificFlag(value: FilterFlag.Self)
                            })
                    },
                    effects: new List<EffectId>
                    {
                        EffectId.Mortar.DeadlyAmmunitionDamage
                    },
                    target: Location.Entity),

                new Damage(
                    id: EffectId.Mortar.DeadlyAmmunitionDamage,
                    damageType: DamageType.OverrideRanged,
                    areaOfEffect: true),

                new ApplyBehaviour(
                    id: EffectId.Mortar.ReloadApplyBehaviour,
                    behavioursToApply: new List<BehaviourId>
                    {
                        BehaviourId.Mortar.ReloadBuff
                    },
                    target: Location.Self),

                new Reload(
                    id: EffectId.Mortar.ReloadReload,
                    ammunitionToTarget: BehaviourId.Mortar.DeadlyAmmunitionAmmunition,
                    target: Location.Self),

                new ApplyBehaviour(
                    id: EffectId.Mortar.PiercingBlastApplyBehaviour,
                    behavioursToApply: new List<BehaviourId>
                    {
                        BehaviourId.Mortar.PiercingBlastBuff
                    },
                    target: Location.Self),

                new ApplyBehaviour(
                    id: EffectId.Hawk.TacticalGogglesApplyBehaviour,
                    behavioursToApply: new List<BehaviourId>
                    {
                        BehaviourId.Hawk.TacticalGogglesBuff
                    },
                    target: Location.Self),

                new ApplyBehaviour(
                    id: EffectId.Hawk.LeadershipApplyBehaviour,
                    behavioursToApply: new List<BehaviourId>
                    {
                        BehaviourId.Hawk.LeadershipBuff
                    },
                    target: Location.Entity,
                    filters: new List<IFilterItem>
                    {
                        new FilterGroup(
                            policy: Policy.Include, 
                            quantifier: Quantifier.Any, 
                            filters: new List<IFilterItem>
                            {
                                new SpecificFlag(value: FilterFlag.Player),
                                new SpecificFlag(value: FilterFlag.Ally),
                            }),
                        new SpecificFlag(value: FilterFlag.Unit),
                        new SpecificCombatAttribute(ActorAttribute.Ranged)
                    }),

                new Search(
                    id: EffectId.Hawk.LeadershipSourceSearch,
                    shape: new Circle(radius: 1),
                    height: SearchHeight.All,
                    filters: new List<IFilterItem>
                    {
                        new SpecificFlag(FilterFlag.Source)
                    },
                    target: Location.Self,
                    usedForValidator: true),

                new Search(
                    id: EffectId.Hawk.HealthKitSearch,
                    shape: new Circle(radius: 1),
                    height: SearchHeight.All,
                    filters: new List<IFilterItem>
                    {
                        new FilterGroup(
                            policy: Policy.Include, 
                            quantifier: Quantifier.Any, 
                            filters: new List<IFilterItem>
                            {
                                new SpecificFlag(value: FilterFlag.Player),
                                new SpecificFlag(value: FilterFlag.Ally),
                            }),
                        new SpecificFlag(value: FilterFlag.Unit),
                        new FilterGroup(
                            policy: Policy.Exclude,
                            quantifier: Quantifier.Any,
                            filters: new List<IFilterItem>
                            {
                                new SpecificFlag(value: FilterFlag.Self)
                            })
                    },
                    triggerFlags: new List<SearchTriggerFlag>
                    {
                        SearchTriggerFlag.AppliedOnPlanningPhaseStart
                    },
                    effects: new List<EffectId>
                    {
                        EffectId.Hawk.HealthKitHeal
                    },
                    target: Location.Self),

                new Heal(
                    id: EffectId.Hawk.HealthKitHeal,
                    statType: StatType.Health,
                    amount: new Amount(1)),

                new ApplyBehaviour(
                    id: EffectId.Engineer.OperateApplyBehaviour,
                    behavioursToApply: new List<BehaviourId>
                    {
                        BehaviourId.Engineer.OperateBuff
                    },
                    target: Location.Entity,
                    filters: new List<IFilterItem>
                    {
                        new FilterGroup(
                            policy: Policy.Include, 
                            quantifier: Quantifier.Any, 
                            filters: new List<IFilterItem>
                            {
                                new SpecificEntity(value: UnitId.Cannon),
                                new SpecificEntity(value: UnitId.Ballista),
                                new SpecificEntity(value: UnitId.Radar),
                                new SpecificEntity(value: UnitId.Vessel),
                            }),
                        // Decided: own and allied machines only
                        new FilterGroup(
                            policy: Policy.Include, 
                            quantifier: Quantifier.Any, 
                            filters: new List<IFilterItem>
                            {
                                new SpecificFlag(value: FilterFlag.Player),
                                new SpecificFlag(value: FilterFlag.Ally),
                            }),
                        new SpecificFlag(value: FilterFlag.Unit)
                    },
                    behaviourOwner: null,
                    validators: new List<Validator>
                    {
                        new Validator(conditions: new List<Condition>
                        {
                            new Condition(conditionFlag: ConditionFlag.TargetIsCompleted)
                        }),
                        // Not fully operated yet: each machine is born with its buff, gone at its number of operators
                        new Validator(conditions: new List<Condition>
                        {
                            new BehaviourCondition(
                                conditionFlag: ConditionFlag.Exists,
                                conditionedBehaviour: BehaviourId.Cannon.MachineBuff),
                            new BehaviourCondition(
                                conditionFlag: ConditionFlag.Exists,
                                conditionedBehaviour: BehaviourId.Ballista.MachineBuff),
                            new BehaviourCondition(
                                conditionFlag: ConditionFlag.Exists,
                                conditionedBehaviour: BehaviourId.Radar.MachineBuff),
                            new BehaviourCondition(
                                conditionFlag: ConditionFlag.Exists,
                                conditionedBehaviour: BehaviourId.Vessel.MachineBuff)
                        })
                    }),

                new ModifyCounter(
                    id: EffectId.Engineer.OperateModifyCounter,
                    countersToModify: new List<BehaviourId>
                    {
                        BehaviourId.Cannon.MachineCounter,
                        BehaviourId.Ballista.MachineCounter,
                        BehaviourId.Radar.MachineCounter,
                        BehaviourId.Vessel.MachineCounter
                    },
                    change: Change.AddCurrent,
                    amount: 1,
                    target: Location.Self),

                // Decided: an operating Engineer leaves the game without dying.
                new Destroy(
                    id: EffectId.Engineer.OperateDestroy,
                    target: Location.Origin,
                    ignoreOnDeath: true),

                new ApplyBehaviour(
                    id: EffectId.Engineer.RepairStructureApplyBehaviour,
                    behavioursToApply: new List<BehaviourId>
                    {
                        BehaviourId.Engineer.RepairStructureOrMachineBuff
                    },
                    target: Location.Entity,
                    filters: new List<IFilterItem>
                    {
                        new FilterGroup(
                            policy: Policy.Include, 
                            quantifier: Quantifier.Any, 
                            filters: new List<IFilterItem>
                            {
                                new SpecificFlag(value: FilterFlag.Player),
                                new SpecificFlag(value: FilterFlag.Ally),
                            }),
                        new SpecificFlag(value: FilterFlag.Structure)
                    },
                    behaviourOwner: null,
                    validators: new List<Validator>
                    {
                        new Validator(conditions: new List<Condition>
                        {
                            new Condition(conditionFlag: ConditionFlag.TargetDoesNotHaveFullHealth)
                        })
                    }),

                new ApplyBehaviour(
                    id: EffectId.Engineer.RepairMachineApplyBehaviour,
                    behavioursToApply: new List<BehaviourId>
                    {
                        BehaviourId.Engineer.RepairStructureOrMachineBuff
                    },
                    target: Location.Entity,
                    filters: new List<IFilterItem>
                    {
                        new FilterGroup(
                            policy: Policy.Include, 
                            quantifier: Quantifier.Any, 
                            filters: new List<IFilterItem>
                            {
                                new SpecificEntity(value: UnitId.Cannon),
                                new SpecificEntity(value: UnitId.Ballista),
                                new SpecificEntity(value: UnitId.Radar),
                                new SpecificEntity(value: UnitId.Vessel),
                            }),
                        new FilterGroup(
                            policy: Policy.Include, 
                            quantifier: Quantifier.Any, 
                            filters: new List<IFilterItem>
                            {
                                new SpecificFlag(value: FilterFlag.Player),
                                new SpecificFlag(value: FilterFlag.Ally),
                            }),
                        new SpecificFlag(value: FilterFlag.Unit)
                    },
                    behaviourOwner: null,
                    validators: new List<Validator>
                    {
                        new Validator(conditions: new List<Condition>
                        {
                            new Condition(conditionFlag: ConditionFlag.TargetDoesNotHaveFullHealth)
                        })
                    }),

                new ApplyBehaviour(
                    id: EffectId.Engineer.RepairHorriorApplyBehaviour,
                    behavioursToApply: new List<BehaviourId>
                    {
                        BehaviourId.Engineer.RepairHorriorBuff
                    },
                    target: Location.Entity,
                    filters: new List<IFilterItem>
                    {
                        new FilterGroup(
                            policy: Policy.Include, 
                            quantifier: Quantifier.Any, 
                            filters: new List<IFilterItem>
                            {
                                new SpecificFlag(value: FilterFlag.Player),
                                new SpecificFlag(value: FilterFlag.Ally),
                            }),
                        new SpecificEntity(value: UnitId.Horrior)
                    },
                    behaviourOwner: null,
                    validators: new List<Validator>
                    {
                        new Validator(conditions: new List<Condition>
                        {
                            new BehaviourCondition(
                                conditionFlag: ConditionFlag.Exists,
                                conditionedBehaviour: BehaviourId.Horrior.MountWait)
                        })
                    }),

                new ApplyBehaviour(
                    id: EffectId.Engineer.RepairApplyBehaviourSelf,
                    behavioursToApply: new List<BehaviourId>
                    {
                        BehaviourId.Engineer.RepairWait
                    },
                    target: Location.Origin),

                new ApplyBehaviour(
                    id: EffectId.Cannon.MachineApplyBehaviour,
                    behavioursToApply: new List<BehaviourId>
                    {
                        BehaviourId.Cannon.MachineCounter,
                        BehaviourId.Cannon.MachineBuff
                    },
                    target: Location.Self),

                new RemoveBehaviour(
                    id: EffectId.Cannon.MachineRemoveBehaviour,
                    behavioursToRemove: new List<BehaviourId>
                    {
                        BehaviourId.Cannon.MachineBuff
                    },
                    target: Location.Self),

                new CreateEntity(
                    id: EffectId.Cannon.HeatUpCreateEntity,
                    entityToCreate: DoodadId.CannonHeatUpDangerZone,
                    initialEntityBehaviours: new List<BehaviourId>
                    {
                        BehaviourId.Cannon.HeatUpDangerZoneBuff
                    },
                    target: Location.Point),

                new ApplyBehaviour(
                    id: EffectId.Cannon.HeatUpApplyWaitBehaviour,
                    behavioursToApply: new List<BehaviourId>
                    {
                        BehaviourId.Cannon.HeatUpWait
                    },
                    target: Location.Origin,
                    filters: new List<IFilterItem>
                    {
                        new FilterGroup(
                            policy: Policy.Include, 
                            quantifier: Quantifier.Any, 
                            filters: new List<IFilterItem>
                            {
                                new SpecificFlag(value: FilterFlag.Player),
                                new SpecificFlag(value: FilterFlag.Ally),
                            }),
                        new SpecificFlag(value: FilterFlag.Unit)
                    }),

                new Search(
                    id: EffectId.Cannon.HeatUpSearch,
                    shape: new Circle(radius: 0),
                    height: SearchHeight.All,
                    filters: new List<IFilterItem>
                    {
                        new FilterGroup(
                            policy: Policy.Include, 
                            quantifier: Quantifier.Any, 
                            filters: new List<IFilterItem>
                            {
                                new SpecificFlag(value: FilterFlag.Player),
                                new SpecificFlag(value: FilterFlag.Ally),
                                new SpecificFlag(value: FilterFlag.Enemy)
                            }),
                        new FilterGroup(
                            policy: Policy.Include, 
                            quantifier: Quantifier.Any, 
                            filters: new List<IFilterItem>
                            {
                                new SpecificFlag(value: FilterFlag.Unit),
                                new SpecificFlag(value: FilterFlag.Structure)
                            })
                    },
                    effects: new List<EffectId>
                    {
                        EffectId.Cannon.HeatUpDamage
                    },
                    target: Location.Self),

                new Damage(
                    id: EffectId.Cannon.HeatUpDamage,
                    damageType: DamageType.OverrideRanged,
                    areaOfEffect: true),

                new Destroy(
                    id: EffectId.Cannon.HeatUpDestroy,
                    target: Location.Self,
                    blocksBehaviours: true),

                new RemoveBehaviour(
                    id: EffectId.Cannon.HeatUpRemoveBehaviour,
                    behavioursToRemove: new List<BehaviourId>
                    {
                        BehaviourId.Cannon.HeatUpWait
                    },
                    target: Location.Origin,
                    filters: new List<IFilterItem>
                    {
                        new FilterGroup(
                            policy: Policy.Include, 
                            quantifier: Quantifier.Any, 
                            filters: new List<IFilterItem>
                            {
                                new SpecificFlag(value: FilterFlag.Player),
                                new SpecificFlag(value: FilterFlag.Ally),
                            }),
                        new SpecificFlag(value: FilterFlag.Unit)
                    }),

                new ApplyBehaviour(
                    id: EffectId.Ballista.MachineApplyBehaviour,
                    behavioursToApply: new List<BehaviourId>
                    {
                        BehaviourId.Ballista.MachineCounter,
                        BehaviourId.Ballista.MachineBuff
                    },
                    target: Location.Self),

                new RemoveBehaviour(
                    id: EffectId.Ballista.MachineRemoveBehaviour,
                    behavioursToRemove: new List<BehaviourId>
                    {
                        BehaviourId.Ballista.MachineBuff
                    },
                    target: Location.Self),

                new Damage(
                    id: EffectId.Ballista.AimDamage,
                    damageType: DamageType.OverrideRanged,
                    amount: null,
                    bonusTo: null,
                    bonusAmount: null,
                    target: Location.Entity,
                    filters: new List<IFilterItem>
                    {
                        new FilterGroup(
                            policy: Policy.Include, 
                            quantifier: Quantifier.Any, 
                            filters: new List<IFilterItem>
                            {
                                new SpecificFlag(value: FilterFlag.Structure),
                                new SpecificFlag(value: FilterFlag.Unit)
                            }),
                        new SpecificFlag(value: FilterFlag.Enemy)
                    },
                    validators: new List<Validator>
                    {
                        new Validator(conditions: new List<Condition>
                        {
                            new BehaviourCondition(
                                conditionFlag: ConditionFlag.Exists,
                                conditionedBehaviour: BehaviourId.Ballista.AimBuff,
                                behaviourOwner: Location.Origin)
                        })
                    }),

                new ApplyBehaviour(
                    id: EffectId.Ballista.AimApplyBehaviour,
                    behavioursToApply: new List<BehaviourId>
                    {
                        BehaviourId.Ballista.AimBuff
                    },
                    target: Location.Entity,
                    filters: new List<IFilterItem>
                    {
                        new FilterGroup(
                            policy: Policy.Include, 
                            quantifier: Quantifier.Any, 
                            filters: new List<IFilterItem>
                            {
                                new SpecificFlag(value: FilterFlag.Structure),
                                new SpecificFlag(value: FilterFlag.Unit)
                            }),
                        new SpecificFlag(value: FilterFlag.Enemy)
                    },
                    behaviourOwner: Location.Origin),

                new ApplyBehaviour(
                    id: EffectId.Radar.MachineApplyBehaviour,
                    behavioursToApply: new List<BehaviourId>
                    {
                        BehaviourId.Radar.MachineCounter,
                        BehaviourId.Radar.MachineBuff
                    },
                    target: Location.Self),

                new RemoveBehaviour(
                    id: EffectId.Radar.MachineRemoveBehaviour,
                    behavioursToRemove: new List<BehaviourId>
                    {
                        BehaviourId.Radar.MachineBuff
                    },
                    target: Location.Self),

                new CreateEntity(
                    id: EffectId.Radar.ResonatingSweepCreateEntity,
                    entityToCreate: DoodadId.RadarResonatingSweep,
                    initialEntityBehaviours: new List<BehaviourId>
                    {
                        BehaviourId.Radar.ResonatingSweepBuff
                    },
                    target: Location.Point),

                new Destroy(
                    id: EffectId.Radar.ResonatingSweepDestroy,
                    target: Location.Self),

                new Search(
                    id: EffectId.Radar.RadioLocationSearch,
                    shape: new Circle(radius: 15, ignoreRadius: 0),
                    height: SearchHeight.All,
                    filters: new List<IFilterItem>
                    {
                        new SpecificFlag(value: FilterFlag.Enemy),
                        new SpecificFlag(value: FilterFlag.Unit)
                    },
                    triggerFlags: new List<SearchTriggerFlag>
                    {
                        SearchTriggerFlag.AppliedOnPlanningPhaseStart
                    },
                    effects: new List<EffectId>
                    {
                        EffectId.Radar.RadioLocationCreateEntity
                    },
                    target: Location.Self),

                // Decided: one dot in the middle of the unit, whatever its size
                new CreateEntity(
                    id: EffectId.Radar.RadioLocationCreateEntity,
                    entityToCreate: DoodadId.RadarRedDot,
                    initialEntityBehaviours: new List<BehaviourId>
                    {
                        BehaviourId.Radar.RadioLocationFeatureBuff
                    },
                    target: Location.Entity),

                new Destroy(
                    id: EffectId.Radar.RadioLocationDestroy,
                    target: Location.Self),

                new ApplyBehaviour(
                    id: EffectId.Vessel.MachineApplyBehaviour,
                    behavioursToApply: new List<BehaviourId>
                    {
                        BehaviourId.Vessel.MachineCounter,
                        BehaviourId.Vessel.MachineBuff
                    },
                    target: Location.Self),

                new RemoveBehaviour(
                    id: EffectId.Vessel.MachineRemoveBehaviour,
                    behavioursToRemove: new List<BehaviourId>
                    {
                        BehaviourId.Vessel.MachineBuff
                    },
                    target: Location.Self),

                new Search(
                    id: EffectId.Vessel.AbsorbentFieldSearch,
                    shape: new Circle(radius: 3),
                    height: SearchHeight.All,
                    filters: new List<IFilterItem>
                    {
                        new FilterGroup(
                            policy: Policy.Include, 
                            quantifier: Quantifier.Any, 
                            filters: new List<IFilterItem>
                            {
                                new SpecificFlag(value: FilterFlag.Player),
                                new SpecificFlag(value: FilterFlag.Ally),
                            }),
                        new SpecificFlag(value: FilterFlag.Unit),
                        new FilterGroup(
                            policy: Policy.Exclude,
                            quantifier: Quantifier.Any,
                            filters: new List<IFilterItem>
                            {
                                new SpecificFlag(value: FilterFlag.Self)
                            })
                    },
                    triggerFlags: new List<SearchTriggerFlag>
                    {
                        SearchTriggerFlag.AppliedOnEnter,
                        SearchTriggerFlag.AppliedOnPlanningPhaseStart,
                        SearchTriggerFlag.AppliedOnActionPhaseStart,
                        SearchTriggerFlag.RemovedOnExit
                    },
                    effects: new List<EffectId>
                    {
                        EffectId.Vessel.AbsorbentFieldApplyBehaviour
                    },
                    target: Location.Self),

                new ApplyBehaviour(
                    id: EffectId.Vessel.AbsorbentFieldApplyBehaviour,
                    behavioursToApply: new List<BehaviourId>
                    {
                        BehaviourId.Vessel.AbsorbentFieldInterceptDamage
                    },
                    target: Location.Entity,
                    filters: new List<IFilterItem>
                    {
                        new FilterGroup(
                            policy: Policy.Include, 
                            quantifier: Quantifier.Any, 
                            filters: new List<IFilterItem>
                            {
                                new SpecificFlag(value: FilterFlag.Player),
                                new SpecificFlag(value: FilterFlag.Ally),
                            }),
                        new SpecificFlag(value: FilterFlag.Unit)
                    },
                    behaviourOwner: Location.Origin),

                new CreateEntity(
                    id: EffectId.Vessel.FortifyCreateEntity,
                    entityToCreate: DoodadId.VesselFortification,
                    initialEntityBehaviours: new List<BehaviourId>
                    {
                        BehaviourId.Vessel.FortifyDestroyBuff
                    }),

                new Destroy(
                    id: EffectId.Vessel.FortifyDestroy,
                    target: Location.Self),

                new Search(
                    id: EffectId.Vessel.FortifySearch,
                    shape: new Circle(radius: 3),
                    height: SearchHeight.All,
                    filters: new List<IFilterItem>
                    {
                        new FilterGroup(
                            policy: Policy.Include, 
                            quantifier: Quantifier.Any, 
                            filters: new List<IFilterItem>
                            {
                                new SpecificFlag(value: FilterFlag.Player),
                                new SpecificFlag(value: FilterFlag.Ally),
                            }),
                        new SpecificFlag(value: FilterFlag.Unit)
                    },
                    triggerFlags: new List<SearchTriggerFlag>
                    {
                        SearchTriggerFlag.AppliedOnEnter,
                        SearchTriggerFlag.RemovedOnExit
                    },
                    effects: new List<EffectId>
                    {
                        EffectId.Vessel.FortifyApplyBehaviour
                    },
                    target: Location.Self),

                new ApplyBehaviour(
                    id: EffectId.Vessel.FortifyApplyBehaviour,
                    behavioursToApply: new List<BehaviourId>
                    {
                        BehaviourId.Vessel.FortifyBuff
                    },
                    target: Location.Entity,
                    filters: new List<IFilterItem>
                    {
                        new FilterGroup(
                            policy: Policy.Include, 
                            quantifier: Quantifier.Any, 
                            filters: new List<IFilterItem>
                            {
                                new SpecificFlag(value: FilterFlag.Player),
                                new SpecificFlag(value: FilterFlag.Ally),
                            }),
                        new SpecificFlag(value: FilterFlag.Unit)
                    }),

                new ApplyBehaviour(
                    id: EffectId.Omen.RenditionPlacementApplyBehaviour,
                    behavioursToApply: new List<BehaviourId>
                    {
                        BehaviourId.Omen.RenditionPlacementBuff
                    },
                    target: Location.Entity,
                    filters: new List<IFilterItem>
                    {
                        new SpecificFlag(value: FilterFlag.Enemy),
                        new SpecificFlag(value: FilterFlag.Unit)
                    },
                    waitForInitialEffects: true),

                new CreateEntity(
                    id: EffectId.Omen.RenditionPlacementCreateEntity,
                    entityToCreate: DoodadId.OmenRendition,
                    initialEntityBehaviours: new List<BehaviourId>
                    {
                        BehaviourId.Omen.RenditionInterceptDamage,
                        BehaviourId.Omen.RenditionBuffDeath,
                        // Order is important, death check should happen first through the FinalEffect, because 
                        // the timer check disables any further Behaviours when it goes through the destroy
                        BehaviourId.Omen.RenditionBuffTimer
                    },
                    behaviourOwner: Location.Self,
                    target: Location.Point),

                new Destroy(
                    id: EffectId.Omen.RenditionDestroy,
                    target: Location.Self,
                    validators: null,
                    blocksBehaviours: true),

                new Search(
                    id: EffectId.Omen.RenditionSearch,
                    shape: new Circle(radius: 1),
                    height: SearchHeight.All,
                    filters: new List<IFilterItem>
                    {
                        new FilterGroup(
                            policy: Policy.Include, 
                            quantifier: Quantifier.Any, 
                            filters: new List<IFilterItem>
                            {
                                new SpecificFlag(value: FilterFlag.Player),
                                new SpecificFlag(value: FilterFlag.Ally),
                            }),
                        new SpecificFlag(value: FilterFlag.Unit),
                        new FilterGroup(
                            policy: Policy.Exclude,
                            quantifier: Quantifier.Any,
                            filters: new List<IFilterItem>
                            {
                                new SpecificFlag(value: FilterFlag.Source)
                            })
                    },
                    effects: new List<EffectId>
                    {
                        EffectId.Omen.RenditionDamage,
                        EffectId.Omen.RenditionApplyBehaviourSlow
                    },
                    target: Location.Source),

                new Damage(
                    id: EffectId.Omen.RenditionDamage,
                    damageType: DamageType.Melee,
                    amount: new Amount(flat: 10),
                    areaOfEffect: true),

                new ApplyBehaviour(
                    id: EffectId.Omen.RenditionApplyBehaviourSlow,
                    behavioursToApply: new List<BehaviourId>
                    {
                        BehaviourId.Omen.RenditionBuffSlow
                    })

                #endregion
            };
        }
    }
}