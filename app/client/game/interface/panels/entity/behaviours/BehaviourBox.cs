using Godot;
using LowAgeCommon.Extensions;

public partial class BehaviourBox : NinePatchRect
{
    private const string ScenePath = "res://app/client/game/interface/panels/entity/behaviours/BehaviourBox.tscn";
    private static BehaviourBox Instance() => CachedResources.Instantiate<BehaviourBox>(ScenePath);
    public static BehaviourBox InstantiateAsChild(BehaviourNode behaviour, Node parentNode)
    {
        var behaviourBox = Instance();
        parentNode.AddChild(behaviourBox);
        behaviourBox.Initialize(behaviour);
        return behaviourBox;
    }
    
    private TextureRect _texture = null!;
    private Text _counter = null!;
    private BehaviourNode? _behaviour;

    public override void _Ready()
    {
        base._Ready();
        _texture = GetNode<TextureRect>($"{nameof(TextureRect)}");
        _counter = GetNode<Text>($"Counter");
    }

    public override void _ExitTree()
    {
        if (_behaviour is not null)
            _behaviour.Changed -= OnBehaviourChanged;

        base._ExitTree();
    }

    public void Initialize(BehaviourNode behaviour)
    {
        _behaviour = behaviour;
        _behaviour.Changed += OnBehaviourChanged;
        if (behaviour.SpriteLocation != null)
            _texture.Texture = CachedResources.Load<Texture2D>(behaviour.SpriteLocation);

        ShowCount(behaviour);
        
        if (behaviour.Alignment.Equals(Alignment.Negative))
            _texture.Modulate = Colors.Red; // TODO take colors from palette
        if (behaviour.Alignment.Equals(Alignment.Positive))
            _texture.Modulate = Colors.Green;
    }

    private void OnBehaviourChanged()
    {
        if (_behaviour is not null && IsInstanceValid(_behaviour))
            ShowCount(_behaviour);
    }

    /// <summary>Its counter and its tooltip: the description, then its stacks or when it ends.</summary>
    private void ShowCount(BehaviourNode behaviour)
    {
        var text = behaviour.Description;
        // TODO tooltip should probably also include the name of the behaviour (and remove the behaviour type from the name)

        _counter.Visible = behaviour.Counter is not null;
        _counter.Text = behaviour.Counter?.ToString() ?? string.Empty;
        if (behaviour.Stack.Count > 1)
        {
            var stacksEndText = behaviour.CanResetDuration ? "All stacks end at" : "Earliest stack ends at";
            text += $"\n\nThis is currently stacked {behaviour.Stack.Count} times.\n\n" +
                    $"{stacksEndText} {behaviour.CurrentDuration.GetText(cooldownPhrasing: false)}.";
        }
        else
            text += $"\n\nEnds at {behaviour.CurrentDuration.GetText(cooldownPhrasing: false)}.";

        TooltipText = text.WrapToLines(Constants.MaxTooltipCharCount);
    }
}
