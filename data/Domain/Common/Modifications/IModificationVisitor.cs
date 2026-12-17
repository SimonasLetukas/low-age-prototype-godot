namespace LowAgeData;

public interface IModificationVisitor
{
    void Visit(AttackModification modification);
    void Visit(ClimbingModification modification);
    void Visit(DurationModification modification);
    void Visit(ResourceModification modification);
    void Visit(SizeModification modification);
    void Visit(StatCopyModification modification);
    void Visit(StatModification modification);
}