using System;
using System.Collections.Generic;
using System.Linq;
using LowAgeCommon;

namespace LowAgeCore;

/// <summary>
/// Map positions covered by a shape (circle, custom areas, line, sides, whole map) around a point of a given size and
/// rotation, clipped to the map.
/// </summary>
public static class ShapeExtensions
{
    public static IEnumerable<Vector2Int> ToPositions(this IShape shape, Entity entity, Vector2Int mapSize)
        => shape.ToPositions(entity.PrimaryPosition, mapSize, entity.Size,
            entity is Actor actor ? actor.Rotation : IsometricRotation.BottomRight);

    public static IEnumerable<Vector2Int> ToPositions(this IShape shape, Vector2Int centerPoint, 
        Vector2Int mapSize, Vector2Int? pointSize = null, IsometricRotation? pointRotation = null)
    {
        List<Vector2Int> positions;
        switch (shape)
        {
            case Circle circle:
                positions = GetPositionsForCircle(circle, centerPoint, pointSize);
                break;
            case Custom custom:
                positions = GetPositionsForCustom(custom, centerPoint, pointSize, pointRotation);
                break;
            case Line line:
                positions = GetPositionsForLine(line, centerPoint, pointSize, pointRotation);
                break;
            case SideLines sides:
                positions = GetPositionsForSides(sides, centerPoint, pointSize);
                break;
            case Data.Map _:
                return GetPositionsForMap(mapSize);
            default:
                throw new ArgumentOutOfRangeException(nameof(shape), shape, 
                    $"The type '{shape.GetType().Name}' of provided shape is not supported.");
        }

        positions.RemoveAll(p => p.X < 0 || p.Y < 0 || p.X >= mapSize.X || p.Y >= mapSize.Y);
        return positions;
    }

    /// <summary>
    /// The positions of a line laid from an entity towards a point: along the entity's side the point lies beyond (the
    /// side it is farther beyond; equally far beyond two, the side along X), as wide as that side, as
    /// <see cref="Line.Length"/> and <see cref="Line.IgnoreLength"/> say; clipped to the map. None when the point is
    /// within the entity.
    /// </summary>
    public static IEnumerable<Vector2Int> ToPositionsTowards(this Line line, Vector2Int entityPosition,
        Vector2Int entitySize, Vector2Int point, Vector2Int mapSize)
    {
        if (SideTowards(entityPosition, entitySize, point) is not { } rotation)
            return [];

        var positions = GetPositionsForLine(line, entityPosition, entitySize, rotation);
        positions.RemoveAll(p => p.X < 0 || p.Y < 0 || p.X >= mapSize.X || p.Y >= mapSize.Y);
        return positions;
    }

    /// <summary>
    /// The side of an entity (as the rotation facing it) a point lies beyond: the one it is farther beyond, the side
    /// along X when equally far; none when the point is within the entity.
    /// </summary>
    public static IsometricRotation? SideTowards(Vector2Int entityPosition, Vector2Int entitySize, Vector2Int point)
    {
        var beyondX = Beyond(point.X, entityPosition.X, entitySize.X);
        var beyondY = Beyond(point.Y, entityPosition.Y, entitySize.Y);
        if (beyondX == 0 && beyondY == 0)
            return null;

        return Math.Abs(beyondX) >= Math.Abs(beyondY)
            ? beyondX > 0 ? IsometricRotation.BottomRight : IsometricRotation.TopLeft
            : beyondY > 0 ? IsometricRotation.BottomLeft : IsometricRotation.TopRight;

        static int Beyond(int coordinate, int start, int length) => coordinate >= start + length
            ? coordinate - (start + length - 1)
            : coordinate < start ? coordinate - start : 0;
    }

    private static List<Vector2Int> GetPositionsForCircle(Circle circle, Vector2Int centerPoint, 
        Vector2Int? actorSize = null)
    {
        var includedPositions = new HashSet<Vector2Int>();
        var excludedPositions = new HashSet<Vector2Int>();
        var size = actorSize ?? new Vector2Int(1, 1);
        var includedRadiusSquared = circle.Radius * circle.Radius;
        var excludedRadiusSquared = circle.IgnoreRadius * circle.IgnoreRadius;
        
        for (var sizeOffsetX = 0; sizeOffsetX < size.X; sizeOffsetX++)
        {
            for (var sizeOffsetY = 0; sizeOffsetY < size.Y; sizeOffsetY++)
            {
                var centerX = centerPoint.X + sizeOffsetX;
                var centerY = centerPoint.Y + sizeOffsetY;
                includedPositions = DrawCircle(circle.Radius, centerX, centerY, 
                    includedRadiusSquared, includedPositions);
                includedPositions.Add(new Vector2Int(centerX, centerY));
                
                if (circle.IgnoreRadius < 0)
                    continue;

                excludedPositions = DrawCircle(circle.IgnoreRadius, centerX, centerY,
                    excludedRadiusSquared, excludedPositions);
                excludedPositions.Add(new Vector2Int(centerX, centerY));
            }
        }
        
        includedPositions.ExceptWith(excludedPositions);
        return includedPositions.ToList();
    }

    private static HashSet<Vector2Int> DrawCircle(int radius, int centerX, int centerY, int? radiusSquared = null, 
        HashSet<Vector2Int>? existingPositions = null)
    {
        radiusSquared ??= radius * radius;
        var positions = existingPositions ?? [];
        
        for (var x = -radius; x < radius + 1; x++)
        {
            // Bubbly circle:
            var hh = (int)MathF.Sqrt(radiusSquared.Value - x * x + radius);
            // Sharp circle:
            //var hh = (int)MathF.Sqrt(radiusSquared.Value - x * x);
            var rx = centerX + x;
            var ph = centerY + hh;

            for (var y = centerY - hh; y < ph + 1; y++)
                positions.Add(new Vector2Int(rx, y));
        }

        return positions;
    }

    /// <summary>
    /// The custom areas around an entity: written as offsets from its first tile in its default rotation
    /// (<see cref="IsometricRotation.BottomRight"/>), they turn with it, a quarter turn clockwise for each step of its
    /// rotation, about its footprint as the footprint itself turns (a tile (x, y) of a W×H footprint goes to
    /// (H − 1 − y, x)), so they keep their place around it whatever its size and rotation.
    /// </summary>
    private static List<Vector2Int> GetPositionsForCustom(Custom custom, Vector2Int centerPoint,
        Vector2Int? actorSize = null, IsometricRotation? actorRotation = null)
    {
        var turns = TurnsClockwise(actorRotation ?? IsometricRotation.BottomRight);
        var size = actorSize ?? Vector2Int.One;
        var unrotatedSize = turns % 2 == 0 ? size : new Vector2Int(size.Y, size.X);

        var positions = new HashSet<Vector2Int>();
        foreach (var area in custom.Areas)
        {
            for (var x = area.Start.X; x < area.Size.X + area.Start.X; x++)
            {
                for (var y = area.Start.Y; y < area.Size.Y + area.Start.Y; y++)
                {
                    var offset = Turned(new Vector2Int(x, y), unrotatedSize, turns);
                    positions.Add(new Vector2Int(centerPoint.X + offset.X, centerPoint.Y + offset.Y));
                }
            }
        }
        
        return positions.ToList();
    }

    private static int TurnsClockwise(IsometricRotation rotation)
    {
        var turns = 0;
        for (var current = IsometricRotation.BottomRight; current != rotation; current = current.RotatedClockwise())
            turns++;

        return turns;
    }

    private static Vector2Int Turned(Vector2Int offset, Vector2Int size, int turns)
    {
        for (var turn = 0; turn < turns; turn++)
        {
            offset = new Vector2Int(size.Y - 1 - offset.Y, offset.X);
            size = new Vector2Int(size.Y, size.X);
        }

        return offset;
    }
    
    private static List<Vector2Int> GetPositionsForLine(Line line, Vector2Int centerPoint, 
        Vector2Int? actorSize = null, IsometricRotation? actorRotation = null)
    {
        var positions = new List<Vector2Int>();
        var size = actorSize ?? Vector2Int.One;
        actorRotation ??= IsometricRotation.BottomRight;
        var xAxis = actorRotation is IsometricRotation.BottomRight or IsometricRotation.TopLeft;
        var positiveGrowth = actorRotation is IsometricRotation.BottomRight or IsometricRotation.BottomLeft;
        var offset = positiveGrowth
            ? xAxis 
                ? size.X 
                : size.Y
            : 1;

        for (var length = offset; length < line.Length + offset; length++)
        {
            if (line.IgnoreLength >= 0 && length < line.IgnoreLength + offset)
                continue;

            for (var width = 0; width < (xAxis ? size.Y : size.X); width++)
            {
                var x = centerPoint.X + (xAxis 
                    ? length * (positiveGrowth ? 1 : -1)
                    : width);
                var y = centerPoint.Y + (xAxis 
                    ? width 
                    : length * (positiveGrowth ? 1 : -1));
                
                positions.Add(new Vector2Int(x, y));
            }
        }

        if (line is { IgnoreLength: -1, Length: > 0 })
        {
            for (var x = 0; x < size.X; x++)
            {
                for (var y = 0; y < size.Y; y++)
                {
                    positions.Add(new Vector2Int(centerPoint.X + x, centerPoint.Y + y));
                }
            }
        }
        
        return positions;
    }
    
    /// <summary>The four lines out of the sides (each laid as <see cref="GetPositionsForLine"/> in its direction).</summary>
    private static List<Vector2Int> GetPositionsForSides(SideLines sides, Vector2Int centerPoint, Vector2Int? size)
    {
        var line = new Line(sides.Length, sides.IgnoreLength);
        return Enum.GetValues<IsometricRotation>()
            .SelectMany(rotation => GetPositionsForLine(line, centerPoint, size, rotation))
            .Distinct()
            .ToList();
    }

    private static IEnumerable<Vector2Int> GetPositionsForMap(Vector2Int mapSize)
    {
        var positions = new List<Vector2Int>();
        for (var x = 0; x < mapSize.X; x++)
        {
            for (var y = 0; y < mapSize.Y; y++)
            {
                positions.Add(new Vector2Int(x, y));
            }
        }

        return positions;
    }
}
