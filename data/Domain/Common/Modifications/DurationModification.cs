namespace LowAgeData;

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