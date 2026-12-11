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

    /// <inheritdoc cref="Placement.PlaceCandidate"/>
    public bool PlaceCandidate(Entity entity) => placement.PlaceCandidate(entity);

    /// <inheritdoc cref="Placement.PlaceStartingEntities"/>
    public void PlaceStartingEntities(Area startingArea) => placement.PlaceStartingEntities(Player, startingArea);

    /// <inheritdoc cref="Placement.CancelCandidate"/>
    public void CancelCandidate(Entity entity) => placement.CancelCandidate(Player, entity);

    /// <inheritdoc cref="Movement.GetAvailableMoves"/>
    public IList<MultipurposePathfinding.Point> GetAvailableMoves(Unit unit) => movement.GetAvailableMoves(unit);

    /// <inheritdoc cref="Movement.RequestMove"/>
    public ValidationResult RequestMove(Unit unit, MultipurposePathfinding.Point to) => movement.RequestMove(unit, to);

    /// <inheritdoc cref="Combat.ValidateAttack"/>
    public ValidationResult ValidateAttack(Actor source, Entity target, AttackType attackType)
        => combat.ValidateAttack(source, target, attackType);

    /// <inheritdoc cref="Combat.RequestAttack"/>
    public ValidationResult RequestAttack(Actor source, Entity target, AttackType attackType)
        => combat.RequestAttack(source, target, attackType);

    /// <summary>The player is done with the current phase or action.</summary>
    public void EndTurn() => turns.RequestEnd();
}
