namespace LowAgeVisualData;

/// <summary>The visuals of a behaviour.</summary>
/// <param name="Id">The behaviour shown.</param>
/// <param name="Look">Its icon in the entity panel.</param>
/// <param name="HighGroundHeights">
/// For a behaviour providing high ground: how many pixels up its levels are drawn, with everything standing on them.
/// One height per area of <see cref="HighGround.HighGroundAreas"/> or <see cref="Ascendable.Path"/>, in their order.
/// </param>
/// <param name="Mark">What the behaviour shows on its entity while it lasts.</param>
/// <param name="Preview">
/// What the behaviour will do, shown on its entity while the entity is selected: areas drawn like an ability's preview
/// (<see cref="AbilityVisual.Preview"/>), the first layer's top-most tile on the entity's primary tile.
/// </param>
/// <param name="Link">The line drawn while it lasts between its entity and a tether's source, or for any other behaviour
/// the entity it belongs to (see <see cref="LowAgeVisualData.Link"/>).</param>
/// <param name="EntityLook">
/// The look its entity takes while the behaviour lasts, seen from its front side, in place of its own (drawn, hovered,
/// selected and sorted as the entity's own); its own comes back when the behaviour ends. With several such behaviours,
/// the latest one's shows.
/// </param>
/// <param name="EntityBackSide">
/// <see cref="EntityLook"/> rotated to its back side (as <see cref="EntityVisual.BackSide"/>), the front one when not
/// given.
/// </param>
/// <param name="Clinging">For a tether whose entities stand on the same tiles: where the one that came sits on the other.
/// </param>
/// <param name="EntityLooksByCount">
/// Looks its entity takes by the behaviour's count (its stacks, an ammunition's amount), each from its count up, in
/// place of <see cref="EntityLook"/>, which its entity takes below the lowest (its own look when none is given); the
/// look follows the count as it changes. Of several behaviours giving looks the latest one's shows, the one for its
/// count.
/// </param>
/// <param name="EntityLookWhileOpen">
/// For a closing path (<see cref="Ascendable.ClosingEnabled"/>): the look its entity takes while the path's lock is
/// open, in place of any other this behaviour gives (its entity's own look, or <see cref="EntityLook"/>, while locked);
/// the look follows the lock as it changes.
/// </param>
public sealed record BehaviourVisual(BehaviourId Id, Look Look, IList<int>? HighGroundHeights = null,
    Mark? Mark = null, IList<PreviewArea>? Preview = null, Link? Link = null, Look? EntityLook = null,
    Look? EntityBackSide = null, Clinging? Clinging = null, IList<CountedLook>? EntityLooksByCount = null,
    Look? EntityLookWhileOpen = null)
{
    /// <summary>Whether the behaviour gives its entity a look at some count or lock.</summary>
    public bool GivesEntityLook() => EntityLook is not null || EntityLooksByCount is { Count: > 0 }
                                     || EntityLookWhileOpen is not null;

    /// <summary>
    /// The look the behaviour gives its entity at the count (and, for a closing path, with its lock open or not), from
    /// its front and its back side: <see cref="EntityLookWhileOpen"/> while open, otherwise the one of
    /// <see cref="EntityLooksByCount"/> starting at the highest count up to it, otherwise <see cref="EntityLook"/>
    /// (none: the entity keeps its own).
    /// </summary>
    public (Look Front, Look Back)? EntityLookAt(int count, bool opened = false)
    {
        if (opened && EntityLookWhileOpen is not null)
            return (EntityLookWhileOpen, EntityLookWhileOpen);

        var counted = (EntityLooksByCount ?? [])
            .Where(look => look.FromCount <= count)
            .MaxBy(look => look.FromCount);
        if (counted is not null)
            return (counted.Look, counted.BackSide ?? counted.Look);
        return EntityLook is null ? null : (EntityLook, EntityBackSide ?? EntityLook);
    }
}
