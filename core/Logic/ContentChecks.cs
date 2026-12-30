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
        foreach (var actor in Actors(content))
        foreach (var id in AbilityForms(actor, content).SelectMany(forms => forms).Distinct().Where(reaches.ContainsKey))
            if (actor.Statistics.OfType<Data.AttackStat>().Any(attack => attack.AttackType.Equals(reaches[id])) is false)
                yield return $"{actor.Id}: {id} follows its {reaches[id]} attack, which it doesn't have";
    }

    /// <summary>
    /// An ability standing in for an attack (<see cref="Data.AttackOverride"/>) is on actors with that attack, and the
    /// only one for it, whatever its abilities are turned into (<see cref="AbilityForms"/>).
    /// </summary>
    public static IEnumerable<string> AttackOverrideProblems(Blueprint content)
    {
        var overrides = content.Abilities.OfType<Data.AttackOverride>().ToDictionary(ability => ability.Id);
        foreach (var actor in Actors(content))
        foreach (var ofType in AbilityForms(actor, content)
                     .SelectMany((forms, index) => forms.Where(overrides.ContainsKey)
                         .Select(id => (Index: index, Ability: overrides[id])))
                     .GroupBy(form => form.Ability.AttackType))
        {
            if (ofType.Select(form => form.Index).Distinct().Count() > 1)
                yield return $"{actor.Id}: {string.Join(" and ", ofType.Select(form => form.Ability.Id))} both stand in " +
                             $"for its {ofType.Key} attack";
            if (actor.Statistics.OfType<Data.AttackStat>().Any(attack => attack.AttackType.Equals(ofType.Key)) is false)
                yield return $"{actor.Id}: {ofType.First().Ability.Id} stands in for its {ofType.Key} attack, which it " +
                             "doesn't have";
        }
    }

    /// <summary>
    /// An ability allowed after moving (<see cref="Data.Ability.AllowedAfterMoving"/>) is one used in its actor's action
    /// that takes its ability action: anywhere else it would say nothing.
    /// </summary>
    public static IEnumerable<string> AllowedAfterMovingProblems(Blueprint content) => content.Abilities
        .Where(ability => ability.AllowedAfterMoving && (ability.TurnPhase.Equals(TurnPhase.Action) is false
                                                         || ability is Data.AttackOverride))
        .Select(ability => $"{ability.Id}: it isn't used with the ability action of an action phase, so moving doesn't matter");

    private static IEnumerable<Data.Actor> Actors(Blueprint content)
        => content.Entities.Units.Cast<Data.Actor>().Concat(content.Entities.Structures);

    /// <summary>
    /// For each ability an actor is made with: itself and everything it can be turned into
    /// (<see cref="Data.ModifyAbility"/>), one of which the actor has at a time.
    /// </summary>
    private static IEnumerable<IReadOnlyCollection<AbilityId>> AbilityForms(Data.Actor actor, Blueprint content)
    {
        var turnedInto = content.Effects.OfType<Data.ModifyAbility>()
            .ToLookup(modify => modify.AbilityToModify, modify => modify.ModifiedAbility);
        foreach (var ability in actor.Abilities.Distinct())
        {
            var forms = new HashSet<AbilityId>();
            var left = new Queue<AbilityId>([ability]);
            while (left.TryDequeue(out var form))
            {
                if (forms.Add(form) is false)
                    continue;

                foreach (var next in turnedInto[form])
                    left.Enqueue(next);
            }

            yield return forms;
        }
    }

    /// <summary>
    /// An owner of a behaviour, or an attacker, is named as one of the chain: its initiator, source or origin
    /// (<see cref="Location.Self"/>, <see cref="Location.Source"/>, <see cref="Location.Origin"/>). Any other location
    /// names nobody, so the behaviour would be nobody's and the condition never met.
    /// </summary>
    public static IEnumerable<string> NamedEntityProblems(Blueprint content)
    {
        var named = new List<(string Where, Location? Location)>();
        foreach (var effect in content.Effects)
        {
            named.Add((effect.Id.ToString(), effect switch
            {
                Data.ApplyBehaviour apply => apply.BehaviourOwner,
                Data.RemoveBehaviour remove => remove.BehaviourOwner,
                Data.CreateEntity create => create.BehaviourOwner,
                _ => null
            }));
            named.AddRange(NamedIn(effect.Validators).Select(location => (effect.Id.ToString(), location)));
        }

        foreach (var behaviour in content.Behaviours)
        {
            named.AddRange(NamedIn(Behaviour.ValidatorsOf(behaviour))
                .Select(location => (behaviour.Id.ToString(), location)));
        }

        return named
            .Where(each => each.Location is not null && each.Location.Equals(Location.Self) is false
                                                     && each.Location.Equals(Location.Source) is false
                                                     && each.Location.Equals(Location.Origin) is false)
            .Select(each => $"{each.Where}: it names an entity at {each.Location}, which is none of its chain");

        static IEnumerable<Location?> NamedIn(IEnumerable<Data.Validator> validators) => validators
            .SelectMany(validator => validator.Conditions)
            .Select(condition => condition switch
            {
                BehaviourCondition behaviour => behaviour.BehaviourOwner,
                AttackDistanceCondition distance => distance.Attacker,
                _ => null
            });
    }

    /// <summary>
    /// A doodad born with a buff that changes stats or gives vision has stats, copied from its creator
    /// (<see cref="Data.Doodad.StatsCopiedFromSource"/>): without them the buff would do nothing.
    /// </summary>
    public static IEnumerable<string> DoodadStatsProblems(Blueprint content)
    {
        foreach (var create in content.Effects.OfType<Data.CreateEntity>())
        {
            if (content.Entities.Doodads.FirstOrDefault(doodad => doodad.Id.Equals(create.EntityToCreate))
                is not { StatsCopiedFromSource: false } without)
                continue;

            foreach (var buff in content.Behaviours.OfType<Data.Buff>()
                         .Where(buff => create.InitialEntityBehaviours.Contains(buff.Id) && NeedsStats(buff)))
                yield return $"{create.Id}: {buff.Id} needs stats, which {without.Id} doesn't copy from its creator";
        }

        static bool NeedsStats(Data.Buff buff)
            => buff.ModificationFlags.Contains(Data.EntityModificationFlag.ProvidesVisionToOriginPlayer)
               || buff.ModificationFlags.Contains(Data.EntityModificationFlag.ProvidesVisionToOriginAllies)
               || buff.InitialModifications.Concat(buff.FinalModifications)
                   .Any(modification => modification is StatModification or StatCopyModification or AttackModification);
    }

    /// <summary>
    /// A creation replaces (<see cref="Data.CreateEntity.Replaces"/>) the entity it is created on, by a unit or a
    /// structure; a structure is created only so, and only a replacing creation takes work over.
    /// </summary>
    public static IEnumerable<string> CreationProblems(Blueprint content)
    {
        foreach (var create in content.Effects.OfType<Data.CreateEntity>())
        {
            var isStructure = content.Entities.Structures.Any(structure => structure.Id.Equals(create.EntityToCreate));
            if (create.Replaces && isStructure is false
                                && content.Entities.Units.Any(unit => unit.Id.Equals(create.EntityToCreate)) is false)
                yield return $"{create.Id}: only a unit or a structure can take another entity's place";
            if (create.Replaces && create.Target.Equals(Location.Point))
                yield return $"{create.Id}: there is no entity on a tile it could replace";
            if (isStructure && create.Replaces is false)
                yield return $"{create.Id}: creating a structure that replaces nothing isn't implemented";
            if (create.TakesOverWork && create.Replaces is false)
                yield return $"{create.Id}: it replaces nobody whose work it could take over";
        }

        foreach (var modify in content.Effects.OfType<Data.ModifyResearch>()
                     .Where(modify => modify.ResearchToRemove.Count > 0))
            yield return $"{modify.Id}: taking research away isn't implemented";
    }

    /// <summary>
    /// An interception sharing damage (<see cref="Data.InterceptDamage.ShareWith"/>) says how much, with who applied it or
    /// its chain's origin; one reduced once for all owners has an instance for each.
    /// </summary>
    public static IEnumerable<string> InterceptionProblems(Blueprint content)
    {
        foreach (var intercept in content.Behaviours.OfType<Data.InterceptDamage>())
        {
            if (intercept.ShareWith is { } with && with.Equals(Location.Origin) is false
                                                && with.Equals(Location.Source) is false)
                yield return $"{intercept.Id}: damage is shared with its source or origin, not {with}";
            if (intercept.ShareWith is null != intercept.AmountShared is null)
                yield return $"{intercept.Id}: sharing damage needs both whom with and how much";
            if (intercept.ShareWith is null && (intercept.ReduceByTheSharedAmount || intercept.DamageTypeShared is not null))
                yield return $"{intercept.Id}: it shares nothing its damage could be reduced by or have a type for";
            if (intercept.DamageTypeDealtInstead is not null && intercept.AmountDealtInstead is null)
                yield return $"{intercept.Id}: it changes the damage's type only with an amount dealt instead";
            if (intercept.ReduceOnceForAllOwners
                && (intercept.OwnerAllowed is false || intercept.HasSameInstanceForAllOwners))
                yield return $"{intercept.Id}: only one kept apart by its owners can be reduced once for all of them";
        }
    }

    /// <summary>
    /// No behaviour applies itself as it starts (<see cref="Behaviour.EffectsOnStart"/>), directly or through others it
    /// applies: it isn't there yet when they run, so whether it stacks wouldn't end it.
    /// </summary>
    public static IEnumerable<string> EndlessStarts(Blueprint content)
    {
        var applies = content.Effects.OfType<Data.ApplyBehaviour>()
            .ToDictionary(apply => apply.Id, apply => apply.BehavioursToApply);
        var startedBy = content.Behaviours.ToDictionary(behaviour => behaviour.Id, behaviour => Behaviour
            .EffectsOnStart(behaviour).SelectMany(effect => applies.GetValueOrDefault(effect) ?? []).ToHashSet());
        foreach (var behaviour in startedBy.Keys)
        {
            var reached = new HashSet<BehaviourId>();
            var next = new Queue<BehaviourId>(startedBy[behaviour]);
            while (next.TryDequeue(out var started))
                if (reached.Add(started) && startedBy.TryGetValue(started, out var further))
                    foreach (var each in further)
                        next.Enqueue(each);
            if (reached.Contains(behaviour))
                yield return $"{behaviour}: it applies itself as it starts, for ever";
        }
    }

    /// <summary>
    /// What a lasting area does (a high ground's collision effects, a doodad's periodic one, see
    /// <see cref="LastingAreas"/>) is a search from its owner acting on entering or leaving only.
    /// </summary>
    public static IEnumerable<string> LastingAreaProblems(Blueprint content)
    {
        var areas = content.Behaviours.OfType<Data.HighGround>()
            .SelectMany(highGround => highGround.OnCollisionSearchEffects.Select(effect => (Of: highGround.Id.ToString(), effect)))
            .Concat(content.Entities.Doodads.Where(doodad => doodad.PeriodicEffect is not null)
                .Select(doodad => (Of: doodad.Id.ToString(), effect: doodad.PeriodicEffect!)));
        foreach (var (of, effect) in areas)
        {
            if (content.Effects.FirstOrDefault(each => each.Id.Equals(effect)) is not Data.Search search)
            {
                yield return $"{of}: {effect} is no search, which says who is in the area and when what it applies comes and goes";
                continue;
            }

            if (search.Target.Equals(Location.Self) is false)
                yield return $"{of}: {effect} doesn't look around its owner";
            if (search.TriggerFlags.Any(flag => flag.Equals(SearchTriggerFlag.AppliedOnEnter) is false
                                                && flag.Equals(SearchTriggerFlag.RemovedOnExit) is false))
                yield return $"{of}: {effect} acts on more than entering and leaving, which isn't implemented";
        }
    }

    /// <summary>
    /// An ability with a second aim (<see cref="Data.Target.PointAreaAfterTarget"/>) is aimed at an entity first, stands in
    /// for no attack, and its second area is no attack's reach (which is its owner's, not the aimed entity's).
    /// </summary>
    public static IEnumerable<string> SecondAimProblems(Blueprint content)
    {
        foreach (var target in content.Abilities.OfType<Data.Target>())
        {
            if (target.PointAreaAfterTarget is not { } area)
                continue;

            if (content.Effects.FirstOrDefault(effect => effect.Id.Equals(target.Effects.FirstOrDefault()))
                    ?.Target.Equals(Location.Point) is true)
                yield return $"{target.Id}: it is aimed at a tile, around which nothing more can be aimed at";
            if (area is Data.AttackReach)
                yield return $"{target.Id}: its second aim is around the entity aimed at, which an attack's reach isn't";
            if (target is Data.AttackOverride)
                yield return $"{target.Id}: an attack is aimed once";
        }
    }

    /// <summary>
    /// A doodad that can be attacked (<see cref="Data.Doodad.CanBeAttacked"/>) has whom that hurts: it stands in as its
    /// source with the stats it copied, or a tether it is created with shares damage or extends selection.
    /// </summary>
    public static IEnumerable<string> AttackableDoodadProblems(Blueprint content)
    {
        foreach (var doodad in content.Entities.Doodads
                     .Where(doodad => doodad is { CanBeAttacked: true, StatsCopiedFromSource: false }))
        {
            var tethered = content.Effects.OfType<Data.CreateEntity>()
                .Where(create => create.EntityToCreate.Equals(doodad.Id))
                .All(create => content.Behaviours.OfType<Data.Tether>()
                    .Any(tether => create.InitialEntityBehaviours.Contains(tether.Id)
                                   && (tether.SharedDamage || tether.ExtendsSelection)));
            if (tethered is false)
                yield return $"{doodad.Id}: it can be attacked, but has neither stats of its own nor a tether to whom that hurts";
        }
    }

    /// <summary>
    /// A mask has no behaviours of its own (they aren't implemented), and each mask provided or asked for by a
    /// condition is defined and created by some provider: one only passed on (<see cref="Data.MaskProvider.Relays"/>)
    /// never comes.
    /// </summary>
    public static IEnumerable<string> MaskProblems(Blueprint content)
    {
        foreach (var mask in content.Masks.Where(mask => mask.MaskBehaviours.Count > 0))
            yield return $"{mask.Id}: a mask's own behaviours aren't implemented";

        var providers = content.Behaviours.OfType<Data.MaskProvider>().ToList();
        var validators = content.Effects
            .SelectMany(effect => effect.Validators, (effect, validator) => (Where: effect.Id.ToString(), validator))
            .Concat(content.Behaviours.SelectMany(behaviour => Behaviour.ValidatorsOf(behaviour),
                (behaviour, validator) => (Where: behaviour.Id.ToString(), validator)));
        var named = providers.Select(provider => (Where: provider.Id.ToString(), Mask: provider.MaskCreated))
            .Concat(validators.SelectMany(each => each.validator.Conditions.OfType<MaskCondition>(),
                (each, condition) => (each.Where, Mask: condition.ConditionedMask)));
        foreach (var (where, mask) in named)
        {
            if (content.Masks.Any(defined => defined.Id.Equals(mask)) is false)
                yield return $"{where}: {mask} is no mask";
            else if (providers.Any(provider => provider.MaskCreated.Equals(mask) && provider.Relays is false) is false)
                yield return $"{where}: nothing creates {mask}";
        }
    }

    /// <summary>
    /// Nothing a player can read is blank: the description of every entity picked from a menu and of every doodad, of
    /// every ability with a button, and of every behaviour (the log names each), research and resource.
    /// </summary>
    public static IEnumerable<string> BlankDescriptions(Blueprint content)
    {
        var picked = content.Abilities.OfType<Data.Build>().SelectMany(build => build.Selection)
            .Concat(content.Abilities.OfType<Data.Produce>().SelectMany(produce => produce.Selection))
            .Select(selection => selection.Name).ToHashSet();
        return content.Entities.Units.Cast<Data.Entity>().Concat(content.Entities.Structures)
            .Where(entity => picked.Contains(entity.Id))
            .Concat(content.Entities.Doodads)
            .Select(entity => (Id: entity.Id.ToString(), entity.Description))
            .Concat(content.Abilities.Where(ability => ability.HasButton)
                .Select(ability => (ability.Id.ToString(), ability.Description)))
            .Concat(content.Behaviours.Select(behaviour => (behaviour.Id.ToString(), behaviour.Description)))
            .Concat(content.Researches.Select(research => (research.Id.ToString(), research.Description)))
            .Concat(content.Resources.Select(resource => (resource.Id.ToString(), resource.Description)))
            .Where(each => string.IsNullOrWhiteSpace(each.Item2))
            .Select(each => $"{each.Item1}: its description is blank");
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
