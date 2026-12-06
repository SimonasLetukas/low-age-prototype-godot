using System.Collections.Generic;
using System.Linq;
using LowAgeCommon.Extensions;
using LowAgeData.Domain.Common;
using LowAgeData.Domain.Common.Flags;
using LowAgeData.Domain.Logic;
using Newtonsoft.Json;

public class ValidationHandler
{
    public static ValidationHandler Validate(IList<Validator> validators, GameContext context) 
        => new(validators, context);
    
    private readonly IList<Validator> _validators;
    private readonly GameContext _context;
    private Player? _playerSource;
    private IList<ITargetable>? _targetSource = null;
    private Effects? _effectHistorySource;

    private ValidationHandler(IList<Validator> validators, GameContext context)
    {
        _validators = validators;
        _context = context;
    }
    
    public ValidationHandler With(Player playerSource)
    {
        _playerSource = playerSource;
        return this;
    }

    public ValidationHandler With(IEnumerable<ITargetable> targetSource)
    {
        _targetSource = targetSource.ToList();
        return this;
    }

    public ValidationHandler With(Effects effectHistorySource)
    {
        _effectHistorySource = effectHistorySource;
        return this;
    }

    public ValidationResult Handle()
    {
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
        
        var effect = new Effects(
            _effectHistorySource, 
            validator.SearchEffect, 
            _targetSource ?? [], 
            _effectHistorySource.Last.InitiatorPlayer, 
            _effectHistorySource.Last.InitiatorEntity).Last;
        
        if (effect is not SearchNode searchEffect || searchEffect.UsedForValidator is false)
            return ValidationResult.Invalid("Result could not be validated: incorrect configuration.");

        var targetSource = searchEffect.FoundTargets;
        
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
        var result = ValidationResult.Invalid("Condition failed.");
        foreach (var condition in validator.Conditions) // ANY
        {
            result = Handle(condition, null);
            if (result.IsValid)
                return result;
        }
        
        return result;
    }

    private ValidationResult Handle(Condition condition, IList<ITargetable>? targetSource)
    {
        return condition switch
        {
            BehaviourCondition behaviourCondition => Handle(behaviourCondition, targetSource),
            MaskCondition maskCondition => ValidationResult.Valid, // TODO
            ResearchCondition researchCondition => Handle(researchCondition),
            ResourceCondition resourceCondition => Handle(resourceCondition),
            TargetedAbilityCondition targetedAbilityCondition => Handle(targetedAbilityCondition, targetSource),
            TileCondition tileCondition => Handle(tileCondition, targetSource),
            _ => Handle(condition.ConditionFlag, targetSource)
        };
    }

    private ValidationResult Handle(BehaviourCondition behaviourCondition, IList<ITargetable>? targetSource)
    {
        targetSource ??= _targetSource;
        if (targetSource is null || targetSource.Count == 0)
            return ValidationResult.Invalid("Behaviour condition failed: no found targets.");

        var behaviours = targetSource
            .Where(target => target is EntityNode)
            .Cast<EntityNode>()
            .SelectMany(e => e.Behaviours.GetAll())
            .ToHashSet();
        var conditionedBehaviourId = behaviourCondition.ConditionedBehaviour;
        var counter = behaviours.Count(b => b.BlueprintId.Equals(conditionedBehaviourId));
        var data = Data.Instance.Blueprint.Behaviours.First(b => b.Id.Equals(conditionedBehaviourId));
        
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
    
    private ValidationResult Handle(ResearchCondition researchCondition)
    {
        if (Log.VerboseDebugEnabled)
            Log.Info(nameof(ValidationHandler), $"{nameof(Handle)}.{nameof(ResearchCondition)}", 
                string.Empty);

        var location = researchCondition.ResearchOwner;
        HashSet<Player?>? players = location switch
        {
            _ when location.Equals(Location.Inherited) => [_playerSource],
            _ when location.Equals(Location.Self) => [_effectHistorySource?.Last.InitiatorPlayer],
            _ when location.Equals(Location.Entity) => _effectHistorySource?.Last.FoundTargets
                .Where(t => t is EntityNode)
                .Cast<EntityNode>()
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
            => _context.Research.GetResearchByPlayer(p).Contains(researchCondition.ConditionedResearchId));
        
        if (Log.DebugEnabled)
            Log.Info(nameof(ValidationHandler), $"{nameof(Handle)}.{nameof(ResearchCondition)}", 
                $"Found {researchCondition.ConditionedResearchId} research: '{string.Join(", ", 
                    hasRequiredResearchByPlayer.Select(kvp => $"Player '{kvp.Key.StableId}' is {kvp.Value}"))}'." +
                $"Condition '{researchCondition.ConditionFlag}'.");

        var conditionedResearchDisplayName = _context.Research.GetResearchById(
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
        if (Log.DebugEnabled)
            Log.Info(nameof(ValidationHandler), $"{nameof(Handle)}.{nameof(ResourceCondition)}", 
                string.Empty);
        
        if (_playerSource is null)
            return ValidationResult.Invalid("Resource condition failed: player not found.");

        var counter = _context.Resources.GetCurrentPlayerStockpile(_playerSource)
            .FirstOrDefault(r => r.Resource.Equals(resourceCondition.ConditionedResource))?.Amount;

        if (counter is null)
            return ValidationResult.Invalid("Resource condition failed: required resource was not found.");
        
        if (Log.DebugEnabled)
            Log.Info(nameof(ValidationHandler), $"{nameof(Handle)}.{nameof(ResourceCondition)}", 
                $"Found {resourceCondition.ConditionedResource} resources: {counter}. Required: " +
                $"{resourceCondition.AmountOfResourcesRequired}. Exists: " +
                $"{counter >= resourceCondition.AmountOfResourcesRequired}. DoesNotExist: " +
                $"{counter < resourceCondition.AmountOfResourcesRequired}");
        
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

    private ValidationResult Handle(TargetedAbilityCondition targetedAbilityCondition, IList<ITargetable>? targetSource)
    {
        targetSource ??= _targetSource;
        if (targetSource is null || targetSource.Count == 0)
            return ValidationResult.Invalid("Targeted ability condition failed: no found targets.");

        var abilities = targetSource
            .SelectMany(e => e.TargetedBy)
            .ToHashSet();
        var targetedByAbilityId = targetedAbilityCondition.TargetedBy;
        var counter = abilities.Count(b => b.Id.Equals(targetedByAbilityId));
        var data = Data.Instance.Blueprint.Abilities.First(b => b.Id.Equals(targetedByAbilityId));
        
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

    private ValidationResult Handle(TileCondition tileCondition, IList<ITargetable>? targetSource)
    {
        targetSource ??= _targetSource;
        var counter = targetSource?.Count(target 
                          => target is Tiles.TileInstance tile && tile.Blueprint.Equals(tileCondition.ConditionedTile)) 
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

    private ValidationResult Handle(ConditionFlag conditionFlag, IList<ITargetable>? targetSource)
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
                => targetSource.Any(t => t is ActorNode) 
                    ? ValidationResult.Invalid("Found forbidden targets.")
                    : ValidationResult.Valid,
            
            _ when conditionFlag.Equals(ConditionFlag.TargetIsLowGround) 
                => targetSource.All(TargetIsLowGround) 
                    ? ValidationResult.Valid 
                    : ValidationResult.Invalid("Target was not low ground."),
            
            _ when conditionFlag.Equals(ConditionFlag.TargetIsUnoccupied) 
                => targetSource.All(TargetIsUnoccupied) 
                    ? ValidationResult.Valid 
                    : ValidationResult.Invalid("Target was not unoccupied."),
            
            _ => ValidationResult.Invalid("Unknown condition flag.")
        };
    }
    
    private static bool TargetIsCompleted(ITargetable target) => target switch
    {
        EntityNode entity => entity.IsCompleted(),
        _ => false
    };
    
    private static bool TargetDoesNotHaveFullHealth(ITargetable target) => target switch
    {
        Tiles.TileInstance => false,
        ActorNode actor => (int?)actor.Health?.CurrentAmount < actor.Health?.MaxAmount,
        _ => false
    };

    private static bool TargetIsLowGround(ITargetable target) => target switch
    {
        Tiles.TileInstance tile => tile.Point.IsHighGround is false,
        UnitNode unit => unit.IsOnHighGround is false,
        EntityNode => true,
        _ => false
    };

    private static bool TargetIsUnoccupied(ITargetable target) => target switch
    {
        Tiles.TileInstance tile => tile.IsOccupied() is false,
        EntityNode => true,
        _ => false
    };
}