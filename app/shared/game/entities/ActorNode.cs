using System;
using System.Collections.Generic;
using System.Linq;
using Godot;
using LowAgeCommon;
using LowAgeCommon.Extensions;
using MultipurposePathfinding;
using AttackStat = LowAgeCore.AttackStat;
using CombatStat = LowAgeCore.CombatStat;
using Stat = LowAgeCore.Stat;

/// <summary>
/// <see cref="StructureNode"/> or <see cref="UnitNode"/> with abilities and stats.
/// </summary>
public partial class ActorNode : EntityNode, INodeFromBlueprint<Data.Actor>, ITurnActor
{
    public bool HasHealth => StatBlock.HasHealth;
    public bool HasShields => StatBlock.HasShields;
    public CombatStat? Health => StatBlock.Health;
    public CombatStat? Shields => StatBlock.Shields;
    public bool HasMeleeArmour => StatBlock.HasMeleeArmour;
    public bool HasRangedArmour => StatBlock.HasRangedArmour;
    public CombatStat? MeleeArmour => StatBlock.MeleeArmour;
    public CombatStat? RangedArmour => StatBlock.RangedArmour;
    public bool HasInitiative => StatBlock.HasInitiative;
    public CombatStat? Initiative => StatBlock.Initiative;
    public bool HasVision => StatBlock.HasVision;
    public CombatStat? Vision => StatBlock.Vision;
    public bool HasMeleeAttack => StatBlock.HasMeleeAttack;
    public bool HasRangedAttack => StatBlock.HasRangedAttack;
    public AttackStat? MeleeAttack => StatBlock.MeleeAttack;
    public AttackStat? RangedAttack => StatBlock.RangedAttack;

    public bool CannotBeHealed => Actor.CannotBeHealed;
    public bool AbilitiesDisabled => Actor.AbilitiesDisabled;
    
    public Core.Actor Actor => (Core.Actor)Entity;
    public ActionEconomy ActionEconomy => Actor.ActionEconomy;
    public ActorStats StatBlock => Actor.Stats;
    public IList<AttackStat> Attacks => StatBlock.Attacks;
    public IList<CombatStat> Stats => StatBlock.Combat;
    public IList<ActorAttribute> Attributes => Actor.Attributes;
    public IsometricRotation ActorRotation => Actor.Rotation;
    public Abilities Abilities { get; protected set; } = null!;
    public IList<WorkingOnAbility> WorkingOn { get; } = new List<WorkingOnAbility>();

    private Data.Actor Blueprint { get; set; } = null!;
    private TextureProgressBar _health = null!;
    private TextureProgressBar _shields = null!;
    private Vector2 _startingHealthPosition;
    private Vector2 _startingShieldsPosition;

    public override void _Ready()
    {
        base._Ready();

        Abilities = GetNode<Abilities>(nameof(Abilities));
        _health = GetNode<TextureProgressBar>($"Vitals/Health");
        _shields = GetNode<TextureProgressBar>($"Vitals/Shields");

        _startingHealthPosition = _health.Position;
        _startingShieldsPosition = _shields.Position;

        _health.Visible = false;
        _shields.Visible = false;
    }

    public override void _ExitTree()
    {
        if (Entity is Core.Actor actor)
        {
            actor.Stats.Updated -= OnStatUpdated;
            actor.RawDamageDone -= OnRawDamageDone;
            actor.FinalDamageDone -= OnFinalDamageDone;
            actor.SimulateOnHitDamage = null;
        }
        
        base._ExitTree();
    }

    public void SetBlueprint(Data.Actor blueprint)
    {
        base.SetBlueprint(blueprint);
        Blueprint = blueprint;
        Abilities.PopulateFromBlueprint(Blueprint.Abilities);
        Behaviours.AddOnBuildBehaviours(Abilities.GetPassives());
        CreationProgress = Behaviours.GetBuildables().FirstOrDefault();
        ActionEconomy.Config.MaxAbilitiesInActionPhase = Abilities.GetForActionPhase().Any() ? 1 : 0;
        ActionEconomy.Config.MaxAbilitiesInPlanningPhase = Abilities.GetForPlanningPhase().Any() ? 1 : 0;
        
        StatBlock.Updated += OnStatUpdated;
        Actor.RawDamageDone += OnRawDamageDone;
        Actor.FinalDamageDone += OnFinalDamageDone;
        Actor.SimulateOnHitDamage = SimulateOnHitDamage;
        if (CreationProgress is not null)
        {
            CreationProgress.Updated += OnCreationProgressUpdated;
            CreationProgress.Completed += OnCreationProgressCompleted;
        }
        
        UpdateVitalsValuesForDisplay();
    }
    
    public override void SetOutline(bool to)
    {
        base.SetOutline(to);
        _health.Visible = to && HasHealth;
        _shields.Visible = to && HasShields;
    }

    public override void ForcePlace(EntityPlacedResponseEvent @event)
    {
        SetActorRotation(@event.ActorRotation);
        base.ForcePlace(@event);
    }

    protected override void Complete()
    {
        base.Complete();

        if (CreationProgress is not null)
        {
            CreationProgress.Updated -= OnCreationProgressUpdated;
            CreationProgress.Completed -= OnCreationProgressCompleted;
        }
        
        Behaviours.RemoveAll<BuildableNode>();
        CreationProgress = null;

        StatBlock.RestoreBaseVision();
        
        Abilities.OnActorBirth();
    }

    public override void SetCost(IList<Payment> cost)
    {
        base.SetCost(cost);
        
        StatBlock.SetStartingVitals(HasCost);
        
        UpdateVitalsValuesForDisplay();
    }

    public override void AddModificationFlag(EntityModificationFlag flag)
    {
        base.AddModificationFlag(flag);

        foreach (var ability in Abilities.GetAll())
        {
            ability.SetDisabled(AbilitiesDisabled);
        }
    }

    public override void RemoveModificationFlag(EntityModificationFlag flag)
    {
        base.RemoveModificationFlag(flag);

        foreach (var ability in Abilities.GetAll())
        {
            ability.SetDisabled(AbilitiesDisabled);
        }
    }

    public bool IsOriginallyFrom(FactionId faction) => Blueprint.OriginalFaction.Equals(faction);

    public void RestoreActionEconomy(TurnPhase phase, bool restoringOnlyAbilityAction)
    {
        var restoreActionAllowed = IsCompleted()
                                   && WorkingOn.All(x => x.ConsumesAction is false);
        
        if (Log.DebugEnabled)
            Log.Info(nameof(ActorNode), nameof(RestoreActionEconomy), 
                $"{this} in {phase}, {nameof(restoringOnlyAbilityAction)} '{restoringOnlyAbilityAction}', " +
                $"{nameof(restoreActionAllowed)} '{restoreActionAllowed}', {nameof(IsCompleted)} '{IsCompleted()}', " +
                $"{nameof(WorkingOn)} '{string.Join(", ", WorkingOn.Select(w => w.ToString()))}'");
        
        if (restoreActionAllowed)
            ActionEconomy.Restore(phase, restoringOnlyAbilityAction);
        
        if (Log.DebugEnabled)
            Log.Info(nameof(ActorNode), nameof(RestoreActionEconomy), 
                $"{this} resulting action economy: melee '{ActionEconomy.MeleeAttackActions}', " +
                $"ranged '{ActionEconomy.RangedAttackActions}', ability '{ActionEconomy.AbilityActions}', " +
                $"move '{ActionEconomy.CanMove}'.");
    }

    public bool AddWorkingOnAbility(IAbilityNode ability, TurnPhase timing, bool consumesAction)
    {
        var workingOn = new WorkingOnAbility
        {
            Ability = ability,
            Timing = timing,
            ConsumesAction = consumesAction
        };

        if (WorkingOn.Contains(workingOn) is false)
        {
            if (Log.DebugEnabled)
                Log.Info(nameof(ActorNode), nameof(AddWorkingOnAbility), $"{this}: adding {workingOn}.");
            
            WorkingOn.Add(workingOn);
            return true;
        }

        return false;
    }

    public void RemoveWorkingOnAbility(IAbilityNode ability)
    {
        foreach (var workingOnAbility in WorkingOn
                     .ToList()
                     .Where(workingOnAbility => workingOnAbility.Ability.Equals(ability)))
        {
            if (Log.DebugEnabled)
                Log.Info(nameof(ActorNode), nameof(RemoveWorkingOnAbility), 
                    $"{this}: removing {workingOnAbility}.");
            
            WorkingOn.Remove(workingOnAbility);
        }
    }

    public void Heal(int amount, bool isShields = false)
    {
        var potentialHealAmount = Actor.Heal(amount, isShields);
        if (potentialHealAmount is null)
            return;
        
        EventBus.Instance.RaiseActorHealed(this, potentialHealAmount.Value);
    }

    public bool CanAttack(bool? isMelee) => isMelee is null 
        ? CanAttack(AttackType.Melee) || CanAttack(AttackType.Ranged) 
        : CanAttack(isMelee is true ? AttackType.Melee : AttackType.Ranged);

    public bool CanAttack(AttackType attackType) 
        => (attackType.Equals(AttackType.Melee) && ActionEconomy.CanMeleeAttack) 
           || (attackType.Equals(AttackType.Ranged) && ActionEconomy.CanRangedAttack);

    public void Rotate()
    {
        Actor.RotateClockwise();
        OnRotated();

        UpdateSprite();
        UpdateVitalsPosition();
    }

    protected virtual void OnRotated() { }

    protected override Core.Entity CreateEntity(Data.Entity blueprint) 
        => new Core.Actor((Data.Actor)blueprint, Player, InstanceId);

    public void SetActorRotation(IsometricRotation targetRotation)
    {
        var startingRotation = ActorRotation;
        for (var r = 0; r < startingRotation.CountTo(targetRotation); r++)
            Rotate();
    }

    public virtual List<Tiles.TileInstance> GetMeleeAttackTargetTiles(Vector2Int mapSize, 
        IEnumerable<Point> availablePoints) 
        => HasMeleeAttack ? GetAttackTargetTiles(AttackType.Melee, mapSize) : [];
    
    public virtual List<Tiles.TileInstance> GetRangedAttackTargetTiles(Vector2Int mapSize) => HasRangedAttack 
        ? GetAttackTargetTiles(AttackType.Ranged, mapSize)
        : [];

    protected Data.Actor GetActorBlueprint() => Blueprint;
    
    protected void UpdateVitalsValuesForDisplay()
    {
        _health.MaxValue = Health?.MaxAmount ?? 0;
        _health.Value = Health?.CurrentAmount ?? 0;
        _shields.MaxValue = Shields?.MaxAmount ?? 0;
        _shields.Value = Shields?.CurrentAmount ?? 0;
    }

    protected void UpdateVitalsPosition()
    {
        var offset = GetTopCenterOffset();
        
        _health.Position = new Vector2(_startingHealthPosition.X, -2) + offset;
        _shields.Position = new Vector2(_startingShieldsPosition.X, -3) + offset;
    }
    
    /// <summary>
    /// Extra damage this actor's passive on-hit effects would deal to the target (for attack previews).
    /// </summary>
    private int SimulateOnHitDamage(AttackType attackType, Core.Actor target) => Abilities.GetPassives()
        .Select(passive => passive.GetValidOnHitDamageEffects(attackType, target.ToNode()))
        .Select(damageEffects => 
            damageEffects.Sum(damageEffect => 
                damageEffect.ApplyDamage(Actor, target, true)))
        .Sum();

    private void OnRawDamageDone(Core.Actor to, Core.Actor from, int amount, DamageType type) 
        => EventBus.Instance.RaiseRawDamageDone(this, from.ToNode(), amount, type);

    private void OnFinalDamageDone(Core.Actor to, Core.Actor from, int amount, DamageType type) 
        => EventBus.Instance.RaiseFinalDamageDone(this, from.ToNode(), amount, type);
    
    private List<Tiles.TileInstance> GetAttackTargetTiles(AttackType attackType, Vector2Int mapSize)
    {
        var positions = GetPotentialAttackPositions(attackType, mapSize);
        
        var foundTiles = new List<Tiles.TileInstance>();
        foreach (var position in positions)
        {
            var highGroundTile = GetTile(position, true);
            if (highGroundTile is not null)
                foundTiles.Add(highGroundTile);

            var lowGroundTile = GetTile(position, false);
            if (lowGroundTile is not null)
                foundTiles.Add(lowGroundTile);
        }

        return foundTiles;
    }
    
    private IEnumerable<Vector2Int> GetPotentialAttackPositions(AttackType attackType, Vector2Int mapSize)
    {
        var attack = StatBlock.GetAttack(attackType);
        if (attack is null)
            return [];
        
        var radius = attack.MaximumDistance;
        var skip = Math.Max(attack.MinimumDistance - 1, 0);
        return new Circle(radius, skip).ToPositions(EntityPrimaryPosition, mapSize, this);
    }

    protected override void OnPhaseStarted(int turn, TurnPhase phase)
    {
        if (Log.DebugEnabled)
            Log.Info(nameof(ActorNode), nameof(OnPhaseStarted), 
                $"{phase.ToDisplayValue()} for {this} is starting.");
        
        RestoreActionEconomy(phase, false);
        
        base.OnPhaseStarted(turn, phase);
    }
    
    private void OnStatUpdated(Stat stat) => UpdateVitalsValuesForDisplay();

    private void OnCreationProgressUpdated((int DeltaGainedHealth, int DeltaGainedShields) delta)
    {
        StatBlock.GainCreationProgress(delta.DeltaGainedHealth, delta.DeltaGainedShields);
        
        UpdateVitalsValuesForDisplay();
    }
    
    private void OnCreationProgressCompleted() => Complete();
}
