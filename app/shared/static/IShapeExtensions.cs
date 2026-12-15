using System;
using System.Collections.Generic;
using System.Linq;
using LowAgeCommon;

/// <summary>
/// Shape positions around entity nodes; the calculation is the core <see cref="ShapeExtensions"/>.
/// </summary>
public static class IShapeExtensions
{
    public static IEnumerable<Vector2Int> ToPositions(this IShape shape, EntityNode entity, Vector2Int mapSize)
    {
        return shape.ToPositions(
            entity.EntityPrimaryPosition, 
            mapSize, 
            entity);
    }
    
    public static IEnumerable<Vector2Int> ToPositions(this IShape shape, Vector2Int centerPoint, 
        Vector2Int mapSize, EntityNode entity)
    {
        return shape.ToPositions(
            centerPoint, 
            mapSize, 
            entity.EntitySize,
            entity is ActorNode actor 
                ? actor.ActorRotation 
                : IsometricRotation.BottomRight);
    }
    
    public static IEnumerable<Vector2Int> ToPositions(this IShape shape, ActorNode actor, 
        Vector2Int mapSize)
    {
        return shape.ToPositions(
            actor.EntityPrimaryPosition, 
            mapSize, 
            actor.EntitySize,
            actor.ActorRotation);
    }
}
