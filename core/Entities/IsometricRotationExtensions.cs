using System;

namespace LowAgeCore.Entities;

public static class IsometricRotationExtensions
{
    public static IsometricRotation RotatedClockwise(this IsometricRotation rotation) => rotation switch
    {
        IsometricRotation.BottomRight => IsometricRotation.BottomLeft,
        IsometricRotation.BottomLeft => IsometricRotation.TopLeft,
        IsometricRotation.TopLeft => IsometricRotation.TopRight,
        IsometricRotation.TopRight => IsometricRotation.BottomRight,
        _ => throw new ArgumentOutOfRangeException(nameof(rotation), rotation, null)
    };
}
