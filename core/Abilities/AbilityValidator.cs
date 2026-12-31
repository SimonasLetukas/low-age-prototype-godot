using System.Collections.Generic;
using System.Linq;
using LowAgeCommon;
using LowAgeCommon.Extensions;

namespace LowAgeCore;

/// <summary>
/// Checks whether an ability can be activated: runs its items in order and returns the first failure.
/// </summary>
public sealed class AbilityValidator
{
    public interface IAbilityValidatorItem
    {
        ValidationResult Validate();
    }

    public static AbilityValidator With(IEnumerable<IAbilityValidatorItem> validators) => new(validators);

    private readonly IEnumerable<IAbilityValidatorItem> _validators;

    private AbilityValidator(IEnumerable<IAbilityValidatorItem> validators)
    {
        _validators = validators;
    }

    public ValidationResult Validate()
    {
        foreach (var validator in _validators)
        {
            var result = validator.Validate();
            if (result.IsValid is false)
                return result;
        }

        return ValidationResult.Valid;
    }

    /// <summary>
    /// The actor is completed: one still being placed, built or trained uses none of its abilities, and doesn't go on
    /// with one either (a requeued activation). Judged first, so that the refusal says so rather than what comes of it
    /// (e.g. no ability action: actions are restored only once it is completed, <see cref="Actor.RestoreActionEconomy"/>).
    /// </summary>
    public sealed class ActorIsCompleted : IAbilityValidatorItem
    {
        public static ValidationResult NotCompleted(Actor actor) => ValidationResult.Invalid(
            $"Ability cannot be activated until {actor.Blueprint.DisplayName} is completed.");

        public required Actor Actor { get; init; }

        public ValidationResult Validate() => Actor.Lifecycle.IsCompleted
            ? ValidationResult.Valid
            : NotCompleted(Actor);
    }

    /// <summary>
    /// The validators of all effects that act pass (each chain's last effect). One that found no target of its own while
    /// another did does nothing, so it refuses nothing: an ability can have an effect for each kind of target (e.g. a
    /// repair of structures, of machines). With no target found by any, all are judged. With <see cref="OneIsEnough"/>,
    /// each is judged on its own: one that passes is enough (<see cref="AttackOverride"/>).
    /// </summary>
    public sealed class EffectsValidatorsPass : IAbilityValidatorItem
    {
        public required IEnumerable<EffectChain> Effects { get; init; }
        public bool OneIsEnough { get; init; }

        public ValidationResult Validate()
        {
            var effects = Effects.ToList();
            var anyFoundTargets = effects.Any(FoundTargets);
            ValidationResult? refusal = null;
            foreach (var effect in effects.Where(effect => FoundTargets(effect) || anyFoundTargets is false))
            {
                var result = effect.ValidateLast();
                if (result.IsValid && OneIsEnough)
                    return result;
                if (result.IsValid is false)
                    refusal ??= result;
            }

            return refusal ?? ValidationResult.Valid;

            static bool FoundTargets(EffectChain effect) => effect.Last.FoundTargets.Count > 0;
        }
    }

    /// <summary>
    /// An ability aimed at an entity is aimed at one (not at a bare tile) and does something there: one of its effects at
    /// least finds a target (the entity, when its filters accept it, or any other target it acts on); otherwise it would
    /// do nothing. Nothing is checked for an ability aimed at a tile with no entity aimed at.
    /// </summary>
    public sealed class EffectsFindTargets : IAbilityValidatorItem
    {
        public static ValidationResult NothingToActOn
            => ValidationResult.Invalid("Not a valid target for this ability.");

        public required Entity? AimedAt { get; init; }
        public required IEnumerable<EffectChain> Effects { get; init; }

        /// <summary>The ability is aimed at an entity (not a tile): with no entity aimed at, it has nothing to act on.</summary>
        public bool NeedsEntity { get; init; }

        public ValidationResult Validate() => AimedAt is null
            ? NeedsEntity ? NothingToActOn : ValidationResult.Valid
            : Effects.Any(chain => chain.Last.FoundTargets.Count > 0)
                ? ValidationResult.Valid
                : NothingToActOn;
    }

    /// <summary>The entity aimed at, if any, is no doodad, or one that stands for an actor (see
    /// <see cref="LowAgeCore.Entity.AimedAt"/>) or in as one (<see cref="Doodad.StandsIn"/>).</summary>
    public sealed class EntityCanBeTargeted : IAbilityValidatorItem
    {
        public required Entity? Entity { get; init; }

        public ValidationResult Validate() => Entity is Doodad { AimedAt: not Actor, StandsIn: false }
            ? Doodad.CannotBeTargeted
            : ValidationResult.Valid;
    }

    /// <summary>
    /// There is an entity to build, from the selection, that is placed or can be placed where it is.
    /// </summary>
    public sealed class BuildableEntityCanBePlaced : IAbilityValidatorItem
    {
        public required Entity? Entity { get; init; }
        public required bool AlreadyPlaced { get; init; }
        public required IList<Selection<EntityId>> Selection { get; init; }

        public ValidationResult Validate()
        {
            if (Entity is null)
                return ValidationResult.Invalid("There is nothing to build!");

            if (Selection.Any(s => s.Name.Equals(Entity.Blueprint.Id)) is false)
                return ValidationResult.Invalid("Can only work on something from the available selection.");

            if (AlreadyPlaced)
                return ValidationResult.Valid;

            return Entity.Lifecycle.CanBePlaced
                ? ValidationResult.Valid
                : ValidationResult.Invalid("Cannot be placed here!");
        }
    }

    /// <summary>What is worked on with one ability isn't worked on with another at the same time.</summary>
    public sealed class NotWorkedOnElsewhere : IAbilityValidatorItem
    {
        public required bool IsWorkedOnElsewhere { get; init; }

        public ValidationResult Validate() => IsWorkedOnElsewhere
            ? ValidationResult.Invalid("This is already being worked on elsewhere.")
            : ValidationResult.Valid;
    }

    /// <summary>A selection item that greys out once it exists can be chosen only while it does not.</summary>
    public sealed class SelectionDoesNotExistYet : IAbilityValidatorItem
    {
        public required bool GreyedOutIfAlreadyExists { get; init; }
        public required bool AlreadyExists { get; init; }
        public required bool IsRequeued { get; init; }

        public ValidationResult Validate() => GreyedOutIfAlreadyExists && AlreadyExists && IsRequeued is false
            ? ValidationResult.Invalid("This already exists.")
            : ValidationResult.Valid;
    }

    public sealed class PlayerHasResearch : IAbilityValidatorItem
    {
        public required Player Player { get; init; }
        public required IList<ResearchId> ResearchNeeded { get; init; }
        public required IResearchService Research { get; init; }

        public ValidationResult Validate()
        {
            var missingResearch = ResearchNeeded
                .Where(research => Research.GetResearchByPlayer(Player).Contains(research) is false)
                .Select(research => Research.GetResearchById(research).DisplayName)
                .ToList();

            if (missingResearch.Count > 0)
                return ValidationResult.Invalid($"Ability cannot be activated due to missing research: " +
                                                $"{string.Join(", ", missingResearch)}.");

            return ValidationResult.Valid;
        }
    }

    public sealed class CooldownCompleted : IAbilityValidatorItem
    {
        public required EndsAt Cooldown { get; init; }

        public ValidationResult Validate() => Cooldown.HasCompleted()
            ? ValidationResult.Valid
            : ValidationResult.Invalid($"Ability cannot be activated until cooldown " +
                                       $"completes (remaining: {Cooldown.GetText()}).");
    }

    public sealed class CorrectTurnPhase : IAbilityValidatorItem
    {
        public required TurnPhase CurrentTurnPhase { get; init; }
        public required TurnPhase RequiredTurnPhase { get; init; }
        public required bool IsRequeued { get; init; }

        public ValidationResult Validate() => IsRequeued || CurrentTurnPhase.Equals(RequiredTurnPhase)
            ? ValidationResult.Valid
            : ValidationResult.Invalid("Ability cannot be activated in the current turn phase.");
    }

    public sealed class ActorHasEnoughAction : IAbilityValidatorItem
    {
        public required ActionEconomy ActionEconomy { get; init; }

        /// <inheritdoc cref="Data.Ability.AllowedAfterMoving"/>
        public required bool AllowedAfterMoving { get; init; }

        public required bool ActionNeeded { get; init; }
        public required bool IsRequeued { get; init; }

        public ValidationResult Validate()
        {
            if (IsRequeued)
                return ValidationResult.Valid;

            if (ActionNeeded is false)
                return ValidationResult.Valid;

            if (ActionEconomy.CanUseAbility(AllowedAfterMoving))
                return ValidationResult.Valid;

            return ValidationResult.Invalid(ActionEconomy.MovedTooFarForAbilities
                ? "This ability can't be used after moving more than " +
                  $"{ActionEconomy.Config.MinimumAllowedMovement} tile."
                : "Ability action is not available.");
        }
    }

    /// <summary>The actor has an attack of the type left and the ammunition for it (see <see cref="Combat.HasAttackLeft"/>).</summary>
    public sealed class ActorHasAttackAction : IAbilityValidatorItem
    {
        public required Actor Actor { get; init; }
        public required AttackType AttackType { get; init; }
        public required bool IsRequeued { get; init; }

        public ValidationResult Validate() => IsRequeued
            ? ValidationResult.Valid
            : Combat.HasAttackLeft(Actor, AttackType);
    }

    public sealed class HasEnoughConsumableResources : IAbilityValidatorItem
    {
        public required bool UseConsumableResources { get; init; }
        public required IList<Payment> ConsumableCost { get; init; }
        public required Player Player { get; init; }
        public required IResourceService Resources { get; init; }

        public ValidationResult Validate()
        {
            if (UseConsumableResources is false || ConsumableCost.IsEmpty())
                return ValidationResult.Valid;

            var stockpile = Resources.GetCurrentPlayerStockpile(Player);
            var canSubtractResources = Resources.CanSubtractResources(stockpile, ConsumableCost);

            return canSubtractResources
                ? ValidationResult.Valid
                : ValidationResult.Invalid("Not enough resources.");
        }
    }

    public sealed class TargetWithinArea : IAbilityValidatorItem
    {
        public required IEnumerable<Vector2Int> AvailablePositions { get; init; }
        public required IEnumerable<Vector2Int> TargetPositions { get; init; }

        public ValidationResult Validate() => AvailablePositions.Any(availablePosition =>
            TargetPositions.Any(targetPosition => targetPosition.Equals(availablePosition)))
            ? ValidationResult.Valid
            : ValidationResult.Invalid("Target must be within the allowed range.");
    }

    /// <summary>The tile of a second aim, if there is one, is within its area.</summary>
    public sealed class SecondTargetWithinArea : IAbilityValidatorItem
    {
        public required bool IsAimed { get; init; }
        public required Func<IReadOnlyCollection<Vector2Int>> AvailablePositions { get; init; }
        public required Tile? Tile { get; init; }

        public ValidationResult Validate() => IsAimed is false || (Tile is not null && AvailablePositions().Contains(Tile.Position))
            ? ValidationResult.Valid
            : ValidationResult.Invalid("Target must be within the allowed range.");
    }

    /// <summary>What the ability would create (<see cref="Target.PreviewCreations"/>) can be there.</summary>
    public sealed class CreationsPass : IAbilityValidatorItem
    {
        public required Func<IReadOnlyList<(Creation Creation, ValidationResult Result)>> Creations { get; init; }

        public ValidationResult Validate() => Creations().Select(creation => (ValidationResult?)creation.Result)
            .FirstOrDefault(result => result is { IsValid: false }) ?? ValidationResult.Valid;
    }

    /// <summary>
    /// Whether a target's tiles (at their levels) are among the tiles an area that is an attack's reach covers
    /// (<see cref="Data.AttackReach"/>): one of them is enough.
    /// </summary>
    public sealed class TargetWithinTiles : IAbilityValidatorItem
    {
        public required IEnumerable<Tile> AvailableTiles { get; init; }
        public required IEnumerable<Tile> TargetTiles { get; init; }

        public ValidationResult Validate() => AvailableTiles.ToHashSet() is var available
                                              && TargetTiles.Any(available.Contains)
            ? ValidationResult.Valid
            : ValidationResult.Invalid("Target must be within the allowed range.");
    }

    /// <summary>
    /// Whether <see cref="Helper"/> may start or help building: the entity must be buildable, the helper not already
    /// helping, the helper limit not reached, helping allowed, and the help still needed (it would not finish in
    /// one turn without this helper anyway). A requeued builder that is the only one building goes on, also where
    /// helping isn't allowed (it is still listed among the helpers, but doesn't help itself).
    /// </summary>
    public sealed class HelpApplicableAndAllowed<THelper> : IAbilityValidatorItem where THelper : notnull
    {
        /// <summary>Build progress of the entity to build, null when it cannot be built.</summary>
        public required Buildable<THelper>? Progress { get; init; }
        public required THelper Helper { get; init; }
        public required bool HelpingAllowed { get; init; }
        public required IList<Payment> NonConsumableStockpile { get; init; }
        public required bool IsRequeued { get; init; }

        public ValidationResult Validate()
        {
            var creationProgress = Progress;

            if (creationProgress is null)
                return ValidationResult.Invalid("This entity cannot be built!");

            var helpers = creationProgress.Helpers.Keys;

            if (helpers.Any(a => a.Equals(Helper))
                && IsRequeued is false)
                return ValidationResult.Invalid("Already working on this.");

            if (creationProgress.CanAddNewHelper() is false
                && IsRequeued is false)
                return ValidationResult.Invalid("Maximum amount of workers are already working on this.");

            // A requeued builder is still among the helpers: it doesn't help itself
            var others = helpers.Where(helper => helper.Equals(Helper) is false).ToList();
            if (others.IsEmpty())
                return ValidationResult.Valid; // We are starting (or going on alone), not helping

            if (HelpingAllowed is false)
                return ValidationResult.Invalid("Helping to work on this is not allowed.");

            var remainingProductionLength = creationProgress.GetRemainingProductionLength(NonConsumableStockpile,
                [Helper]);
            if (remainingProductionLength <= 1)
                return ValidationResult.Invalid("There is enough help to finish this in 1 turn.");

            return ValidationResult.Valid;
        }
    }
}
