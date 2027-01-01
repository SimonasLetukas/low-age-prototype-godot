using System;
using Godot;
using Newtonsoft.Json;
using FileAccess = Godot.FileAccess;

public partial class Config : Node, IGameOptions
{
    public const string SavePath = @"user://config.json";
    public static Config Instance = null!;

    /// <summary>A preference changed that the running game has to show at once (the others are read when needed).</summary>
    public event Action ShownPreferenceChanged = delegate { };
    
    public void Save()
    {
        _data ??= new ConfigData();
        
        using var file = FileAccess.Open(SavePath, FileAccess.ModeFlags.Write);
        
        if (file == null)
        {
            var err = FileAccess.GetOpenError();
            Log.Error(nameof(Config), nameof(Save), $"Failed to open config file. Error: {err}");
            return;
        }
        
        file.StoreString(ToString());
        file.Close();
    }

    public void Load()
    {
        if (FileAccess.FileExists(SavePath) is false)
        {
            _data = new ConfigData();
            return;
        }

        using var file = FileAccess.Open(SavePath, FileAccess.ModeFlags.Read);
        FromString(file.GetAsText());
        file.Close();
    }

    public override string ToString() => JsonConvert.SerializeObject(_data);

    public bool FromString(string value)
    {
        try
        {
            var obj = JsonConvert.DeserializeObject<ConfigData>(value);
            _data = obj ?? throw new Exception($"Config value '{value}' returned null after deserialization.");
            return true;
        }
        catch (Exception e)
        {
            Log.Error(nameof(Config), nameof(FromString), e.Message);
            return false;
        }
    }

    public AnimationSpeeds AnimationSpeed
    {
        get => GetData().AnimationSpeed;
        set => GetData().AnimationSpeed = value;
    }

    /// <summary>
    /// How long one animation step lasts at the animation speed: a unit moving one tile, a transition's step.
    /// </summary>
    public float AnimationStepSeconds => AnimationSpeed switch
    {
        AnimationSpeeds.Fast => 0.1f,
        AnimationSpeeds.Medium => 0.25f,
        AnimationSpeeds.Slow => 0.5f,
        _ => 0.25f
    };

    /// <summary>How long the AI seats this player hosts wait between their steps in the action phase.</summary>
    public AiSpeeds AiSpeed
    {
        get => GetData().AiSpeed;
        set => GetData().AiSpeed = value;
    }

    /// <summary>
    /// The least time between a hosted AI seat's steps in the action phase, by <see cref="AiSpeed"/>.
    /// </summary>
    public TimeSpan AiActionStepDelay => AiSpeed switch
    {
        AiSpeeds.Slow => TimeSpan.FromSeconds(1.5),
        AiSpeeds.Medium => TimeSpan.FromSeconds(0.8),
        AiSpeeds.Fast => TimeSpan.FromSeconds(0.4),
        _ => TimeSpan.Zero
    };

    public bool ConnectTerrain
    {
        get => GetData().ConnectTerrain;
        set => GetData().ConnectTerrain = value;
    }

    public FactionId StartingFaction
    {
        get => GetData().StartingFaction;
        set => GetData().StartingFaction = value;
    }

    public bool LargeCursor
    {
        get => GetData().LargeCursor;
        set
        {
            GetData().LargeCursor = value;
            ShownPreferenceChanged();
        }
    }

    /// <summary>How many times its normal size the interface is drawn at (see <see cref="InterfaceScaler"/>).</summary>
    public int InterfaceScale
    {
        get => GetData().InterfaceScale;
        set => GetData().InterfaceScale = value;
    }

    public bool ShowHints
    {
        get => GetData().ShowHints;
        set
        {
            GetData().ShowHints = value;
            ShownPreferenceChanged();
        }
    }
    
    public bool WaitForCompletedMovement
    {
        get => GetData().WaitForCompletedMovement;
        set => GetData().WaitForCompletedMovement = value;
    }

    public bool AllowSameTeamCombat
    {
        get => GetData().AllowSameTeamCombat;
        set => GetData().AllowSameTeamCombat = value;
    }
    
    public bool ResearchEnabled
    {
        get => GetData().ResearchEnabled;
        set => GetData().ResearchEnabled = value;
    }

    public bool DeterministicInitiative
    {
        get => GetData().DeterministicInitiative;
        set => GetData().DeterministicInitiative = value;
    }

    public bool UseLineOfSight
    {
        get => GetData().UseLineOfSight;
        set => GetData().UseLineOfSight = value;
    }

    /// <summary>What every player starts with (none: the factions' first starting setup).</summary>
    public StartingSetupId? StartingSetup
    {
        get => GetData().StartingSetup;
        set => GetData().StartingSetup = value;
    }

    /// <summary>
    /// The gameplay options (the rules, synced to every player when this player starts a game); the other settings
    /// are this player's own.
    /// </summary>
    public GameOptions ToGameOptions() => new(AllowSameTeamCombat, DeterministicInitiative, UseLineOfSight,
        ResearchEnabled, StartingSetup);

    public void SetGameplayDefaults()
    {
        var configData = new ConfigData();
        AllowSameTeamCombat = configData.AllowSameTeamCombat;
        ResearchEnabled = configData.ResearchEnabled;
        DeterministicInitiative = configData.DeterministicInitiative;
        UseLineOfSight = configData.UseLineOfSight;
        StartingSetup = configData.StartingSetup;
    }

    private ConfigData? _data;
    private ConfigData GetData()
    {
        if (_data is null)
            Load();
        
        return _data!;
    }
    
    public override void _Ready()
    {
        base._Ready();

        if (LaunchMode.IsServer)
            return;
        
        Log.Info(nameof(Config), nameof(_Ready), $"User data dir: {OS.GetUserDataDir()}");
        
        // ReSharper disable once NullCoalescingConditionIsAlwaysNotNullAccordingToAPIContract
        Instance ??= this;
        
        Load();
        Save();
    }

    private class ConfigData
    {
        // Preferences
        public AnimationSpeeds AnimationSpeed { get; set; } = AnimationSpeeds.Fast;
        public AiSpeeds AiSpeed { get; set; } = AiSpeeds.Medium;
        public bool ConnectTerrain { get; set; } = false;
        public FactionId StartingFaction { get; set; } = FactionId.Uee;
        public bool LargeCursor { get; set; } = false;
        public int InterfaceScale { get; set; } = 1;
        public bool ShowHints { get; set; } = true;
        public bool WaitForCompletedMovement { get; set; } = false; // TODO missing from settings
        
        // Gameplay
        public bool AllowSameTeamCombat { get; set; } = false;
        public bool ResearchEnabled { get; set; } = true;
        public bool DeterministicInitiative { get; set; } = false;
        public bool UseLineOfSight { get; set; } = true;
        public StartingSetupId? StartingSetup { get; set; }
    }

    public enum AnimationSpeeds
    {
        Slow,
        Medium,
        Fast
    }

    public enum AiSpeeds
    {
        Slow,
        Medium,
        Fast,
        Instant
    }
}