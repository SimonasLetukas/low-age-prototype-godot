using System.Collections.Generic;
using LowAgeData.Domain.Researches;

/// <summary>
/// Research acquired per player and research definitions. Implemented by <see cref="Researches"/>.
/// </summary>
public interface IResearchQueries
{
    HashSet<ResearchId> GetResearchByPlayer(Player player);
    Research GetResearchById(ResearchId id);
}
