namespace LowAgeVisualData.Collections;

/// <summary>The visuals of the researches.</summary>
public static class ResearchVisualsCollection
{
    public static List<ResearchVisual> Get()
    {
        return
        [
            new ResearchVisual(ResearchId.Revelators.PoisonedSlits,
                new Icon("res://assets/icons/icon_ability_cripple.png")),
            new ResearchVisual(ResearchId.Revelators.RadioactiveChyme,
                new Icon("res://assets/icons/icon_ability_disease.png")),
            new ResearchVisual(ResearchId.Revelators.SpikedRope, new Icon("res://assets/icons/icon_ability_climb.png")),
            new ResearchVisual(ResearchId.Revelators.QuestionableCargo,
                new Icon("res://assets/icons/icon_ability_phantom_menace.png")),
            new ResearchVisual(ResearchId.Revelators.HumanfleshRations, new Icon("res://assets/icons/icon_ability_leap_of_hunger.png")),
            new ResearchVisual(ResearchId.Revelators.AdaptiveDigestion, new Icon("res://assets/icons/icon_ability_corrosive_spit.png")),
            new ResearchVisual(ResearchId.Uee.FusionCoreUpgrade,
                new Icon("res://assets/icons/icon_ability_core_upgrade.png")),
            new ResearchVisual(ResearchId.Uee.CelestiumCoreUpgrade,
                new Icon("res://assets/icons/icon_ability_core_upgrade.png")),
            new ResearchVisual(ResearchId.Uee.HeightenedConductivity,
                new Icon("res://assets/icons/icon_ability_improved_power_grid.png")),
            new ResearchVisual(ResearchId.Uee.HoverboardReignition,
                new Icon("res://assets/icons/icon_ability_mount.png")),
            new ResearchVisual(ResearchId.Uee.ExplosiveShrapnel,
                new Icon("res://assets/icons/icon_ability_piercing_blast.png")),
            new ResearchVisual(ResearchId.Uee.MdPractice, new Icon("res://assets/icons/icon_ability_health_kit.png")),
            new ResearchVisual(ResearchId.Uee.CelestiumCoatedMaterials,
                new Icon("res://assets/icons/icon_ability_radio_location.png")),
            new ResearchVisual(ResearchId.Uee.HardenedMatrix, new Icon("res://assets/icons/icon_ability_fortify.png")),
        ];
    }
}
