using System;
using System.Collections.Generic;
using System.Linq;

namespace LowAgeCore;

/// <summary>
/// An actor's actions in a turn: moves, melee and ranged attacks and the ability action. An ability that takes the
/// ability action counts as a ranged attack here (decided: no other attack in that action, none after moving more than
/// a tile unless the ability allows it, <see cref="Data.Ability.AllowedAfterMoving"/>, no move after it), but is no attack for what reacts to attacks (on-hit passives, being-attacked triggers)
/// and gets no high ground bonus distance (unless its area is an attack's reach, <see cref="Data.AttackReach"/>). One
/// standing in for an attack (<see cref="AttackOverride"/>) takes that attack's action instead.
/// </summary>
public class ActionEconomy
{
    public event Action Updated = delegate { };
    
    public int MeleeAttackActions => GetMeleeAttackActions();
    public int RangedAttackActions => GetRangedAttackActions();

    /// <summary>
    /// The ability actions some ability of its actor can take (after moving maybe not each one:
    /// <see cref="CanUseAbility"/>).
    /// </summary>
    public int AbilityActions => GetAbilityActions(Config.SomeAbilityAllowedAfterMoving);
    public bool CanMeleeAttack => MeleeAttackActions > 0;
    public bool CanRangedAttack => RangedAttackActions > 0;
    public bool CanUseAbilityAction => AbilityActions > 0;

    /// <summary>Whether an ability action is left for an ability that is allowed after moving, or one that isn't.</summary>
    public bool CanUseAbility(bool allowedAfterMoving) => GetAbilityActions(allowedAfterMoving) > 0;

    /// <summary>Whether an ability not allowed after moving has no action left only because its actor moved.</summary>
    public bool MovedTooFarForAbilities => CanUseAbility(false) is false && CanUseAbility(true);

    /// <summary>Whether its actor moved farther than what allows everything afterwards.</summary>
    public bool MovedMoreThanAStep => IsMinimumMovementExceeded();

    public bool CanMove => GetCanMove();
    public int NumberOfPossibleActions => MeleeAttackActions 
                                          + RangedAttackActions 
                                          + AbilityActions 
                                          + (CanMove ? 1 : 0);

    public Configuration Config { get; set; } = new();

    /// <summary>Whether its actions are those of the planning phase.</summary>
    public bool IsPlanning { get; private set; }

    /// <summary>No attack actions while set (its actor's flags, <see cref="Data.EntityModificationFlag.CannotAttack"/>).</summary>
    public bool AttacksDisabled
    {
        get => _attacksDisabled;
        set
        {
            if (_attacksDisabled == value)
                return;
            _attacksDisabled = value;
            Updated();
        }
    }

    /// <summary>No move while set (its actor's flags, <see cref="Data.EntityModificationFlag.MovementDisabled"/>).</summary>
    public bool MovementDisabled
    {
        get => _movementDisabled;
        set
        {
            if (_movementDisabled == value)
                return;
            _movementDisabled = value;
            Updated();
        }
    }

    /// <summary>
    /// The attack types its actor has too little ammunition for (<see cref="Ammunition"/>): no attack action of them.
    /// </summary>
    public IReadOnlySet<AttackType> AttackTypesOutOfAmmunition
    {
        get => _outOfAmmunition;
        set
        {
            if (_outOfAmmunition.SetEquals(value))
                return;
            _outOfAmmunition = value.ToHashSet();
            Updated();
        }
    }

    private bool _attacksDisabled;
    private bool _movementDisabled;
    private HashSet<AttackType> _outOfAmmunition = [];
    public class Configuration
    {
        public int MaxMeleeAttackActions { get; set; } = 1;
        public int MaxRangedAttackActions { get; set; } = 1;
        public int MaxAbilitiesInActionPhase { get; set; } = 1;
        public int MaxAbilitiesInPlanningPhase { get; set; } = 1;
        public bool MovementAllowed { get; set; } = true;
        public bool CanMoveAfterAnyAction { get; set; } = false;
        public bool CanMoveAfterMeleeAttackAction { get; set; } = false;
        public bool CanMoveAfterRangedAttackAction { get; set; } = false;
        public bool CanMoveAfterAbilityAction { get; set; } = false;
        public int MinimumAllowedMovement { get; set; } = 1;
        public bool MeleeAttackActionAllowedAfterMinimumMovement { get; set; } = true;
        public bool MeleeAttackActionAllowedAfterFullMovement { get; set; } = true;
        public bool RangedAttackActionAllowedAfterMinimumMovement { get; set; } = false;
        public bool RangedAttackActionAllowedAfterFullMovement { get; set; } = false;
        public bool AbilityActionAllowedAfterMinimumMovement { get; set; } = false;
        public bool AbilityActionAllowedAfterFullMovement { get; set; } = false;

        /// <summary>Whether the actor has an ability that is allowed after any movement.</summary>
        public bool SomeAbilityAllowedAfterMoving { get; set; } = false;
    }

    private readonly IList<IAction> _actionsDone = [];
    
    private float _movementSpent = 0f;

    public void Restore(TurnPhase phase, bool restoringOnlyAbilityAction = false)
    {
        IsPlanning = phase == TurnPhase.Planning;

        if (restoringOnlyAbilityAction)
        {
            var abilityAction = _actionsDone.FirstOrDefault(a => a is AbilityAction);
            if (abilityAction is not null)
                _actionsDone.Remove(abilityAction);

            Updated();
            return;
        }

        _movementSpent = 0f;
        _actionsDone.Clear();
        Updated();
    }

    public void Moved(float value, bool anyMovementRemaining)
    {
        _movementSpent += value;
        if (anyMovementRemaining is false)
            _actionsDone.Add(new MovementDepletedAction());
        
        Updated();
    }

    public void Attacked(AttackType attackType)
    {
        if (attackType.Equals(AttackType.Melee))
            _actionsDone.Add(new MeleeAttackAction());

        if (attackType.Equals(AttackType.Ranged))
            _actionsDone.Add(new RangedAttackAction());
        
        Updated();
    }

    /// <summary>An attack made is taken back (its action given back), if there was one.</summary>
    public void GiveBackAttack(AttackType attackType)
    {
        var attack = _actionsDone.LastOrDefault(action => attackType.Equals(AttackType.Melee)
            ? action is MeleeAttackAction
            : action is RangedAttackAction);
        if (attack is null)
            return;

        _actionsDone.Remove(attack);
        Updated();
    }

    public void UsedAbilityAction()
    {
        _actionsDone.Add(new AbilityAction());   
        
        Updated();
    }
    
    private int GetMeleeAttackActions()
    {
        if (AttacksDisabled || _outOfAmmunition.Contains(AttackType.Melee))
            return 0;

        var maxActions = IsPlanning 
            ? 0
            : Config.MaxMeleeAttackActions;

        if (maxActions is 0)
            return 0;

        var otherActionMade = _actionsDone.Any(a => a is RangedAttackAction or AbilityAction);
        if (otherActionMade)
            return 0;

        var movementDepleted = _actionsDone.Any(a => a is MovementDepletedAction);
        if (IsMinimumMovementExceeded() && movementDepleted 
                                        && Config.MeleeAttackActionAllowedAfterFullMovement is false)
            return 0;
        
        if (IsMinimumMovementExceeded() && Config.MeleeAttackActionAllowedAfterMinimumMovement is false)
            return 0;
        
        return maxActions - _actionsDone.Count(a => a is MeleeAttackAction);
    }

    private int GetRangedAttackActions()
    {
        if (AttacksDisabled || _outOfAmmunition.Contains(AttackType.Ranged))
            return 0;

        var maxActions = IsPlanning 
            ? 0
            : Config.MaxRangedAttackActions;

        if (maxActions is 0)
            return 0;

        var otherActionMade = _actionsDone.Any(a => a is MeleeAttackAction or AbilityAction);
        if (otherActionMade)
            return 0;

        var movementDepleted = _actionsDone.Any(a => a is MovementDepletedAction);
        if (IsMinimumMovementExceeded() && movementDepleted 
                                        && Config.RangedAttackActionAllowedAfterFullMovement is false)
            return 0;
        
        if (IsMinimumMovementExceeded() && Config.RangedAttackActionAllowedAfterMinimumMovement is false)
            return 0;
        
        return maxActions - _actionsDone.Count(a => a is RangedAttackAction);
    }

    private int GetAbilityActions(bool allowedAfterMoving)
    {
        var maxActions = IsPlanning 
            ? Config.MaxAbilitiesInPlanningPhase 
            : Config.MaxAbilitiesInActionPhase;
        
        if (maxActions is 0)
            return 0;

        var otherActionMade = _actionsDone.Any(a => a is MeleeAttackAction or RangedAttackAction);
        if (otherActionMade)
            return 0;

        var movementDepleted = _actionsDone.Any(a => a is MovementDepletedAction);

        if (allowedAfterMoving is false && IsMinimumMovementExceeded() && movementDepleted
            && Config.AbilityActionAllowedAfterFullMovement is false)
            return 0;
        
        if (allowedAfterMoving is false && IsMinimumMovementExceeded()
                                       && Config.AbilityActionAllowedAfterMinimumMovement is false)
            return 0;
        
        return maxActions - _actionsDone.Count(a => a is AbilityAction);
    }

    private bool GetCanMove()
    {
        if (Config.MovementAllowed is false || MovementDisabled)
            return false;

        if (IsPlanning)
            return false;

        var movementDepleted = _actionsDone.Any(a => a is MovementDepletedAction);
        if (movementDepleted)
            return false;

        if (Config.CanMoveAfterAnyAction)
            return true;

        var meleeAttacked = _actionsDone.Any(a => a is MeleeAttackAction);
        if (meleeAttacked && Config.CanMoveAfterMeleeAttackAction is false)
            return false;

        var rangedAttacked = _actionsDone.Any(a => a is RangedAttackAction);
        if (rangedAttacked && Config.CanMoveAfterRangedAttackAction is false)
            return false;
        
        var usedAbility = _actionsDone.Any(a => a is AbilityAction);
        if (usedAbility && Config.CanMoveAfterAbilityAction is false)
            return false;

        return true;
    }

    private bool IsMinimumMovementExceeded()
        => _movementSpent > Config.MinimumAllowedMovement + MovementRules.SearchIncrement;
    
    private interface IAction;
    private class MeleeAttackAction : IAction;
    private class RangedAttackAction : IAction;
    private class AbilityAction : IAction;
    private class MovementDepletedAction : IAction;
}