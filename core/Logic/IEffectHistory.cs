using System.Collections.Generic;

namespace LowAgeCore;

/// <summary>
/// What conditions and filters need to know about the effect chain they are evaluated in.
/// </summary>
public interface IEffectHistory
{
    /// <summary>Player that started the latest effect of the chain.</summary>
    Player LastInitiatorPlayer { get; }

    /// <summary>Targets found by the latest effect of the chain.</summary>
    IList<ITarget> LastFoundTargets { get; }

    /// <summary>Entity that started the effect before the latest one, if any.</summary>
    Entity? SourceEntityOrNull { get; }

    /// <summary>Entity that started the chain, if any.</summary>
    Entity? OriginEntityOrNull { get; }
}
