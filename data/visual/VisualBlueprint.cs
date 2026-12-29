using LowAgeVisualData.Collections;
using Newtonsoft.Json;
using Newtonsoft.Json.Converters;
using Newtonsoft.Json.Serialization;

namespace LowAgeVisualData;

/// <summary>
/// Everything the game draws for its content, keyed by the content's ids (visual.json).
/// </summary>
public class VisualBlueprint
{
    public required IList<EntityVisual> Entities { get; init; }
    public required IList<AbilityVisual> Abilities { get; init; }
    public required IList<BehaviourVisual> Behaviours { get; init; }
    public required IList<ResearchVisual> Researches { get; init; }
    public required IList<ResourceVisual> Resources { get; init; }

    /// <summary>Terrain, in the order it is drawn: each on top of the ones before.</summary>
    public required IList<TileVisual> Tiles { get; init; }

    public required IList<MaskVisual> Masks { get; init; }
    public required IList<MapVisual> Map { get; init; }
    public required IList<TileLayout> TileLayouts { get; init; }

    private static readonly JsonSerializerSettings JsonSettings = new()
    {
        ContractResolver = new DefaultContractResolver { NamingStrategy = new CamelCaseNamingStrategy() },
        Formatting = Formatting.Indented,
        NullValueHandling = NullValueHandling.Ignore,
        SerializationBinder = new LookTypesBinder(),
        TypeNameHandling = TypeNameHandling.Auto,
        Converters = { new StringEnumConverter() }
    };

    /// <summary>The visuals as they are defined in the collections.</summary>
    public static VisualBlueprint FromCollections() => new()
    {
        Entities =
        [
            ..UnitVisualsCollection.Get(),
            ..StructureVisualsCollection.Get(),
            ..DoodadVisualsCollection.Get()
        ],
        Abilities = AbilityVisualsCollection.Get(),
        Behaviours = BehaviourVisualsCollection.Get(),
        Researches = ResearchVisualsCollection.Get(),
        Resources = ResourceVisualsCollection.Get(),
        Tiles = TileVisualsCollection.Get(),
        Masks = MaskVisualsCollection.Get(),
        Map = MapVisualsCollection.Get(),
        TileLayouts = TileLayoutsCollection.Get()
    };

    public static VisualBlueprint FromJson(string json)
        => JsonConvert.DeserializeObject<VisualBlueprint>(json, JsonSettings)
           ?? throw new InvalidOperationException("The visual data is empty.");

    public string ToJson() => JsonConvert.SerializeObject(this, JsonSettings);
}
