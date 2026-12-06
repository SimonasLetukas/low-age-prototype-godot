using System;
using System.Collections.Generic;

/// <summary>
/// Lookup of the game's entities. Implemented by <see cref="Entities"/> (client only).
/// </summary>
public interface IEntityQueries
{
    EntityNode? GetEntityById(Guid instanceId);
    IEnumerable<EntityNode> GetEntities();
}
