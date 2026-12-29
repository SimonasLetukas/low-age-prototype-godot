using System;
using System.Collections.Generic;
using System.Linq;
using LowAgeCommon;
using LowAgeCommon.Extensions;

namespace LowAgeCore;

/// <summary>
/// Entity with stats, an action economy and attributes: a <see cref="Unit"/> or a <see cref="Structure"/>.
/// </summary>
public class Actor : Entity, IClassFromBlueprint<Data.Actor>, ITurnActor
{
    /// <summary>Raw damage (after type resolution and interception, before armour) the actor received.</summary>
    public event Action<Actor, Actor, int, DamageType> RawDamageDone = delegate { };

    /// <summary>Damage the actor received, capped at its remaining vitals.</summary>
    public event Action<Actor, Actor, int, DamageType> FinalDamageDone = delegate { };

    public new Data.Actor Blueprint { get; }
    public override ActorStats Stats { get; }
    public ActionEconomy ActionEconomy { get; }
    public IList<ActorAttribute> Attributes => Blueprint.ActorAttributes;
    public IsometricRotation Rotation { get; private set; } = IsometricRotation.BottomRight;


    /// <summary>The actor turned clockwise.</summary>
    public event Action<Actor> Rotated = delegate { };

    /// <summary>An ability was added to the actor.</summary>
    public event Action<Ability> AbilityAdded = delegate { };

    /// <summary>
    /// An ability of the actor was replaced by another, which took its place (see <see cref="ReplaceAbility"/>).
    /// </summary>
    public event Action<Ability, Ability> AbilityReplaced = delegate { };

    /// <summary>
    /// The actor was interrupted: a change of its flags disabled at least one of its abilities that wasn't disabled.
    /// </summary>
    public event Action<Actor> Interrupted = delegate { };

    public IReadOnlyList<Ability> Abilities => _abilities;

    /// <summary>Abilities the actor is working on (with a queued focus).</summary>
    public IList<WorkingOnAbility> WorkingOn { get; } = new List<WorkingOnAbility>();

    private readonly List<Ability> _abilities = [];

    /// <summary>Abilities waiting to be replaced until they have no focus left, in the order asked.</summary>
    private readonly List<(Ability Replaced, Data.Ability By)> _replacements = [];

    private AbilityServices? _services;

    public bool CannotBeHealed => HasModificationFlag(EntityModificationFlag.CannotBeHealed);
    /// <summary>
    /// Every ability of the actor is disabled, its passives included (<see cref="EntityModificationFlag.AbilitiesDisabled"/>,
    /// or <see cref="FullyDisabled"/>).
    /// </summary>
    public bool AbilitiesDisabled => HasModificationFlag(EntityModificationFlag.AbilitiesDisabled) || FullyDisabled;

    /// <summary>
    /// The actor can't act (<see cref="EntityModificationFlag.FullyDisabled"/>): every ability disabled, no attack and no
    /// move of its own (it can still be moved, pushed or dragged), and it sits out the action phase
    /// (<see cref="Initiative"/>, <see cref="LocalPlayer.HasNothingToDo"/>).
    /// </summary>
    public bool FullyDisabled => HasModificationFlag(EntityModificationFlag.FullyDisabled);

    /// <summary>Its attacks may target any team (<see cref="EntityModificationFlag.CanAttackAnyTeam"/>).</summary>
    public bool CanAttackAnyTeam => HasModificationFlag(EntityModificationFlag.CanAttackAnyTeam);

    /// <summary>
    /// Whether the actor's flags disable the ability: every ability with
    /// <see cref="EntityModificationFlag.AbilitiesDisabled"/>; one of the planning phase with
    /// <see cref="EntityModificationFlag.PlanningAbilitiesDisabled"/>; one of the action phase with
    /// <see cref="EntityModificationFlag.ActionAbilitiesDisabled"/> or <see cref="EntityModificationFlag.MustExecuteAttack"/>
    /// (its action may hold only attacks and moves, so not one standing in for an attack). Passives, of a phase of their
    /// own, only by the first.
    /// </summary>
    public bool Disables(Ability ability)
    {
        if (AbilitiesDisabled)
            return true;

        var phase = ability.Blueprint.TurnPhase;
        if (phase.Equals(TurnPhase.Planning))
            return HasModificationFlag(EntityModificationFlag.PlanningAbilitiesDisabled);

        return phase.Equals(TurnPhase.Action)
               && (HasModificationFlag(EntityModificationFlag.ActionAbilitiesDisabled)
                   || (HasModificationFlag(EntityModificationFlag.MustExecuteAttack)
                       && ability is not AttackOverride));
    }

    /// <summary>
    /// The ability limits of the <see cref="ActionEconomy"/> (one ability action per phase when the actor has
    /// abilities for that phase) are configured by the owner once the actor's abilities exist.
    /// </summary>
    public Actor(Data.Actor blueprint, Player player, Guid instanceId) : base(blueprint, player, instanceId)
    {
        Blueprint = blueprint;
        Stats = new ActorStats(blueprint.Statistics);
        ActionEconomy = new ActionEconomy
        {
            Config =
            {
                MaxMeleeAttackActions = Stats.HasMeleeAttack ? 1 : 0,
                MaxRangedAttackActions = Stats.HasRangedAttack ? 1 : 0,
                MovementAllowed = this is Unit
            }
        };
    }

    public virtual void RotateClockwise()
    {
        Rotation = Rotation.RotatedClockwise();
        Rotated(this);
    }

    /// <summary>Turns clockwise until the actor faces the rotation.</summary>
    public void RotateTo(IsometricRotation rotation)
    {
        var turns = Rotation.CountTo(rotation);
        for (var i = 0; i < turns; i++)
            RotateClockwise();
    }

    /// <summary>
    /// Sets the actor up once created: its abilities, the buildables of its passives' on-build behaviours, its build
    /// progress (the first buildable) and its ability actions per phase (one where it has abilities for the phase).
    /// </summary>
    public void Initialize(Blueprint content, AbilityServices services)
    {
        _services = services;
        PopulateAbilities(Blueprint.Abilities, content, services);

        foreach (var passive in _abilities.OfType<Passive>())
        {
            if (passive.OnBuildBehaviour is { } onBuildBehaviour)
                AddOnBuildBehaviour(onBuildBehaviour, content, services.Resources);
        }

        CreationProgress = Behaviours.OfType<Buildable<Ability>>().FirstOrDefault();
        SetAbilityActions();
    }

    /// <summary>
    /// One ability action per phase when the actor has abilities for that phase (those standing in for its attacks take
    /// the attacks' actions).
    /// </summary>
    private void SetAbilityActions()
    {
        ActionEconomy.Config.MaxAbilitiesInActionPhase = 
            _abilities.Any(a => a.Blueprint.TurnPhase.Equals(TurnPhase.Action) && a is not AttackOverride) ? 1 : 0;
        ActionEconomy.Config.MaxAbilitiesInPlanningPhase = 
            _abilities.Any(a => a.Blueprint.TurnPhase.Equals(TurnPhase.Planning)) ? 1 : 0;
    }

    /// <summary>
    /// Replaces the ability with a new one of the blueprint, in its place among the actor's abilities, with what is
    /// left of its cooldown (<see cref="EndsAt.CarryOver"/>). Its executions that arrived still finish as its own:
    /// while it holds such focuses the replacement waits, and happens once it holds none, right after the phase or
    /// action end that emptied its queue (after their countdowns, so the cooldown carried over loses no count). It is
    /// decided on what every peer knows (<see cref="Ability.HoldsSharedFoci"/>), so an activation its player's peer
    /// hasn't sent yet is cancelled and refunded. What it did stays; a passive taken off takes back what its periodic
    /// search applied, and a new passive is born with its owner (<see cref="Ability.LeaveOwner"/>,
    /// <see cref="Ability.JoinOwner"/>).
    /// </summary>
    public void ReplaceAbility(Ability replaced, Data.Ability by)
    {
        if (_abilities.Contains(replaced) is false || _replacements.Any(pending => pending.Replaced == replaced))
            return;

        if (_replacements.Count == 0 && _services?.Notifications is { } notifications)
        {
            notifications.Turns.AfterPhaseEnded += OnAfterPhaseEnded;
            notifications.Turns.AfterActionEnded += OnAfterActionEnded;
        }

        _replacements.Add((replaced, by));
        ReplaceThoseWithoutFoci();
    }

    private void OnAfterPhaseEnded(int turn, TurnPhase phase) => ReplaceThoseWithoutFoci();

    private void OnAfterActionEnded(Actor actor) => ReplaceThoseWithoutFoci();

    private void ReplaceThoseWithoutFoci()
    {
        foreach (var (replaced, by) in _replacements
                     .Where(pending => pending.Replaced.HoldsSharedFoci is false).ToList())
        {
            _replacements.Remove((replaced, by));
            var index = _abilities.IndexOf(replaced);
            if (index < 0)
                continue;

            replaced.LeaveOwner();
            var ability = Ability.Create(by, _services!.Resources);
            ability.Owner = this;
            ability.Services = _services;
            ability.Cooldown.CarryOver(replaced.Cooldown);
            _abilities[index] = ability;
            SetAbilityActions();
            AbilityReplaced(replaced, ability);
            if (_services.Notifications is not null)
                ability.JoinOwner();
            ability.SetDisabled(Disables(ability));
        }

        if (_replacements.Count == 0 && _services?.Notifications is { } notifications)
        {
            notifications.Turns.AfterPhaseEnded -= OnAfterPhaseEnded;
            notifications.Turns.AfterActionEnded -= OnAfterActionEnded;
        }
    }

    /// <summary>Whether the actor has an action left for an attack of the type.</summary>
    public bool CanAttack(AttackType attackType)
        => (attackType.Equals(AttackType.Melee) && ActionEconomy.CanMeleeAttack)
           || (attackType.Equals(AttackType.Ranged) && ActionEconomy.CanRangedAttack);

    /// <summary>
    /// Whether an action of the actor can hold nothing, whatever it does with it: its stats, flags and abilities leave it
    /// no attack, no move of its own and no action-phase ability (<see cref="FullyDisabled"/>, or any other combination,
    /// e.g. one that can neither attack nor move and has no ability for its action). What it has already done, its
    /// targets, ammunition, cooldowns and resources don't count: those are its player's to judge.
    /// </summary>
    public bool ActionHoldsNothing => FullyDisabled
                                      || (MayAttack(AttackType.Melee) is false
                                          && MayAttack(AttackType.Ranged) is false
                                          && MayMove is false
                                          && MayUseActionAbility is false);

    private bool MayAttack(AttackType attackType)
        => HasModificationFlag(EntityModificationFlag.CannotAttack) is false
           && Stats.GetAttack(attackType) is not null
           && OverrideOf(attackType) is not { Disabled: true, Blueprint.FallbackToAttack: false };

    private bool MayMove => this is Unit { Movement.MaxAmount: > 0 }
                            && HasModificationFlag(EntityModificationFlag.MovementDisabled) is false;

    private bool MayUseActionAbility => _abilities.Any(ability => ability is not AttackOverride
                                                                  && ability.Disabled is false
                                                                  && ability.Blueprint.TurnPhase.Equals(TurnPhase.Action));

    /// <summary>The ability standing in for its attack of the type, if any.</summary>
    public AttackOverride? OverrideOf(AttackType attackType) => _abilities.OfType<AttackOverride>()
        .FirstOrDefault(attackOverride => attackOverride.AttackType.Equals(attackType));

    /// <summary>
    /// Whether its attack of the type is aimed at tiles only: an ability aimed at tiles stands in for it and never falls
    /// back to the attack.
    /// </summary>
    public bool AttacksOnlyTiles(AttackType attackType)
        => OverrideOf(attackType) is { TargetsTiles: true, Blueprint.FallbackToAttack: false };

    /// <summary>
    /// The tiles where the actor can use its attack of the type: those the attack reaches, or those the ability standing
    /// in for it covers (with both, where it falls back to the attack).
    /// </summary>
    public IList<Tile> GetAttackableTiles(AttackType attackType, GameMap map)
    {
        if (OverrideOf(attackType) is not { } attackOverride)
            return GetAttackTargetTiles(attackType, map);

        var covered = attackOverride.GetCoveredTiles(map);
        return attackOverride.Blueprint.FallbackToAttack
            ? covered.Union(GetAttackTargetTiles(attackType, map)).ToList()
            : covered;
    }

    /// <summary>
    /// The tiles the actor's attack of the type reaches: both ground levels at each position within the
    /// attack's distance (none without such an attack).
    /// </summary>
    public virtual IList<Tile> GetAttackTargetTiles(AttackType attackType, GameMap map)
    {
        var attack = Stats.GetAttack(attackType);
        if (attack is null)
            return [];

        var skip = Math.Max(attack.MinimumDistance - 1, 0);
        var positions = new Circle(attack.MaximumDistance, skip).ToPositions(this, map.Size);

        var found = new List<Tile>();
        foreach (var position in positions)
        {
            if (map.Grid.GetTile(position, true) is { } highGroundTile)
                found.Add(highGroundTile);

            if (map.Grid.GetTile(position, false) is { } lowGroundTile)
                found.Add(lowGroundTile);
        }

        return found;
    }

    /// <summary>Its abilities stop listening to the game, then the actor does.</summary>
    protected override void LeaveGame()
    {
        foreach (var ability in _abilities)
            ability.Detach();

        if (_replacements.Count > 0 && _services?.Notifications is { } notifications)
        {
            notifications.Turns.AfterPhaseEnded -= OnAfterPhaseEnded;
            notifications.Turns.AfterActionEnded -= OnAfterActionEnded;
        }
        _replacements.Clear();

        base.LeaveGame();
    }

    /// <summary>Its action economy is restored for the phase.</summary>
    protected override void OnPhaseStarted(TurnPhase phase)
    {
        RestoreActionEconomy(phase, false);
        base.OnPhaseStarted(phase);
    }

    /// <summary>Being built, the actor starts with minimal vitals that grow with the build progress.</summary>
    public override void SetCost(IList<Payment> cost)
    {
        base.SetCost(cost);
        Stats.SetStartingVitals(Lifecycle.HasCost);
    }

    /// <summary>
    /// The actor's birth: its buildables are taken off, its creation progress cleared, its base vision restored and its
    /// passives' on-birth effects activated.
    /// </summary>
    protected override void OnCompleted()
    {
        foreach (var buildable in Behaviours.OfType<Buildable<Ability>>().ToList())
            DetachBehaviour(buildable);

        CreationProgress = null;

        Stats.RestoreBaseVision();

        foreach (var passive in Abilities.OfType<Passive>())
            passive.OnActorBirth(this);
    }

    /// <summary>The attack types it has too little ammunition for follow its ammunition (<see cref="Ammunition"/>).</summary>
    public void RefreshAmmunition() => ActionEconomy.AttackTypesOutOfAmmunition = Behaviours.OfType<Ammunition>()
        .Where(ammunition => ammunition.IsBeingDestroyed is false && ammunition.IsShort)
        .SelectMany(ammunition => ammunition.Blueprint.AmmunitionAttackTypes)
        .ToHashSet();

    /// <summary>
    /// The actor's flags, re-evaluated on every change: abilities disabled as <see cref="Disables"/> says (disabling
    /// cancels their activations; disabling one raises <see cref="Interrupted"/>), attacks with
    /// <see cref="EntityModificationFlag.CannotAttack"/>, moves with <see cref="EntityModificationFlag.MovementDisabled"/>,
    /// both with <see cref="FullyDisabled"/>.
    /// </summary>

    protected override void OnModificationFlagsChanged()
    {
        var interrupted = false;
        foreach (var ability in _abilities)
        {
            var wasDisabled = ability.Disabled;
            ability.SetDisabled(Disables(ability));
            interrupted |= wasDisabled is false && ability.Disabled;
        }

        ActionEconomy.AttacksDisabled = HasModificationFlag(EntityModificationFlag.CannotAttack) || FullyDisabled;
        ActionEconomy.MovementDisabled = HasModificationFlag(EntityModificationFlag.MovementDisabled) || FullyDisabled;

        if (interrupted)
            Interrupted(this);
    }

    /// <summary>
    /// While being built, the actor grows its vitals with its creation progress and completes with it.
    /// </summary>
    protected override void OnCreationProgressChanged(Buildable<Ability>? previous, Buildable<Ability>? current)
    {
        if (previous is not null)
        {
            previous.ProgressUpdated -= OnCreationProgressUpdated;
            previous.Completed -= OnCreationProgressCompleted;
        }

        if (current is not null)
        {
            current.ProgressUpdated += OnCreationProgressUpdated;
            current.Completed += OnCreationProgressCompleted;
        }
    }

    private void OnCreationProgressUpdated(int deltaGainedHealth, int deltaGainedShields)
        => Stats.GainCreationProgress(deltaGainedHealth, deltaGainedShields);

    private void OnCreationProgressCompleted() => Complete();

    /// <summary>
    /// Adds the actor's abilities from their blueprints (each once, in the order of the content's abilities; types
    /// that are not implemented yet are skipped).
    /// </summary>
    public void PopulateAbilities(IEnumerable<AbilityId> abilityIds, Blueprint content, AbilityServices services)
    {
        foreach (var blueprint in content.Abilities.Join(abilityIds.Distinct(), ability => ability.Id, id => id,
                     (ability, _) => ability))
        {
            if (blueprint is not (Data.Build or Data.Instant or Data.Passive or Data.Research or Data.Target
                or Data.Toggle))
                continue;

            var ability = Ability.Create(blueprint, services.Resources);
            ability.Owner = this;
            ability.Services = services;
            _abilities.Add(ability);
            AbilityAdded(ability);
            if (services.Notifications is not null)
                ability.Attach();
        }
    }

    public Ability? GetAbility(AbilityId id) => _abilities.FirstOrDefault(a => a.Blueprint.Id.Equals(id));

    /// <summary>
    /// The actor starts working on an ability (once per ability, timing and whether it consumed the action).
    /// </summary>
    /// <returns>Whether it was not working on it like this yet.</returns>
    public bool AddWorkingOnAbility(Ability ability, TurnPhase timing, bool consumesAction)
    {
        var workingOn = new WorkingOnAbility
        {
            Ability = ability,
            Timing = timing,
            ConsumesAction = consumesAction
        };

        if (WorkingOn.Contains(workingOn))
            return false;

        WorkingOn.Add(workingOn);
        return true;
    }

    public void RemoveWorkingOnAbility(Ability ability)
    {
        foreach (var workingOnAbility in WorkingOn.ToList().Where(w => w.Ability.Equals(ability)))
            WorkingOn.Remove(workingOnAbility);
    }

    /// <summary>
    /// The actor is about to be replaced by one of the blueprint: what it works on with an ability that one has too waits
    /// for it (<see cref="TakeOverWork"/>) instead of being cancelled as this one goes.
    /// </summary>
    public void KeepWorkFor(Data.Actor replacement)
    {
        foreach (var ability in _abilities)
            ability.WorkIsTakenOver = replacement.Abilities.Contains(ability.Blueprint.Id);
    }

    /// <summary>
    /// Goes on with what the actor it replaced worked on (<see cref="KeepWorkFor"/>), with the same abilities of its own:
    /// their activations as they are (what they paid and built so far), the action they took taken from it too.
    /// </summary>
    public void TakeOverWork(Actor replaced)
    {
        foreach (var from in replaced._abilities.Where(ability => ability.WorkIsTakenOver))
        {
            if (GetAbility(from.Blueprint.Id) is not { } ability)
                continue;

            ability.TakeOverWork(from);
            foreach (var work in replaced.WorkingOn.Where(work => ReferenceEquals(work.Ability, from)).ToList())
            {
                replaced.WorkingOn.Remove(work);
                if (AddWorkingOnAbility(ability, work.Timing, work.ConsumesAction) && work.ConsumesAction
                    && ActionEconomy.AbilityActions > 0)
                    ActionEconomy.UsedAbilityAction();
            }
        }
    }

    /// <summary>
    /// Restores the actor's actions for the phase (or only its ability action), unless it is not completed yet or
    /// works on an ability that consumed its action.
    /// </summary>
    public void RestoreActionEconomy(TurnPhase phase, bool restoringOnlyAbilityAction)
    {
        var restoreActionAllowed = Lifecycle.IsCompleted && WorkingOn.All(x => x.ConsumesAction is false);
        if (restoreActionAllowed)
            ActionEconomy.Restore(phase, restoringOnlyAbilityAction);
    }

    /// <summary>
    /// The behaviours it would have were it born now, where it stands: those its passives' on-birth effects would apply
    /// to it, with the passives these turn its abilities into (<see cref="ModifyAbility"/>, e.g. by a research its player
    /// has), and those applied by the initial effects of the buffs among them, through any chain of effects. Nothing
    /// changes (a dry run). For showing what an entity will be before it is there.
    /// </summary>
    public IReadOnlyList<Data.Behaviour> PreviewBirth()
    {
        var dryRun = new DryRun();
        try
        {
            foreach (var passive in _abilities.OfType<Passive>())
                passive.SimulateBirth(dryRun);

            var bornInto = new HashSet<AbilityId>();
            for (var i = 0; i < dryRun.Modified.Count; i++)
            {
                var (of, into) = dryRun.Modified[i];
                if (ReferenceEquals(of, this) is false || bornInto.Add(into.Id) is false
                    || Ability.Create(into, _services!.Resources) is not Passive passive)
                    continue;

                passive.Owner = this;
                passive.Services = _services;
                passive.SimulateBirth(dryRun);
            }

            var started = new HashSet<BehaviourId>();
            while (dryRun.Applied.FirstOrDefault(applied => ReferenceEquals(applied.To, this)
                                                            && started.Contains(applied.Behaviour.Id) is false) is
                   { Behaviour: { } behaviour, By: { } by })
            {
                started.Add(behaviour.Id);
                foreach (var effectId in behaviour is Data.Buff buff ? buff.InitialEffects : [])
                {
                    var chain = new EffectChain(by, effectId, [this], Player, this);
                    if (chain.ValidateLast().IsValid)
                        chain.ExecuteLast();
                }
            }

            return dryRun.Applied.Where(applied => ReferenceEquals(applied.To, this))
                .Select(applied => applied.Behaviour).Distinct().ToList();
        }
        finally
        {
            dryRun.Restore();
        }
    }

    /// <inheritdoc/>
    /// <remarks>Its own player too.</remarks>
    public override bool GivesVisionTo(Player player) => Player.Equals(player) || base.GivesVisionTo(player);

    /// <summary>The actor was healed (by the given amount).</summary>
    public event Action<Actor, int> Healed = delegate { };

    /// <returns>The amount that could actually be healed, or null when the actor cannot be healed or has no such
    /// stat.</returns>
    public int? Heal(int amount, bool isShields)
    {
        var healed = CannotBeHealed ? null : Stats.Heal(amount, isShields);
        if (healed is not null)
            Healed(this, healed.Value);

        return healed;
    }

    /// <summary>
    /// An attack of the given type from the attacker: its attack damage (in a preview, plus its on-hit damage and what the
    /// attacked target's reactions to it would deal, see <see cref="Entity.SimulateAttackedDamage"/>).
    /// </summary>
    /// <remarks>
    /// A preview (simulation) runs the same pipeline but leaves the actor as it was: damage interceptions it uses are
    /// given back afterwards and don't end their behaviours.
    /// </remarks>
    /// <param name="hit">In a preview, the actor the attack hits, whose damage this one shares (the attacker's on-hit
    /// effects are validated on it); by default this one.</param>
    public (int Damage, bool IsLethal) ReceiveAttack(Actor attacker, AttackType attackType, bool isSimulation,
        Actor? hit = null)
    {
        if (isSimulation is false)
            return AbsorbDamage(attacker, GetAttackDamage(attacker, attackType, false).Amount, false, false);

        var interceptionsLeft = Behaviours.OfType<InterceptDamage>()
            .Select(interceptor => (Interceptor: interceptor, interceptor.InterceptionsLeft))
            .ToList();
        try
        {
            var simulatedOnHitDamage = attacker.SimulateOnHitDamage(attackType, hit ?? this, this);
            var simulatedReactionDamage = (hit ?? this).SimulateAttackedDamage(attacker, this);
            var (attackDamage, _) = GetAttackDamage(attacker, attackType, true);
            return AbsorbDamage(attacker, attackDamage + simulatedOnHitDamage + simulatedReactionDamage, false, true);
        }
        finally
        {
            foreach (var (interceptor, left) in interceptionsLeft)
                interceptor.RestoreInterceptionsLeft(left);
        }
    }

    /// <summary>
    /// The actor (or something sharing damage with it) fell from high ground: half its maximum vitals as pure damage.
    /// </summary>
    public void TakeFallDamage()
    {
        var vitalsAmount = Stats.HasShields
            ? Stats.Shields!.MaxAmount + Stats.Health!.MaxAmount
            : Stats.Health?.MaxAmount ?? 0;
        var (damage, _) = GetDamage(this, vitalsAmount / 2, DamageType.Pure, true, false);
        AbsorbDamage(this, damage, false, false);
    }

    /// <summary>
    /// The preview of an attack of the type from the attacker on this actor, for each actor it would hurt: this one and
    /// those sharing its damage (<see cref="Entity.HitReaches"/>), in that order, each with its attack damage, the
    /// attacker's on-hit damage and what this actor's reactions to the attack would deal (e.g. a mark consumed), resolved
    /// against itself, and whether that would destroy it; then what the attacker's ammunition for the attack type would
    /// deal (<see cref="Ammunition"/>, a dry run of its on-hit effects), added to the actors already there. Where an
    /// ability stands in for the attack, that ability's damage instead (this actor's first).
    /// </summary>
    public IReadOnlyList<(Actor Actor, int Damage, bool IsLethal)> PreviewAttack(Actor attacker, AttackType attackType)
    {
        if (attacker.OverrideOf(attackType) is { } attackOverride
            && (attackOverride.ValidateAttackOn(this).IsValid || attackOverride.Blueprint.FallbackToAttack is false))
            return attackOverride.PreviewDamageTo(this)
                .OrderByDescending(pair => pair.Key.Equals(this))
                .Select(pair => (pair.Key, pair.Value.Damage, pair.Value.IsLethal))
                .ToList();

        var ammunitions = Combat.AmmunitionsFor(attacker, attackType);
        var preview = ammunitions.All(ammunition => ammunition.Blueprint.ApplyOriginalAttackToTarget)
            ? HitReaches()
                .Select(actor => (actor, actor.ReceiveAttack(attacker, attackType, true, this)))
                .Select(pair => (pair.actor, pair.Item2.Damage, pair.Item2.IsLethal))
                .ToList()
            : [];
        if (ammunitions.Count == 0)
            return preview;

        var reached = preview.Select(entry => entry.actor).ToHashSet();
        var dryRun = new DryRun();
        try
        {
            foreach (var chain in ammunitions.SelectMany(ammunition => ammunition.OnHitChains(this, reached)))
            {
                chain.DryRun = dryRun;
                if (chain.ValidateLast().IsValid)
                    chain.ExecuteLast();
            }
        }
        finally
        {
            dryRun.Restore();
        }

        foreach (var (actor, (damage, isLethal)) in dryRun.Damage)
        {
            var index = preview.FindIndex(entry => entry.actor.Equals(actor));
            if (index < 0)
            {
                preview.Add((actor, damage, isLethal));
                continue;
            }

            var total = preview[index].Damage + damage;
            preview[index] = (actor, total,
                preview[index].IsLethal || isLethal || total >= actor.Stats.GetCurrentVitals(false));
        }

        return preview;
    }

    /// <summary>
    /// Extra damage this actor's passive on-hit effects would deal with an attack of the type on the target (for
    /// attack previews): those valid on it, resolved against the actor hurt (the target by default, or an actor sharing
    /// its damage).
    /// </summary>
    public int SimulateOnHitDamage(AttackType attackType, Actor target, Actor? hurt = null) => Abilities.OfType<Passive>()
        .Select(passive => passive.GetValidOnHitDamageEffects(attackType, target))
        .Sum(damageEffects => damageEffects.Sum(damageEffect => damageEffect.ApplyDamage(this, hurt ?? target, true)));

    /// <summary>
    /// Damage of a type from a source: resolved, intercepted and reduced by armour, then absorbed.
    /// </summary>
    /// <param name="dealtWith">The stats it is dealt with (for a type taking the source's attack damage), when not the
    /// source's own (e.g. those a doodad copied from it).</param>
    public (int Damage, bool IsLethal) ReceiveDamage(Actor source, int amount, DamageType type,
        bool ignoreArmour, bool ignoreShields, bool isSimulation, ActorStats? dealtWith = null)
    {
        var (finalAmount, finalType) = GetDamage(source, amount, type, ignoreArmour, isSimulation, dealtWith);

        if (isSimulation is false)
        {
            var currentVitals = Stats.GetCurrentVitals(ignoreShields);
            var finalDamageAmount = finalAmount > currentVitals ? currentVitals : finalAmount;
            FinalDamageDone(this, source, (int)finalDamageAmount, finalType);
        }

        return AbsorbDamage(source, finalAmount, ignoreShields, isSimulation);
    }

    /// <summary>
    /// Takes the damage on shields, then health; destroys the actor when its health is gone. A simulation only
    /// tells whether it would be lethal.
    /// </summary>
    public (int Damage, bool IsLethal) AbsorbDamage(Actor source, int amount, bool ignoreShields, bool isSimulation)
    {
        if (isSimulation)
            return Stats.SimulateDamage(amount, ignoreShields);

        var isDepleted = Stats.AbsorbDamage(amount, ignoreShields);
        if (Stats.HasHealth is false)
            return (0, false);

        if (isDepleted)
            Destroy(source);

        return (0, false);
    }

    /// <summary>
    /// Damage after type resolution, interception by the actor's behaviours (each once, the damage resolved again
    /// after an interception that deals a special type instead) and armour; notifies the damage dealt
    /// (<see cref="RawDamageDone"/>) unless it is a preview.
    /// </summary>
    public (int Amount, DamageType Type) GetDamage(Actor from, int damage, DamageType type, bool ignoreArmour,
        bool isSimulation, ActorStats? dealtWith = null)
    {
        var (initialAmount, initialType) = ResolveDamageType(damage, type, from, dealtWith);
        var (interceptedAmount, interceptedType) = InterceptDamage(initialAmount, initialType, from, isSimulation);
        var (adjustedAmount, adjustedType) = ResolveDamageType(interceptedAmount, interceptedType, from, dealtWith);

        if (isSimulation is false)
            RawDamageDone(this, from, adjustedAmount, adjustedType);

        var amountAfterArmour = Stats.ResolveArmour(adjustedAmount, adjustedType, ignoreArmour);
        return (amountAfterArmour, adjustedType);
    }

    /// <summary>
    /// Resolves special damage types (current/override/target melee or ranged) with the raw attack damage of the
    /// source (or of the stats it is dealt with) or of this actor against this actor's attributes: not intercepted, not
    /// reduced by armour and not dealt itself, so resolving has no side effects.
    /// </summary>
    public (int Amount, DamageType Type) ResolveDamageType(int damage, DamageType type, Actor from,
        ActorStats? dealtWith = null) =>
        DamageTypeResolver.Resolve(damage, type,
            attackType => GetRawAttackDamage(dealtWith ?? from.Stats, attackType),
            attackType => GetRawAttackDamage(Stats, attackType));

    /// <summary>
    /// The attack damage of the stats' attack of the type against this actor's attributes, before interception and armour;
    /// 0 when they have no such attack.
    /// </summary>
    private int GetRawAttackDamage(ActorStats stats, AttackType attackType)
    {
        var attack = stats.GetAttack(attackType);
        return attack is null ? 0 : ActorStats.GetAttackDamage(attack, Attributes);
    }

    private (int Amount, DamageType Type) GetAttackDamage(Actor from, AttackType attackType, bool isSimulation)
    {
        var attack = attackType.Equals(AttackType.Melee) ? from.Stats.MeleeAttack : from.Stats.RangedAttack;
        if (attack is null)
            return (0, DamageType.Pure);

        var damage = ActorStats.GetAttackDamage(attack, Attributes);
        var damageType = attackType.Equals(AttackType.Melee) ? DamageType.Melee : DamageType.Ranged;

        var finalDamage = GetDamage(from, damage, damageType, attack.IgnoresArmour, isSimulation);

        var currentVitals = (Stats.Shields?.CurrentAmount ?? 0) + (Stats.Health?.CurrentAmount ?? 0);
        var finalDamageAmount = finalDamage.Amount > currentVitals ? currentVitals : finalDamage.Amount;
        if (isSimulation is false)
            FinalDamageDone(this, from, (int)finalDamageAmount, finalDamage.Type);
        return finalDamage;
    }

    /// <summary>
    /// The actor's damage-intercepting behaviours in turn (those with multiplied amounts last); each sees the damage
    /// resolved again.
    /// </summary>
    private (int Amount, DamageType Type) InterceptDamage(int damage, DamageType type, Actor from,
        bool isSimulation)
    {
        var interceptDamageBehaviours = Behaviours.OfType<InterceptDamage>()
            .OrderBy(i => i.HasMultiplication())
            .ToList();

        if (interceptDamageBehaviours.Count == 0)
            return (damage, type);

        var currentDamage = damage;
        var currentType = type;
        foreach (var interceptDamage in interceptDamageBehaviours)
        {
            var (resolvedDamage, resolvedType) = ResolveDamageType(currentDamage, currentType, from);
            (currentDamage, currentType) = interceptDamage.Resolve(resolvedDamage, resolvedType, from, this,
                isSimulation);
        }

        return (currentDamage, currentType);
    }
}
