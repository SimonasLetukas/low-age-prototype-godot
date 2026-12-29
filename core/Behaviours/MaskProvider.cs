namespace LowAgeCore;

/// <summary>
/// Provides a mask around its owner, for its owner's side (see <see cref="Data.MaskProvider"/>). Whether it does right now
/// (<see cref="Provides"/>) is decided for all of them together (<see cref="Masks"/>).
/// </summary>
public class MaskProvider : Behaviour, IClassFromBlueprint<Data.MaskProvider>
{
    public new Data.MaskProvider Blueprint { get; }

    /// <summary>
    /// Whether it provides its mask, as when the masks were last looked at: one creating it always does, one passing it on
    /// (<see cref="Data.MaskProvider.Relays"/>) only while the mask comes to it.
    /// </summary>
    public bool Provides { get; internal set; }

    public MaskProvider(Data.MaskProvider blueprint) : base(blueprint)
    {
        Blueprint = blueprint;
    }
}
