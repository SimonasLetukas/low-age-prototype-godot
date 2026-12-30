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
                    startingEntities: new List<EntityId>
                    {
                        StructureId.Citadel,
                        StructureId.Workshop,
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
                        UnitId.Mummy
                    },
                    bonusStartingResources: new List<Payment>
                    {
                        new Payment(resource: ResourceId.Scraps, amount: 17),
                        new Payment(resource: ResourceId.MeleeWeapon, amount: 4),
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
                    startingEntities: new List<EntityId>
                    {
                        StructureId.BatteryCore,
                        StructureId.Gate,
                        StructureId.Watchtower,
                        StructureId.MilitaryBase,
                        UnitId.Engineer,
                        UnitId.Engineer,
                        UnitId.Engineer,
                        UnitId.Marksman,
                        UnitId.Horrior,
                        UnitId.Horrior,
                        UnitId.Surfer,
                        UnitId.Hawk,
                        UnitId.Mortar,
                        UnitId.Vessel,
                        UnitId.Omen,
                    },
                    bonusStartingResources: new List<Payment>
                    {
                        new Payment(resource: ResourceId.Scraps, amount: 17),
                    })
            };
        }
    }
}