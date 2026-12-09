using System.Collections.Generic;
using System.Linq;
using LowAgeData.Domain.Common;
using LowAgeData.Domain.Entities;

/// <summary>
/// Ability validator items that still need entity nodes or effect chains; the others are in the core
/// <see cref="AbilityValidator"/>.
/// </summary>
public static class AbilityValidatorNode
{
    public sealed class BuildableEntityCanBePlaced : AbilityValidator.IAbilityValidatorItem
    {
        public required EntityNode? Entity { get; init; }
        public required bool AlreadyPlaced { get; init; }
        public required IList<Selection<EntityId>> Selection { get; init; } 

        public ValidationResult Validate()
        {
            if (Entity is null)
                return ValidationResult.Invalid("There is nothing to build!");
            
            if (Selection.Any(s => s.Name.Equals(Entity.BlueprintId)) is false)
                return ValidationResult.Invalid("Can only work on something from the available selection.");
            
            if (AlreadyPlaced)
                return ValidationResult.Valid;

            return Entity.CanBePlaced
                ? ValidationResult.Valid
                : ValidationResult.Invalid("Cannot be placed here!");
        }
    }

    public sealed class EffectsValidatorsPass : AbilityValidator.IAbilityValidatorItem
    {
        public required IEnumerable<Effects> Effects { get; init; }
        
        public ValidationResult Validate()
        {
            foreach (var effect in Effects)
            {
                var result = effect.ValidateLast();
                if (result.IsValid is false)
                    return result;
            }
            
            return ValidationResult.Valid;
        }
    }
}
