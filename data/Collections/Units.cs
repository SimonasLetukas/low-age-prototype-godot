using LowAgeCommon;

namespace LowAgeData.Collections
{
    public static class UnitsCollection
    {
        public static List<Unit> Get()
        {
            return new List<Unit>
            {
                new Unit(
                    id: UnitId.Slave,
                    displayName: nameof(UnitId.Slave),
                    description: "The backbone labour force of the Revelators. Slaves build and repair structures, " +
                                 "working together to speed up construction. They can also extract Scraps from " +
                                 "nearby Huts through manual labour.",
                    statistics: new List<Stat>
                    {
                        new CombatStat(maxAmount: 6, hasCurrent: true, combatType: StatType.Health),
                        new CombatStat(maxAmount: 0, hasCurrent: false, combatType: StatType.MeleeArmour),
                        new CombatStat(maxAmount: 0, hasCurrent: false, combatType: StatType.RangedArmour),
                        new CombatStat(maxAmount: 14, hasCurrent: true, combatType: StatType.Movement, allowsOverflow: true),
                        new CombatStat(maxAmount: 20, hasCurrent: true, combatType: StatType.Initiative, allowsOverflow: true),
                        new CombatStat(maxAmount: 5, hasCurrent: false, combatType: StatType.Vision, minAmount: 1),
                        new AttackStat(
                            displayName: "Bite",
                            maxAmount: 1, 
                            attackType: AttackType.Melee, 
                            minimumDistance: 1, 
                            maximumDistance: 1)
                    },
                    originalFaction: FactionId.Revelators,
                    actorAttributes: new List<ActorAttribute>
                    {
                        ActorAttribute.Light,
                        ActorAttribute.Biological
                    },
                    abilities: new List<AbilityId>
                    {
                        AbilityId.Shared.UnitInProduction,
                        AbilityId.Shared.Revelators.PopulationCost,
                        AbilityId.Slave.Build,
                        AbilityId.Slave.Repair,
                        AbilityId.Slave.ManualLabour
                    }),

                new Unit(
                    id: UnitId.Leader,
                    displayName: nameof(UnitId.Leader),
                    description: "",
                    statistics: new List<Stat>
                    {
                        new CombatStat(maxAmount: 50, hasCurrent: true, combatType: StatType.Health),
                        new CombatStat(maxAmount: 1, hasCurrent: false, combatType: StatType.MeleeArmour),
                        new CombatStat(maxAmount: 5, hasCurrent: false, combatType: StatType.RangedArmour),
                        new CombatStat(maxAmount: 7, hasCurrent: true, combatType: StatType.Movement, allowsOverflow: true),
                        new CombatStat(maxAmount: 28, hasCurrent: true, combatType: StatType.Initiative, allowsOverflow: true),
                        new CombatStat(maxAmount: 5, hasCurrent: false, combatType: StatType.Vision, minAmount: 1),
                        new AttackStat(
                            displayName: "Glory Blade",
                            maxAmount: 5, 
                            attackType: AttackType.Melee, 
                            minimumDistance: 1, 
                            maximumDistance: 2, 
                            bonusTo: ActorAttribute.Biological, 
                            bonusAmount: 7)
                    },
                    originalFaction: FactionId.Revelators,
                    actorAttributes: new List<ActorAttribute>
                    {
                        ActorAttribute.Armoured,
                        ActorAttribute.Celestial
                    },
                    abilities: new List<AbilityId>
                    {
                        AbilityId.Shared.Revelators.PopulationCost,
                        AbilityId.Leader.AllForOne,
                        AbilityId.Leader.MenacingPresence,
                        AbilityId.Leader.OneForAll
                    },
                    size: 2),

                new Unit(
                    id: UnitId.Quickdraw,
                    displayName: nameof(UnitId.Quickdraw),
                    description: "A versatile ranged fighter. Quickdraws can fire twice and excel at stopping " +
                                 "fast-moving Light enemies. Their attacks can be upgraded to cripple targets for " +
                                 "a short duration.",
                    statistics: new List<Stat>
                    {
                        new CombatStat(maxAmount: 13, hasCurrent: true, combatType: StatType.Health),
                        new CombatStat(maxAmount: 1, hasCurrent: false, combatType: StatType.MeleeArmour),
                        new CombatStat(maxAmount: 0, hasCurrent: false, combatType: StatType.RangedArmour),
                        new CombatStat(maxAmount: 8, hasCurrent: true, combatType: StatType.Movement, allowsOverflow: true),
                        new CombatStat(maxAmount: 18, hasCurrent: true, combatType: StatType.Initiative, allowsOverflow: true),
                        new CombatStat(maxAmount: 5, hasCurrent: false, combatType: StatType.Vision, minAmount: 1),
                        new AttackStat(
                            displayName: "Dagger",
                            maxAmount: 1,
                            attackType: AttackType.Melee,
                            minimumDistance: 1,
                            maximumDistance: 1),
                        new AttackStat(
                            displayName: "Desert Eagle",
                            maxAmount: 3,
                            attackType: AttackType.Ranged, 
                            minimumDistance: 2,
                            maximumDistance: 6,
                            bonusTo: ActorAttribute.Light,
                            bonusAmount: 2)
                    },
                    originalFaction: FactionId.Revelators, 
                    actorAttributes: new List<ActorAttribute>
                    {
                        ActorAttribute.Light,
                        ActorAttribute.Biological,
                        ActorAttribute.Ranged
                    },
                    abilities: new List<AbilityId>
                    {
                        AbilityId.Shared.UnitInProduction,
                        AbilityId.Shared.Revelators.PopulationCost,
                        AbilityId.Quickdraw.Doubleshot,
                        AbilityId.Quickdraw.Cripple
                    }),

                new Unit(
                    id: UnitId.Gorger,
                    displayName: nameof(UnitId.Gorger),
                    description: "A volatile suicide unit. Gorgers detonate to deal area damage to all nearby " +
                                 "units and are most effective against biological targets. Their explosions can " +
                                 "be upgraded to spread disease, which then continues to spread on its own.",
                    statistics: new List<Stat>
                    {
                        new CombatStat(maxAmount: 7, hasCurrent: true, combatType: StatType.Health),
                        new CombatStat(maxAmount: 2, hasCurrent: false, combatType: StatType.MeleeArmour),
                        new CombatStat(maxAmount: 0, hasCurrent: false, combatType: StatType.RangedArmour),
                        new CombatStat(maxAmount: 9, hasCurrent: true, combatType: StatType.Movement, allowsOverflow: true),
                        new CombatStat(maxAmount: 26, hasCurrent: true, combatType: StatType.Initiative, allowsOverflow: true),
                        new CombatStat(maxAmount: 5, hasCurrent: false, combatType: StatType.Vision, minAmount: 1),
                        new AttackStat(
                            displayName: "Stomach Acid",
                            maxAmount: 3,
                            attackType: AttackType.Melee,
                            minimumDistance: 1,
                            maximumDistance: 1,
                            bonusTo: ActorAttribute.Biological,
                            bonusAmount: 3)
                    },
                    originalFaction: FactionId.Revelators,
                    actorAttributes: new List<ActorAttribute>
                    {
                        ActorAttribute.Armoured,
                        ActorAttribute.Biological
                    },
                    abilities: new List<AbilityId>
                    {
                        AbilityId.Shared.UnitInProduction,
                        AbilityId.Shared.Revelators.PopulationCost,
                        AbilityId.Gorger.FanaticDetonation,
                        AbilityId.Gorger.FanaticDetonationPassive,
                        AbilityId.Gorger.Disease
                    },
                    size: 2),

                new Unit(
                    id: UnitId.Camou,
                    displayName: nameof(UnitId.Camou),
                    description: "A silent assassin. Camous excel when operating alone, picking off isolated " +
                                 "armoured enemies and exploiting weak points in enemy defenses. Their infiltration " +
                                 "capabilities can be upgraded to climb walls.",                    
                    statistics: new List<Stat>
                    {
                        new CombatStat(maxAmount: 19, hasCurrent: true, combatType: StatType.Health),
                        new CombatStat(maxAmount: 0, hasCurrent: false, combatType: StatType.MeleeArmour),
                        new CombatStat(maxAmount: 1, hasCurrent: false, combatType: StatType.RangedArmour),
                        new CombatStat(maxAmount: 10, hasCurrent: true, combatType: StatType.Movement, allowsOverflow: true),
                        new CombatStat(maxAmount: 23, hasCurrent: true, combatType: StatType.Initiative, allowsOverflow: true),
                        new CombatStat(maxAmount: 5, hasCurrent: false, combatType: StatType.Vision, minAmount: 1),
                        new AttackStat(
                            displayName: "Elongated Claws",
                            maxAmount: 6,
                            attackType: AttackType.Melee,
                            minimumDistance: 1,
                            maximumDistance: 1,
                            bonusTo: ActorAttribute.Armoured,
                            bonusAmount: 4)
                    },
                    originalFaction: FactionId.Revelators,
                    actorAttributes: new List<ActorAttribute>
                    {
                        ActorAttribute.Light,
                        ActorAttribute.Biological
                    },
                    abilities: new List<AbilityId>
                    {
                        AbilityId.Shared.UnitInProduction,
                        AbilityId.Shared.Revelators.PopulationCost,
                        AbilityId.Camou.SilentAssassin,
                        AbilityId.Camou.InfiltrationPassive,
                        AbilityId.Camou.Infiltration
                    }),

                new Unit(
                    id: UnitId.Shaman, 
                    displayName: nameof(UnitId.Shaman),
                    description: "A specialized anti-ranged unit. Shamans contaminate areas that expand over " +
                                 "time, reducing enemy vision as well as attack range.",
                    statistics: new List<Stat>
                    {
                        new CombatStat(maxAmount: 18, hasCurrent: true, combatType: StatType.Health),
                        new CombatStat(maxAmount: 1, hasCurrent: false, combatType: StatType.MeleeArmour),
                        new CombatStat(maxAmount: 1, hasCurrent: false, combatType: StatType.RangedArmour),
                        new CombatStat(maxAmount: 8, hasCurrent: true, combatType: StatType.Movement, allowsOverflow: true),
                        new CombatStat(maxAmount: 19, hasCurrent: true, combatType: StatType.Initiative, allowsOverflow: true),
                        new CombatStat(maxAmount: 5, hasCurrent: false, combatType: StatType.Vision, minAmount: 1),
                        new AttackStat(
                            displayName: "Staff",
                            maxAmount: 1,
                            attackType: AttackType.Melee,
                            minimumDistance: 1,
                            maximumDistance: 1),
                        new AttackStat(
                            displayName: "Experimental Grenade",
                            maxAmount: 2,
                            attackType: AttackType.Ranged,
                            minimumDistance: 2,
                            maximumDistance: 4,
                            bonusTo: ActorAttribute.Ranged,
                            bonusAmount: 9)
                    },
                    originalFaction: FactionId.Revelators,
                    actorAttributes: new List<ActorAttribute>
                    {
                        ActorAttribute.Armoured,
                        ActorAttribute.Biological,
                        ActorAttribute.Ranged
                    },
                    abilities: new List<AbilityId>
                    {
                        AbilityId.Shared.UnitInProduction,
                        AbilityId.Shared.Revelators.PopulationCost,
                        //AbilityId.Shaman.WondrousGoo
                    }),

                new Unit(
                    id: UnitId.Pyre,
                    displayName: nameof(UnitId.Pyre),
                    description: "",
                    statistics: new List<Stat>
                    {
                        new CombatStat(maxAmount: 22, hasCurrent: true, combatType: StatType.Health),
                        new CombatStat(maxAmount: 1, hasCurrent: false, combatType: StatType.MeleeArmour),
                        new CombatStat(maxAmount: 0, hasCurrent: false, combatType: StatType.RangedArmour),
                        new CombatStat(maxAmount: 11, hasCurrent: true, combatType: StatType.Movement, allowsOverflow: true),
                        new CombatStat(maxAmount: 12, hasCurrent: true, combatType: StatType.Initiative, allowsOverflow: true),
                        new CombatStat(maxAmount: 5, hasCurrent: false, combatType: StatType.Vision, minAmount: 1),
                        new AttackStat(
                            displayName: "Kick",
                            maxAmount: 1,
                            attackType: AttackType.Melee,
                            minimumDistance: 1,
                            maximumDistance: 1),
                        new AttackStat(
                            displayName: "Fire Arrows",
                            maxAmount: 6,
                            attackType: AttackType.Ranged,
                            minimumDistance: 2,
                            maximumDistance: 5,
                            bonusTo: ActorAttribute.Armoured,
                            bonusAmount: 8)
                    },
                    originalFaction: FactionId.Revelators,
                    actorAttributes: new List<ActorAttribute>
                    {
                        ActorAttribute.Light,
                        ActorAttribute.Mechanical,
                        ActorAttribute.Ranged
                    },
                    abilities: new List<AbilityId>
                    {
                        AbilityId.Shared.UnitInProduction,
                        AbilityId.Shared.Revelators.PopulationCost,
                        //AbilityId.Pyre.WallOfFlames,
                        //AbilityId.Pyre.PhantomMenace
                    }),

                new Unit(
                    id: UnitId.BigBadBull,
                    displayName: nameof(UnitId.BigBadBull).CamelCaseToWords(),
                    description: "",
                    statistics: new List<Stat>
                    {
                        new CombatStat(maxAmount: 40, hasCurrent: true, combatType: StatType.Health),
                        new CombatStat(maxAmount: 1, hasCurrent: false, combatType: StatType.MeleeArmour),
                        new CombatStat(maxAmount: 0, hasCurrent: false, combatType: StatType.RangedArmour),
                        new CombatStat(maxAmount: 9, hasCurrent: true, combatType: StatType.Movement, allowsOverflow: true),
                        new CombatStat(maxAmount: 25, hasCurrent: true, combatType: StatType.Initiative, allowsOverflow: true),
                        new CombatStat(maxAmount: 6, hasCurrent: false, combatType: StatType.Vision, minAmount: 1),
                        new AttackStat(
                            displayName: "Hardened Antlers",
                            maxAmount: 8,
                            attackType: AttackType.Melee,
                            minimumDistance: 1,
                            maximumDistance: 1,
                            bonusTo: ActorAttribute.Giant,
                            bonusAmount: 6)
                    },
                    originalFaction: FactionId.Revelators,
                    actorAttributes: new List<ActorAttribute>
                    {
                        ActorAttribute.Giant,
                        ActorAttribute.Biological
                    },
                    abilities: new List<AbilityId>
                    {
                        AbilityId.Shared.UnitInProduction,
                        AbilityId.Shared.Revelators.PopulationCost,
                        //AbilityId.BigBadBull.UnleashTheRage
                    },
                    size: 3),

                new Unit(
                    id: UnitId.Mummy,
                    displayName: nameof(UnitId.Mummy),
                    description: "",
                    statistics: new List<Stat>
                    {
                        new CombatStat(maxAmount: 39, hasCurrent: true, combatType: StatType.Health),
                        new CombatStat(maxAmount: 0, hasCurrent: false, combatType: StatType.MeleeArmour),
                        new CombatStat(maxAmount: 0, hasCurrent: false, combatType: StatType.RangedArmour),
                        new CombatStat(maxAmount: 4, hasCurrent: true, combatType: StatType.Movement, allowsOverflow: true),
                        new CombatStat(maxAmount: 16, hasCurrent: true, combatType: StatType.Initiative, allowsOverflow: true),
                        new CombatStat(maxAmount: 5, hasCurrent: false, combatType: StatType.Vision, minAmount: 1),
                        new AttackStat(
                            displayName: "Infected Syringe",
                            maxAmount: 3,
                            attackType: AttackType.Melee,
                            minimumDistance: 1,
                            maximumDistance: 1)
                    },
                    originalFaction: FactionId.Revelators,
                    actorAttributes: new List<ActorAttribute>
                    {
                        ActorAttribute.Light,
                        ActorAttribute.Biological
                    },
                    abilities: new List<AbilityId>
                    {
                        AbilityId.Shared.UnitInProduction,
                        AbilityId.Shared.Revelators.PopulationCost,
                        //AbilityId.Mummy.SpawnRoach,
                        //AbilityId.Mummy.LeapOfHunger
                    },
                    size: 2),

                new Unit(
                    id: UnitId.Roach,
                    displayName: nameof(UnitId.Roach),
                    description: "",
                    statistics: new List<Stat>
                    {
                        new CombatStat(maxAmount: 5, hasCurrent: true, combatType: StatType.Health),
                        new CombatStat(maxAmount: 0, hasCurrent: false, combatType: StatType.MeleeArmour),
                        new CombatStat(maxAmount: 2, hasCurrent: false, combatType: StatType.RangedArmour),
                        new CombatStat(maxAmount: 10, hasCurrent: true, combatType: StatType.Movement, allowsOverflow: true),
                        new CombatStat(maxAmount: 15, hasCurrent: true, combatType: StatType.Initiative, allowsOverflow: true),
                        new CombatStat(maxAmount: 5, hasCurrent: false, combatType: StatType.Vision, minAmount: 1),
                        new AttackStat(
                            displayName: "Corrosive Sting",
                            maxAmount: 6,
                            attackType: AttackType.Melee,
                            minimumDistance: 1,
                            maximumDistance: 1,
                            bonusTo: ActorAttribute.Mechanical,
                            bonusAmount: 4)
                    },
                    originalFaction: FactionId.Revelators,
                    actorAttributes: new List<ActorAttribute>
                    {
                        ActorAttribute.Armoured,
                        ActorAttribute.Biological
                    },
                    abilities: new List<AbilityId>
                    {
                        //AbilityId.Roach.DegradingCarapace,
                        //AbilityId.Roach.CorrosiveSpit
                    }),

                new Unit(
                    id: UnitId.Parasite,
                    displayName: nameof(UnitId.Parasite),
                    description: "",
                    statistics: new List<Stat>
                    {
                        new CombatStat(maxAmount: 36, hasCurrent: true, combatType: StatType.Health),
                        new CombatStat(maxAmount: 1, hasCurrent: false, combatType: StatType.MeleeArmour),
                        new CombatStat(maxAmount: 1, hasCurrent: false, combatType: StatType.RangedArmour),
                        new CombatStat(maxAmount: 12, hasCurrent: true, combatType: StatType.Movement, allowsOverflow: true),
                        new CombatStat(maxAmount: 14, hasCurrent: true, combatType: StatType.Initiative, allowsOverflow: true),
                        new CombatStat(maxAmount: 5, hasCurrent: false, combatType: StatType.Vision, minAmount: 1),
                        new AttackStat(
                            displayName: "Shrivelling Touch",
                            maxAmount: 0,
                            attackType: AttackType.Melee,
                            minimumDistance: 1,
                            maximumDistance: 1)
                    },
                    originalFaction: FactionId.Revelators,
                    actorAttributes: new List<ActorAttribute>
                    {
                        ActorAttribute.Light,
                        ActorAttribute.Celestial
                    },
                    abilities: new List<AbilityId>
                    {
                        AbilityId.Shared.UnitInProduction,
                        AbilityId.Shared.Revelators.PopulationCost,
                        //AbilityId.Parasite.ParalysingGrasp
                    }),

                new Unit(
                    id: UnitId.Horrior, 
                    displayName: nameof(UnitId.Horrior),
                    description: "",
                    statistics: new List<Stat>
                    {
                        new CombatStat(maxAmount: 25, hasCurrent: true, combatType: StatType.Health),
                        new CombatStat(maxAmount: 12, hasCurrent: true, combatType: StatType.Shields),
                        new CombatStat(maxAmount: 3, hasCurrent: false, combatType: StatType.MeleeArmour),
                        new CombatStat(maxAmount: 1, hasCurrent: false, combatType: StatType.RangedArmour),
                        new CombatStat(maxAmount: 4, hasCurrent: true, combatType: StatType.Movement, allowsOverflow: true),
                        new CombatStat(maxAmount: 32, hasCurrent: true, combatType: StatType.Initiative, allowsOverflow: true),
                        new CombatStat(maxAmount: 5, hasCurrent: false, combatType: StatType.Vision, minAmount: 1),
                        new AttackStat(
                            displayName: "Energy Sword",
                            maxAmount: 9,
                            attackType: AttackType.Melee,
                            minimumDistance: 1,
                            maximumDistance: 1,
                            bonusTo: ActorAttribute.Armoured,
                            bonusAmount: 4)
                    },
                    originalFaction: FactionId.Uee,
                    actorAttributes: new List<ActorAttribute>
                    {
                        ActorAttribute.Armoured,
                        ActorAttribute.Biological
                    },
                    abilities: new List<AbilityId>
                    {
                        AbilityId.Shared.UnitInProduction,
                        //AbilityId.Horrior.ExpertFormation,
                        //AbilityId.Horrior.Mount
                    }),

                new Unit(
                    id: UnitId.Marksman,
                    displayName: nameof(UnitId.Marksman),
                    description: "",
                    statistics: new List<Stat>
                    {
                        new CombatStat(maxAmount: 7, hasCurrent: true, combatType: StatType.Health),
                        new CombatStat(maxAmount: 4, hasCurrent: true, combatType: StatType.Shields),
                        new CombatStat(maxAmount: 0, hasCurrent: false, combatType: StatType.MeleeArmour),
                        new CombatStat(maxAmount: 1, hasCurrent: false, combatType: StatType.RangedArmour),
                        new CombatStat(maxAmount: 10, hasCurrent: true, combatType: StatType.Movement, allowsOverflow: true),
                        new CombatStat(maxAmount: 17, hasCurrent: true, combatType: StatType.Initiative, allowsOverflow: true),
                        new CombatStat(maxAmount: 5, hasCurrent: false, combatType: StatType.Vision, minAmount: 1),
                        new AttackStat(
                            displayName: "Punch",
                            maxAmount: 1,
                            attackType: AttackType.Melee,
                            minimumDistance: 1,
                            maximumDistance: 1),
                        new AttackStat(
                            displayName: "Sniper Rifle",
                            maxAmount: 4,
                            attackType: AttackType.Ranged, 
                            minimumDistance: 2,
                            maximumDistance: 7,
                            bonusTo: ActorAttribute.Ranged,
                            bonusAmount: 3)
                    },
                    originalFaction: FactionId.Uee,
                    actorAttributes: new List<ActorAttribute>
                    {
                        ActorAttribute.Light,
                        ActorAttribute.Biological,
                        ActorAttribute.Ranged
                    },
                    abilities: new List<AbilityId>
                    {
                        AbilityId.Shared.UnitInProduction,
                        //AbilityId.Marksman.CriticalMark
                    }),

                new Unit(
                    id: UnitId.Surfer,
                    displayName: nameof(UnitId.Surfer),
                    description: "",
                    statistics: new List<Stat>
                    {
                        new CombatStat(maxAmount: 2, hasCurrent: true, combatType: StatType.Health),
                        new CombatStat(maxAmount: 2, hasCurrent: true, combatType: StatType.Shields),
                        new CombatStat(maxAmount: 1, hasCurrent: false, combatType: StatType.MeleeArmour),
                        new CombatStat(maxAmount: 0, hasCurrent: false, combatType: StatType.RangedArmour),
                        new CombatStat(maxAmount: 11, hasCurrent: true, combatType: StatType.Movement, allowsOverflow: true),
                        new CombatStat(maxAmount: 30, hasCurrent: true, combatType: StatType.Initiative, allowsOverflow: true),
                        new CombatStat(maxAmount: 5, hasCurrent: false, combatType: StatType.Vision, minAmount: 1),
                        new AttackStat(
                            displayName: "Energy Sword",
                            maxAmount: 5,
                            attackType: AttackType.Melee,
                            minimumDistance: 1,
                            maximumDistance: 1,
                            bonusTo: ActorAttribute.Light,
                            bonusAmount: 4)
                    },
                    originalFaction: FactionId.Uee,
                    actorAttributes: new List<ActorAttribute>
                    {
                        ActorAttribute.Light,
                        ActorAttribute.Biological
                    },
                    abilities: new List<AbilityId>
                    {
                        AbilityId.Shared.UnitInProduction,
                        //AbilityId.Surfer.Dismount
                    }),

                new Unit(
                    id: UnitId.Mortar, 
                    displayName: nameof(UnitId.Mortar),
                    description: "",
                    statistics: new List<Stat>
                    {
                        new CombatStat(maxAmount: 10, hasCurrent: true, combatType: StatType.Health),
                        new CombatStat(maxAmount: 10, hasCurrent: true, combatType: StatType.Shields),
                        new CombatStat(maxAmount: 1, hasCurrent: false, combatType: StatType.MeleeArmour),
                        new CombatStat(maxAmount: 0, hasCurrent: false, combatType: StatType.RangedArmour),
                        new CombatStat(maxAmount: 8, hasCurrent: true, combatType: StatType.Movement, allowsOverflow: true),
                        new CombatStat(maxAmount: 21, hasCurrent: true, combatType: StatType.Initiative, allowsOverflow: true),
                        new CombatStat(maxAmount: 5, hasCurrent: false, combatType: StatType.Vision, minAmount: 1),
                        new AttackStat(
                            displayName: "Buttstroke",
                            maxAmount: 2,
                            attackType: AttackType.Melee,
                            minimumDistance: 1,
                            maximumDistance: 1),
                        new AttackStat(
                            displayName: "Grenade Launcher",
                            maxAmount: 8,
                            attackType: AttackType.Ranged,
                            minimumDistance: 2,
                            maximumDistance: 5,
                            bonusTo: ActorAttribute.Armoured,
                            bonusAmount: 9)
                    },
                    originalFaction: FactionId.Uee,
                    actorAttributes: new List<ActorAttribute>
                    {
                        ActorAttribute.Armoured,
                        ActorAttribute.Biological,
                        ActorAttribute.Ranged
                    },
                    abilities: new List<AbilityId>
                    {
                        AbilityId.Shared.UnitInProduction,
                        //AbilityId.Mortar.DeadlyAmmunition,
                        //AbilityId.Mortar.Reload,
                        //AbilityId.Mortar.PiercingBlast
                    }),

                new Unit(
                    id: UnitId.Hawk,
                    displayName: nameof(UnitId.Hawk),
                    description: "",
                    statistics: new List<Stat>
                    {
                        new CombatStat(maxAmount: 9, hasCurrent: true, combatType: StatType.Health),
                        new CombatStat(maxAmount: 5, hasCurrent: true, combatType: StatType.Shields),
                        new CombatStat(maxAmount: 0, hasCurrent: false, combatType: StatType.MeleeArmour),
                        new CombatStat(maxAmount: 0, hasCurrent: false, combatType: StatType.RangedArmour),
                        new CombatStat(maxAmount: 8, hasCurrent: true, combatType: StatType.Movement, allowsOverflow: true),
                        new CombatStat(maxAmount: 45, hasCurrent: true, combatType: StatType.Initiative, allowsOverflow: true),
                        new CombatStat(maxAmount: 5, hasCurrent: false, combatType: StatType.Vision, minAmount: 1),
                        new AttackStat(
                            displayName: "Silver Army Knife",
                            maxAmount: 3,
                            attackType: AttackType.Melee,
                            minimumDistance: 1,
                            maximumDistance: 1,
                            bonusTo: ActorAttribute.Celestial,
                            bonusAmount: 3)
                    },
                    originalFaction: FactionId.Uee,
                    actorAttributes: new List<ActorAttribute>
                    {
                        ActorAttribute.Light,
                        ActorAttribute.Biological
                    },
                    abilities: new List<AbilityId>
                    {
                        AbilityId.Shared.UnitInProduction,
                        //AbilityId.Hawk.TacticalGoggles,
                        //AbilityId.Hawk.Leadership,
                        //AbilityId.Hawk.HealthKit
                    }),

                new Unit(
                    id: UnitId.Engineer,
                    displayName: nameof(UnitId.Engineer),
                    description: "",
                    statistics: new List<Stat>
                    {
                        new CombatStat(maxAmount: 8, hasCurrent: true, combatType: StatType.Health),
                        new CombatStat(maxAmount: 4, hasCurrent: true, combatType: StatType.Shields),
                        new CombatStat(maxAmount: 1, hasCurrent: false, combatType: StatType.MeleeArmour),
                        new CombatStat(maxAmount: 1, hasCurrent: false, combatType: StatType.RangedArmour),
                        new CombatStat(maxAmount: 8, hasCurrent: true, combatType: StatType.Movement, allowsOverflow: true),
                        new CombatStat(maxAmount: 11, hasCurrent: true, combatType: StatType.Initiative, allowsOverflow: true),
                        new CombatStat(maxAmount: 5, hasCurrent: false, combatType: StatType.Vision, minAmount: 1),
                        new AttackStat(
                            displayName: "Crowbar",
                            maxAmount: 1,
                            attackType: AttackType.Melee,
                            minimumDistance: 1,
                            maximumDistance: 1,
                            bonusTo: ActorAttribute.Mechanical,
                            bonusAmount: 5)
                    },
                    originalFaction: FactionId.Uee,
                    actorAttributes: new List<ActorAttribute>
                    {
                        ActorAttribute.Light,
                        ActorAttribute.Biological
                    },
                    abilities: new List<AbilityId>
                    {
                        AbilityId.Shared.UnitInProduction,
                        //AbilityId.Engineer.AssembleMachine,
                        //AbilityId.Engineer.Operate,
                        //AbilityId.Engineer.Repair
                    }),                
                
                new Unit(
                    id: UnitId.Cannon,
                    displayName: nameof(UnitId.Cannon),
                    description: "",
                    statistics: new List<Stat>
                    {
                        new CombatStat(maxAmount: 30, hasCurrent: true, combatType: StatType.Health),
                        new CombatStat(maxAmount: 8, hasCurrent: true, combatType: StatType.Shields),
                        new CombatStat(maxAmount: 1, hasCurrent: false, combatType: StatType.MeleeArmour),
                        new CombatStat(maxAmount: 3, hasCurrent: false, combatType: StatType.RangedArmour),
                        new CombatStat(maxAmount: 1, hasCurrent: true, combatType: StatType.Movement, allowsOverflow: true),
                        new CombatStat(maxAmount: 8, hasCurrent: true, combatType: StatType.Initiative, allowsOverflow: true),
                        new CombatStat(maxAmount: 5, hasCurrent: false, combatType: StatType.Vision, minAmount: 1),
                        new AttackStat(
                            displayName: "Heavy Artillery",
                            maxAmount: 20,
                            attackType: AttackType.Ranged,
                            minimumDistance: 1,
                            maximumDistance: 10,
                            bonusTo: ActorAttribute.Structure,
                            bonusAmount: 20)
                    },
                    originalFaction: FactionId.Uee,
                    actorAttributes: new List<ActorAttribute>
                    {
                        ActorAttribute.Armoured,
                        ActorAttribute.Mechanical,
                        ActorAttribute.Ranged
                    },
                    abilities: new List<AbilityId>
                    { 
                        //AbilityId.Cannon.Assembling,
                        //AbilityId.Cannon.Machine,
                        //AbilityId.Cannon.HeatUp
                    },
                    size: 2),                
                
                new Unit(
                    id: UnitId.Ballista,
                    displayName: nameof(UnitId.Ballista),
                    description: "",
                    statistics: new List<Stat>
                    {
                        new CombatStat(maxAmount: 14, hasCurrent: true, combatType: StatType.Health),
                        new CombatStat(maxAmount: 10, hasCurrent: true, combatType: StatType.Shields),
                        new CombatStat(maxAmount: 0, hasCurrent: false, combatType: StatType.MeleeArmour),
                        new CombatStat(maxAmount: 1, hasCurrent: false, combatType: StatType.RangedArmour),
                        new CombatStat(maxAmount: 0, hasCurrent: true, combatType: StatType.Movement, allowsOverflow: true),
                        new CombatStat(maxAmount: 27, hasCurrent: true, combatType: StatType.Initiative, allowsOverflow: true),
                        new CombatStat(maxAmount: 6, hasCurrent: false, combatType: StatType.Vision, minAmount: 1),
                        new AttackStat(
                            displayName: "Homing Missile",
                            maxAmount: 9,
                            attackType: AttackType.Ranged,
                            minimumDistance: 1,
                            maximumDistance: 9,
                            bonusTo: ActorAttribute.Giant,
                            bonusAmount: 6)
                    },
                    originalFaction: FactionId.Uee,
                    actorAttributes: new List<ActorAttribute>
                    {
                        ActorAttribute.Light,
                        ActorAttribute.Mechanical,
                        ActorAttribute.Ranged
                    },
                    abilities: new List<AbilityId>
                    {
                        //AbilityId.Ballista.Assembling,
                        //AbilityId.Ballista.Machine,
                        //AbilityId.Ballista.AddOn,
                        //AbilityId.Ballista.Aim
                    }),                
                
                new Unit(
                    id: UnitId.Radar,
                    displayName: nameof(UnitId.Radar),
                    description: "",
                    statistics: new List<Stat>
                    {
                        new CombatStat(maxAmount: 20, hasCurrent: true, combatType: StatType.Health),
                        new CombatStat(maxAmount: 12, hasCurrent: true, combatType: StatType.Shields),
                        new CombatStat(maxAmount: 2, hasCurrent: false, combatType: StatType.MeleeArmour),
                        new CombatStat(maxAmount: 5, hasCurrent: false, combatType: StatType.RangedArmour),
                        new CombatStat(maxAmount: 0, hasCurrent: true, combatType: StatType.Movement, allowsOverflow: true),
                        new CombatStat(maxAmount: 8, hasCurrent: true, combatType: StatType.Initiative, allowsOverflow: true),
                        new CombatStat(maxAmount: 5, hasCurrent: false, combatType: StatType.Vision, minAmount: 1)
                    },
                    originalFaction: FactionId.Uee,
                    actorAttributes: new List<ActorAttribute>
                    {
                        ActorAttribute.Light,
                        ActorAttribute.Mechanical
                    },
                    abilities: new List<AbilityId>
                    {
                        //AbilityId.Radar.Assembling,
                        //AbilityId.Radar.Machine,
                        //AbilityId.Shared.Uee.PowerDependency,
                        //AbilityId.Radar.ResonatingSweep,
                        //AbilityId.Radar.RadioLocation
                    }),                
                
                new Unit(
                    id: UnitId.Vessel,
                    displayName: nameof(UnitId.Vessel),
                    description: "",
                    statistics: new List<Stat>
                    {
                        new CombatStat(maxAmount: 50, hasCurrent: true, combatType: StatType.Health),
                        new CombatStat(maxAmount: 10, hasCurrent: true, combatType: StatType.Shields),
                        new CombatStat(maxAmount: 2, hasCurrent: false, combatType: StatType.MeleeArmour),
                        new CombatStat(maxAmount: 2, hasCurrent: false, combatType: StatType.RangedArmour),
                        new CombatStat(maxAmount: 6, hasCurrent: true, combatType: StatType.Movement, allowsOverflow: true),
                        new CombatStat(maxAmount: 29, hasCurrent: true, combatType: StatType.Initiative, allowsOverflow: true),
                        new CombatStat(maxAmount: 6, hasCurrent: false, combatType: StatType.Vision, minAmount: 1),
                        new AttackStat(
                            displayName: "Electric Blast",
                            maxAmount: 2,
                            attackType: AttackType.Melee,
                            minimumDistance: 1,
                            maximumDistance: 1,
                            bonusTo: ActorAttribute.Mechanical,
                            bonusAmount: 8)
                    },
                    originalFaction: FactionId.Uee,
                    actorAttributes: new List<ActorAttribute>
                    {
                        ActorAttribute.Giant,
                        ActorAttribute.Mechanical
                    },
                    abilities: new List<AbilityId>
                    {
                        AbilityId.Shared.UnitInProduction,
                        //AbilityId.Vessel.Machine,
                        //AbilityId.Vessel.AbsorbentField,
                        //AbilityId.Vessel.Fortify
                    },
                    size: 2),                
                
                new Unit(
                    id: UnitId.Omen,
                    displayName: nameof(UnitId.Omen),
                    description: "",
                    statistics: new List<Stat>
                    {
                        new CombatStat(maxAmount: 5, hasCurrent: true, combatType: StatType.Health),
                        new CombatStat(maxAmount: 20, hasCurrent: true, combatType: StatType.Shields),
                        new CombatStat(maxAmount: 1, hasCurrent: false, combatType: StatType.MeleeArmour),
                        new CombatStat(maxAmount: 1, hasCurrent: false, combatType: StatType.RangedArmour),
                        new CombatStat(maxAmount: 10, hasCurrent: true, combatType: StatType.Movement, allowsOverflow: true),
                        new CombatStat(maxAmount: 13, hasCurrent: true, combatType: StatType.Initiative, allowsOverflow: true),
                        new CombatStat(maxAmount: 5, hasCurrent: false, combatType: StatType.Vision, minAmount: 1),
                        new AttackStat(
                            displayName: "Purification",
                            maxAmount: 10,
                            attackType: AttackType.Melee,
                            minimumDistance: 1,
                            maximumDistance: 1,
                            bonusTo: ActorAttribute.Biological,
                            bonusAmount: 10),
                        new AttackStat(
                            displayName: "Purification",
                            maxAmount: 5,
                            attackType: AttackType.Ranged,
                            minimumDistance: 2,
                            maximumDistance: 4,
                            bonusTo: ActorAttribute.Biological,
                            bonusAmount: 5)
                    },
                    originalFaction: FactionId.Uee,
                    actorAttributes: new List<ActorAttribute>
                    {
                        ActorAttribute.Celestial,
                        ActorAttribute.Ranged
                    },
                    abilities: new List<AbilityId>
                    {
                        AbilityId.Shared.UnitInProduction,
                        //AbilityId.Omen.Rendition
                    })
            };
        }
    }
}
