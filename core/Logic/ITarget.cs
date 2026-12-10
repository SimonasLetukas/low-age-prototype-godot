using System.Collections.Generic;

namespace LowAgeCore;

/// <summary>
/// Something effects, filters and conditions can target: an <see cref="Entity"/> or a <see cref="Tile"/>.
/// </summary>
public interface ITarget
{
    /// <summary>
    /// Abilities currently targeting it (e.g. a planned attack), used by targeted-ability conditions.
    /// </summary>
    ISet<Ability> TargetedBy { get; }
}
