using System.Collections.Generic;
using System.Linq;
using Godot;

/// <summary>
/// Draws the arrows between entities and their targets: for the selected entity, from the builders helping it, from
/// the owners of abilities aimed at it, to the targets queued by the abilities it works on, and between it and what it
/// created or was created by (<see cref="EntityNode.ArrowFrom"/>); for every reservation,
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
    private readonly Node2D _createdArrows;
    private readonly Dictionary<Core.Reservation, ParabolicArrow> _arrowByReservation = new();
    private readonly Dictionary<Core.Entity, ParabolicArrow> _arrowByCreated = new();
    private EntityNode? _shownFor;

    /// <param name="space">The node whose coordinates the arrows are drawn in.</param>
    /// <param name="selectionArrows">The parent of the selected entity's arrows.</param>
    /// <param name="reservationArrows">The parent of the reservations' arrows.</param>
    /// <param name="createdArrows">The parent of the arrows between creators and what they created.</param>
    public MapArrows(Core.Game game, Tiles tiles, Node2D space, Node2D selectionArrows, Node2D reservationArrows,
        Node2D createdArrows)
    {
        _game = game;
        _tiles = tiles;
        _space = space;
        _selectionArrows = selectionArrows;
        _reservationArrows = reservationArrows;
        _createdArrows = createdArrows;
    }

    /// <summary>The arrows of the selected entity.</summary>
    public void ShowFor(EntityNode entity)
    {
        _shownFor = entity;
        UpdateCreated();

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
        _shownFor = null;
        UpdateCreated();

        foreach (var arrow in _selectionArrows.GetChildren())
            arrow.QueueFree();
    }

    /// <summary>
    /// The arrows between the selected entity and what it created or was created by, as both are shown now: they come and
    /// go with what is created, destroyed and seen while the entity stays selected, in front of every entity, so what
    /// stands there doesn't hide where they point.
    /// </summary>
    public void UpdateCreated()
    {
        var pointedAt = _shownFor is null ? [] : CreatedShownWith(_shownFor);

        foreach (var (created, arrow) in _arrowByCreated.Where(pair => pointedAt.ContainsKey(pair.Key) is false).ToList())
        {
            _arrowByCreated.Remove(created);
            arrow.QueueFree();
        }

        foreach (var (created, creator) in pointedAt)
        {
            if (_arrowByCreated.TryGetValue(created, out var arrow) is false)
                _arrowByCreated[created] = arrow = ParabolicArrow.InstantiateAsChild(_createdArrows, Vector2.Zero,
                    Vector2.Zero);

            PointFrom(arrow, creator.GlobalPosition, created.ToNode().GlobalPosition, Constants.OnTopZIndex);
        }
    }

    /// <summary>What is pointed at while the entity is selected, each with its creator.</summary>
    private Dictionary<Core.Entity, EntityNode> CreatedShownWith(EntityNode selected) => _game.Entities.All
        .Where(created => created is { CreatedBy: not null, Lifecycle.IsBeingDestroyed: false })
        .Select(created => (Created: created, Creator: created.ToNode().ArrowFrom))
        .Where(pair => pair.Creator is { Lifecycle.IsBeingDestroyed: false })
        .Select(pair => (pair.Created, Creator: pair.Creator!.ToNode()))
        .Where(pair => (selected.Equals(pair.Creator) || selected.Equals(pair.Created.ToNode()))
                       && pair.Creator.IsRevealed() && pair.Created.ToNode().IsRevealed())
        .ToDictionary(pair => pair.Created, pair => pair.Creator);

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
        PointFrom(arrow, fromGlobalPosition, toGlobalPosition, zIndex);
    }

    private void PointFrom(ParabolicArrow arrow, Vector2 fromGlobalPosition, Vector2 toGlobalPosition, int zIndex)
    {
        arrow.Start = _space.ToLocal(fromGlobalPosition);
        arrow.End = _space.ToLocal(toGlobalPosition);
        arrow.ZIndex = zIndex;
        arrow.Redraw();
    }
}
