using LowAgeCommon;

namespace LowAgeData.Collections
{
    public static class DoodadsCollection
    {
        public static List<Doodad> Get()
        {
            return new List<Doodad>
            {
                new Doodad(
                    id: DoodadId.ShamanWondrousGoo,
                    displayName: "Wondrous Goo",
                    description: "Any unit in or passing through this area is contaminated: has its Vision and attack " +
                                 "Distance reduced by 4 (up to a minimum) until the end of its next action and " +
                                 "receives 3 Pure Damage at the start of it.",
                    onCollisionEffect: EffectId.Shaman.WondrousGooSearch,
                    collisionFilters: new List<IFilterItem>
                    {
                        new SpecificFlag(value: FilterFlag.Unit)
                    },
                    onlyOneCanExist: true),

                new Doodad(
                    id: DoodadId.PyreCargo,
                    displayName: "Cargo",
                    description: "Follows Pyre and stands for it: attacking or targeting the cargo targets Pyre, and " +
                                 "damage done to it is done to Pyre. Leaves a path of flames when moved, which stay " +
                                 "until the start of the next Pyre's action or until Pyre's death.",
                    canBeAttacked: true,
                    occupiesSpace: true,
                    onlyOneCanExist: true),

                new Doodad(
                    id: DoodadId.PyreFlames,
                    displayName: "Flames",
                    description: "Any unit, Pyre included, which moves onto or over the flames or starts its action on " +
                                 "them receives 5 Melee Damage. Flames never hurt as they appear.",
                    onCollisionEffect: EffectId.Pyre.WallOfFlamesSearch,
                    collisionFilters: new List<IFilterItem>
                    {
                        new SpecificFlag(value: FilterFlag.Unit)
                    },
                    onlyOneCanExist: true),

                new Doodad(
                    id: DoodadId.CannonHeatUpDangerZone,
                    displayName: "Heat Up Danger Zone",
                    description:
                    "This tile will receive massive damage on the next Cannon's turn. Until then, Cannon's " +
                    "owner has vision of this tile.",
                    size: 1,
                    statsCopiedFromSource: true,
                    alliesCanStack: true,
                    otherKindsCanStack: true),

                new Doodad(
                    id: DoodadId.RadarResonatingSweep,
                    displayName: "Resonating Sweep",
                    description:
                    "These tiles are revealed for Radar's owner until the start of the next planning phase.",
                    size: 3,
                    statsCopiedFromSource: true,
                    alliesCanStack: true,
                    otherKindsCanStack: true),

                new Doodad(
                    id: DoodadId.RadarRedDot,
                    displayName: "Red Dot",
                    description: "Shows where an enemy unit was located in the fog of war. Updated at the start of each " +
                                 "planning phase.",
                    size: 1,
                    otherKindsCanStack: true),

                new Doodad(
                    id: DoodadId.VesselFortification,
                    displayName: "Fortification",
                    description:
                    "Provides +3 Melee Armour and +3 Range Armour to all friendly units until the start of " +
                    "Vessel's action.",
                    periodicEffect: EffectId.Vessel.FortifySearch,
                    size: 7,
                    alliesCanStack: true,
                    onlyOneCanExist: false),

                new Doodad(
                    id: DoodadId.OmenRendition,
                    displayName: "Rendition",
                    description:
                    "50% of all damage done to this rendition will be done as Pure Damage to the original " +
                    "target.",
                    canBeAttacked: true,
                    occupiesSpace: true,
                    statsCopiedFromSource: true)
            };
        }
    }
}