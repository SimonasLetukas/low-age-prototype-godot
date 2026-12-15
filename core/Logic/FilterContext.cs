namespace LowAgeCore;

public class FilterContext
{
    public required Entity? Initiator { get; init; }
    public required Player InitiatorPlayer { get; init; }
    public required IEffectHistory Chain { get; init; }
}
