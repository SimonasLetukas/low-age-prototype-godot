using System.Collections.Generic;
using Godot;
using LowAgeCommon;

/// <summary>
/// Identifies abilities that show a target area when selected
/// </summary>
public interface IAbilityHasTargetArea : IAbilityNode
{
    bool WholeMapIsTargeted();
    IEnumerable<Vector2Int> GetTargetPositions(EntityNode caster);

    /// <summary>
    /// The tiles of its area at their levels, when it is an attack's reach (<see cref="Data.AttackReach"/>); none for
    /// an area of positions (<see cref="GetTargetPositions"/>).
    /// </summary>
    IEnumerable<Core.Tile>? GetTargetTiles(EntityNode caster) => null;

    IEnumerable<Vector2> GetGlobalPositionsOfFocusedTargets();
}