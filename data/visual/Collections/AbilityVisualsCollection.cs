namespace LowAgeVisualData.Collections;

/// <summary>The visuals of the abilities (those that show an icon).</summary>
public static class AbilityVisualsCollection
{
    public static List<AbilityVisual> Get()
    {
        return
        [
            #region Shared

            new AbilityVisual(AbilityId.Shared.PassiveIncome, Icon.Placeholder),
            new AbilityVisual(AbilityId.Shared.ScrapsIncome, Icon.Placeholder),
            new AbilityVisual(AbilityId.Shared.CelestiumIncome, Icon.Placeholder),
            new AbilityVisual(AbilityId.Shared.Uee.PowerGenerator, Icon.Placeholder),
            new AbilityVisual(AbilityId.Shared.Uee.Build, Icon.Placeholder),
            new AbilityVisual(AbilityId.Shared.Uee.PowerDependency, Icon.Placeholder),

            #endregion

            #region Structures

            new AbilityVisual(AbilityId.Citadel.ExecutiveStash, Icon.Placeholder),
            new AbilityVisual(AbilityId.Citadel.Ascendable, Icon.Placeholder),
            new AbilityVisual(AbilityId.Citadel.HighGround, Icon.Placeholder),
            new AbilityVisual(AbilityId.Citadel.PromoteGoons, Icon.Placeholder),
            new AbilityVisual(AbilityId.Obelisk.CelestiumDischarge,
                new Icon("res://assets/icons/icon_ability_celestium_discharge.png")),
            new AbilityVisual(AbilityId.Shack.Accommodation, Icon.Placeholder),
            new AbilityVisual(AbilityId.Shack.ExchangeForRangedWeapon, Icon.Placeholder),
            new AbilityVisual(AbilityId.Shack.ExchangeForSpecialWeapon, Icon.Placeholder),
            new AbilityVisual(AbilityId.Shack.ExchangeForMeleeWeapons, Icon.Placeholder),
            new AbilityVisual(AbilityId.Smith.MeleeWeaponProduction, Icon.Placeholder),
            new AbilityVisual(AbilityId.Fletcher.RangedWeaponProduction, Icon.Placeholder),
            new AbilityVisual(AbilityId.Alchemy.SpecialWeaponProduction, Icon.Placeholder),
            new AbilityVisual(AbilityId.Depot.WeaponStorage, Icon.Placeholder),
            new AbilityVisual(AbilityId.Workshop.Research, Icon.Placeholder),
            new AbilityVisual(AbilityId.Outpost.Ascendable, Icon.Placeholder),
            new AbilityVisual(AbilityId.Outpost.HighGround, Icon.Placeholder),
            new AbilityVisual(AbilityId.Barricade.ProtectiveShield,
                new Icon("res://assets/icons/icon_ability_protective_shield.png")),
            new AbilityVisual(AbilityId.Barricade.Caltrops, new Icon("res://assets/icons/icon_ability_caltrops.png")),
            new AbilityVisual(AbilityId.Barricade.Decompose, new Icon("res://assets/icons/icon_ability_decompose.png")),
            new AbilityVisual(AbilityId.BatteryCore.PowerGrid, Icon.Placeholder),
            new AbilityVisual(AbilityId.BatteryCore.FusionCoreUpgrade, Icon.Placeholder),
            new AbilityVisual(AbilityId.FusionCore.PowerGrid, Icon.Placeholder),
            new AbilityVisual(AbilityId.FusionCore.DefenceProtocol, Icon.Placeholder),
            new AbilityVisual(AbilityId.FusionCore.CelestiumCoreUpgrade, Icon.Placeholder),
            new AbilityVisual(AbilityId.CelestiumCore.PowerGrid, Icon.Placeholder),
            new AbilityVisual(AbilityId.CelestiumCore.DefenceProtocol, Icon.Placeholder),
            new AbilityVisual(AbilityId.CelestiumCore.HeightenedConductivity, Icon.Placeholder),
            new AbilityVisual(AbilityId.Collector.DirectTransitSystem, Icon.Placeholder),
            new AbilityVisual(AbilityId.Extractor.ReinforcedInfrastructure, Icon.Placeholder),
            new AbilityVisual(AbilityId.PowerPole.PowerGrid, Icon.Placeholder),
            new AbilityVisual(AbilityId.PowerPole.ExcessDistribution, Icon.Placeholder),
            new AbilityVisual(AbilityId.PowerPole.ImprovedPowerGrid, Icon.Placeholder),
            new AbilityVisual(AbilityId.PowerPole.PowerGridImproved, Icon.Placeholder),
            new AbilityVisual(AbilityId.PowerPole.ExcessDistributionImproved, Icon.Placeholder),
            new AbilityVisual(AbilityId.Temple.KeepingTheFaith, Icon.Placeholder),
            new AbilityVisual(AbilityId.MilitaryBase.Train, Icon.Placeholder),
            new AbilityVisual(AbilityId.Factory.Train, Icon.Placeholder),
            new AbilityVisual(AbilityId.Laboratory.Train, Icon.Placeholder),
            new AbilityVisual(AbilityId.Armoury.Research, Icon.Placeholder),
            new AbilityVisual(AbilityId.Wall.HighGround, Icon.Placeholder),
            new AbilityVisual(AbilityId.Stairs.Ascendable, Icon.Placeholder),
            new AbilityVisual(AbilityId.Gate.HighGround, Icon.Placeholder),
            new AbilityVisual(AbilityId.Gate.Ascendable, Icon.Placeholder),
            new AbilityVisual(AbilityId.Gate.Entrance, Icon.Placeholder),
            new AbilityVisual(AbilityId.Watchtower.VantagePoint, Icon.Placeholder),
            new AbilityVisual(AbilityId.Bastion.Battlement, Icon.Placeholder),

            #endregion

            #region Units

            new AbilityVisual(AbilityId.Leader.AllForOne, new Icon("res://assets/icons/icon_ability_all_for_one.png")),
            new AbilityVisual(AbilityId.Leader.MenacingPresence,
                new Icon("res://assets/icons/icon_ability_menacing_presence.png")),
            new AbilityVisual(AbilityId.Leader.OneForAll, new Icon("res://assets/icons/icon_ability_one_for_all.png")),
            new AbilityVisual(AbilityId.Slave.Build, new Icon("res://assets/icons/icon_ability_build.png")),
            new AbilityVisual(AbilityId.Slave.Repair, new Icon("res://assets/icons/icon_ability_repair.png")),
            new AbilityVisual(AbilityId.Slave.ManualLabour,
                new Icon("res://assets/icons/icon_ability_manual_labour.png")),
            new AbilityVisual(AbilityId.Quickdraw.Doubleshot,
                new Icon("res://assets/icons/icon_ability_doubleshot.png")),
            new AbilityVisual(AbilityId.Quickdraw.Cripple, new Icon("res://assets/icons/icon_ability_cripple.png")),
            new AbilityVisual(AbilityId.Gorger.FanaticDetonation,
                new Icon("res://assets/icons/icon_ability_fanatic_suicide.png")),
            new AbilityVisual(AbilityId.Gorger.Disease, new Icon("res://assets/icons/icon_ability_disease.png")),
            new AbilityVisual(AbilityId.Camou.SilentAssassin,
                new Icon("res://assets/icons/icon_ability_silent_assassin.png")),
            new AbilityVisual(AbilityId.Camou.Infiltration, new Icon("res://assets/icons/icon_ability_climb.png")),
            new AbilityVisual(AbilityId.Shaman.WondrousGoo,
                new Icon("res://assets/icons/icon_ability_wondrous_goo.png"),
                Preview:
                [
                    new EntityArea(DoodadId.ShamanWondrousGoo),
                    new EntityArea(DoodadId.ShamanWondrousGoo, With: BehaviourId.Shaman.WondrousGooFeatureBuff)
                ]),
            new AbilityVisual(AbilityId.Pyre.WallOfFlames,
                new Icon("res://assets/icons/icon_ability_wall_of_flames.png")),
            new AbilityVisual(AbilityId.Pyre.PhantomMenace,
                new Icon("res://assets/icons/icon_ability_phantom_menace.png")),
            new AbilityVisual(AbilityId.BigBadBull.UnleashTheRage,
                new Icon("res://assets/icons/icon_ability_unleash_the_rage.png"),
                Preview:
                [
                    new SearchArea(EffectId.BigBadBull.UnleashTheRageSearch),
                    new SearchArea(EffectId.BigBadBull.UnleashTheRageSearch, OnlyFound: true)
                ]),
            new AbilityVisual(AbilityId.Mummy.SpawnRoach, new Icon("res://assets/icons/icon_ability_spawn_roach.png"),
                Preview: [new EntityArea(UnitId.Roach)]),
            new AbilityVisual(AbilityId.Mummy.LeapOfHunger,
                new Icon("res://assets/icons/icon_ability_leap_of_hunger.png")),
            new AbilityVisual(AbilityId.Mummy.SpawnRoachModified,
                new Icon("res://assets/icons/icon_ability_spawn_roach.png"),
                Preview: [new EntityArea(UnitId.Roach)]),
            new AbilityVisual(AbilityId.Roach.DegradingCarapace,
                new Icon("res://assets/icons/icon_ability_degrading_carapace.png")),
            new AbilityVisual(AbilityId.Roach.CorrosiveSpit,
                new Icon("res://assets/icons/icon_ability_corrosive_spit.png")),
            new AbilityVisual(AbilityId.Parasite.ParalysingGrasp,
                new Icon("res://assets/icons/icon_ability_paralysing_grasp.png")),
            new AbilityVisual(AbilityId.Horrior.ExpertFormation, Icon.Placeholder),
            new AbilityVisual(AbilityId.Horrior.Mount, Icon.Placeholder),
            new AbilityVisual(AbilityId.Marksman.CriticalMark, Icon.Placeholder),
            new AbilityVisual(AbilityId.Surfer.Dismount, Icon.Placeholder),
            new AbilityVisual(AbilityId.Mortar.DeadlyAmmunition, Icon.Placeholder),
            new AbilityVisual(AbilityId.Mortar.Reload, Icon.Placeholder),
            new AbilityVisual(AbilityId.Mortar.PiercingBlast, Icon.Placeholder),
            new AbilityVisual(AbilityId.Hawk.TacticalGoggles, Icon.Placeholder),
            new AbilityVisual(AbilityId.Hawk.Leadership, Icon.Placeholder),
            new AbilityVisual(AbilityId.Hawk.HealthKit, Icon.Placeholder),
            new AbilityVisual(AbilityId.Engineer.AssembleMachine, Icon.Placeholder),
            new AbilityVisual(AbilityId.Engineer.Operate, Icon.Placeholder),
            new AbilityVisual(AbilityId.Engineer.Repair, Icon.Placeholder),
            new AbilityVisual(AbilityId.Cannon.Machine, Icon.Placeholder),
            new AbilityVisual(AbilityId.Cannon.HeatUp, Icon.Placeholder),
            new AbilityVisual(AbilityId.Ballista.Machine, Icon.Placeholder),
            new AbilityVisual(AbilityId.Ballista.AddOn, Icon.Placeholder),
            new AbilityVisual(AbilityId.Ballista.Aim, Icon.Placeholder),
            new AbilityVisual(AbilityId.Radar.Machine, Icon.Placeholder),
            new AbilityVisual(AbilityId.Radar.ResonatingSweep, Icon.Placeholder),
            new AbilityVisual(AbilityId.Radar.RadioLocation, Icon.Placeholder),
            new AbilityVisual(AbilityId.Vessel.Machine, Icon.Placeholder),
            new AbilityVisual(AbilityId.Vessel.AbsorbentField, Icon.Placeholder),
            new AbilityVisual(AbilityId.Vessel.Fortify, Icon.Placeholder),
            new AbilityVisual(AbilityId.Omen.Rendition, Icon.Placeholder),
            new AbilityVisual(AbilityId.Omen.RenditionPlacement, Icon.Placeholder),

            #endregion
        ];
    }
}
