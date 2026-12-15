using LowAgeCommon;

namespace LowAgeData;

public class ResearchDefinition : IDisplayable
{
    public ResearchDefinition(
        ResearchId id,
        string displayName,
        string description,
        FactionId faction,
        string sprite)
    {
        Id = id;
        DisplayName = displayName;
        Description = description;
        Faction = faction;
        Sprite = sprite;
        CenterOffset = Vector2Int.Zero;
    }
    
    public ResearchId Id { get; }
    public string DisplayName { get; }
    public string Description { get; }
    public FactionId Faction { get; }
    public string? Sprite { get; }
    public Vector2Int CenterOffset { get; }
}