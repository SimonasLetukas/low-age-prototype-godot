using Godot;
using System.Linq;

public partial class AvailableActionsDisplay : VFlowContainer
{
	public enum AvailableActionType
	{
		Movement,
		MeleeAttack,
		RangedAttack,
		Ability
	}
	
	[Export] public Godot.Collections.Dictionary<AvailableActionType, Texture2D> Icons { get; set; } 
	
	public override void _Ready()
	{
		Reset();
	}

	public void Populate(ActionEconomy actionEconomy)
	{
		for (var i = 0; i < actionEconomy.MeleeAttackActions; i++)
		{
			var item = CachedResources.Instantiate<AvailableActionItem>(AvailableActionItem.ScenePath);
			if (Icons.TryGetValue(AvailableActionType.MeleeAttack, out var icon) is false)
			{
				icon = Icons.Values.First();
			}
			item.Set(icon, ActionHints.Attack(actionEconomy, AttackType.Melee));
			AddChild(item);
		}
		
		for (var i = 0; i < actionEconomy.RangedAttackActions; i++)
		{
			var item = CachedResources.Instantiate<AvailableActionItem>(AvailableActionItem.ScenePath);
			if (Icons.TryGetValue(AvailableActionType.RangedAttack, out var icon) is false)
			{
				icon = Icons.Values.First();
			}
			item.Set(icon, ActionHints.Attack(actionEconomy, AttackType.Ranged));
			AddChild(item);
		}
		
		for (var i = 0; i < actionEconomy.AbilityActions; i++)
		{
			var item = CachedResources.Instantiate<AvailableActionItem>(AvailableActionItem.ScenePath);
			if (Icons.TryGetValue(AvailableActionType.Ability, out var icon) is false)
			{
				icon = Icons.Values.First();
			}
			item.Set(icon, ActionHints.Ability(actionEconomy));
			AddChild(item);
		}

		if (actionEconomy.CanMove)
		{
			var item = CachedResources.Instantiate<AvailableActionItem>(AvailableActionItem.ScenePath);
			if (Icons.TryGetValue(AvailableActionType.Movement, out var icon) is false)
			{
				icon = Icons.Values.First();
			}
			item.Set(icon, ActionHints.Movement(actionEconomy));
			AddChild(item);
		}
	}
	
	public void Reset()
	{
		foreach (var child in GetChildren())
		{
			child.QueueFree();
		}
	}
}
