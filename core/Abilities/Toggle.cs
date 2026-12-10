namespace LowAgeCore;

/// <summary>
/// An ability toggled on and off (not implemented yet: its type is skipped when abilities are added).
/// </summary>
public class Toggle : ActiveAbility<ToggleRequest, ToggleFocus>, IClassFromBlueprint<Data.Toggle>
{
    public new Data.Toggle Blueprint { get; }

    public Toggle(Data.Toggle blueprint, IResourceService resources) : base(blueprint, resources)
    {
        Blueprint = blueprint;
    }

    /// <summary>Not implemented yet: does not listen to the game.</summary>
    public override void Attach()
    {
    }

    public override void Detach()
    {
    }

    public override ValidationResult ValidateActivation(ToggleRequest request) => throw new NotImplementedException();
    public override void CancelActivation(ToggleRequest request) => throw new NotImplementedException();
    public override ToggleRequest ToActivationRequest(ToggleFocus focus, bool forRequeue) 
        => throw new NotImplementedException();
    public override bool ExecutePostPaymentAndDetermineIfPaymentCompleted(ToggleFocus focus) 
        => throw new NotImplementedException();
    public override void ExecuteFocus(ToggleFocus focus) => throw new NotImplementedException();
    protected override IList<Payment> ReserveResources(ToggleRequest request) => throw new NotImplementedException();
    protected override ToggleFocus CreateFocus(ToggleRequest request, AbilityReservationResult reservation) 
        => throw new NotImplementedException();
}
