using System;
using System.Collections.Generic;
using System.Linq;
using Godot;

/// <summary>
/// The shields and health of an entity that can be hurt (<see cref="Core.Entity.Vitals"/>) above its sprite, shown while it
/// or another standing as one with it (see <see cref="Core.EntityBody"/>) is outlined (hovered or selected), so the health
/// of each reads at a glance.
/// </summary>
public partial class VitalsBars : Node2D
{
    /// <summary>The rows a member's vitals take (shields above health), with a row between members.</summary>
    private const int RowHeight = 3;

    private EntityNode? _entity;
    private ActorStats? _stats;
    private TextureProgressBar _health = null!;
    private TextureProgressBar _shields = null!;
    private Vector2 _startingHealthPosition;
    private Vector2 _startingShieldsPosition;
    private bool _outlined;

    public override void _Ready()
    {
        base._Ready();

        _health = GetNode<TextureProgressBar>("Health");
        _shields = GetNode<TextureProgressBar>("Shields");
        _startingHealthPosition = _health.Position;
        _startingShieldsPosition = _shields.Position;
        _health.Visible = false;
        _shields.Visible = false;
    }

    public override void _ExitTree()
    {
        if (_stats is not null)
            _stats.Updated -= OnStatUpdated;
        _stats = null;

        base._ExitTree();
    }

    /// <summary>Shows the stats of the entity from now on.</summary>
    public void Initialize(EntityNode entity, ActorStats stats)
    {
        _entity = entity;
        _stats = stats;
        _stats.Updated += OnStatUpdated;
        UpdateValues();
    }

    public void SetOutlined(bool to)
    {
        if (_entity is null)
            return;

        _outlined = to;
        foreach (var other in OthersInBody())
            other.UpdateShown();
        UpdateShown();
    }

    /// <summary>The entity's sprite moved where it stands: the vitals of its body follow.</summary>
    public void OnSpriteMoved()
    {
        UpdatePosition();
        if (IsShown is false)
            return;
        foreach (var other in OthersInBody().Where(other => other.IsShown))
            other.UpdatePosition();
    }

    /// <summary>
    /// They sit above the top centre of the entity's sprite. Standing as one with others, their sprites overlap, so the
    /// vitals of the members with any are stacked from the topmost of their tops up, a row each in the body's order, so
    /// the vitals of one never cover those of another (placed again when shown).
    /// </summary>
    public void UpdatePosition()
    {
        if (_entity is null)
            return;

        var offset = _entity.GetTopCenterOffset();
        var withVitals = IsShown ? BodyWithVitals() : [];
        if (withVitals.Count > 1)
        {
            var topmost = withVitals.Min(member => _entity.ToLocal(member.ToGlobal(member.GetTopCenterOffset())).Y);
            offset.Y = topmost - withVitals.IndexOf(_entity) * RowHeight;
        }

        _health.Position = new Vector2(_startingHealthPosition.X, -2) + offset;
        _shields.Position = new Vector2(_startingShieldsPosition.X, -3) + offset;
    }

    private bool HasAny => _stats is { HasHealth: true } or { HasShields: true };

    private bool IsShown => _health.Visible || _shields.Visible;

    private void UpdateShown()
    {
        var shown = _outlined || OthersInBody().Any(other => other._outlined);
        _health.Visible = shown && _stats?.HasHealth is true;
        _shields.Visible = shown && _stats?.HasShields is true;
        if (shown)
            UpdatePosition();
    }

    private void OnStatUpdated(Core.Stat stat) => UpdateValues();

    private void UpdateValues()
    {
        _health.MaxValue = _stats?.Health?.MaxAmount ?? 0;
        _health.Value = _stats?.Health?.CurrentAmount ?? 0;
        _shields.MaxValue = _stats?.Shields?.MaxAmount ?? 0;
        _shields.Value = _stats?.Shields?.CurrentAmount ?? 0;
    }

    private IEnumerable<VitalsBars> OthersInBody() => _entity is null || _entity.Lifecycle.IsBeingDestroyed
        ? []
        : _entity.Context.Game.Movement.BodyOf(_entity.Entity).OthersThan(_entity.Entity)
            .Where(other => other.Lifecycle.IsBeingDestroyed is false)
            .Select(other => other.ToNode())
            .Where(IsInstanceValid)
            .Select(other => other.VitalsBars);

    /// <summary>The members of its body with vitals to show (itself included), in the body's order.</summary>
    private List<EntityNode> BodyWithVitals()
    {
        if (_entity!.Lifecycle.IsBeingDestroyed)
            return [_entity];

        return _entity.Context.Game.Movement.BodyOf(_entity.Entity).Members
            .Where(member => member.Equals(_entity.Entity) || member.Lifecycle.IsBeingDestroyed is false)
            .Select(member => member.ToNode())
            .Where(member => IsInstanceValid(member) && member.VitalsBars.HasAny)
            .ToList();
    }
}
