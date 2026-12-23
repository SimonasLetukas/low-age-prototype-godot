using System;
using System.Collections.Generic;
using Godot;
using LowAgeCommon;

/// <summary>
/// Client-only view state and the events of the local presentation (input feedback, view toggles, rendering order).
/// Not part of the game rules: nothing here is shared between peers or affects the game state.
/// </summary>
public partial class ClientState : Node
{
    public static ClientState Instance = null!;

    public bool Flattened { get; private set; } = false;
    public bool MovementToggled { get; private set; } = true;
    public bool AttackToggled => MovementToggled is false;
    public bool UiLoading { get; private set; }

    #region Events

    public event Action<string> ValidationError = delegate { };
    public void RaiseValidationError(string message) => ValidationError(message);

    /// <summary>A tile was focused: its position, terrain and what is on it (<see cref="Tiles.TileInstance.GetEntities"/>).</summary>
    public event Action<Vector2Int, Terrain, IList<EntityNode>?> NewTileFocused = delegate { };
    public void RaiseNewTileFocused(Vector2Int mapPosition, Terrain terrain, IList<EntityNode>? entities)
        => NewTileFocused(mapPosition, terrain, entities);

    public event Action<EntityNode, EntityNode, AttackType> EntityTargeted = delegate { };
    public void RaiseEntityTargeted(EntityNode target, EntityNode source, AttackType attackType) 
        => EntityTargeted(target, source, attackType);

    /// <summary>
    /// The damage the target ability being aimed would do to each actor the local player sees (none: no preview).
    /// </summary>
    public event Action<IReadOnlyList<(EntityNode Entity, int Damage, bool IsLethal)>> AbilityDamagePreviewed 
        = delegate { };
    public void RaiseAbilityDamagePreviewed(IReadOnlyList<(EntityNode Entity, int Damage, bool IsLethal)> previews) 
        => AbilityDamagePreviewed(previews);

    public event Action<EntityNode, int> EntityZIndexUpdated = delegate { };
    public void RaiseEntityZIndexUpdated(EntityNode entity, int zIndex) => EntityZIndexUpdated(entity, zIndex);

    public event Action<bool> WhenFlattenedChanged = delegate { };
    public void RaiseWhenFlattenedChanged(bool to) => WhenFlattenedChanged(to);

    public event Action<bool> AfterFlattenedChanged = delegate { };
    public void RaiseAfterFlattenedChanged(bool to) => AfterFlattenedChanged(to);

    public event Action<EntityNode> MovementAttackOverlayChanged = delegate { };
    public void RaiseMovementAttackOverlayChanged(EntityNode selectedEntity) 
        => MovementAttackOverlayChanged(selectedEntity);

    public event Action<EntityNode, bool> EntityRevealedUpdated = delegate { };
    public void RaiseEntityRevealedUpdated(EntityNode entity, bool isRevealed) 
        => EntityRevealedUpdated(entity, isRevealed);

    #endregion Events

    public override void _Ready()
    {
        base._Ready();

        // ReSharper disable once NullCoalescingConditionIsAlwaysNotNullAccordingToAPIContract
        Instance ??= this;
    }

    public bool ToggleFlattened()
    {
        Flattened = !Flattened;
        RaiseWhenFlattenedChanged(Flattened);
        RaiseAfterFlattenedChanged(Flattened);
        return Flattened;
    }

    public void ToggleMovementAttackOverlay(EntityNode selectedEntity)
    {
        MovementToggled = !MovementToggled;
        RaiseMovementAttackOverlayChanged(selectedEntity);
    }

    public void ResetMovementAttackOverlayToggle(bool movementToggled, EntityNode selectedEntity)
    {
        MovementToggled = movementToggled;
        RaiseMovementAttackOverlayChanged(selectedEntity);
    }
    
    public void SetUiLoading(bool value)
    {
        if (value is false)
            Callable.From(() => UiLoading = value).CallDeferred();
        else
            UiLoading = value;
    }
}