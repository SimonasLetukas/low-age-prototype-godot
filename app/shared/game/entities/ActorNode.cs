using System;
using System.Collections.Generic;
using System.Linq;
using Godot;
using LowAgeCommon;
using LowAgeData.Domain.Common;
using LowAgeData.Domain.Entities.Actors;
using LowAgeCommon.Extensions;
using LowAgeData.Domain.Common.Flags;
using LowAgeData.Domain.Common.Modifications;
using LowAgeData.Domain.Common.Shape;
using LowAgeData.Domain.Factions;
using MultipurposePathfinding;

/// <summary>
/// <see cref="StructureNode"/> or <see cref="UnitNode"/> with abilities and stats.
/// </summary>
public partial class ActorNode : EntityNode, INodeFromBlueprint<Actor>, ITurnActor
{
    public bool HasHealth => StatBlock.HasHealth;
    public bool HasShields => StatBlock.HasShields;
    public ActorCombatStat? Health => StatBlock.Health;
    public ActorCombatStat? Shields => StatBlock.Shields;
    public bool HasMeleeArmour => StatBlock.HasMeleeArmour;
    public bool HasRangedArmour => StatBlock.HasRangedArmour;
    public ActorCombatStat? MeleeArmour => StatBlock.MeleeArmour;
    public ActorCombatStat? RangedArmour => StatBlock.RangedArmour;
    public bool HasInitiative => StatBlock.HasInitiative;
    public ActorCombatStat? Initiative => StatBlock.Initiative;
    public bool HasVision => StatBlock.HasVision;
    public ActorCombatStat? Vision => StatBlock.Vision;
    public bool HasMeleeAttack => StatBlock.HasMeleeAttack;
    public bool HasRangedAttack => StatBlock.HasRangedAttack;
    public ActorAttackStat? MeleeAttack => StatBlock.MeleeAttack;
    public ActorAttackStat? RangedAttack => StatBlock.RangedAttack;

    public bool CannotBeHealed => ModificationFlags.Contains(EntityModificationFlag.CannotBeHealed);
    public bool AbilitiesDisabled => ModificationFlags.Contains(EntityModificationFlag.AbilitiesDisabled);
    
    public ActionEconomy ActionEconomy { get; protected set; } = null!;
    public ActorStats StatBlock { get; private set; } = null!;
    public IList<ActorAttackStat> Attacks => StatBlock.Attacks;
    public IList<ActorCombatStat> Stats => StatBlock.Combat;
    public IList<ActorAttribute> Attributes { get; protected set; } = null!;
    public IsometricRotation ActorRotation { get; protected set; }
    public Abilities Abilities { get; protected set; } = null!;
    public IList<WorkingOnAbility> WorkingOn { get; } = new List<WorkingOnAbility>();

    private Actor Blueprint { get; set; } = null!;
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
        if (StatBlock is not null)
            StatBlock.Updated -= OnStatUpdated;
        
        base._ExitTree();
    }

    public void SetBlueprint(Actor blueprint)
    {
        base.SetBlueprint(blueprint);
        Blueprint = blueprint;
        StatBlock = new ActorStats(blueprint.Statistics);
        Attributes = blueprint.ActorAttributes;
        ActorRotation = IsometricRotation.BottomRight;
        Abilities.PopulateFromBlueprint(Blueprint.Abilities);
        Behaviours.AddOnBuildBehaviours(Abilities.GetPassives());
        CreationProgress = Behaviours.GetBuildables().FirstOrDefault();
        ActionEconomy = new ActionEconomy
        {
            Config =
            {
                MaxMeleeAttackActions = HasMeleeAttack ? 1 : 0,
                MaxRangedAttackActions = HasRangedAttack ? 1 : 0,
                MaxAbilitiesInActionPhase = Abilities.GetForActionPhase().Any() ? 1 : 0,
                MaxAbilitiesInPlanningPhase = Abilities.GetForPlanningPhase().Any() ? 1 : 0,
                MovementAllowed = this is UnitNode
            }
        };
        
        StatBlock.Updated += OnStatUpdated;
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
        if (CannotBeHealed)
            return;
        
        var potentialHealAmount = StatBlock.Heal(amount, isShields);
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

    public override (int Damage, bool IsLethal) ReceiveAttack(EntityNode source, AttackType attackType, 
        bool isSimulation)
    {
        base.ReceiveAttack(source, attackType, isSimulation);

        if (source is not ActorNode attacker)
            return (0, false);

        var simulatedOnHitDamage = isSimulation ? GetSimulatedOnHitDamage(attacker, attackType) : 0;
        var (attackDamage, _) = GetAttackDamage(attacker, attackType, isSimulation);
        var summedDamage = attackDamage + simulatedOnHitDamage;
        
        return ReceiveDamage(source, summedDamage, false, isSimulation);
    }

    public (int Damage, bool IsLethal) ReceiveDamage(ActorNode source, int amount, DamageType type,
        bool ignoreArmour, bool ignoreShields, bool isSimulation)
    {
        if (Log.VerboseDebugEnabled)
            Log.Info(nameof(ActorNode), nameof(ReceiveDamage), 
                $"{nameof(source)} '{source}', {nameof(amount)} '{amount}', {nameof(type)} '{type}', " +
                $"{nameof(ignoreArmour)} '{ignoreArmour}', {nameof(ignoreShields)} '{ignoreShields}', " +
                $"{nameof(isSimulation)} '{isSimulation}'.");
        
        var (finalAmount, finalType) = GetDamage(source, amount, type, ignoreArmour, isSimulation);
        
        if (isSimulation is false)
        {
            var currentVitals = StatBlock.GetCurrentVitals(ignoreShields);
            var finalDamageAmount = amount > currentVitals ? currentVitals : amount;
            EventBus.Instance.RaiseFinalDamageDone(this, source, (int)finalDamageAmount, finalType);
        }
        
        return ReceiveDamage(source, finalAmount, ignoreShields, isSimulation);
    }

    protected override (int Damage, bool IsLethal) ReceiveDamage(EntityNode source, int amount, 
        bool ignoreShields, bool isSimulation)
    {
        base.ReceiveDamage(source, amount, ignoreShields, isSimulation);
        
        if (source is not ActorNode)
            return (0, false);
        
        if (isSimulation)
            return StatBlock.SimulateDamage(amount, ignoreShields);

        var isDepleted = StatBlock.AbsorbDamage(amount, ignoreShields);
        if (HasHealth is false)
            return (0, false);

        if (isDepleted)
            Destroy(source);
        
        UpdateVitalsValuesForDisplay();
        return (0, false);
    }

    public virtual void Rotate()
    {
        ActorRotation = ActorRotation switch
        {
            IsometricRotation.BottomRight => IsometricRotation.BottomLeft,
            IsometricRotation.BottomLeft => IsometricRotation.TopLeft,
            IsometricRotation.TopLeft => IsometricRotation.TopRight,
            IsometricRotation.TopRight => IsometricRotation.BottomRight,
            _ => throw new ArgumentOutOfRangeException()
        };

        UpdateSprite();
        UpdateVitalsPosition();
    }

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

    protected Actor GetActorBlueprint() => Blueprint;
    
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
    
    protected (int Amount, DamageType Type) GetDamage(ActorNode from, int damage, DamageType type, 
        bool ignoreArmour, bool isSimulation)
    {
        var (initialAmount, initialType) = ResolveDamageType(damage, type, from, isSimulation);
        
        if (Log.VerboseDebugEnabled)
            Log.Info(nameof(ActorNode), nameof(GetDamage), 
                $"After resolving: amount '{initialAmount}', type '{type}'.");
        
        var (interceptedAmount, interceptedType) = Behaviours.InterceptDamage(initialAmount, initialType, 
            from, isSimulation);
        
        var (adjustedAmount, adjustedType) = ResolveDamageType(interceptedAmount, interceptedType, from, 
            isSimulation);
        
        if (Log.VerboseDebugEnabled)
            Log.Info(nameof(ActorNode), nameof(GetDamage), 
                $"After second resolving: amount '{adjustedAmount}', type '{adjustedType}'.");
        
        if (isSimulation is false)
            EventBus.Instance.RaiseRawDamageDone(this, from, adjustedAmount, adjustedType);
        
        var amountAfterArmour = ResolveDamageArmour(adjustedAmount, adjustedType, ignoreArmour);
        
        if (Log.VerboseDebugEnabled)
            Log.Info(nameof(ActorNode), nameof(GetDamage), 
                $"Amount after armour '{amountAfterArmour}'.");
        
        return (amountAfterArmour, adjustedType);
    }
    
    protected override (int Amount, DamageType Type) GetAttackDamage(EntityNode from, AttackType attackType, 
        bool isSimulation)
    {
        if (from is not ActorNode fromActor)
            return base.GetAttackDamage(from, attackType, isSimulation);
        
        var attack = attackType.Equals(AttackType.Melee) ? fromActor.MeleeAttack : fromActor.RangedAttack;
        if (attack is null)
            return (0, DamageType.Pure);
        
        var damage = ActorStats.GetAttackDamage(attack, Attributes);

        var damageType = attackType.Equals(AttackType.Melee) ? DamageType.Melee : DamageType.Ranged;
        
        var finalDamage = GetDamage(fromActor, damage, damageType, false, isSimulation);
        
        var currentVitals = (Shields?.CurrentAmount ?? 0) + (Health?.CurrentAmount ?? 0);
        var finalDamageAmount = finalDamage.Amount > currentVitals ? currentVitals : finalDamage.Amount;
        if (isSimulation is false) 
            EventBus.Instance.RaiseFinalDamageDone(this, from, (int)finalDamageAmount, finalDamage.Type);
        return finalDamage;
    }
    
    protected override int ResolveDamageArmour(int damage, DamageType damageType, bool ignoreArmour) 
        => StatBlock.ResolveArmour(damage, damageType, ignoreArmour);
    
    private int GetSimulatedOnHitDamage(ActorNode attacker, AttackType attackType) => attacker.Abilities.GetPassives()
        .Select(passive => passive.GetValidOnHitDamageEffects(attackType, this))
        .Select(damageEffects => 
            damageEffects.Sum(damageEffect => 
                damageEffect.ApplyDamage(attacker, this, true)))
        .Sum();
    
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
    
    private void OnStatUpdated(ActorStat stat) => UpdateVitalsValuesForDisplay();

    private void OnCreationProgressUpdated((int DeltaGainedHealth, int DeltaGainedShields) delta)
    {
        StatBlock.GainCreationProgress(delta.DeltaGainedHealth, delta.DeltaGainedShields);
        
        UpdateVitalsValuesForDisplay();
    }
    
    private void OnCreationProgressCompleted() => Complete();
}
