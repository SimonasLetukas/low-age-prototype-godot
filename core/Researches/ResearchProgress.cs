namespace LowAgeCore;

/// <summary>
/// Where each research of a player stands: researched, in progress (by which of the player's research abilities and how
/// many turns it still needs), paused (started, with nobody working on it) or not researched yet. Covers the research
/// of the player's faction and any other the player has or researches.
/// </summary>
public sealed class ResearchProgress(GameWorld world)
{
    public IList<ResearchStatus> Of(Player player)
    {
        var researched = world.Research.GetResearchByPlayer(player);
        var started = world.Research.GetStartedByPlayer(player).ToHashSet();
        var abilities = world.Entities.All
            .OfType<Actor>()
            .Where(actor => actor.Player.Equals(player))
            .SelectMany(actor => actor.Abilities.OfType<Research>())
            .ToList();
        var inProgress = abilities
            .SelectMany(ability => ability.FocusQueue.Take(1).Select(focus => (Ability: ability, Focus: focus)))
            .GroupBy(work => work.Focus.ResearchId)
            .ToDictionary(group => group.Key, group => group.ToList());

        return world.Content.Researches
            .Where(research => research.Faction.Equals(player.Faction)
                               || researched.Contains(research.Id)
                               || started.Contains(research.Id)
                               || inProgress.ContainsKey(research.Id))
            .Select(research => researched.Contains(research.Id)
                ? new ResearchStatus(research, ResearchStatus.State.Researched, null, [])
                : inProgress.TryGetValue(research.Id, out var work)
                    ? new ResearchStatus(research, ResearchStatus.State.InProgress,
                        work.Min(w => w.Ability.TurnsLeft(w.Focus)), work.Select(w => w.Ability).ToList())
                    : started.Contains(research.Id)
                        ? new ResearchStatus(research, ResearchStatus.State.Paused, TurnsLeft(research.Id), [])
                        : new ResearchStatus(research, ResearchStatus.State.NotResearched, null, []))
            .ToList();

        int? TurnsLeft(ResearchId research) => abilities
            .Where(ability => ability.Selection.Any(item => item.Name.Equals(research)))
            .Select(ability => (int?)ability.TurnsLeft(research))
            .Min();
    }
}

/// <summary>
/// A research of a player (<see cref="ResearchProgress"/>): <see cref="TurnsLeft"/> while in progress, the fewest of
/// its <see cref="ResearchedBy"/>, or paused, the fewest it would still need (<see cref="int.MaxValue"/> when it would
/// never finish; null when none of the player's abilities offers it).
/// </summary>
public sealed record ResearchStatus(
    ResearchDefinition Research,
    ResearchStatus.State Status,
    int? TurnsLeft,
    IList<Research> ResearchedBy)
{
    public enum State
    {
        NotResearched,
        InProgress,
        Paused,
        Researched
    }
}
