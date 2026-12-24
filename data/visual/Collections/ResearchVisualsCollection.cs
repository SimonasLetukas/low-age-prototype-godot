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
            new ResearchVisual(ResearchId.Uee.FusionCoreUpgrade, Icon.Placeholder),
            new ResearchVisual(ResearchId.Uee.CelestiumCoreUpgrade, Icon.Placeholder),
            new ResearchVisual(ResearchId.Uee.HeightenedConductivity, Icon.Placeholder),
            new ResearchVisual(ResearchId.Uee.HoverboardReignition, Icon.Placeholder),
            new ResearchVisual(ResearchId.Uee.ExplosiveShrapnel, Icon.Placeholder),
            new ResearchVisual(ResearchId.Uee.MdPractice, Icon.Placeholder),
            new ResearchVisual(ResearchId.Uee.CelestiumCoatedMaterials, Icon.Placeholder),
            new ResearchVisual(ResearchId.Uee.HardenedMatrix, Icon.Placeholder),
        ];
    }
}
