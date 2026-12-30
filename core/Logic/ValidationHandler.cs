using System;
using System.Collections.Generic;
using System.Linq;
using LowAgeCommon.Extensions;

namespace LowAgeCore;

/// <summary>
/// Evaluates data <see cref="Validator"/>s: <b>all</b> validators must pass, a validator passes when <b>any</b> of its
/// conditions does. Conditions look at the given targets (or the targets found by a result validator's search), the
/// player, the effect chain, research and resources. A validator with filters has its conditions look only at the
/// targets its filters accept, judged from the initiator and player the validation was given (or the chain's latest
/// player), and fails when they accept none.
/// </summary>
public class ValidationHandler
{
    public static ValidationHandler Validate(IList<Validator> validators, IResourceService resources,
        IResearchService research, Blueprint content) => new(validators, resources, research, content);

    private readonly IList<Validator> _validators;
    private readonly IResourceService _resources;
    private readonly IResearchService _research;
    private readonly Blueprint _content;
    private Player? _playerSource;
    private IList<ITarget>? _targetSource = null;
    private Func<IList<ITarget>>? _currentTargets;
    private bool _targetsGivenForOnce;
    private IEffectHistory? _effectHistorySource;
    private Entity? _initiator;
    private Func<ResultValidator, IList<ITarget>?>? _resultSearch;
    private Func<Tile, IEnumerable<Entity>>? _entitiesOn;
    private Func<Actor, AttackType, IList<Tile>>? _attackedTiles;
    private TileGrid? _masks;

    private ValidationHandler(IList<Validator> validators, IResourceService resources, IResearchService research,
        Blueprint content)
    {
        _validators = validators;
        _resources = resources;
        _research = research;
        _content = content;
    }
    
    public ValidationHandler With(Player playerSource)
    {
        _playerSource = playerSource;
        return this;
    }

    public ValidationHandler With(IEnumerable<ITarget> targetSource)
    {
        _targetSource = targetSource.ToList();
        return this;
    }

    /// <summary>
    /// The targets as they are at each validation (e.g. a behaviour owner's tiles, wherever it stands then), in place
    /// of targets given once.
    /// </summary>
    public ValidationHandler With(Func<IList<ITarget>> currentTargets)
    {
        _currentTargets = currentTargets;
        return this;
    }

    /// <summary>
    /// The initiator of what is validated (an effect's, or a behaviour's owner for its triggers): a behaviour condition
    /// on <see cref="Location.Self"/> looks at its behaviours.
    /// </summary>
    public ValidationHandler WithInitiator(Entity? initiator)
    {
        _initiator = initiator;
        return this;
    }

    /// <summary>
    /// The entities on a tile an entity condition looks at (<see cref="TileGrid.EntitiesOn"/>: with the provider of a
    /// high-ground tile); without it, a tile's occupants.
    /// </summary>
    public ValidationHandler WithEntitiesOn(Func<Tile, IEnumerable<Entity>> entitiesOn)
    {
        _entitiesOn = entitiesOn;
        return this;
    }

    /// <summary>
    /// The tiles an attacker's attack of a type reaches, which an attack distance condition measures by (without it,
    /// none passes).
    /// </summary>
    public ValidationHandler WithAttackedTiles(Func<Actor, AttackType, IList<Tile>> attackedTiles)
    {
        _attackedTiles = attackedTiles;
        return this;
    }

    /// <summary>
    /// The grid whose masks a mask condition finds under an entity (a tile knows its own; without it, an entity has
    /// none).
    /// </summary>
    public ValidationHandler WithMasksOf(TileGrid grid)
    {
        _masks = grid;
        return this;
    }

    /// <param name="resultSearch">Runs a result validator's search effect from the chain's latest effect and returns
    /// the found targets, or null when the validator is misconfigured (its effect is no search used for
    /// validators).</param>
    public ValidationHandler With(IEffectHistory effectHistorySource,
        Func<ResultValidator, IList<ITarget>?> resultSearch)
    {
        _effectHistorySource = effectHistorySource;
        _resultSearch = resultSearch;
        return this;
    }

    /// <summary>
    /// Validates as <see cref="Handle()"/> does with these targets in place of the given ones (e.g. a trigger's
    /// validators looking at the attacker of an attack); the given ones stay for the next validation.
    /// </summary>
    public ValidationResult Handle(IEnumerable<ITarget> targets)
    {
        var given = _targetSource;
        _targetSource = targets.ToList();
        _targetsGivenForOnce = true;
        try
        {
            return Handle();
        }
        finally
        {
            _targetSource = given;
            _targetsGivenForOnce = false;
        }
    }

    public ValidationResult Handle()
    {
        if (_currentTargets is not null && _targetsGivenForOnce is false)
            _targetSource = _currentTargets();

        foreach (var validator in _validators) // ALL
        {
            if (validator is ResultValidator resultValidator)
            {
                var result = Handle(resultValidator);
                if (result.IsValid is false)
                    return result;

                continue;
            }
            
            var validationResult = Handle(validator);
            if (validationResult.IsValid is false)
                return validationResult;
        }
        
        return ValidationResult.Valid;
    }

    private ValidationResult Handle(ResultValidator validator)
    {
        if (_effectHistorySource is null)
            return ValidationResult.Invalid("Result could not be validated.");
        
        var targetSource = _resultSearch?.Invoke(validator);
        if (targetSource is null)
            return ValidationResult.Invalid("Result could not be validated: incorrect configuration.");

        targetSource = TargetsFor(validator, targetSource);
        if (targetSource is { Count: 0 } && validator.Filters.Count > 0)
            return ValidationResult.Invalid("No target passes the validator's filters.");

        var result = ValidationResult.Invalid("Condition failed.");
        foreach (var condition in validator.Conditions) // ANY
        {
            result = Handle(condition, targetSource);
            if (result.IsValid)
                return result;
        }
        
        return result;
    }

    private ValidationResult Handle(Validator validator)
    {
        var targetSource = TargetsFor(validator, _targetSource);
        if (targetSource is { Count: 0 } && validator.Filters.Count > 0)
            return ValidationResult.Invalid("No target passes the validator's filters.");

        var result = ValidationResult.Invalid("Condition failed.");
        foreach (var condition in validator.Conditions) // ANY
        {
            result = Handle(condition, validator.Filters.Count > 0 ? targetSource : null);
            if (result.IsValid)
                return result;
        }
        
        return result;
    }

    /// <summary>
    /// The targets the validator's conditions look at: those of the targets its filters accept (all of them when it has
    /// none), judged from the given initiator and player, or the chain's latest player; none when there are no targets,
    /// or no player or chain to judge them from.
    /// </summary>
    private IList<ITarget>? TargetsFor(Validator validator, IList<ITarget>? targets)
    {
        if (validator.Filters.Count == 0)
            return targets;

        if (targets is null || (_playerSource ?? _effectHistorySource?.LastInitiatorPlayer) is not { } player
            || _effectHistorySource is not { } chain)
            return [];

        return FilterEvaluator.Apply(targets, validator.Filters, new FilterContext
        {
            Initiator = _initiator,
            InitiatorPlayer = player,
            Chain = chain
        }).ToList();
    }

    private ValidationResult Handle(Condition condition, IList<ITarget>? targetSource)
    {
        return condition switch
        {
            AttackDistanceCondition attackDistanceCondition => Handle(attackDistanceCondition, targetSource),
            BehaviourCondition behaviourCondition => Handle(behaviourCondition, targetSource),
            MaskCondition maskCondition => Handle(maskCondition, targetSource),
            ResearchCondition researchCondition => Handle(researchCondition),
            ResourceCondition resourceCondition => Handle(resourceCondition),
            TargetedAbilityCondition targetedAbilityCondition => Handle(targetedAbilityCondition, targetSource),
            TileCondition tileCondition => Handle(tileCondition, targetSource),
            EntityCondition entityCondition => Handle(entityCondition, targetSource),
            _ => Handle(condition.ConditionFlag, targetSource)
        };
    }

    private ValidationResult Handle(BehaviourCondition behaviourCondition, IList<ITarget>? targetSource)
    {
        var conditionedBehaviourId = behaviourCondition.ConditionedBehaviour;
        var data = _content.Behaviours.First(b => b.Id.Equals(conditionedBehaviourId));
        var named = behaviourCondition.BehaviourOwner is { } location ? EntityAt(location) : null;
        if (behaviourCondition.BehaviourOwner is null || data.OwnerAllowed)
            targetSource ??= _targetSource;
        else
            targetSource = named is null ? [] : [named];
        if (targetSource is null || targetSource.Count == 0)
            return ValidationResult.Invalid("Behaviour condition failed: no found targets.");

        var behaviours = targetSource
            .Where(target => target is Entity)
            .Cast<Entity>()
            .SelectMany(e => e.Behaviours)
            .ToHashSet();
        var counter = behaviours.Count(b => b.Blueprint.Id.Equals(conditionedBehaviourId)
                                            && (behaviourCondition.BehaviourOwner is null || data.OwnerAllowed is false
                                                || Equals(b.BelongsTo, named)));

        if (behaviourCondition.ConditionFlag.Equals(ConditionFlag.Exists))
            return counter > 0
                ? ValidationResult.Valid 
                : ValidationResult.Invalid($"Could not find {data.DisplayName} which must exist.");

        if (behaviourCondition.ConditionFlag.Equals(ConditionFlag.DoesNotExist))
            return counter <= 0
                ? ValidationResult.Valid 
                : ValidationResult.Invalid($"Found {data.DisplayName} which cannot exist.");
        
        return ValidationResult.Invalid("Behaviour condition failed.");
    }

    /// <summary>
    /// The entity a condition names: the initiator, or the chain's source or origin (none at any other location).
    /// </summary>
    private Entity? EntityAt(Location location) => location switch
    {
        _ when location.Equals(Location.Self) => _initiator,
        _ when location.Equals(Location.Source) => _effectHistorySource?.SourceEntityOrNull,
        _ when location.Equals(Location.Origin) => _effectHistorySource?.OriginEntityOrNull,
        _ => null
    };

    /// <summary>Whether any tile of the targets is one the attacker's attack reaches.</summary>
    private ValidationResult Handle(AttackDistanceCondition condition, IList<ITarget>? targetSource)
    {
        targetSource ??= _targetSource;
        if (targetSource is null || targetSource.Count == 0)
            return ValidationResult.Invalid("Attack distance condition failed: no found targets.");

        if (_attackedTiles is null || EntityAt(condition.Attacker) is not Actor attacker)
            return ValidationResult.Invalid("Attack distance condition failed: no attacker found.");

        var isWithin = _attackedTiles(attacker, condition.AttackType).Any(tile => targetSource.Any(target
            => target.Equals(tile) || (target is Entity entity && tile.GetOccupants().Contains(entity))));

        if (condition.ConditionFlag.Equals(ConditionFlag.Exists))
            return isWithin
                ? ValidationResult.Valid
                : ValidationResult.Invalid("Target is out of the attack's distance.");

        if (condition.ConditionFlag.Equals(ConditionFlag.DoesNotExist))
            return isWithin
                ? ValidationResult.Invalid("Target is within the attack's distance.")
                : ValidationResult.Valid;

        return ValidationResult.Invalid("Attack distance condition failed.");
    }
    
    /// <summary>
    /// Whether any tile of the targets (an entity's: those it stands on) has the mask of the player judged: the given
    /// one, or the chain's latest.
    /// </summary>
    private ValidationResult Handle(MaskCondition condition, IList<ITarget>? targetSource)
    {
        targetSource ??= _targetSource;
        if (targetSource is null || targetSource.Count == 0)
            return ValidationResult.Invalid("Mask condition failed: no found targets.");

        if ((_playerSource ?? _effectHistorySource?.LastInitiatorPlayer) is not { } player)
            return ValidationResult.Invalid("Mask condition failed: player not found.");

        var mask = condition.ConditionedMask;
        var has = targetSource.Any(target => target switch
        {
            Tile tile => tile.HasMask(mask, player.Team),
            Entity entity => entity.OccupyingPositions.Any(at => _masks?.HasMask(mask, player.Team, at) is true),
            _ => false
        });

        if (condition.ConditionFlag.Equals(ConditionFlag.Exists))
            return has
                ? ValidationResult.Valid
                : ValidationResult.Invalid("Could not find the mask which must exist.");

        if (condition.ConditionFlag.Equals(ConditionFlag.DoesNotExist))
            return has
                ? ValidationResult.Invalid("Found the mask which cannot exist.")
                : ValidationResult.Valid;

        return ValidationResult.Invalid("Mask condition failed.");
    }

    private ValidationResult Handle(ResearchCondition researchCondition)
    {

        var location = researchCondition.ResearchOwner;
        HashSet<Player?>? players = location switch
        {
            _ when location.Equals(Location.Inherited) => [_playerSource],
            _ when location.Equals(Location.Self) => [_effectHistorySource?.LastInitiatorPlayer],
            _ when location.Equals(Location.Entity) => _effectHistorySource?.LastFoundTargets
                .Where(t => t is Entity)
                .Cast<Entity>()
                .Select(e => e.Player)
                .ToHashSet(),
            _ when location.Equals(Location.Source) => [_effectHistorySource?.SourceEntityOrNull?.Player],
            _ when location.Equals(Location.Origin) => [_effectHistorySource?.OriginEntityOrNull?.Player],
            _ => null
        };

        var nonNullPlayers = players?.WhereNotNull().ToList();
        if (nonNullPlayers is null || nonNullPlayers.IsEmpty())
            return ValidationResult.Invalid("Research condition failed: found no eligible players.");

        var hasRequiredResearchByPlayer = nonNullPlayers.ToDictionary(p => p, p 
            => _research.GetResearchByPlayer(p).Contains(researchCondition.ConditionedResearchId));

        var conditionedResearchDisplayName = _research.GetResearchById(
            researchCondition.ConditionedResearchId);
        
        if (researchCondition.ConditionFlag.Equals(ConditionFlag.Exists))
            return hasRequiredResearchByPlayer.Values.All(v => v)
                ? ValidationResult.Valid 
                : ValidationResult.Invalid($"Required research {conditionedResearchDisplayName} was not found for " +
                                           $"players: {string.Join(", ", hasRequiredResearchByPlayer.Where(kvp => 
                                               kvp.Value is false).Select(kvp => kvp.Key.Name))}.");

        if (researchCondition.ConditionFlag.Equals(ConditionFlag.DoesNotExist))
            return hasRequiredResearchByPlayer.Values.All(v => v is false)
                ? ValidationResult.Valid 
                : ValidationResult.Invalid($"Found forbidden research {conditionedResearchDisplayName} for " +
                                           $"players: {string.Join(", ", hasRequiredResearchByPlayer.Where(kvp => 
                                               kvp.Value).Select(kvp => kvp.Key.Name))}.");

        return ValidationResult.Invalid("Research condition failed.");
    }

    private ValidationResult Handle(ResourceCondition resourceCondition)
    {
        
        if (_playerSource is null)
            return ValidationResult.Invalid("Resource condition failed: player not found.");

        var counter = _resources.GetCurrentPlayerStockpile(_playerSource)
            .FirstOrDefault(r => r.Resource.Equals(resourceCondition.ConditionedResource))?.Amount;

        if (counter is null)
            return ValidationResult.Invalid("Resource condition failed: required resource was not found.");

        if (resourceCondition.ConditionFlag.Equals(ConditionFlag.Exists))
            return counter >= resourceCondition.AmountOfResourcesRequired 
                ? ValidationResult.Valid 
                : ValidationResult.Invalid("Not enough required resources found.");

        if (resourceCondition.ConditionFlag.Equals(ConditionFlag.DoesNotExist))
            return counter < resourceCondition.AmountOfResourcesRequired 
                ? ValidationResult.Valid 
                : ValidationResult.Invalid("Found too many forbidden resources.");

        return ValidationResult.Invalid("Resource condition failed.");
    }

    private ValidationResult Handle(TargetedAbilityCondition targetedAbilityCondition, IList<ITarget>? targetSource)
    {
        targetSource ??= _targetSource;
        if (targetSource is null || targetSource.Count == 0)
            return ValidationResult.Invalid("Targeted ability condition failed: no found targets.");

        var abilities = targetSource
            .SelectMany(e => e.TargetedBy)
            .ToHashSet();
        var targetedByAbilityId = targetedAbilityCondition.TargetedBy;
        var counter = abilities.Count(b => b.Blueprint.Id.Equals(targetedByAbilityId));
        var data = _content.Abilities.First(b => b.Id.Equals(targetedByAbilityId));
        
        if (targetedAbilityCondition.ConditionFlag.Equals(ConditionFlag.Exists))
            return counter > 0
                ? ValidationResult.Valid 
                : ValidationResult.Invalid($"Could not find {data.DisplayName} ability which must exist.");

        if (targetedAbilityCondition.ConditionFlag.Equals(ConditionFlag.DoesNotExist))
            return counter <= 0
                ? ValidationResult.Valid 
                : ValidationResult.Invalid($"Found {data.DisplayName} ability which cannot exist.");
        
        return ValidationResult.Invalid("Targeted ability condition failed.");
    }

    /// <summary>
    /// The entities of its blueprint among the targets, each once, against the amount required: for a tile, those on
    /// it (<see cref="WithEntitiesOn"/>); for an entity, itself.
    /// </summary>
    private ValidationResult Handle(EntityCondition entityCondition, IList<ITarget>? targetSource)
    {
        targetSource ??= _targetSource;
        var counter = (targetSource ?? [])
            .SelectMany(target => target switch
            {
                Tile tile => _entitiesOn?.Invoke(tile) ?? tile.GetOccupants(),
                Entity entity => [entity],
                _ => []
            })
            .Distinct()
            .Count(entity => entity.Blueprint.Id.Equals(entityCondition.ConditionedEntity));

        if (entityCondition.ConditionFlag.Equals(ConditionFlag.Exists))
            return counter >= entityCondition.AmountOfEntitiesRequired
                ? ValidationResult.Valid
                : ValidationResult.Invalid("Not enough required entities found.");

        if (entityCondition.ConditionFlag.Equals(ConditionFlag.DoesNotExist))
            return counter < entityCondition.AmountOfEntitiesRequired
                ? ValidationResult.Valid
                : ValidationResult.Invalid("Found too many forbidden entities.");

        return ValidationResult.Invalid("Entity condition failed.");
    }

    private ValidationResult Handle(TileCondition tileCondition, IList<ITarget>? targetSource)
    {
        targetSource ??= _targetSource;
        var counter = targetSource?.Count(target 
                          => target is Tile tile && tile.Blueprint.Id.Equals(tileCondition.ConditionedTile)) 
                      ?? 0;
        
        if (tileCondition.ConditionFlag.Equals(ConditionFlag.Exists))
            return counter >= tileCondition.AmountOfTilesRequired 
                ? ValidationResult.Valid 
                : ValidationResult.Invalid("Not enough required tiles found.");

        if (tileCondition.ConditionFlag.Equals(ConditionFlag.DoesNotExist))
            return counter < tileCondition.AmountOfTilesRequired 
                ? ValidationResult.Valid 
                : ValidationResult.Invalid("Found too many forbidden tiles.");

        return ValidationResult.Invalid("Tile condition failed.");
    }

    private ValidationResult Handle(ConditionFlag conditionFlag, IList<ITarget>? targetSource)
    {
        targetSource ??= _targetSource;
        return conditionFlag switch
        {
            _ when targetSource is null => ValidationResult.Invalid("No valid targets."),
            
            _ when conditionFlag.Equals(ConditionFlag.TargetIsCompleted)
                => targetSource.All(TargetIsCompleted)
                    ? ValidationResult.Valid 
                    : ValidationResult.Invalid("Target is not yet completed."),
            
            _ when conditionFlag.Equals(ConditionFlag.TargetDoesNotHaveFullHealth) 
                => targetSource.All(TargetDoesNotHaveFullHealth) 
                    ? ValidationResult.Valid 
                    : ValidationResult.Invalid("Target has full health."),
            
            _ when conditionFlag.Equals(ConditionFlag.NoActorTargetsFound) 
                => targetSource.Any(t => t is Entity { AimedAt.Vitals: not null }) 
                    ? ValidationResult.Invalid("Found forbidden targets.")
                    : ValidationResult.Valid,
            
            _ when conditionFlag.Equals(ConditionFlag.TargetIsLowGround) 
                => targetSource.All(TargetIsLowGround) 
                    ? ValidationResult.Valid 
                    : ValidationResult.Invalid("Target was not low ground."),
            
            _ when conditionFlag.Equals(ConditionFlag.TargetIsHighGround) 
                => targetSource.All(TargetIsHighGround) 
                    ? ValidationResult.Valid 
                    : ValidationResult.Invalid("Target was not high ground."),
            
            _ when conditionFlag.Equals(ConditionFlag.TargetIsUnoccupied) 
                => targetSource.All(TargetIsUnoccupied) 
                    ? ValidationResult.Valid 
                    : ValidationResult.Invalid("Target was not unoccupied."),

            _ when conditionFlag.Equals(ConditionFlag.TargetIsDifferentTypeThanOrigin)
                => _effectHistorySource?.OriginEntityOrNull is { } origin
                   && targetSource.All(target => TargetIsOfAnotherTypeThan(target, origin))
                    ? ValidationResult.Valid
                    : ValidationResult.Invalid("Target is of the same type as the origin."),
            
            _ => ValidationResult.Invalid("Unknown condition flag.")
        };
    }
    
    private static bool TargetIsCompleted(ITarget target) => target switch
    {
        Entity entity => entity.Lifecycle.IsCompleted,
        _ => false
    };
    
    private static bool TargetDoesNotHaveFullHealth(ITarget target) => target switch
    {
        Tile => false,
        Actor actor => (int?)actor.Stats.Health?.CurrentAmount < actor.Stats.Health?.MaxAmount,
        _ => false
    };

    private static bool TargetIsLowGround(ITarget target) => target switch
    {
        Tile tile => tile.Point.IsHighGround is false,
        Entity entity => entity.IsOnHighGround is false,
        _ => false
    };

    private static bool TargetIsHighGround(ITarget target) => target switch
    {
        Tile tile => tile.Point.IsHighGround,
        Entity entity => entity.IsOnHighGround,
        _ => false
    };

    /// <summary>An entity of another blueprint than the origin's, each judged as what it stands for.</summary>
    private static bool TargetIsOfAnotherTypeThan(ITarget target, Entity origin)
        => target is Entity entity && entity.AimedAt.Blueprint.Id.Equals(origin.AimedAt.Blueprint.Id) is false;

    private static bool TargetIsUnoccupied(ITarget target) => target switch
    {
        Tile tile => tile.IsOccupied() is false && tile.Reservation is null,
        Entity => true,
        _ => false
    };
}