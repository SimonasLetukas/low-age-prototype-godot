using Godot;

/// <summary>
/// The view of a core <see cref="Core.Counter"/>: its box shows how much it counted, even nothing, and its description
/// says out of how much.
/// </summary>
public partial class CounterNode : BehaviourNode
{
    private const string ScenePath = @"res://app/shared/game/behaviours/CounterNode.tscn";

    public static CounterNode InstantiateAsChild(Core.Counter behaviour, Node parentNode, EntityNode parentEntity)
        => InstantiateAsChild<CounterNode>(ScenePath, behaviour, parentNode, parentEntity);

    private Core.Counter CoreCounter => (Core.Counter)Behaviour;

    public override int? Counter => CoreCounter.Amount;

    public override void OnStarted()
    {
        base.OnStarted();
        UpdateDescription();
    }

    protected override void OnCountChanged() => UpdateDescription();

    private void UpdateDescription() => Description = CoreCounter.Blueprint.Description +
        $"\n\n{CoreCounter.Amount} of {CoreCounter.Blueprint.MaxAmount}.";
}
