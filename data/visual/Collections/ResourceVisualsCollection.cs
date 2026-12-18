namespace LowAgeVisualData.Collections;

/// <summary>The visuals of the resources.</summary>
public static class ResourceVisualsCollection
{
    public static List<ResourceVisual> Get()
    {
        return
        [
            new ResourceVisual(ResourceId.Scraps, new Icon("res://assets/sprites/resources/scraps indexed.png")),
            new ResourceVisual(ResourceId.Celestium, new Icon("res://assets/sprites/resources/celestium indexed.png")),
            new ResourceVisual(ResourceId.Population,
                new Icon("res://assets/sprites/resources/population indexed.png")),
            new ResourceVisual(ResourceId.WeaponStorage,
                new Icon("res://assets/sprites/resources/weapon all indexed.png")),
            new ResourceVisual(ResourceId.MeleeWeapon,
                new Icon("res://assets/sprites/resources/weapon melee indexed.png")),
            new ResourceVisual(ResourceId.RangedWeapon,
                new Icon("res://assets/sprites/resources/weapon ranged indexed.png")),
            new ResourceVisual(ResourceId.SpecialWeapon,
                new Icon("res://assets/sprites/resources/weapon special indexed.png")),
            new ResourceVisual(ResourceId.Faith, new Icon("res://assets/sprites/resources/faith indexed.png")),
        ];
    }
}
