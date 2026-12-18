using LowAgeData;
using LowAgeData.Collections;
using Newtonsoft.Json;
using Newtonsoft.Json.Converters;
using Newtonsoft.Json.Serialization;

var resources = ResourcesCollection.Get();
var factions = FactionsCollection.Get();
var researches = ResearchesCollection.Get();
var tiles = TilesCollection.Get();
var units = UnitsCollection.Get();
var structures = StructuresCollection.Get();
var doodads = DoodadsCollection.Get();
var abilities = AbilitiesCollection.Get();
var effects = EffectsCollection.Get();
var behaviours = BehavioursCollection.Get();
var masks = MasksCollection.Get();

var outputObject = new Blueprint
{
    Resources = resources,
    Factions = factions,
    Researches = researches,
    Entities = new EntityBlueprint
    {
        Units = units,
        Structures = structures,
        Doodads = doodads
    },
    Tiles = tiles,
    Abilities = abilities,
    Effects = effects,
    Behaviours = behaviours,
    Masks = masks
};

var jsonSettings = new JsonSerializerSettings
{
    ContractResolver = new DefaultContractResolver
    {
        NamingStrategy = new CamelCaseNamingStrategy()
        //NamingStrategy = new SnakeCaseNamingStrategy()
    },
    Formatting = Formatting.Indented,
    TypeNameAssemblyFormatHandling = TypeNameAssemblyFormatHandling.Simple,
    SerializationBinder = new KnownTypesBinder(),
    TypeNameHandling = TypeNameHandling.Auto
};
jsonSettings.Converters.Add(new StringEnumConverter());
var outputJson = JsonConvert.SerializeObject(outputObject, jsonSettings);

Write("data.json", outputJson);
Write("visual.json", VisualBlueprint.FromCollections().ToJson());

static void Write(string fileName, string json)
{
    var path = Path.Combine(FindRepositoryRoot(), "data", fileName);
    File.WriteAllText(path, json);
    Console.WriteLine($"Written {path}");
}

// The generator can run from any build output folder; the repository root is where LowAge.sln is.
static string FindRepositoryRoot()
{
    var directory = new DirectoryInfo(AppContext.BaseDirectory);
    while (directory is not null && File.Exists(Path.Combine(directory.FullName, "LowAge.sln")) is false)
        directory = directory.Parent;

    return directory?.FullName 
           ?? throw new DirectoryNotFoundException("Could not find the repository root (LowAge.sln).");
}
