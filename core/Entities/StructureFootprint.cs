using System.Collections.Generic;
using System.Linq;
using LowAgeCommon;

namespace LowAgeCore.Entities;

/// <summary>
/// Tiles a structure covers relative to its primary position: size, center point and walkable areas, all of which
/// change when the structure is rotated.
/// </summary>
public class StructureFootprint
{
    public Vector2Int Size { get; private set; }
    public Vector2Int CenterPoint { get; private set; }
    public IList<Area> WalkableAreas { get; private set; }

    public IEnumerable<Vector2Int> WalkablePositions => WalkableAreas
        .Select(walkableArea => walkableArea.ToList())
        .SelectMany(walkablePositions => walkablePositions)
        .ToHashSet();

    /// <summary>
    /// Bounding area of the non-walkable part of the structure.
    /// </summary>
    public Area RelativeSize => Size.Except(WalkablePositions);

    public StructureFootprint(Vector2Int size, Vector2Int centerPoint, IEnumerable<Area> walkableAreas)
    {
        Size = size;
        CenterPoint = centerPoint;
        WalkableAreas = walkableAreas.Select(area => area.TrimTo(size)).ToList();
    }

    public IEnumerable<Area> WalkableAreasAt(Vector2Int primaryPosition) => WalkableAreas
        .Select(x => new Area(x.Start + primaryPosition, x.Size))
        .ToList();

    public IEnumerable<Vector2Int> WalkablePositionsAt(Vector2Int primaryPosition) => WalkableAreasAt(primaryPosition)
        .Select(walkableArea => walkableArea.ToList())
        .SelectMany(walkablePositions => walkablePositions)
        .ToHashSet();

    public void RotateClockwise()
    {
        var centerPointAssigned = false;

        for (var x = 0; x < Size.X; x++)
        {
            if (centerPointAssigned)
                break;

            for (var y = 0; y < Size.Y; y++)
            {
                if (centerPointAssigned)
                    break;

                var currentPoint = new Vector2Int(x, y);
                var newX = Size.Y - 1 - y;
                var newY = x;

                if (CenterPoint.Equals(currentPoint) is false)
                    continue;

                CenterPoint = new Vector2Int(newX, newY);
                centerPointAssigned = true;
            }
        }

        WalkableAreas = WalkableAreas.RotateClockwiseInside(Size);
        Size = new Vector2Int(Size.Y, Size.X);
    }
}
