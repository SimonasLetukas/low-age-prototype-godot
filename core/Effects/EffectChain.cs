using System;
using System.Collections.Generic;
using System.Linq;

namespace LowAgeCore;

/// <summary>
/// A chain of effects. A new chain is always created from abilities; behaviours and effects then continue the chain.
/// Effects that create other effects retain the same initiator. Behaviours that create effects set their attached
/// entities as initiators, and entity owners as initiator players.
/// </summary>
public class EffectChain : IEffectHistory
{
    private IList<Effect> Chain { get; set; } = new List<Effect>();

    public Effect First => Chain.First();
    public Effect Last => Chain.Last();
    public Effect? PreviousOrNull => Chain.Count > 1 ? Chain[^2] : null;
    public Entity? SourceEntityOrNull => PreviousOrNull?.InitiatorEntity;
    public Entity? OriginEntityOrNull => First.InitiatorEntity;

    /// <summary>
    /// The tile the chain was aimed at (among its first effect's initial targets), if any: e.g. the tile a targeted
    /// ability was aimed at, also for the effects its search runs on what it found there. What an effect aimed at a
    /// <see cref="Location.Point"/> takes when it was given no tile itself.
    /// </summary>
    public Tile? AimedTile => First.InitialTile;

    /// <summary>The initiator closest to the latest effect (itself included) that is an actor.</summary>
    public Actor? ClosestActorOrNull => Chain.Reverse().Select(effect => effect.InitiatorEntity)
        .OfType<Actor>().FirstOrDefault();

    /// <summary>The initiator closest before the latest effect that is an actor.</summary>
    public Actor? ClosestActorBeforeOrNull => Chain.SkipLast(1).Reverse().Select(effect => effect.InitiatorEntity)
        .OfType<Actor>().FirstOrDefault();

    /// <summary>
    /// Game the chain runs in; chained effects inherit it from the previous chain.
    /// </summary>
    public EffectContext Context { get; }

    /// <summary>
    /// The chain was about to execute but its last effect refused (see <see cref="ValidateLast"/>): its player is told
    /// why when the effect says so (<see cref="Effect.RefusalToTell"/>): the player who started the chain.
    /// </summary>
    public void TellRefusal(ValidationResult refusal)
    {
        if (Last.RefusalToTell(refusal) is { } message)
            Context.RaiseRefusalTold(First.InitiatorPlayer, message);
    }

    /// <summary>Of the chains about to execute, each one whose last effect refuses tells its refusal.</summary>
    public static void TellRefusals(IEnumerable<EffectChain> chains)
    {
        foreach (var chain in chains)
        {
            var result = chain.ValidateLast();
            if (result.IsValid is false)
                chain.TellRefusal(result);
        }
    }

    /// <summary>
    /// While a search runs its effects on a target through this chain: the actors each of its damage effects has hurt,
    /// so the effects those effects run (e.g. a push's collision effects) hurt each actor once too; none otherwise.
    /// </summary>
    public IDictionary<EffectId, HashSet<Entity>>? DamagedByEffect { get; internal set; }

    /// <summary>
    /// The dry run this chain is part of, if any (see <see cref="LowAgeCore.DryRun"/>): chains continuing it are too.
    /// </summary>
    public DryRun? DryRun { get; set; }

    /// <summary>The ability that started the chain, if one did; chains continuing it carry it too.</summary>
    public Ability? Ability { get; init; }

    /// <summary>
    /// When an attack's ammunition set the chain off (<see cref="Ammunition"/>): the actors the attack's own hit reached,
    /// which an area's damage in it counts as reached, so the attack and its area are one hit; chains continuing it
    /// carry it too. None otherwise.
    /// </summary>
    public IReadOnlySet<Entity>? ReachedByAttack { get; init; }

    public EffectChain(EffectContext context, EffectId effectId, IList<ITarget> initialTargets,
        Player initiatorPlayer, Entity? initiatorEntity)
    {
        Context = context;
        var effect = CreateEffect(effectId, initialTargets, initiatorPlayer, initiatorEntity);

        Chain.Add(effect);
        effect.UpdateFoundTargets();
    }

    public EffectChain(EffectChain previousEffects, EffectId effectId, IList<ITarget> initialTargets,
        Player initiatorPlayer, Entity? initiatorEntity)
    {
        Context = previousEffects.Context;
        var effect = CreateEffect(effectId, initialTargets, initiatorPlayer, initiatorEntity);

        Chain = previousEffects.Chain.ToList();
        DryRun = previousEffects.DryRun;
        Ability = previousEffects.Ability;
        ReachedByAttack = previousEffects.ReachedByAttack;
        Chain.Add(effect);
        effect.UpdateFoundTargets();
    }

    public ValidationResult ValidateLast() => Chain.LastOrDefault()?.Validate()
                                              ?? ValidationResult.Invalid("Validation failed.");

    /// <summary>Executes the latest effect; in a dry run, only if it acts in one (<see cref="Effect.ActsInDryRun"/>).</summary>
    public void ExecuteLast()
    {
        if (DryRun is not null && Last.ActsInDryRun is false)
            return;

        Chain.LastOrDefault()?.Execute();
    }

    /// <summary>
    /// Executes the latest effect as one of the runs of an area, with the record of the actors it has reached
    /// (<see cref="Effect.Execute(ISet{Actor})"/>); in a dry run, only if it acts in one.
    /// </summary>
    public void ExecuteLast(ISet<Entity> areaReached)
    {
        if (DryRun is not null && Last.ActsInDryRun is false)
            return;

        Chain.LastOrDefault()?.Execute(areaReached);
    }

    /// <summary>
    /// Whether the chain runs from what an area's lingering effect left (an application marked
    /// <see cref="Data.ApplyBehaviour.AreaOfEffect"/> before its latest effect, at any depth): a hit it deals is its
    /// target's own, never shared (<see cref="DamageSharing"/>).
    /// </summary>
    public bool LeftByAreaOfEffect => Chain.SkipLast(1)
        .Any(effect => effect is ApplyBehaviour { Blueprint.AreaOfEffect: true });

    Player IEffectHistory.LastInitiatorPlayer => Last.InitiatorPlayer;
    IList<ITarget> IEffectHistory.LastFoundTargets => Last.FoundTargets;

    /// <summary>
    /// Runs a result validator's search effect from the latest effect of this chain, initiated by the latest effect's
    /// initiator unless another is given (a trigger's: its behaviour's owner, so the search's self is that owner and
    /// its source whoever applied the behaviour); null when that effect is no search used for validators.
    /// </summary>
    public IList<ITarget>? SearchResult(ResultValidator validator, IList<ITarget> targets,
        Entity? initiatorEntity = null, Player? initiatorPlayer = null)
    {
        var effect = new EffectChain(this, validator.SearchEffect, targets, initiatorPlayer ?? Last.InitiatorPlayer,
            initiatorEntity ?? Last.InitiatorEntity).Last;

        if (effect is not Search searchEffect || searchEffect.UsedForValidator is false)
            return null;

        return searchEffect.FoundTargets;
    }

    /// <summary>
    /// Stats of the entity an amount multiplier's target location refers to in this chain (null when it has none):
    /// self is the initiator (or the latest effect's), source and origin fall back to the initiator.
    /// </summary>
    /// <param name="source">The source, when seen from elsewhere than the latest effect (see
    /// <see cref="AppliedEffectChain"/>); by default the chain's own.</param>
    public Func<Location, ActorStats?> StatsAt(Entity? initiatorEntity, Entity? targetEntity, 
        Entity? source = null) => target =>
        GetEntity(target, initiatorEntity, targetEntity, source ?? SourceEntityOrNull)?.Stats;

    private Entity? GetEntity(Location target, Entity? initiatorEntity, Entity? targetEntity, Entity? source) 
        => target switch
    {
        _ when target.Equals(Location.Self) => initiatorEntity ?? Last.InitiatorEntity,
        _ when target.Equals(Location.Entity) => targetEntity,
        _ when target.Equals(Location.Source) => source ?? initiatorEntity,
        _ when target.Equals(Location.Origin) => OriginEntityOrNull ?? initiatorEntity,
        _ => targetEntity
    };

    private Effect CreateEffect(EffectId effectId, IList<ITarget> initialTargets, Player initiatorPlayer,
        Entity? initiatorEntity)
    {
        var foundEffect = Context.Content.Effects.FirstOrDefault(x => x.Id.Equals(effectId));
        return foundEffect switch
        {
            Data.ApplyBehaviour applyBehaviour
                => new ApplyBehaviour(applyBehaviour, this, initialTargets, initiatorPlayer, initiatorEntity),
            Data.CreateEntity createEntity
                => new CreateEntity(createEntity, this, initialTargets, initiatorPlayer, initiatorEntity),
            Data.Damage damage => new Damage(damage, this, initialTargets, initiatorPlayer, initiatorEntity),
            Data.Destroy destroy => new Destroy(destroy, this, initialTargets, initiatorPlayer, initiatorEntity),
            Data.Force force => new Force(force, this, initialTargets, initiatorPlayer, initiatorEntity),
            Data.Heal heal => new Heal(heal, this, initialTargets, initiatorPlayer, initiatorEntity),
            Data.ModifyAbility modifyAbility
                => new ModifyAbility(modifyAbility, this, initialTargets, initiatorPlayer, initiatorEntity),
            Data.ModifyCounter modifyCounter
                => new ModifyCounter(modifyCounter, this, initialTargets, initiatorPlayer, initiatorEntity),
            Data.ModifyPlayer modifyPlayer
                => new ModifyPlayer(modifyPlayer, this, initialTargets, initiatorPlayer, initiatorEntity),
            Data.ModifyResearch modifyResearch
                => new ModifyResearch(modifyResearch, this, initialTargets, initiatorPlayer, initiatorEntity),
            Data.RemoveBehaviour removeBehaviour
                => new RemoveBehaviour(removeBehaviour, this, initialTargets, initiatorPlayer, initiatorEntity),
            Data.Search search => new Search(search, this, initialTargets, initiatorPlayer, initiatorEntity),
            Data.Reload reload => new Reload(reload, this, initialTargets, initiatorPlayer, initiatorEntity),
            Data.Teleport teleport => new Teleport(teleport, this, initialTargets, initiatorPlayer, initiatorEntity),
            null => throw new InvalidOperationException($"There is no effect '{effectId}' in the content."),
            _ => throw new NotSupportedException($"Effects of the type {foundEffect.GetType().Name} aren't implemented.")
        };
    }

    public override string ToString() => string.Join(", ", Chain.Select(e => e.Id));
}
