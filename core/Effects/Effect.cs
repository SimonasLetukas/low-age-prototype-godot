using System;
using System.Collections.Generic;
using System.Linq;

namespace LowAgeCore;

/// <summary>
/// One effect of a chain: finds its targets (by its target location from the initial targets, initiator or chain,
/// then filtered), validates them and executes on them.
/// </summary>
public abstract class Effect : IClassFromBlueprint<Data.Effect>
{
    public Data.Effect Blueprint { get; }
    public EffectId Id => Blueprint.Id;
    public Player InitiatorPlayer { get; }
    public Entity? InitiatorEntity { get; }
    public IList<ITarget> FoundTargets { get; private set; } = null!;

    protected IList<ITarget> InitialTarget { get; }
    protected EffectChain History { get; }

    /// <summary>The chain this effect is the latest of.</summary>
    internal EffectChain Chain => History;

    /// <summary>The tile among its initial targets, if any.</summary>
    internal Tile? InitialTile => InitialTarget.OfType<Tile>().FirstOrDefault();
    protected bool IsValidated { get; private set; }
    protected EffectContext Context => History.Context;

    protected Effect(Data.Effect blueprint, EffectChain history, IList<ITarget> initialTargets,
        Player initiatorPlayer, Entity? initiatorEntity)
    {
        Blueprint = blueprint;
        History = history;
        InitialTarget = initialTargets;
        InitiatorPlayer = initiatorPlayer;
        InitiatorEntity = initiatorEntity;
    }

    public void UpdateFoundTargets() => FoundTargets = GetTargets(Blueprint.Target, InitialTarget, InitiatorEntity);

    /// <summary>
    /// What its player is told when it no longer validates as it is about to execute (none by default): e.g. a creation
    /// whose tile was taken meanwhile, so the player learns why nothing appeared.
    /// </summary>
    public virtual string? RefusalToTell(ValidationResult refusal) => null;

    public ValidationResult Validate()
    {
        var foundTargets = FoundTargets;
        var result = ValidationHandler
            .Validate(Blueprint.Validators, Context.Resources, Context.Research, Context.Content)
            .With(foundTargets)
            .WithInitiator(InitiatorEntity)
            .WithAttackedTiles(Context.Host.GetAttackTargetTiles)
            .WithMasksOf(Context.Tiles)
            .With(History, validator => History.SearchResult(validator, foundTargets))
            .Handle();
        if (result.IsValid)
            result = ValidateOwnRules();

        IsValidated = result.IsValid;
        return result;
    }

    /// <summary>What the effect's type needs to run, on top of the data's validators (nothing by default).</summary>
    protected virtual ValidationResult ValidateOwnRules() => ValidationResult.Valid;

    public abstract bool Execute();

    /// <summary>
    /// Executes as one of the runs of an area (a search's on each target it found, a doodad's over one move), with the
    /// record of the actors the area has reached so far, which it adds to; an effect that keeps no record executes as
    /// usual (by default).
    /// </summary>
    public virtual bool Execute(ISet<Entity> areaReached) => Execute();

    /// <summary>
    /// Whether the effect acts in a dry run (see <see cref="DryRun"/>), recording what it would do instead of doing it;
    /// an effect that doesn't does nothing in one (none by default).
    /// </summary>
    public virtual bool ActsInDryRun => false;

    protected abstract IList<IFilterItem> GetFilters();

    protected virtual IEnumerable<ITarget> GetInheritedTargets(IList<ITarget> initialTargets, Entity? initiator)
        => initiator is null ? [] : GetSelfTargets(initiator);

    protected virtual IList<ITarget> GetSelfTargets(Entity initiator) => [initiator];

    protected virtual IList<ITarget> GetEntityTargets(Entity initialTarget) => [initialTarget];

    protected virtual IList<ITarget> GetPointTargets(Tile initialTarget) => [initialTarget];

    protected virtual IList<ITarget> GetSourceTargets(Entity sourceEntity) => [sourceEntity];

    protected virtual IList<ITarget> GetOriginTargets(Entity originEntity) => [originEntity];

    private IList<ITarget> GetTargets(Location location, IList<ITarget> initialTargets, Entity? initiator)
    {
        var foundTargets = location switch
        {
            _ when location.Equals(Location.Inherited) => History.PreviousOrNull is not null
                ? History.PreviousOrNull.GetInheritedTargets(initialTargets, initiator).ToList()
                : GetInheritedTargets(initialTargets, initiator).ToList(),

            _ when location.Equals(Location.Self) && initiator is not null
                => GetSelfTargets(initiator),

            _ when location.Equals(Location.Entity) && initialTargets.Any(t => t is Entity)
                => GetEntityTargets((Entity)initialTargets.First(t => t is Entity)),

            _ when location.Equals(Location.Point)
                   && (initialTargets.OfType<Tile>().FirstOrDefault() ?? History.AimedTile) is { } tile
                => GetPointTargets(tile),

            _ when location.Equals(Location.Source)
                   && History.SourceEntityOrNull is not null => GetSourceTargets(History.SourceEntityOrNull),

            _ when location.Equals(Location.Origin)
                   && History.OriginEntityOrNull is not null => GetOriginTargets(History.OriginEntityOrNull),

            _ => []
        };

        return Filter(foundTargets);
    }

    /// <summary>
    /// The entity at a location naming one of the chain: its initiator, its source or its origin; none for any other.
    /// </summary>
    protected Entity? EntityOfChain(Location? location) => location switch
    {
        null => null,
        _ when location.Equals(Location.Self) => InitiatorEntity,
        _ when location.Equals(Location.Source) => History.SourceEntityOrNull,
        _ when location.Equals(Location.Origin) => History.OriginEntityOrNull,
        _ => null
    };

    /// <summary>The targets its filters accept.</summary>
    protected IList<ITarget> Filter(IEnumerable<ITarget> targets) => FilterEvaluator
        .Apply(targets, GetFilters(), new FilterContext
        {
            Initiator = InitiatorEntity,
            InitiatorPlayer = InitiatorPlayer,
            Chain = History
        })
        .ToList();

    public override string ToString() => $"{Id} effect";
}
