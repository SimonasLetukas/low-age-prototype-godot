namespace LowAgeVisualData;

/// <summary>
/// The neighbours an isometric tile's picture connects to: through its sides or through its corners.
/// </summary>
[Flags]
public enum TileConnections
{
    None = 0,

    TopLeft = 1,
    TopRight = 2,
    BottomLeft = 4,
    BottomRight = 8,
    Sides = TopLeft | TopRight | BottomLeft | BottomRight,

    Top = 16,
    Right = 32,
    Bottom = 64,
    Left = 128,
    Corners = Top | Right | Bottom | Left
}
