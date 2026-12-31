using System.Collections.Generic;
using System.Linq;
using Godot;

/// <summary>
/// Looks at the game while a save replays (the look-at-the-game skill): copied into tools/save-replay/ of a throwaway
/// worktree, never committed. Fill in <see cref="Probe"/>; the helpers find nodes, hover a tile, read the hovering
/// panel and save enlarged crops of the screen.
/// </summary>
public partial class SaveReplayMonitor
{
    /// <summary>Where the screenshots go: an absolute folder outside the repository (e.g. the session's scratchpad).</summary>
    private const string ShotDirectory = "C:/path/to/scratchpad/shots";

    /// <summary>
    /// Events delivered while the game is set up; after them its views behave as in a live game (see
    /// <see cref="BeforeDelivering"/>). Lower it if what you look at happens earlier.
    /// </summary>
    private const int SetupEvents = 50;

    private int _probeFrame;
    private int _shots;

    partial void BeforeDelivering(ClientGame game, int delivered)
    {
        // A replay counts as loading a save to its end, which skips moves, transitions and appearance holds
        if (delivered < SetupEvents || game.LoadingSavedGame is false)
            return;

        typeof(GameEventQueue).GetProperty(nameof(GameEventQueue.LoadingSavedGame))!
            .SetValue(game.Game.Events, false);
        Nodes<Entities>().First().FinishMoves();
    }

    partial void Probe()
    {
        _probeFrame++;
        if (GetTree().CurrentScene is not ClientGame game || _probeFrame % 3 != 0)
            return;

        Nodes<LoadingScreen>().First().Hide(); // Only a server lifts it, once every player has loaded

        // Example: follow a unit while it moves, log what matters and shoot the area around it
        var unit = Nodes<UnitNode>().FirstOrDefault(node => node.BlueprintId.ToString().Contains("pyre"));
        if (unit is null || unit.IsShownMoving is false)
            return;

        GD.Print($"PROBE f{_probeFrame} {unit.BlueprintId} at {unit.EntityPrimaryPosition}, z {unit.Renderer.ZIndex}");
        Shot($"f{_probeFrame:00000}", unit, new Vector2I(140, 90), 5);
    }

    /// <summary>Every node of the type in the scene, freed ones left out (a node moved under another parent may be renamed: find nodes by type, not name).</summary>
    private IEnumerable<T> Nodes<T>() where T : Node => All(GetTree().Root).OfType<T>()
        .Where(node => IsInstanceValid(node) && node.IsQueuedForDeletion() is false);

    private static IEnumerable<Node> All(Node node)
    {
        foreach (var child in node.GetChildren())
        {
            yield return child;
            foreach (var deeper in All(child))
                yield return deeper;
        }
    }

    /// <summary>
    /// Saves the area of the screen around the node, enlarged with nearest-neighbour pixels (crop rather than move the
    /// camera: the camera script undoes direct changes).
    /// </summary>
    private void Shot(string name, CanvasItem around, Vector2I size, int scale)
    {
        if (_shots++ >= 300)
            return;

        var image = GetViewport().GetTexture().GetImage();
        var centre = around.GetGlobalTransformWithCanvas().Origin;
        var start = new Vector2I((int)centre.X - size.X / 2, (int)centre.Y - size.Y / 2)
            .Clamp(Vector2I.Zero, image.GetSize() - size);
        var crop = image.GetRegion(new Rect2I(start, size));
        crop.Resize(size.X * scale, size.Y * scale, Image.Interpolation.Nearest);
        crop.SavePng($"{ShotDirectory}/{name}.png");
    }

    /// <summary>Hovers the tile as the mouse would (mouse input doesn't reach a window off screen).</summary>
    private void Hover(ClientGame game, LowAgeCommon.Vector2Int position, bool isOnHighGround = false)
    {
        var tile = game.Game.Map!.Grid.GetTile(position, isOnHighGround)!.ToNode();
        var focused = Nodes<FocusedTile>().First();
        focused.SetPaused(true);
        typeof(FocusedTile).GetProperty(nameof(FocusedTile.CurrentTile))!.SetValue(focused, tile);
        ClientState.Instance.RaiseNewTileFocused(position, tile.Terrain, tile.GetEntities().ToList());
    }

    /// <summary>The names the hovering panel shows for the hovered tile.</summary>
    private string HoveringPanelNames()
        => Nodes<HoveringPanel>().First().GetNode<Label>("DebugPanel/EntityName").Text;

    /// <summary>Switches the flattened view in memory, like its key (settings stay untouched).</summary>
    private static void ToggleFlattened() => ClientState.Instance.ToggleFlattened();
}
