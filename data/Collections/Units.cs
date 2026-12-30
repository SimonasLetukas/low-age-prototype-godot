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
                    description: "The heart of the Revelators, who lose when their Leader dies. Leader weakens the " +
                                 "attacks of all units nearby, friend or foe, and can sap Obelisks to heal every " +
                                 "friendly unit.",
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
                                 "fast-moving light enemies. Their attacks can be upgraded to cripple targets for " +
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
                                 "armoured enemies and exploiting weak points in enemy defences. Their infiltration " +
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
                                 "time, reducing the vision and attack range of everyone in them, friend or foe.",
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
                        AbilityId.Shaman.WondrousGoo
                    }),

                new Unit(
                    id: UnitId.Pyre,
                    displayName: nameof(UnitId.Pyre),
                    description: "A reckless arsonist. Pyres drag a burning cargo, which leaves a path of flames " +
                                 "hurting anyone who crosses it, and excel at shooting down armoured enemies. They " +
                                 "can be upgraded to move through enemy units.",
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
                        AbilityId.Pyre.WallOfFlames,
                        AbilityId.Pyre.PhantomMenace
                    }),

                new Unit(
                    id: UnitId.BigBadBull,
                    displayName: nameof(UnitId.BigBadBull).CamelCaseToWords(),
                    description: "An enormous brawler. Big Bad Bulls strike everyone next to one of their sides, " +
                                 "friend or foe, pushing them away and hurting those with nowhere to go even more. " +
                                 "They are most effective against other giant enemies.",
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
                        AbilityId.BigBadBull.UnleashTheRage
                    },
                    size: 3),

                new Unit(
                    id: UnitId.Mummy,
                    displayName: nameof(UnitId.Mummy),
                    description: "A slow breeder of Roaches. Mummies keep spawning short-lived Roaches next to " +
                                 "themselves and are best kept behind the front line. Their reach can be upgraded to " +
                                 "spawn Roaches farther away.",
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
                        AbilityId.Mummy.SpawnRoach,
                        AbilityId.Mummy.LeapOfHunger
                    },
                    size: 2),

                new Unit(
                    id: UnitId.Roach,
                    displayName: nameof(UnitId.Roach),
                    description: "A short-lived attacker spawned by Mummies. Roaches wither away a little more with " +
                                 "every action and are most effective against mechanical enemies. They can be " +
                                 "upgraded to spit acid from a distance.",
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
                        AbilityId.Roach.DegradingCarapace,
                        AbilityId.Roach.CorrosiveSpit
                    }),

                new Unit(
                    id: UnitId.Parasite,
                    displayName: nameof(UnitId.Parasite),
                    description: "A clinging saboteur. Parasites leap onto their target, decide where it goes and " +
                                 "force it to attack whoever is in range, friend or foe. They can only let go when " +
                                 "the target is killed, and all damage done to one is done to both.",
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
                            maxAmount: 1,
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
                        AbilityId.Parasite.ParalysingGrasp
                    }),

                new Unit(
                    id: UnitId.Horrior, 
                    displayName: nameof(UnitId.Horrior),
                    description: "A sturdy front line fighter. Horriors are slow but hit hard, especially armoured " +
                                 "enemies, and withstand ranged attacks better when fighting side by side. They can " +
                                 "be upgraded to mount hoverboards and turn into Surfers.",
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
                        AbilityId.Horrior.ExpertFormation,
                        AbilityId.Horrior.Mount
                    }),

                new Unit(
                    id: UnitId.Marksman,
                    displayName: nameof(UnitId.Marksman),
                    description: "A long range shooter. Marksmen excel at taking out other ranged units and mark " +
                                 "everyone they hit, so that the next attack from a different kind of friendly unit " +
                                 "deals additional damage.",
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
                        AbilityId.Marksman.CriticalMark
                    }),

                new Unit(
                    id: UnitId.Surfer,
                    displayName: nameof(UnitId.Surfer),
                    description: "A fast hoverboard raider. Surfers are fragile but cover long distances and excel " +
                                 "at hunting down light enemies. When killed, they carry on fighting on foot as " +
                                 "Horriors.",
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
                        AbilityId.Surfer.Dismount
                    }),

                new Unit(
                    id: UnitId.Mortar, 
                    displayName: nameof(UnitId.Mortar),
                    description: "A mobile artillery unit. Mortars blast everyone around their target, friend or " +
                                 "foe, and are most effective against armoured enemies, but have to reload after " +
                                 "every two shots. Their shells can be upgraded to pierce the target's armour.",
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
                        AbilityId.Mortar.DeadlyAmmunition,
                        AbilityId.Mortar.Reload,
                        AbilityId.Mortar.PiercingBlast
                    }),

                new Unit(
                    id: UnitId.Hawk,
                    displayName: nameof(UnitId.Hawk),
                    description: "A forward scout and support unit. Hawks see farther than other units and extend " +
                                 "the attack range of a ranged unit next to them. They can be upgraded to heal " +
                                 "nearby friendly units.",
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
                        AbilityId.Hawk.TacticalGoggles,
                        AbilityId.Hawk.Leadership,
                        AbilityId.Hawk.HealthKit
                    }),

                new Unit(
                    id: UnitId.Engineer,
                    displayName: nameof(UnitId.Engineer),
                    description: "The technical backbone of the UEE. Engineers assemble and operate machines, " +
                                 "working together to finish them faster and to control them. They can also repair " +
                                 "structures and machines, and speed up the mounting of Horriors.",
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
                        AbilityId.Engineer.AssembleMachine,
                        AbilityId.Engineer.Operate,
                        AbilityId.Engineer.Repair
                    }),                
                
                new Unit(
                    id: UnitId.Cannon,
                    displayName: nameof(UnitId.Cannon),
                    description: "A devastating siege machine. Cannons aim at a tile far away, warning everyone " +
                                 "before the blast lands, and are most effective against structures. They barely " +
                                 "move and need three Engineers to operate.",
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
                        AbilityId.Cannon.Assembling,
                        AbilityId.Cannon.Machine,
                        AbilityId.Cannon.HeatUp
                    },
                    size: 2),                
                
                new Unit(
                    id: UnitId.Ballista,
                    displayName: nameof(UnitId.Ballista),
                    description: "A defensive machine built on top of a Watchtower or Bastion. Ballistas cannot move " +
                                 "and take time to aim at a new target, but then hit it over and over from a long " +
                                 "range. They are most effective against giant enemies and need one Engineer to " +
                                 "operate.",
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
                        AbilityId.Ballista.Assembling,
                        AbilityId.Ballista.Machine,
                        AbilityId.Ballista.AddOn,
                        AbilityId.Ballista.Aim
                    }),                
                
                new Unit(
                    id: UnitId.Radar,
                    displayName: nameof(UnitId.Radar),
                    description: "A stationary reconnaissance machine. Radars reveal distant areas of the map and " +
                                 "need one Engineer to operate. They can be upgraded to locate enemy units hidden in " +
                                 "the fog of war.",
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
                        AbilityId.Radar.Assembling,
                        AbilityId.Radar.Machine,
                        AbilityId.Shared.Uee.PowerDependency,
                        AbilityId.Radar.ResonatingSweep,
                        AbilityId.Radar.RadioLocation
                    }),                
                
                new Unit(
                    id: UnitId.Vessel,
                    displayName: nameof(UnitId.Vessel),
                    description: "A massive protective machine. Vessels absorb half of the damage done to friendly " +
                                 "units around them and need three Engineers to operate. They can be upgraded to " +
                                 "fortify nearby units with additional armour.",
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
                        AbilityId.Vessel.Machine,
                        AbilityId.Vessel.AbsorbentField,
                        AbilityId.Vessel.Fortify
                    },
                    size: 2),                
                
                new Unit(
                    id: UnitId.Omen,
                    displayName: nameof(UnitId.Omen),
                    description: "An experimental celestial being. Omens create ghostly renditions of enemy units " +
                                 "and hurt the originals through them, which is most punishing when enemies stay " +
                                 "close together. Their own attacks are most effective against all biological targets.",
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
                        AbilityId.Omen.Rendition
                    })
            };
        }
    }
}
