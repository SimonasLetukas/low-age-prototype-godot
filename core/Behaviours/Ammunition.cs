namespace LowAgeCore;

/// <summary>
/// Ammunition for its actor's attacks of some types: it starts full, an attack of those types needs at least what a hit
/// uses (otherwise its actor has no attack action of that type, see <see cref="ActionEconomy.AttackTypesOutOfAmmunition"/>),
/// and each such attack uses it, then runs its on-hit effects on the target, initiated by its actor. Its effects and the
/// attack's own hit are one area hit (<see cref="EffectChain.ReachedByAttack"/>); the attack's own hit is left out when
/// <see cref="Data.Ammunition.ApplyOriginalAttackToTarget"/> is off. A reload gives back what it recovers, up to its
/// maximum (<see cref="Reload"/>).
/// </summary>
public class Ammunition : Behaviour, IClassFromBlueprint<Data.Ammunition>
{
    public new Data.Ammunition Blueprint { get; }

    /// <summary>What it holds: full when it starts.</summary>
    public int Amount { get; private set; }

    public Ammunition(Data.Ammunition blueprint) : base(blueprint)
    {
        Blueprint = blueprint;
        Amount = blueprint.MaxAmmunitionAmount;
    }

    /// <summary>What it holds (see <see cref="Behaviour.Count"/>).</summary>
    public override int Count => Amount;

    /// <summary>Whether it is used by its actor's attacks of the type.</summary>
    public bool IsFor(AttackType attackType) => Blueprint.AmmunitionAttackTypes.Contains(attackType);

    /// <summary>Whether it holds less than an attack uses.</summary>
    public bool IsShort => Amount < Blueprint.AmmunitionAmountLostOnHit;

    /// <summary>Its actor's attack actions follow what it holds from the start.</summary>
    public override void StartInGame(GameNotifications notifications) => (Owner as Actor)?.RefreshAmmunition();

    /// <summary>Its actor's attack actions no longer follow it, then it stops listening.</summary>
    protected override void LeaveGame(GameNotifications notifications)
    {
        (Owner as Actor)?.RefreshAmmunition();
        base.LeaveGame(notifications);
    }

    /// <summary>An attack of its types was made: it loses what a hit uses (never below nothing).</summary>
    public void Use() => SetAmount(Amount - Blueprint.AmmunitionAmountLostOnHit);

    /// <summary>It gets back what a reload recovers, up to its maximum.</summary>
    public void Reload() => SetAmount(Amount + Blueprint.AmmunitionRecoveredOnReload);

    /// <summary>
    /// The chains of its on-hit effects on the attack's target, continuing the chain that applied it, initiated by its
    /// actor; an area's damage in them counts the actors the attack's own hit reached as reached.
    /// </summary>
    public IList<EffectChain> OnHitChains(Entity target, IReadOnlySet<Entity> reachedByAttack)
        => Blueprint.OnHitEffects
            .Select(effectId => new EffectChain(History!, effectId, [target], Owner.Player, Owner)
            {
                ReachedByAttack = reachedByAttack
            })
            .ToList();

    /// <summary>Its on-hit effects run on the attack's target (see <see cref="OnHitChains"/>).</summary>
    public void Hit(Entity target, IReadOnlySet<Entity> reachedByAttack)
    {
        foreach (var chain in OnHitChains(target, reachedByAttack))
        {
            if (chain.ValidateLast().IsValid)
                chain.ExecuteLast();
        }
    }

    private void SetAmount(int amount)
    {
        var clamped = Math.Clamp(amount, 0, Blueprint.MaxAmmunitionAmount);
        if (clamped == Amount)
            return;

        Amount = clamped;
        (Owner as Actor)?.RefreshAmmunition();
        RaiseCountChanged();
    }
}
