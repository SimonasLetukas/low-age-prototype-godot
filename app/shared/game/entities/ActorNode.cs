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
    public event Action<ActorNode, StatNode> StatChanged = delegate { };
    
    public bool HasHealth => HasStat(StatType.Health);
    public bool HasShields => HasStat(StatType.Shields) && Shields?.MaxAmount > 0;
    public CombatStatNode? Health => Stats.FirstOrDefault(x => x.StatType == StatType.Health);
    public CombatStatNode? Shields => Stats.FirstOrDefault(x => x.StatType == StatType.Shields);
    public bool HasMeleeArmour => HasStat(StatType.MeleeArmour);
    public bool HasRangedArmour => HasStat(StatType.RangedArmour);
    public CombatStatNode? MeleeArmour => Stats.FirstOrDefault(x => x.StatType == StatType.MeleeArmour);
    public CombatStatNode? RangedArmour => Stats.FirstOrDefault(x => x.StatType == StatType.RangedArmour);
    public bool HasInitiative => HasStat(StatType.Initiative);
    public CombatStatNode? Initiative => Stats.FirstOrDefault(x => x.StatType == StatType.Initiative);
    public bool HasVision => HasStat(StatType.Vision);
    public CombatStatNode? Vision => Stats.FirstOrDefault(x => x.StatType == StatType.Vision);
    public bool HasMeleeAttack => Attacks.Any(x => x.IsMelee);
    public bool HasRangedAttack => Attacks.Any(x => x.IsRanged);
    public AttackStatNode? MeleeAttack => Attacks.FirstOrDefault(x => x.IsMelee);
    public AttackStatNode? RangedAttack => Attacks.FirstOrDefault(x => x.IsRanged);

    public bool CannotBeHealed => ModificationFlags.Contains(EntityModificationFlag.CannotBeHealed);
    public bool AbilitiesDisabled => ModificationFlags.Contains(EntityModificationFlag.AbilitiesDisabled);
    
    public ActionEconomy ActionEconomy { get; protected set; } = null!;
    public IList<AttackStatNode> Attacks { get; protected set; } = null!;
    public IList<CombatStatNode> Stats { get; protected set; } = null!;
    public IList<ActorAttribute> Attributes { get; protected set; } = null!;
    public IsometricRotation ActorRotation { get; protected set; }
    public Abilities Abilities { get; protected set; } = null!;
    public IList<WorkingOnAbility> WorkingOn { get; } = new List<WorkingOnAbility>();

    private Actor Blueprint { get; set; } = null!;
    private Node2D StatsNode { get; set; } = null!;
    private Node2D AttacksNode { get; set; } = null!;
    private TextureProgressBar _health = null!;
    private TextureProgressBar _shields = null!;
    private Vector2 _startingHealthPosition;
    private Vector2 _startingShieldsPosition;

    public override void _Ready()
    {
        base._Ready();

        Abilities = GetNode<Abilities>(nameof(Abilities));
        StatsNode = GetNode<Node2D>("Stats");
        AttacksNode = GetNode<Node2D>("Attacks");
        _health = GetNode<TextureProgressBar>($"Vitals/Health");
        _shields = GetNode<TextureProgressBar>($"Vitals/Shields");

        _startingHealthPosition = _health.Position;
        _startingShieldsPosition = _shields.Position;

        _health.Visible = false;
        _shields.Visible = false;
    }

    public override void _ExitTree()
    {
        foreach (var attack in Attacks)
        {
            attack.Updated -= OnStatUpdated;
        }
        foreach (var stat in Stats)
        {
            stat.Updated -= OnStatUpdated;
        }
        
        base._ExitTree();
    }

    public void SetBlueprint(Actor blueprint)
    {
        base.SetBlueprint(blueprint);
        Blueprint = blueprint;
        Attacks = blueprint.Statistics
            .Where(stat => stat is AttackStat)
            .Select(stat => AttackStatNode.InstantiateAsChild((AttackStat)stat, AttacksNode))
            .ToList();
        Stats = blueprint.Statistics
            .Where(stat => stat is CombatStat)
            .Select(stat => CombatStatNode.InstantiateAsChild((CombatStat)stat, StatsNode))
            .ToList();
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
        
        foreach (var attack in Attacks)
        {
            attack.Updated += OnStatUpdated;
        }
        foreach (var stat in Stats)
        {
            stat.Updated += OnStatUpdated;
        }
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

        if (HasVision)
        {
            var baseVision = Blueprint.Statistics.First(s => s is CombatStat stat 
                                                             && stat.CombatType.Equals(StatType.Vision)).MaxAmount;
            Vision!.Apply(Change.SetMax, baseVision);
        }
        
        Abilities.OnActorBirth();
    }

    public override void SetCost(IList<Payment> cost)
    {
        base.SetCost(cost);
        
        if (HasHealth) 
            Health!.Apply(Change.SetCurrent, HasCost ? 1 : Health!.MaxAmount);

        if (HasShields) 
            Shields!.Apply(Change.SetCurrent, HasCost ? 1 : Shields!.MaxAmount);
        
        if (HasVision)
            Vision!.Apply(Change.SetMax, HasCost ? 1 : Vision!.MaxAmount);
        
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
        
        var stat = isShields ? Shields : Health;
        if (stat is null)
            return;
        
        var potentialHealAmount = (int)Math.Min(amount, stat.MaxAmount - stat.CurrentAmount);

        stat.Apply(Change.AddCurrent, amount);
        
        EventBus.Instance.RaiseActorHealed(this, potentialHealAmount);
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
            var currentVitals = ignoreShields 
                ? (Health?.CurrentAmount ?? 0) 
                : (Shields?.CurrentAmount ?? 0) + (Health?.CurrentAmount ?? 0);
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
            return GetSimulatedResult(amount, ignoreShields);

        if (ignoreShields is false && HasShields && Shields!.CurrentAmount > 0)
        {
            Shields!.Apply(Change.SubtractCurrent, amount);
            if (Shields!.CurrentAmount < 0)
            {
                amount = (int)Shields!.CurrentAmount * -1;
                Shields!.Apply(Change.SetCurrent, 0);
            }
            else
            {
                amount = 0;
            }
        }

        if (HasHealth is false)
            return (0, false);

        Health!.Apply(Change.SubtractCurrent, amount);
        if ((int)Health!.CurrentAmount <= 0)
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
    
    protected bool HasStat(StatType statType) => Stats.Any(x => x.StatType.Equals(statType));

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
        
        var damage = attack.Damage;
        if (attack.HasBonusDamage && Attributes.Any(x => x.Equals(attack.BonusTo)))
            damage += attack.BonusDamage;

        var damageType = attackType.Equals(AttackType.Melee) ? DamageType.Melee : DamageType.Ranged;
        
        var finalDamage = GetDamage(fromActor, damage, damageType, false, isSimulation);
        
        var currentVitals = (Shields?.CurrentAmount ?? 0) + (Health?.CurrentAmount ?? 0);
        var finalDamageAmount = finalDamage.Amount > currentVitals ? currentVitals : finalDamage.Amount;
        if (isSimulation is false) 
            EventBus.Instance.RaiseFinalDamageDone(this, from, (int)finalDamageAmount, finalDamage.Type);
        return finalDamage;
    }
    
    protected override int ResolveDamageArmour(int damage, DamageType damageType, bool ignoreArmour) => damageType switch
    {
        _ when damage == 0 => 0,
        
        _ when ignoreArmour || damageType.Equals(DamageType.Pure) => damage,
        _ when damageType.Equals(DamageType.Melee) => Math.Max(damage - (MeleeArmour?.MaxAmount ?? 0), 1),
        _ when damageType.Equals(DamageType.Ranged) => Math.Max(damage - (RangedArmour?.MaxAmount ?? 0), 1),
        
        _ => 0,
    };
    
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
        var attack = attackType switch
        {
            _ when attackType.Equals(AttackType.Melee) => MeleeAttack,
            _ when attackType.Equals(AttackType.Ranged) => RangedAttack,
            _ => null,
        };

        if (attack is null)
            return [];
        
        var radius = attack.MaximumDistance;
        var skip = Math.Max(attack.MinimumDistance - 1, 0);
        return new Circle(radius, skip).ToPositions(EntityPrimaryPosition, mapSize, this);
    }

    private (int Damage, bool IsLethal) GetSimulatedResult(int damage, bool ignoreShields)
    {
        var vitals = ignoreShields 
            ? (int)(Health?.CurrentAmount ?? 0) 
            : (int)(Health?.CurrentAmount ?? 0) + (int)(Shields?.CurrentAmount ?? 0);
        var isLethal = HasHealth && vitals - damage <= 0;
        return (damage, isLethal);
    }
    
    protected override void OnPhaseStarted(int turn, TurnPhase phase)
    {
        if (Log.DebugEnabled)
            Log.Info(nameof(ActorNode), nameof(OnPhaseStarted), 
                $"{phase.ToDisplayValue()} for {this} is starting.");
        
        RestoreActionEconomy(phase, false);
        
        base.OnPhaseStarted(turn, phase);
    }
    
    private void OnStatUpdated(StatNode stat)
    {
        UpdateVitalsValuesForDisplay();
        
        StatChanged(this, stat);
    }

    private void OnCreationProgressUpdated((int DeltaGainedHealth, int DeltaGainedShields) delta)
    {
        Health!.Apply(Change.AddCurrent, delta.DeltaGainedHealth);
        
        if (HasShields)
            Shields!.Apply(Change.AddCurrent, delta.DeltaGainedShields);
        
        UpdateVitalsValuesForDisplay();
    }
    
    private void OnCreationProgressCompleted() => Complete();
}
