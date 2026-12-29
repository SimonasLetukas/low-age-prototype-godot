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

    /// <summary>
    /// What the player has paid so far of the non-consumable cost of a research started and not finished (nothing, when
    /// it was started without any to pay with); null when the player hasn't started it.
    /// </summary>
    IList<Payment>? GetPaidSoFar(Player player, ResearchId researchId);

    /// <summary>The player's research got this far (while an event applies, on every peer).</summary>
    void KeepPaidSoFar(Player player, ResearchId researchId, IList<Payment> paidSoFar);

    HashSet<ResearchId> GetResearchByPlayer(Player player);
    ResearchDefinition GetResearchById(ResearchId id);
}
