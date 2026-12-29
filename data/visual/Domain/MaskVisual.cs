namespace LowAgeVisualData;

/// <summary>
/// The visuals of a mask: how the tiles having it are drawn, while its player places or selects something that provides or
/// needs it.
/// </summary>
/// <param name="Id">The mask.</param>
/// <param name="Look">How its tiles are drawn: a white image, so that masks can share it.</param>
/// <param name="Tint">The colour its image is multiplied with, e.g. "#9fe8ff".</param>
public sealed record MaskVisual(MaskId Id, TileLook Look, string Tint);
