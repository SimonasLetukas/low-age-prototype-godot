using LowAgeCommon;

namespace LowAgeData.Collections
{
    public static class FactionsCollection
    {
        public static List<Faction> Get()
        {
            return new List<Faction>
            {
                new Faction(id: FactionId.Revelators,
                    displayName: nameof(FactionId.Revelators).CamelCaseToWords(),
                    description: "Mutant war chiefs who thrive on skirmishes and quick counterattacks. Each new unit " +
                                 "takes up Population and is armed with Weapons from the storage. Revelators lose " +
                                 "when their Leader dies.",
                    availableResources: new List<ResourceId>
                    {
                        ResourceId.Scraps,
                        ResourceId.Celestium,
                        ResourceId.Population,
                        ResourceId.MeleeWeapon,
                        ResourceId.RangedWeapon,
                        ResourceId.SpecialWeapon,
                        ResourceId.WeaponStorage
                    },
                    startingSetups: new List<StartingSetup>
                    {
                        new StartingSetup(id: StartingSetupId.Standard,
                            displayName: nameof(StartingSetupId.Standard).CamelCaseToWords(),
                            description: "What a game is meant to start with.",
                            entities: new List<EntityId>
                            {
                                StructureId.Citadel,
                                UnitId.Leader,
                                UnitId.Slave,
                                UnitId.Slave,
                                UnitId.Slave,
                                UnitId.Slave,
                                UnitId.Slave,
                                UnitId.Slave
                            },
                            bonusResources: new List<Payment>
                            {
                                new Payment(resource: ResourceId.Scraps, amount: 17),
                                new Payment(resource: ResourceId.MeleeWeapon, amount: 4)
                            }),
                        new StartingSetup(id: StartingSetupId.Everything,
                            displayName: nameof(StartingSetupId.Everything).CamelCaseToWords(),
                            description: "Everything the faction has, for testing.",
                            // Decided: without the Barricade, whose spikes hurt the units next to it before turn 1
                            entities: new List<EntityId>
                            {
                                StructureId.Citadel,
                                StructureId.Hut,
                                StructureId.Obelisk,
                                StructureId.Workshop,
                                StructureId.Alchemy,
                                StructureId.Fletcher,
                                StructureId.Smith,
                                StructureId.Depot,
                                StructureId.Outpost,
                                StructureId.Shack,
                                UnitId.Leader,
                                UnitId.Parasite,
                                UnitId.Slave,
                                UnitId.Quickdraw,
                                UnitId.Gorger,
                                UnitId.Camou,
                                UnitId.Shaman,
                                UnitId.Pyre,
                                UnitId.BigBadBull,
                                UnitId.Mummy,
                                UnitId.Roach
                            },
                            bonusResources: new List<Payment>
                            {
                                new Payment(resource: ResourceId.Scraps, amount: 17),
                                new Payment(resource: ResourceId.MeleeWeapon, amount: 4)
                            })
                    }),

                new Faction(id: FactionId.Uee,
                    displayName: nameof(FactionId.Uee).CamelCaseToWords().ToUpper(),
                    description: "Disciplined engineers who win by supply lines and superior technology. Most of " +
                                 "their structures depend on Power from the core, whose upgrades unlock better units " +
                                 "and research. UEE loses when its core is destroyed.",
                    availableResources: new List<ResourceId>
                    {
                        ResourceId.Scraps,
                        ResourceId.Celestium,
                        ResourceId.Faith
                    },
                    startingSetups: new List<StartingSetup>
                    {
                        new StartingSetup(id: StartingSetupId.Standard,
                            displayName: nameof(StartingSetupId.Standard).CamelCaseToWords(),
                            description: "What a game is meant to start with.",
                            entities: new List<EntityId>
                            {
                                StructureId.BatteryCore,
                                UnitId.Marksman,
                                UnitId.Horrior
                            },
                            bonusResources: new List<Payment>
                            {
                                new Payment(resource: ResourceId.Scraps, amount: 17)
                            }),
                        new StartingSetup(id: StartingSetupId.Everything,
                            displayName: nameof(StartingSetupId.Everything).CamelCaseToWords(),
                            description: "Everything the faction has, for testing.",
                            // Without the Ballista, which has to stand on a tower
                            entities: new List<EntityId>
                            {
                                StructureId.BatteryCore,
                                StructureId.FusionCore,
                                StructureId.CelestiumCore,
                                StructureId.Collector,
                                StructureId.Extractor,
                                StructureId.Factory,
                                StructureId.Laboratory,
                                StructureId.MilitaryBase,
                                StructureId.Gate,
                                StructureId.Bastion,
                                StructureId.Stairs,
                                StructureId.Armoury,
                                StructureId.Temple,
                                StructureId.PowerPole,
                                StructureId.Wall,
                                StructureId.Watchtower,
                                UnitId.Engineer,
                                UnitId.Engineer,
                                UnitId.Engineer,
                                UnitId.Marksman,
                                UnitId.Horrior,
                                UnitId.Horrior,
                                UnitId.Surfer,
                                UnitId.Hawk,
                                UnitId.Mortar,
                                UnitId.Cannon,
                                UnitId.Radar,
                                UnitId.Vessel,
                                UnitId.Omen
                            },
                            bonusResources: new List<Payment>
                            {
                                new Payment(resource: ResourceId.Scraps, amount: 17)
                            })
                    })
            };
        }
    }
}