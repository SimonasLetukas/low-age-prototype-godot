namespace LowAgeData;

/// <summary>
/// Changes how long the named <see cref="Behaviour"/> of the modified <see cref="Entity"/> still lasts, in its own counts
/// (planning phases, action phases or actions, see <see cref="EndsAt"/>): <see cref="Change.AddCurrent"/>,
/// <see cref="Change.SubtractCurrent"/> or <see cref="Change.SetCurrent"/>, by a whole amount. With nothing left it ends at
/// once, as if its duration ran out (a <see cref="Wait"/> completes). Never restored when the modifying behaviour ends.
/// </summary>
public record DurationModification : Modification
{
    public DurationModification(
        Change change, 
        float amount,
        BehaviourId behaviourToModify) : base(change, amount)
    {
        BehaviourToModify = behaviourToModify;
    }
        
    public BehaviourId BehaviourToModify { get; }
    
    public override void Accept(IModificationVisitor visitor) => visitor.Visit(this);
}