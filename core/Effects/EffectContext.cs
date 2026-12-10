namespace LowAgeCore;

/// <summary>
/// What effect chains of one game need: content, services, the entities and tiles, and the engine host.
/// </summary>
public sealed class EffectContext
{
    public required Blueprint Content { get; init; }
    public required IResourceService Resources { get; init; }
    public required IResearchService Research { get; init; }
    public required EntityRegistry Entities { get; init; }
    public required TileGrid Tiles { get; init; }
    public required LowAgeCommon.Vector2Int MapSize { get; init; }
    public required IEffectHost Host { get; init; }
}
