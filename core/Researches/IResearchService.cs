using System.Collections.Generic;

namespace LowAgeCore;

/// <summary>
/// Research acquired per player and research definitions. Implemented by <see cref="ResearchState"/>.
/// </summary>
public interface IResearchService
{
    void GainResearch(Player player, ResearchId researchId);
    
    HashSet<ResearchId> GetResearchByPlayer(Player player);
    ResearchDefinition GetResearchById(ResearchId id);
}
