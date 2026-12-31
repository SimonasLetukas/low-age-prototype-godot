using System;
using Godot;

/// <summary>
/// Draws the whole interface (menus, panels, texts, tooltips) as large as the player chose
/// (<see cref="Config.InterfaceScale"/>), as far as the window has room for it. It scales the window's content, so the
/// map is kept at its size by the <see cref="Camera"/>.
/// </summary>
public partial class InterfaceScaler : Node
{
    public static InterfaceScaler Instance = null!;

    /// <summary>The least the interface needs, unscaled, for its panels to fit next to each other.</summary>
    private static readonly Vector2I MinimumSize = new(1280, 600);

    public override void _Ready()
    {
        base._Ready();

        // ReSharper disable once NullCoalescingConditionIsAlwaysNotNullAccordingToAPIContract
        Instance ??= this;
        if (LaunchMode.IsServer)
            return;

        GetWindow().SizeChanged += Update;
        Update();
    }

    public override void _ExitTree()
    {
        if (LaunchMode.IsServer is false)
            GetWindow().SizeChanged -= Update;

        base._ExitTree();
    }

    /// <summary>The window or the setting changed.</summary>
    public void Update()
    {
        var window = GetWindow();
        var scale = ScaleFor(window.Size, Config.Instance.InterfaceScale);
        if (Mathf.IsEqualApprox(window.ContentScaleFactor, scale) is false)
            window.ContentScaleFactor = scale;
    }

    /// <summary>
    /// The scale chosen, or the largest whole one below it the window has room for (a fraction would blur the pixels).
    /// </summary>
    public static int ScaleFor(Vector2I windowSize, int chosen)
        => Math.Clamp(Math.Min(windowSize.X / MinimumSize.X, windowSize.Y / MinimumSize.Y), 1, Math.Max(chosen, 1));
}
