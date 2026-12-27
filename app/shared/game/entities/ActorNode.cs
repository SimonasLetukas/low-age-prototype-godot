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
    
    public Core.Actor Actor => (Core.Actor)Entity;
    public ActionEconomy ActionEconomy => Actor.ActionEconomy;
    public ActorStats StatBlock => Actor.Stats;
    public IList<AttackStat> Attacks => StatBlock.Attacks;
    public IList<CombatStat> Stats => StatBlock.Combat;
    public IList<ActorAttribute> Attributes => Actor.Attributes;
    public IsometricRotation ActorRotation => Actor.Rotation;
    public Abilities Abilities { get; protected set; } = null!;
    public IList<WorkingOnAbility> WorkingOn => Actor.WorkingOn;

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
            actor.Rotated -= OnActorRotated;
        }
        
        base._ExitTree();
    }

    public void SetBlueprint(Data.Actor blueprint)
    {
        base.SetBlueprint(blueprint);
        Blueprint = blueprint;
        Abilities.Initialize(Actor);
        
        StatBlock.Updated += OnStatUpdated;
        Actor.Rotated += OnActorRotated;
        
        UpdateVitalsValuesForDisplay();
    }
    
    /// <summary>
    /// Outlined while hovered or selected, it shows its vitals, and so do the others standing as one with it (see
    /// <see cref="Core.EntityBody"/>), so the health of each reads at a glance.
    /// </summary>
    public override void SetOutline(bool to)
    {
        base.SetOutline(to);
        _outlined = to;
        foreach (var other in OthersInBody())
            other.ShowVitals();
        ShowVitals();
    }

    private bool _outlined;

    private void ShowVitals()
    {
        var shown = _outlined || OthersInBody().Any(other => other._outlined);
        _health.Visible = shown && HasHealth;
        _shields.Visible = shown && HasShields;
        if (shown)
            UpdateVitalsPosition();
    }

    private bool ShowsVitals => _health.Visible || _shields.Visible;

    private IEnumerable<ActorNode> OthersInBody() => Lifecycle.IsBeingDestroyed
        ? []
        : Context.Game.Movement.BodyOf(Actor).OthersThan(Actor)
            .Where(other => other.Lifecycle.IsBeingDestroyed is false)
            .Select(other => other.ToNode())
            .OfType<ActorNode>()
            .Where(IsInstanceValid);

    protected override void OnSpriteMoved()
    {
        base.OnSpriteMoved();
        UpdateVitalsPosition();
        if (ShowsVitals is false)
            return;
        foreach (var other in OthersInBody().Where(other => other.ShowsVitals))
            other.UpdateVitalsPosition();
    }

    /// <summary>
    /// The core actor was born: its build progress view is gone.
    /// </summary>

    public bool IsOriginallyFrom(FactionId faction) => Blueprint.OriginalFaction.Equals(faction);

    /// <inheritdoc cref="Core.Actor.RestoreActionEconomy"/>
    public bool CanAttack(bool? isMelee) => isMelee is null 
        ? CanAttack(AttackType.Melee) || CanAttack(AttackType.Ranged) 
        : CanAttack(isMelee is true ? AttackType.Melee : AttackType.Ranged);

    public bool CanAttack(AttackType attackType) => Actor.CanAttack(attackType);

    public void Rotate() => Actor.RotateClockwise();

    private void OnActorRotated(Core.Actor actor)
    {
        OnRotated();

        UpdateSprite();
        UpdateVitalsPosition();
    }

    protected virtual void OnRotated() { }

    public void SetActorRotation(IsometricRotation targetRotation) => Actor.RotateTo(targetRotation);

    /// <inheritdoc cref="Core.Actor.GetAttackTargetTiles"/>
    public List<Tiles.TileInstance> GetAttackTargetTiles(AttackType attackType) => Actor
        .GetAttackTargetTiles(attackType, Context.Map.GameMap)
        .Select(tile => tile.ToNode())
        .ToList();

    protected Data.Actor GetActorBlueprint() => Blueprint;
    
    protected void UpdateVitalsValuesForDisplay()
    {
        _health.MaxValue = Health?.MaxAmount ?? 0;
        _health.Value = Health?.CurrentAmount ?? 0;
        _shields.MaxValue = Shields?.MaxAmount ?? 0;
        _shields.Value = Shields?.CurrentAmount ?? 0;
    }

    /// <summary>
    /// Its vitals sit above the top centre of its sprite. Standing as one with others (see <see cref="Core.EntityBody"/>),
    /// their sprites overlap, so the vitals of the members with any are stacked from the topmost of their tops up, a
    /// row each in the body's order, so the vitals of one never cover those of another (placed again when shown).
    /// </summary>
    protected void UpdateVitalsPosition()
    {
        var offset = GetTopCenterOffset();

        var withVitals = ShowsVitals ? BodyWithVitals() : [];
        if (withVitals.Count > 1)
        {
            var topmost = withVitals.Min(member => ToLocal(member.ToGlobal(member.GetTopCenterOffset())).Y);
            offset.Y = topmost - withVitals.IndexOf(this) * VitalsRowHeight;
        }

        _health.Position = new Vector2(_startingHealthPosition.X, -2) + offset;
        _shields.Position = new Vector2(_startingShieldsPosition.X, -3) + offset;
    }

    /// <summary>The rows a member's vitals take (shields above health), with a row between members.</summary>
    private const int VitalsRowHeight = 3;

    /// <summary>The members of its body with vitals to show (itself included), in the body's order.</summary>
    private List<ActorNode> BodyWithVitals()
    {
        if (Lifecycle.IsBeingDestroyed)
            return [this];

        return Context.Game.Movement.BodyOf(Actor).Members
            .Where(member => member.Equals(Actor) || member.Lifecycle.IsBeingDestroyed is false)
            .Select(member => member.ToNode())
            .OfType<ActorNode>()
            .Where(member => IsInstanceValid(member) && (member.HasHealth || member.HasShields))
            .ToList();
    }
    
    
    
    private void OnStatUpdated(Stat stat) => UpdateVitalsValuesForDisplay();

}
