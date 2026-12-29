namespace LowAgeCore;

/// <summary>
/// Content the rules can't play as written, found when the content is checked (the real content's and the test
/// content's tests): each finding names what is wrong where.
/// </summary>
public static class ContentChecks
{
    /// <summary>
    /// An attack's reach (<see cref="Data.AttackReach"/>) is only a build's placement area (not into its own walkable
    /// tiles) or a targeted ability's target area, there being no owner's attack to follow anywhere else (a search's
    /// shape, a leash area, a mask's shape), and only of actors with that attack.
    /// </summary>
    public static IEnumerable<string> AttackReachProblems(Blueprint content)
    {
        foreach (var search in content.Effects.OfType<Data.Search>().Where(search => search.Shape is Data.AttackReach))
            yield return $"{search.Id}: a search's shape can't be an attack's reach";

        foreach (var mask in content.Behaviours.OfType<Data.MaskProvider>()
                     .Where(mask => mask.MaskShape is Data.AttackReach))
            yield return $"{mask.Id}: a mask's shape can't be an attack's reach";

        foreach (var target in content.Abilities.OfType<Data.Target>()
                     .Where(target => target.LeashArea is Data.AttackReach))
            yield return $"{target.Id}: a leash area can't be an attack's reach";

        foreach (var build in content.Abilities.OfType<Data.Build>()
                     .Where(build => build.UseWalkableTilesAsPlacementArea && build.PlacementArea is Data.AttackReach))
            yield return $"{build.Id}: a build into its own walkable tiles can't take an attack's reach";

        var reaches = content.Abilities
            .Select(ability => (ability.Id, Area: ability switch
            {
                Data.Build build => build.PlacementArea,
                Data.Target target => target.TargetArea,
                _ => null
            }))
            .Where(each => each.Area is Data.AttackReach)
            .ToDictionary(each => each.Id, each => ((Data.AttackReach)each.Area!).AttackType);
        foreach (var actor in content.Entities.Units.Cast<Data.Actor>().Concat(content.Entities.Structures))
        foreach (var id in actor.Abilities.Where(reaches.ContainsKey))
            if (actor.Statistics.OfType<Data.AttackStat>().Any(attack => attack.AttackType.Equals(reaches[id])) is false)
                yield return $"{actor.Id}: {id} follows its {reaches[id]} attack, which it doesn't have";
    }

    /// <summary>
    /// An ability standing in for an attack (<see cref="Data.AttackOverride"/>) is on actors with that attack, and the
    /// only one for it.
    /// </summary>
    public static IEnumerable<string> AttackOverrideProblems(Blueprint content)
    {
        var overrides = content.Abilities.OfType<Data.AttackOverride>().ToDictionary(ability => ability.Id);
        foreach (var actor in content.Entities.Units.Cast<Data.Actor>().Concat(content.Entities.Structures))
        foreach (var ofType in actor.Abilities.Distinct().Where(overrides.ContainsKey).Select(id => overrides[id])
                     .GroupBy(ability => ability.AttackType))
        {
            if (ofType.Count() > 1)
                yield return $"{actor.Id}: {string.Join(" and ", ofType.Select(ability => ability.Id))} both stand in " +
                             $"for its {ofType.Key} attack";
            if (actor.Statistics.OfType<Data.AttackStat>().Any(attack => attack.AttackType.Equals(ofType.Key)) is false)
                yield return $"{actor.Id}: {ofType.First().Id} stands in for its {ofType.Key} attack, which it doesn't have";
        }
    }

    /// <summary>
    /// A counter's trigger amount is one it can count to, and all its counts share its duration; an effect modifying
    /// counters names counters only, and changes what they counted by adding, subtracting or setting
    /// (<see cref="ModifyCounter"/>).
    /// </summary>
    public static IEnumerable<string> CounterProblems(Blueprint content)
    {
        var counters = content.Behaviours.OfType<Data.Counter>().ToList();
        foreach (var counter in counters)
        {
            if (counter.TriggerAmount < 1 || counter.TriggerAmount > counter.MaxAmount)
                yield return $"{counter.Id}: it never counts to its trigger amount {counter.TriggerAmount}, only from " +
                             $"1 to {counter.MaxAmount}";
            if (counter.SeparateDurations)
                yield return $"{counter.Id}: separate durations of its counts aren't implemented";
        }

        foreach (var modify in content.Effects.OfType<Data.ModifyCounter>())
        {
            if (ModifyCounter.IsSupported(modify.Change) is false)
                yield return $"{modify.Id}: {modify.Change} of a counter isn't implemented";
            foreach (var id in modify.CountersToModify.Where(id => counters.Any(counter => counter.Id.Equals(id)) is false))
                yield return $"{modify.Id}: {id} is no counter";
        }
    }

    /// <summary>
    /// A buff's duration modification adds to, subtracts from or sets what is left (<see cref="EndsAt.Modify"/>), by a
    /// whole amount, of a behaviour that counts down (one lasting until death or instant has nothing to change).
    /// </summary>
    public static IEnumerable<string> DurationModificationProblems(Blueprint content)
    {
        foreach (var buff in content.Behaviours.OfType<Data.Buff>())
        foreach (var modification in buff.InitialModifications.Concat(buff.FinalModifications)
                     .OfType<DurationModification>())
        {
            var id = modification.BehaviourToModify;
            if (EndsAt.IsSupported(modification.Change) is false)
                yield return $"{buff.Id}: {modification.Change} of a duration isn't implemented";
            if (modification.Amount % 1 != 0)
                yield return $"{buff.Id}: a duration of {id} can't change by {modification.Amount}, only by whole counts";
            if (content.Behaviours.FirstOrDefault(behaviour => behaviour.Id.Equals(id)) is not { } modified)
                yield return $"{buff.Id}: {id} is no behaviour";
            else if (new EndsAt(modified.EndsAt).CountsDown is false)
                yield return $"{buff.Id}: {id} doesn't count down, so its duration can't change";
        }
    }
}
