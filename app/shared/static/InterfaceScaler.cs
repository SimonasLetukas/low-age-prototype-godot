using System;
using Godot;

/// <summary>
/// Draws the whole interface (menus, panels, texts, tooltips) as large as the player chose
/// (<see cref="Config.InterfaceScale"/>): the window grows to make room for it when it can, otherwise the interface is
/// as large as the window has room for. It scales the window's content, so the map is kept at its size by the
/// <see cref="Camera"/>.
/// </summary>
public partial class InterfaceScaler : Node
{
    public static InterfaceScaler Instance = null!;

    /// <summary>The scale the interface is drawn at changed (see <see cref="Scale"/>).</summary>
    public event Action ScaleChanged = delegate { };

    /// <summary>What the interface is drawn at: the scale chosen, or less where the window has no room for it.</summary>
    public float Scale => GetWindow().ContentScaleFactor;

    /// <summary>The least the interface needs, unscaled, for its panels to fit next to each other.</summary>
    private static readonly Vector2I MinimumSize = new(1280, 600);

    /// <summary>What a window grown for the interface shows of it, unscaled.</summary>
    private static readonly Vector2I ComfortableSize = new(1280, 720);

    /// <summary>The interface's art is drawn four times its size, so in these steps its pixels stay whole.</summary>
    private const float Step = 0.25f;

    public override void _Ready()
    {
        base._Ready();

        // ReSharper disable once NullCoalescingConditionIsAlwaysNotNullAccordingToAPIContract
        Instance ??= this;
        if (LaunchMode.IsServer)
            return;

        GetWindow().SizeChanged += OnWindowSizeChanged;
        Update();
    }

    public override void _ExitTree()
    {
        if (LaunchMode.IsServer is false)
            GetWindow().SizeChanged -= OnWindowSizeChanged;

        base._ExitTree();
    }

    /// <summary>The setting changed: the window makes room for it.</summary>
    public void Update()
    {
        MakeRoom();
        OnWindowSizeChanged();
    }

    private void OnWindowSizeChanged()
    {
        var window = GetWindow();
        var scale = ScaleFor(window.Size, Config.Instance.InterfaceScale);
        if (Mathf.IsEqualApprox(window.ContentScaleFactor, scale))
            return;

        window.ContentScaleFactor = scale;
        Log.Info(nameof(InterfaceScaler), nameof(OnWindowSizeChanged),
            $"Interface drawn at {scale}x of {Config.Instance.InterfaceScale}x in a window of {window.Size}");
        ScaleChanged();
    }

    /// <summary>
    /// Grows a window that is the game's own to resize (not maximized, full screen or inside the editor) around its
    /// centre, as far as its screen allows.
    /// </summary>
    private void MakeRoom()
    {
        var window = GetWindow();
        if (window.Mode is not Window.ModeEnum.Windowed || Engine.IsEmbeddedInEditor())
            return;

        var screen = DisplayServer.ScreenGetUsableRect(window.CurrentScreen);
        var frame = window.GetSizeWithDecorations() - window.Size;
        var size = SizeFor(window.Size, screen.Size - frame, Config.Instance.InterfaceScale);
        if (size == window.Size)
            return;

        var position = window.Position + (window.Size - size) / 2;
        window.Size = size;
        window.Position = position.Clamp(screen.Position + new Vector2I(0, frame.Y), screen.End - size);
    }

    /// <summary>
    /// The window's size with room for the chosen scale, as far as the screen has it; never smaller than it is.
    /// </summary>
    public static Vector2I SizeFor(Vector2I windowSize, Vector2I screenSize, int chosen) => chosen <= 1
        ? windowSize
        : windowSize.Max((ComfortableSize * chosen).Min(screenSize));

    /// <summary>The scale chosen, or the largest below it the window has room for.</summary>
    public static float ScaleFor(Vector2I windowSize, int chosen)
    {
        var room = Math.Min((float)windowSize.X / MinimumSize.X, (float)windowSize.Y / MinimumSize.Y);
        return Math.Clamp(MathF.Floor(room / Step) * Step, 1, Math.Max(chosen, 1));
    }
}
