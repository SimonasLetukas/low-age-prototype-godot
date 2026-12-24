using System;
using System.Collections.Generic;
using System.Linq;

namespace LowAgeCore;

/// <summary>
/// Order in which actors act in the action phase. Each completed actor with initiative that is not working on a
/// planning-phase action rolls 19-sided dice, one per point of its maximum initiative (sum / 10), plus a bonus for the
/// initiative it did not use last time; the result becomes its current initiative. Higher initiative acts first,
/// ties keep the creation order (by creation token, then instance id), and actors with the same initiative alternate
/// between players following a player priority that rotates after every round of alternation.
/// </summary>
public class InitiativeOrder
{
    private readonly List<Player> _playerPriority;
    private readonly SharedRandom _random;

    /// <param name="random">The game's random source (the rolls).</param>
    public InitiativeOrder(IEnumerable<Player> players, SharedRandom random)
    {
        _playerPriority = players.OrderBy(player => player.StableId).ToList();
        _random = random;
    }

    /// <param name="actors">Candidates in the order the game keeps its entities.</param>
    /// <param name="coreOf">The core actor of a candidate.</param>
    /// <param name="isSkipped">Candidates excluded besides the rules above (e.g. being destroyed, or working on a
    /// planning-phase ability that consumes the action).</param>
    /// <param name="deterministic">Debug option: use the maximum initiative instead of rolling.</param>
    public IList<TActor> Sort<TActor>(IEnumerable<TActor> actors, Func<TActor, Actor> coreOf,
        Func<TActor, bool> isSkipped, bool deterministic) where TActor : notnull
    {
        var rolled = Roll(actors, coreOf, isSkipped, deterministic);

        var groupedBySortedInitiative = rolled
            .OrderByDescending(pair => deterministic ? (int)pair.Initiative : pair.Initiative)
            .ThenBy(pair => coreOf(pair.Actor).CreationToken)
            .ThenBy(pair => coreOf(pair.Actor).InstanceId)
            .GroupBy(pair => deterministic ? (int)pair.Initiative : pair.Initiative)
            .Select(group => group.Select(pair => pair.Actor));

        return ResolveIdenticalInitiatives(groupedBySortedInitiative, coreOf);
    }

    private List<(TActor Actor, float Initiative)> Roll<TActor>(IEnumerable<TActor> actors,
        Func<TActor, Actor> coreOf, Func<TActor, bool> isSkipped, bool deterministic)
    {
        var rolled = new List<(TActor Actor, float Initiative)>();

        foreach (var candidate in actors.OrderBy(a => coreOf(a).CreationToken).ThenBy(a => coreOf(a).InstanceId))
        {
            var actor = coreOf(candidate);
            if (isSkipped(candidate)
                || actor.Stats.HasInitiative is false
                || actor.Lifecycle.IsCompleted is false)
                continue;

            var initiativeStat = actor.Stats.Initiative!;
            var initiativeBonus = (initiativeStat.MaxAmount - initiativeStat.CurrentAmount) / 1.5f;

            var initiative = deterministic
                ? initiativeStat.MaxAmount
                : Max((float)_random.RollMultiple(19, initiativeStat.MaxAmount).Sum() / 10 + initiativeBonus, 0);

            initiativeStat.Apply(Change.SetCurrent, initiative);

            rolled.Add((candidate, initiative));
        }

        return rolled;
    }

    private List<TActor> ResolveIdenticalInitiatives<TActor>(IEnumerable<IEnumerable<TActor>> groupedBySortedInitiative,
        Func<TActor, Actor> coreOf)
    {
        var finalOrder = new List<TActor>();

        foreach (var group in groupedBySortedInitiative)
        {
            var actorsByPlayer = new Dictionary<Player, List<TActor>>();
            foreach (var actor in group)
            {
                var player = coreOf(actor).Player;
                if (actorsByPlayer.ContainsKey(player) is false)
                    actorsByPlayer[player] = [];

                actorsByPlayer[player].Add(actor);
            }

            while (actorsByPlayer.Values.Any(entities => entities.Count > 0))
            {
                var uniquePlayerGroup = new List<TActor>();
                foreach (var player in actorsByPlayer.Keys
                             .Where(player => actorsByPlayer[player].Count > 0)
                             .OrderBy(player => player.StableId))
                {
                    uniquePlayerGroup.Add(actorsByPlayer[player].First());
                    actorsByPlayer[player].RemoveAt(0);
                }

                uniquePlayerGroup.Sort((a, b) => ComparePriority(coreOf(a).Player, coreOf(b).Player));
                RotatePriority();

                finalOrder.AddRange(uniquePlayerGroup);
            }
        }

        return finalOrder;
    }

    private int ComparePriority(Player p1, Player p2) => _playerPriority.IndexOf(p1).CompareTo(_playerPriority.IndexOf(p2));

    private void RotatePriority()
    {
        if (_playerPriority.Count < 1)
            return;

        var firstPlayer = _playerPriority.First();
        _playerPriority.RemoveAt(0);
        _playerPriority.Add(firstPlayer);
    }

    /// <summary>
    /// Same as the engine's float maximum the rule was written with (no NaN handling needed here).
    /// </summary>
    private static float Max(float a, float b) => a > b ? a : b;
}
