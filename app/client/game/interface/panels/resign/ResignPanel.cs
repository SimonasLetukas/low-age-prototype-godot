using System;
using Godot;

/// <summary>Lets the player give up the game, after asking once more. Gone once they lost or the game is over.</summary>
public partial class ResignPanel : Control
{
	public event Action Resigned = delegate { };

	private Button _resignButton = null!;
	private NinePatchRect _resignButtonBackground = null!;
	private NinePatchRect _background = null!;
	private Label _question = null!;
	private Button _confirmButton = null!;
	private Button _keepPlayingButton = null!;

	private Core.LocalPlayer _localPlayer = null!;

	public override void _Ready()
	{
		base._Ready();

		_resignButton = GetNode<Button>("ResignButton");
		_resignButtonBackground = GetNode<NinePatchRect>("ResignButtonBackground");
		_background = GetNode<NinePatchRect>("Background");
		_question = GetNode<Label>("Question");
		_confirmButton = GetNode<Button>("ConfirmButton");
		_keepPlayingButton = GetNode<Button>("KeepPlayingButton");
		_localPlayer = this.GetGameContext().Game.LocalPlayer!;

		_resignButton.Pressed += OnResignButtonPressed;
		_confirmButton.Pressed += OnConfirmButtonPressed;
		_keepPlayingButton.Pressed += OnKeepPlayingButtonPressed;
		Ask(false);
	}

	public override void _ExitTree()
	{
		_resignButton.Pressed -= OnResignButtonPressed;
		_confirmButton.Pressed -= OnConfirmButtonPressed;
		_keepPlayingButton.Pressed -= OnKeepPlayingButtonPressed;

		base._ExitTree();
	}

	private void OnResignButtonPressed()
	{
		var canResign = _localPlayer.CanResign();
		if (canResign.IsValid)
			Ask(true);
		else
			ClientState.Instance.RaiseValidationError(canResign.Message);
	}

	private void OnConfirmButtonPressed()
	{
		Ask(false);
		Resigned();
	}

	private void OnKeepPlayingButtonPressed() => Ask(false);

	private void Ask(bool to)
	{
		_resignButton.Visible = to is false;
		_resignButtonBackground.Visible = to is false;
		_background.Visible = to;
		_question.Visible = to;
		_confirmButton.Visible = to;
		_keepPlayingButton.Visible = to;
	}
}
