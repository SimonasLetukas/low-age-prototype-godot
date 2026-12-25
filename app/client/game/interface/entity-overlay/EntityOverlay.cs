using System;
using System.Collections.Generic;
using System.Linq;
using Godot;
using LowAgeCommon;

public partial class EntityOverlay : Control
{
	private Guid _targetInstanceId = Guid.Empty;  
	private Guid _sourceInstanceId = Guid.Empty;
	
	private Text _damageCalculationDisplay = null!;

	public override void _Ready()
	{
		base._Ready();
		
		_damageCalculationDisplay = GetNode<Text>("DamageCalculationDisplay");
		_damageCalculationDisplay.SetFontSize(16);
		_damageCalculationDisplay.Visible = false;

		ClientState.Instance.EntityTargeted += OnEntityTargeted;
		ClientState.Instance.NewTileFocused += OnNewTileFocused;
		ClientState.Instance.AbilityDamagePreviewed += OnAbilityDamagePreviewed;
	}

	public override void _ExitTree()
	{
		ClientState.Instance.EntityTargeted -= OnEntityTargeted;
		ClientState.Instance.NewTileFocused -= OnNewTileFocused;
		ClientState.Instance.AbilityDamagePreviewed -= OnAbilityDamagePreviewed;
		
		base._ExitTree();
	}

	private void SetDamage(int amount, bool isLethal) => SetDamage(_damageCalculationDisplay, amount, isLethal);

	private static void SetDamage(Text display, int amount, bool isLethal)
	{
		display.Text = $"[center]-{amount}";
		display.Modulate = isLethal ? Colors.Red : Colors.White;
	}

	private void SetPosition(EntityNode target) => GlobalPosition = AboveOf(target);

	private Vector2 AboveOf(EntityNode target)
	{
		var targetPosition = target.GlobalPosition + target.GetTopCenterOffset();
		return GetCanvasTransform().AffineInverse() * target.GetCanvasTransform() * targetPosition;
	}

	/// <summary>The labels of the damage the ability being aimed would do, one above each actor it would damage.</summary>
	private readonly List<Control> _abilityDamage = [];

	/// <summary>The labels of an attack's damage on the actors sharing its target's damage, one above each.</summary>
	private readonly List<Control> _sharedDamage = [];

	private void OnAbilityDamagePreviewed(IReadOnlyList<(EntityNode Entity, int Damage, bool IsLethal)> previews)
		=> ShowLabels(_abilityDamage, previews);

	/// <summary>How far a label is put above another it would cover (actors standing on one another's tiles).</summary>
	private const float LabelSpacing = 8f;

	/// <param name="taken">Where labels are shown already: a label that would cover one goes above it.</param>
	private void ShowLabels(List<Control> labels, IEnumerable<(EntityNode Entity, int Damage, bool IsLethal)> previews,
		IEnumerable<Vector2>? taken = null)
	{
		foreach (var label in labels)
			label.QueueFree();
		labels.Clear();

		var placed = taken?.ToList() ?? [];
		foreach (var (entity, damage, isLethal) in previews)
		{
			var holder = new Control { TopLevel = true, MouseFilter = MouseFilterEnum.Ignore };
			AddChild(holder);
			var display = (Text)_damageCalculationDisplay.Duplicate();
			holder.AddChild(display);
			SetDamage(display, damage, isLethal);
			display.Visible = true;
			var position = AboveOf(entity);
			while (placed.Any(other => Mathf.Abs(other.X - position.X) < LabelSpacing * 2
			                           && Mathf.Abs(other.Y - position.Y) < LabelSpacing))
				position.Y -= LabelSpacing;
			placed.Add(position);
			holder.GlobalPosition = position;
			labels.Add(holder);
		}
	}

	private void OnEntityTargeted(EntityNode target, EntityNode source, AttackType attackType)
	{
		if (target.InstanceId.Equals(_targetInstanceId) && source.InstanceId.Equals(_sourceInstanceId))
			return;

		var canBeTargeted = target.CanBeTargetedBy(source);
		if (canBeTargeted.IsValid is false)
			return;
		
		_targetInstanceId = target.InstanceId;
		_sourceInstanceId = source.InstanceId;

		var previews = target.PreviewAttack(source, attackType);
		if (previews.Count == 0)
			return;

		var (hit, damage, isLethal) = previews[0];
		SetDamage(damage, isLethal);
		SetPosition(hit);
		_damageCalculationDisplay.Visible = true;
		ShowLabels(_sharedDamage, previews.Skip(1).Where(preview => preview.Entity.IsRevealed()), [GlobalPosition]);
	}
	
	private void OnNewTileFocused(Vector2Int mapPosition, Terrain terrain, IList<EntityNode>? entities)
	{
		if (entities is not null && entities.Any(x => x.InstanceId.Equals(_targetInstanceId))) 
			return;
		
		_damageCalculationDisplay.Visible = false;
		ShowLabels(_sharedDamage, []);
		_targetInstanceId = Guid.Empty;
		_sourceInstanceId = Guid.Empty;
	}
}
