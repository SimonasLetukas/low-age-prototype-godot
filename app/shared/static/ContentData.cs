using System;
using System.Linq;
using Godot;
using LowAgeData;
using Newtonsoft.Json;
using FileAccess = Godot.FileAccess;

/// <summary>
/// Handles game data blueprint.
/// </summary>
public partial class ContentData : Node
{
    public event Action<Save> SaveUpdated = delegate { };
    
    public static ContentData Instance = null!;

    public Blueprint Blueprint { get; private set; } = null!;
    public string BlueprintHash { get; private set; } = null!;
    public Save? Save { get; private set; }

    /// <summary>
    /// The name of the loaded save's file (without its folder and extension), as the player who loaded it chose.
    /// </summary>
    public string? SaveName { get; private set; }

    /// <summary>
    /// Whether the loaded save was made with another game version or other content (it may replay differently).
    /// </summary>
    public bool SaveIsFromAnotherVersion => Save is not null
                                            && (Save.GameVersion != Save.CurrentGameVersion
                                                || Save.DataHash != BlueprintHash);
    
    private const string DataBlueprintLocation = "res://data/data.json";

    public override void _Ready()
    {
        base._Ready();
        
        // ReSharper disable once NullCoalescingConditionIsAlwaysNotNullAccordingToAPIContract
        Instance ??= this;
    }
    
    public void Reset()
    {
        Blueprint = null!;
        BlueprintHash = null!;
        Save = null;
        SaveName = null;
    }
    
    public void ReadBlueprint() 
        // TODO to save resources currently both server and client read from their local files,
        // it should be transferred by server instead to have one source of truth.
    {
        using var dataFile = FileAccess.Open(DataBlueprintLocation, FileAccess.ModeFlags.Read);
        var dataJson = dataFile.GetAsText(); 
        dataFile.Close();

        BlueprintHash = Blueprint.ComputeHash(dataJson);
        Blueprint = JsonConvert.DeserializeObject<Blueprint>(dataJson, new JsonSerializerSettings
        {
            SerializationBinder = new KnownTypesBinder(),
            TypeNameHandling = TypeNameHandling.Auto
        })!;
    }

    public ResearchDefinition GetResearchBlueprintById(ResearchId id) => Blueprint.Researches.First(x => x.Id.Equals(id));

    public Data.Entity GetEntityBlueprintById(EntityId id)
    {
        return (Blueprint.Entities.Units.FirstOrDefault(x => x.Id.Equals(id)) 
                ?? Blueprint.Entities.Structures.FirstOrDefault(x => x.Id.Equals(id)) as Data.Entity) 
               ?? Blueprint.Entities.Doodads.First(x => x.Id.Equals(id));
    }
    
    public void SetSave(Save save, string? name = null)
    {
        Save = save;
        SaveName = name;
        SaveUpdated(Save);
    }
}