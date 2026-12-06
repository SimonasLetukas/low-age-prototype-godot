using LowAgeCore.Players;
using LowAgeData;
using LowAgeData.Domain.Researches;

namespace LowAgeCore.Researches;

/// <summary>
/// Research acquired by each player in one game, plus the research definitions from the blueprint. Changed by the
/// research ability (and later research effects) through <see cref="GainResearch"/>.
/// </summary>
public sealed class ResearchState : IResearchService
{
    private readonly Dictionary<Player, HashSet<ResearchId>> _researchByPlayer = [];
    private readonly Dictionary<ResearchId, Research> _researchById = [];

    public ResearchState(Blueprint blueprint, IEnumerable<Player> players)
    {
        foreach (var player in players)
            _researchByPlayer[player] = [];

        foreach (var research in blueprint.Researches)
            _researchById[research.Id] = research;
    }

    public void GainResearch(Player player, ResearchId researchId) => _researchByPlayer[player].Add(researchId);

    public HashSet<ResearchId> GetResearchByPlayer(Player player) => _researchByPlayer[player];

    public Research GetResearchById(ResearchId id) => _researchById[id];
}
