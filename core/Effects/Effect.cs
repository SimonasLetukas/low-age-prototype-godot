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

    public ValidationResult Validate()
    {
        var foundTargets = FoundTargets;
        var result = ValidationHandler
            .Validate(Blueprint.Validators, Context.Resources, Context.Research, Context.Content)
            .With(foundTargets)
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

            _ when location.Equals(Location.Point) && initialTargets.Any(t => t is Tile)
                => GetPointTargets((Tile)initialTargets.First(t => t is Tile)),

            // Given only an entity (e.g. an on-birth effect gets its owner), a point is the entity's tile
            _ when location.Equals(Location.Point) 
                   && initialTargets.OfType<Entity>().FirstOrDefault() is { } entity
                   && Context.Tiles.GetTileOf(entity) is { } entityTile
                => GetPointTargets(entityTile),

            _ when location.Equals(Location.Source)
                   && History.SourceEntityOrNull is not null => GetSourceTargets(History.SourceEntityOrNull),

            _ when location.Equals(Location.Origin)
                   && History.OriginEntityOrNull is not null => GetOriginTargets(History.OriginEntityOrNull),

            _ => []
        };

        return Filter(foundTargets);
    }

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
