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
                    description: "",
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
                    description: "",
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
                    },
                    bonusStartingResources: new List<Payment>
                    {
                        new Payment(resource: ResourceId.Scraps, amount: 17),
                    })
            };
        }
    }
}