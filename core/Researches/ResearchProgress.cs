namespace LowAgeCore;

/// <summary>
/// Where each research of a player stands: researched, in progress (by which of the player's research abilities and
/// how many turns it still needs) or not researched yet. Covers the research of the player's faction and any other
/// the player has or researches.
/// </summary>
public sealed class ResearchProgress(GameWorld world)
{
    public IList<ResearchStatus> Of(Player player)
    {
        var researched = world.Research.GetResearchByPlayer(player);
        var inProgress = world.Entities.All
            .OfType<Actor>()
            .Where(actor => actor.Player.Equals(player))
            .SelectMany(actor => actor.Abilities.OfType<Research>())
            .SelectMany(ability => ability.FocusQueue.Take(1).Select(focus => (Ability: ability, Focus: focus)))
            .GroupBy(work => work.Focus.ResearchId)
            .ToDictionary(group => group.Key, group => group.ToList());

        return world.Content.Researches
            .Where(research => research.Faction.Equals(player.Faction)
                               || researched.Contains(research.Id)
                               || inProgress.ContainsKey(research.Id))
            .Select(research => researched.Contains(research.Id)
                ? new ResearchStatus(research, ResearchStatus.State.Researched, null, [])
                : inProgress.TryGetValue(research.Id, out var work)
                    ? new ResearchStatus(research, ResearchStatus.State.InProgress,
                        work.Min(w => w.Ability.TurnsLeft(w.Focus)), work.Select(w => w.Ability).ToList())
                    : new ResearchStatus(research, ResearchStatus.State.NotResearched, null, []))
            .ToList();
    }
}

/// <summary>
/// A research of a player (<see cref="ResearchProgress"/>): <see cref="TurnsLeft"/> while in progress, the fewest of
/// its <see cref="ResearchedBy"/> (<see cref="int.MaxValue"/> when it would never finish).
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
        Researched
    }
}
