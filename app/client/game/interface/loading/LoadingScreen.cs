using Godot;

/// <summary>
/// Covers the game until everyone can play: while the map is made, or while a save loads (how far it got), then until the
/// other players have loaded it too. Nothing below it can be clicked.
/// </summary>
public partial class LoadingScreen : CanvasLayer
{
    private Label _text = null!;

    public override void _Ready()
    {
        base._Ready();

        _text = GetNode<Label>($"{nameof(Panel)}/{nameof(Label)}");
    }

    /// <param name="progress">How much of the save has loaded, from 0 to 1.</param>
    public void ShowLoadingSave(float progress) 
        => _text.Text = $"Loading the saved game... {Mathf.FloorToInt(progress * 100)}%";

    public void ShowWaitingForOthers() => _text.Text = "Waiting for the other players to load...";
}
