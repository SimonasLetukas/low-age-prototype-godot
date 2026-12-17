using System.Collections.Generic;

namespace LowAgeCore;

/// <summary>
/// Research acquired per player and research definitions. Implemented by <see cref="ResearchState"/>.
/// </summary>
public interface IResearchService
{
    /// <summary>The player gained research they didn't have (while an event applies, on every peer).</summary>
    event Action<Player, ResearchId> ResearchGained;

    void GainResearch(Player player, ResearchId researchId);
    
    HashSet<ResearchId> GetResearchByPlayer(Player player);
    ResearchDefinition GetResearchById(ResearchId id);
}
