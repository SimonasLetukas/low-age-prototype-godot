using System.Collections.Generic;
using System.Linq;
using Godot;

/// <summary>
/// Draws the arrows between entities and their targets: for the selected entity, from the builders helping it, from
/// the owners of abilities aimed at it, and to the targets queued by the abilities it works on; for every reservation,
/// from the entity coming to the reserved tile, while the local player sees either. The targets' previews are drawn by
/// <see cref="MapPreviews"/>.
/// </summary>
public class MapArrows
{
    private readonly Core.Game _game;
    private readonly Tiles _tiles;
    private readonly Node2D _space;
    private readonly Node2D _selectionArrows;
    private readonly Node2D _reservationArrows;
    private readonly Dictionary<Core.Reservation, ParabolicArrow> _arrowByReservation = new();

    /// <param name="space">The node whose coordinates the arrows are drawn in.</param>
    /// <param name="selectionArrows">The parent of the selected entity's arrows.</param>
    /// <param name="reservationArrows">The parent of the reservations' arrows.</param>
    public MapArrows(Core.Game game, Tiles tiles, Node2D space, Node2D selectionArrows, Node2D reservationArrows)
    {
        _game = game;
        _tiles = tiles;
        _space = space;
        _selectionArrows = selectionArrows;
        _reservationArrows = reservationArrows;
    }

    /// <summary>The arrows of the selected entity.</summary>
    public void ShowFor(EntityNode entity)
    {
        if (entity.CreationProgress is not null)
        {
            foreach (var helper in entity.CreationProgress.Helpers.Keys)
            {
                var builder = helper.Owner.ToNode();
                Show(builder.GlobalPosition, entity.GlobalPosition, builder.Renderer.ZIndex);
            }
        }

        foreach (var targetedAbility in entity.Entity.TargetedBy)
        {
            var owner = targetedAbility.Owner.ToNode();
            Show(owner.GlobalPosition, entity.GlobalPosition, owner.Renderer.ZIndex);
        }

        if (entity is not ActorNode actor) 
            return;
        
        foreach (var workingOnAbility in actor.WorkingOn)
        {
            if (workingOnAbility.Ability.ToNode() is not IAbilityHasTargetArea abilityWithTargetArea)
                continue;
                
            foreach (var targetGlobalPosition in abilityWithTargetArea.GetGlobalPositionsOfFocusedTargets())
                Show(entity.GlobalPosition, targetGlobalPosition, entity.Renderer.ZIndex);
        }
    }

    /// <summary>Removes the selected entity's arrows.</summary>
    public void Clear()
    {
        foreach (var arrow in _selectionArrows.GetChildren())
            arrow.QueueFree();
    }

    public void ShowReservation(Core.Reservation reservation)
    {
        _arrowByReservation[reservation] = ParabolicArrow.InstantiateAsChild(_reservationArrows, Vector2.Zero, 
            Vector2.Zero);
        UpdateReservations();
    }

    public void HideReservation(Core.Reservation reservation)
    {
        if (_arrowByReservation.Remove(reservation, out var arrow))
            arrow.QueueFree();
    }

    /// <summary>
    /// Each reservation's arrow goes from the entity coming to the reserved tile; it shows while the local player sees
    /// the entity or the tile.
    /// </summary>
    public void UpdateReservations()
    {
        foreach (var (reservation, arrow) in _arrowByReservation)
        {
            var coming = reservation.For.ToNode();
            arrow.Visible = IsSeen(reservation);
            arrow.Start = _space.ToLocal(coming.GlobalPosition);
            arrow.End = _space.ToLocal(_tiles.GetGlobalPositionsFromTiles([reservation.Tile.ToNode()]).First());
            arrow.ZIndex = coming.Renderer.ZIndex;
            arrow.Redraw();
        }
    }

    /// <summary>Whether the local player sees the entity coming or the reserved tile.</summary>
    public bool IsSeen(Core.Reservation reservation) => _game.Perspective is not { } player
                                                        || _game.Vision.IsVisibleTo(reservation.For, player)
                                                        || reservation.Tile.IsVisibleTo(player);

    private void Show(Vector2 fromGlobalPosition, Vector2 toGlobalPosition, int zIndex)
    {
        var arrow = ParabolicArrow.InstantiateAsChild(_selectionArrows, Vector2.Zero, Vector2.Zero);

        arrow.Start = _space.ToLocal(fromGlobalPosition);
        arrow.End = _space.ToLocal(toGlobalPosition);
        arrow.ZIndex = zIndex;
        arrow.Redraw();
    }
}
