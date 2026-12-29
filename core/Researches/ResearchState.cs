using LowAgeData;

namespace LowAgeCore;

/// <summary>
/// Research acquired by each player in one game and how far the ones they started got, plus the research definitions
/// from the blueprint. Changed by the research ability and by research effects.
/// </summary>
public sealed class ResearchState : IResearchService
{
    private readonly Dictionary<Player, HashSet<ResearchId>> _researchByPlayer = [];
    private readonly Dictionary<Player, Dictionary<ResearchId, IList<Payment>>> _paidSoFarByPlayer = [];
    private readonly Dictionary<ResearchId, ResearchDefinition> _researchById = [];

    public ResearchState(Blueprint blueprint, IEnumerable<Player> players)
    {
        foreach (var player in players)
        {
            _researchByPlayer[player] = [];
            _paidSoFarByPlayer[player] = [];
        }

        foreach (var research in blueprint.Researches)
            _researchById[research.Id] = research;
    }

    public event Action<Player, ResearchId> ResearchGained = delegate { };

    public void GainResearch(Player player, ResearchId researchId)
    {
        _paidSoFarByPlayer[player].Remove(researchId);
        if (_researchByPlayer[player].Add(researchId))
            ResearchGained(player, researchId);
    }

    public IList<Payment>? GetPaidSoFar(Player player, ResearchId researchId)
        => _paidSoFarByPlayer[player].GetValueOrDefault(researchId);

    public void KeepPaidSoFar(Player player, ResearchId researchId, IList<Payment> paidSoFar)
        => _paidSoFarByPlayer[player][researchId] = paidSoFar.ToList();

    /// <summary>The researches the player started and hasn't finished.</summary>
    public IEnumerable<ResearchId> GetStartedByPlayer(Player player) => _paidSoFarByPlayer[player].Keys;

    public HashSet<ResearchId> GetResearchByPlayer(Player player) => _researchByPlayer[player];

    public ResearchDefinition GetResearchById(ResearchId id) => _researchById[id];
}
