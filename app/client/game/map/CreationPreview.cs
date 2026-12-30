using System.Collections.Generic;
using System.Linq;
using Godot;
using LowAgeCommon;
using LowAgeVisualData;

/// <summary>
/// What an ability with a second aim would create at the hovered tile (<see cref="Core.Target.PreviewCreations"/>), while
/// the local player aims it: the tiles it would cover and, for one drawn as its creator (<see cref="Likeness"/>), that
/// sprite there, see-through, in the colours a building being placed has.
/// </summary>
public class CreationPreview(Core.Game game, Tiles tiles, Node2D parent)
{
    private (Core.Target Ability, Core.Entity At, Core.Tile Tile, int Events)? _shownFor;
    private readonly List<Node2D> _ghosts = [];

    /// <summary>Shows it anew when the tile or the game changed.</summary>
    public void Show(Core.Target ability, Core.Entity aimedAt, Core.Tile tile)
    {
        var key = (ability, aimedAt, tile, game.Events.Events.Count);
        if (_shownFor.Equals(key))
            return;

        Clear();
        _shownFor = key;
        var creations = ability.PreviewCreations(tile, aimedAt).Select(creation => creation.Creation).ToList();
        tiles.Elevatable.SetPreviews(ElevatableTiles.PreviewKind.Aimed,
            creations.Select(creation => (MapTileSet.Instance.Of(LookId.Preview), 0, TilesOf(creation))));
        var isValid = ability.ValidateActivation(new Core.TargetRequest { Tile = tile, Entity = aimedAt }).IsValid;
        foreach (var creation in creations)
            ShowGhost(creation, isValid);
    }

    public void Clear()
    {
        if (_shownFor is null)
            return;

        _shownFor = null;
        tiles.Elevatable.ClearPreviews(ElevatableTiles.PreviewKind.Aimed);
        foreach (var ghost in _ghosts)
            ghost.QueueFree();
        _ghosts.Clear();
    }

    private IEnumerable<Tiles.TileInstance> TilesOf(Core.Creation creation) => creation.Area.ToList()
        .Select(position => game.Map!.Grid.GetTile(position, creation.IsOnHighGround))
        .OfType<Core.Tile>()
        .Select(tiles.GetInstance);

    private void ShowGhost(Core.Creation creation, bool isValid)
    {
        if (creation is not { By: { } creator, Blueprint: Data.Doodad doodad }
            || VisualData.Instance.Of(doodad.Id).Look is not Likeness
            || creator.ToNode() is not { ShownSprite: not null } original)
            return;

        var (ghost, sprite) = original.Renderer.CopySprite();
        parent.AddChild(ghost);
        ghost.GlobalPosition = tiles.GetGlobalPositionFromMapPosition(creation.Area.Start)
                               + Vector2.Up * TilesOf(creation).Select(tile => tile.YSpriteOffset).DefaultIfEmpty().Max();
        ghost.ZAsRelative = false;
        ghost.ZIndex = Constants.OnTopZIndex;
        sprite.Modulate = new Color(Colors.White, 0.5f);
        if (sprite.Material is ShaderMaterial material)
        {
            material.SetShaderParameter("tint_color", isValid ? original.PlacementColorSuccess : original.PlacementColorInvalid);
            material.SetShaderParameter("tint_effect_factor", 1f);
            material.SetShaderParameter("draw_outline", false);
        }

        _ghosts.Add(ghost);
    }
}
