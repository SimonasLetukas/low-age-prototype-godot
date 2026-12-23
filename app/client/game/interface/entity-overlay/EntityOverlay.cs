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

	private void OnAbilityDamagePreviewed(IReadOnlyList<(EntityNode Entity, int Damage, bool IsLethal)> previews)
	{
		foreach (var label in _abilityDamage)
			label.QueueFree();
		_abilityDamage.Clear();

		foreach (var (entity, damage, isLethal) in previews)
		{
			var holder = new Control { TopLevel = true, MouseFilter = MouseFilterEnum.Ignore };
			AddChild(holder);
			var display = (Text)_damageCalculationDisplay.Duplicate();
			holder.AddChild(display);
			SetDamage(display, damage, isLethal);
			display.Visible = true;
			holder.GlobalPosition = AboveOf(entity);
			_abilityDamage.Add(holder);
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

		var (damage, isLethal) = target.ReceiveAttack(source, attackType, true);
		SetDamage(damage, isLethal);
		SetPosition(target);
		_damageCalculationDisplay.Visible = true;
	}
	
	private void OnNewTileFocused(Vector2Int mapPosition, Terrain terrain, IList<EntityNode>? entities)
	{
		if (entities is not null && entities.Any(x => x.InstanceId.Equals(_targetInstanceId))) 
			return;
		
		_damageCalculationDisplay.Visible = false;
		_targetInstanceId = Guid.Empty;
		_sourceInstanceId = Guid.Empty;
	}
}
