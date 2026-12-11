using LowAgeCommon;

namespace LowAgeCore;

/// <summary>
/// What this peer's player can do in the game: the entry point for the UI (and a bot). Each command validates it
/// as the rules require and requests the matching game event from all peers.
/// </summary>
public sealed class LocalPlayer(Player player, Placement placement, Movement movement, Combat combat,
    TurnFlow<Actor> turns)
{
    public Player Player { get; } = player;

    /// <summary>Whether the entity is the player's (nothing is treated as the player's).</summary>
    public bool Owns(Entity? entity) => entity is null || entity.Player.Equals(Player);

    /// <summary>The player can only act with their own entities.</summary>
    public ValidationResult CanActWith(Entity? entity) => Owns(entity)
        ? ValidationResult.Valid
        : ValidationResult.Invalid("Cannot execute actions for another player.");

    /// <summary>Moving and attacking need the actor's action (its turn in the action phase).</summary>
    public ValidationResult IsTurnOf(Actor actor) => actor.Equals(turns.ActorInAction)
        ? ValidationResult.Valid
        : ValidationResult.Invalid("It is not your turn!");

    /// <summary>
    /// Whether the player can use (or cancel) the ability now: it is the player's, in the ability's phase, and in the
    /// action phase during its owner's action.
    /// </summary>
    public bool CanUse(Ability ability)
    {
        if (Owns(ability.Owner) is false)
            return false;

        if (turns.CurrentPhase.Equals(ability.Blueprint.TurnPhase) is false)
            return false;

        return ability.Blueprint.TurnPhase.Equals(TurnPhase.Action) is false 
               || ability.Owner.Equals(turns.ActorInAction);
    }

    /// <inheritdoc cref="Placement.PlaceCandidate"/>
    public bool PlaceCandidate(Entity entity) => placement.PlaceCandidate(entity);

    /// <inheritdoc cref="Placement.PlaceStartingEntities"/>
    public void PlaceStartingEntities(Area startingArea) => placement.PlaceStartingEntities(Player, startingArea);

    /// <inheritdoc cref="Placement.CancelCandidate"/>
    public void CancelCandidate(Entity entity) => placement.CancelCandidate(Player, entity);

    /// <inheritdoc cref="Movement.GetAvailableMoves"/>
    public IList<MultipurposePathfinding.Point> GetAvailableMoves(Unit unit) => movement.GetAvailableMoves(unit);

    /// <inheritdoc cref="Movement.RequestMove"/>
    public ValidationResult RequestMove(Unit unit, MultipurposePathfinding.Point to)
    {
        var turn = IsTurnOf(unit);
        return turn.IsValid ? movement.RequestMove(unit, to) : turn;
    }

    /// <inheritdoc cref="Combat.ValidateAttack"/>
    public ValidationResult ValidateAttack(Actor source, Entity target, AttackType attackType)
        => combat.ValidateAttack(source, target, attackType);

    /// <inheritdoc cref="Combat.RequestAttack"/>
    public ValidationResult RequestAttack(Actor source, Entity target, AttackType attackType)
    {
        var turn = IsTurnOf(source);
        return turn.IsValid ? combat.RequestAttack(source, target, attackType) : turn;
    }

    /// <summary>The player is done with the current phase or action.</summary>
    public void EndTurn() => turns.RequestEnd();
}
