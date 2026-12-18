using System.Linq;
using Godot;
using LowAgeVisualData;
using FileAccess = Godot.FileAccess;

/// <summary>
/// What the game draws for its content, by the content's ids. Read when a visual is first asked for, so the server,
/// which draws nothing, doesn't need the file.
/// </summary>
public partial class VisualData : Node
{
    public static VisualData Instance = null!;

    private const string VisualBlueprintLocation = "res://data/visual.json";

    private VisualBlueprint Blueprint => _blueprint ??= ReadBlueprint();
    private VisualBlueprint? _blueprint;

    public override void _Ready()
    {
        base._Ready();

        // ReSharper disable once NullCoalescingConditionIsAlwaysNotNullAccordingToAPIContract
        Instance ??= this;
    }

    /// <summary>Every entity has a visual.</summary>
    public EntityVisual Of(EntityId id)
        => Blueprint.Entities.First(visual => visual.Id.Equals(id));

    /// <summary>Null when the ability shows nothing.</summary>
    public AbilityVisual? Of(AbilityId id)
        => Blueprint.Abilities.FirstOrDefault(visual => visual.Id.Equals(id));

    /// <summary>Null when the behaviour shows nothing.</summary>
    public BehaviourVisual? Of(BehaviourId id)
        => Blueprint.Behaviours.FirstOrDefault(visual => visual.Id.Equals(id));

    /// <summary>Null when the research shows nothing.</summary>
    public ResearchVisual? Of(ResearchId id)
        => Blueprint.Researches.FirstOrDefault(visual => visual.Id.Equals(id));

    /// <summary>Null when the resource shows nothing.</summary>
    public ResourceVisual? Of(ResourceId id)
        => Blueprint.Resources.FirstOrDefault(visual => visual.Id.Equals(id));

    /// <summary>
    /// How many pixels up a level of the behaviour's high ground is drawn, with everything standing on it.
    /// </summary>
    public int GetHighGroundHeight(BehaviourId id, int level) => Of(id)?.HighGroundHeights?[level] ?? 0;

    private static VisualBlueprint ReadBlueprint()
    {
        using var file = FileAccess.Open(VisualBlueprintLocation, FileAccess.ModeFlags.Read);
        return VisualBlueprint.FromJson(file.GetAsText());
    }
}
