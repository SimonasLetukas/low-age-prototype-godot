namespace LowAgeBalance;

/// <summary>
/// What a fighter sees of a fight: both sides' actors, how far they are from each other and can reach, and what strikes
/// would do. Distances are in steps (a diagonal one counts as one).
/// </summary>
public sealed class Side(Peer me)
{
    public static readonly Data.AttackType[] AttackTypes = [Data.AttackType.Melee, Data.AttackType.Ranged];

    public Game Game => me.Game;
    public LocalPlayer Player => me.LocalPlayer;

    /// <summary>The own side's actors on the map.</summary>
    public List<Actor> Friends { get; } = On(me.Game, me.Player, true);

    public List<Actor> Foes { get; } = On(me.Game, me.Player, false);

    private static List<Actor> On(Game game, Player player, bool own) => game.Entities.All.OfType<Actor>()
        .Where(actor => actor.Lifecycle.IsOnEveryPeer && actor.Lifecycle.IsBeingDestroyed is false
                                                      && player.Team.IsAllyTo(actor.Player.Team) == own)
        .ToList();

    #region Distances

    /// <summary>The steps between two areas (1: next to each other).</summary>
    public static int Gap(Area one, Area other) => Math.Max(
        Between(one.Start.X, one.Size.X, other.Start.X, other.Size.X),
        Between(one.Start.Y, one.Size.Y, other.Start.Y, other.Size.Y));

    private static int Between(int one, int oneSize, int other, int otherSize)
        => Math.Max(0, Math.Max(other - (one + oneSize - 1), one - (other + otherSize - 1)));

    public static Area AreaOf(Entity entity) => new(entity.PrimaryPosition, entity.Size);

    public static Area AreaAt(Entity entity, Vector2Int position) => new(position, entity.Size);

    /// <summary>The steps from the area to the nearest foe.</summary>
    public int NearestFoe(Area from) => Foes.Count == 0 ? int.MaxValue : Foes.Min(foe => Gap(from, AreaOf(foe)));

    /// <summary>From how far the actor can hurt someone in its next action: it walks and strikes, or steps and shoots.</summary>
    public static int ReachOf(Actor actor)
    {
        var rules = actor.ActionEconomy.Config;
        var movement = actor is Unit unit ? (int)unit.Movement.MaxAmount : 0;
        var step = Math.Min(movement, rules.MinimumAllowedMovement);
        var melee = actor.Stats.MeleeAttack is { } strike && IsWorthwhile(actor, Data.AttackType.Melee)
            ? (rules.MeleeAttackActionAllowedAfterMinimumMovement ? movement : step) + strike.MaximumDistance
            : 0;
        var ranged = actor.Stats.RangedAttack is { } shot
            ? (rules.RangedAttackActionAllowedAfterMinimumMovement ? movement : step) + shot.MaximumDistance
            : 0;
        return Math.Max(melee, ranged);
    }

    /// <summary>Whether the attack is more than a last resort next to the actor's other one.</summary>
    public static bool IsWorthwhile(Actor actor, Data.AttackType type)
        => actor.Stats.GetAttack(type) is { } attack
           && AttackTypes.All(other => actor.Stats.GetAttack(other) is not { } better || attack.Damage * 2 >= better.Damage);

    #endregion

    #region What strikes are worth

    /// <summary>How much the entity counts: by its vitals and what it deals, so prices don't matter.</summary>
    public static float WeightOf(Entity entity)
    {
        var vitals = (entity.Stats?.Health?.MaxAmount ?? 0) + (entity.Stats?.Shields?.MaxAmount ?? 0);
        var damage = entity is Actor actor
            ? AttackTypes.Select(type => actor.Stats.GetAttack(type)).Max(attack => attack is null ? 0 : attack.Damage)
            : 0;
        return MathF.Sqrt(Math.Max(1, vitals) * Math.Max(1, damage));
    }

    public static float MostVitalsOf(Entity entity)
        => (entity.Stats?.Health?.MaxAmount ?? 0) + (entity.Stats?.Shields?.MaxAmount ?? 0);

    public static float VitalsOf(Entity entity)
        => (entity.Stats?.Health?.CurrentAmount ?? 0) + (entity.Stats?.Shields?.CurrentAmount ?? 0);

    /// <summary>
    /// What the damage is worth to the player: half of what an entity counts goes with its vitals, half with its death;
    /// their own losses count against it.
    /// </summary>
    public float WorthOf(IEnumerable<(Entity Entity, int Damage, bool IsLethal)> damage) => damage.Sum(hit =>
    {
        var (entity, amount, isLethal) = hit;
        var maximum = Math.Max(1, (entity.Stats?.Health?.MaxAmount ?? 0) + (entity.Stats?.Shields?.MaxAmount ?? 0));
        var worth = WeightOf(entity) * (0.5f * Math.Min(amount, VitalsOf(entity)) / maximum + (isLethal ? 0.5f : 0));
        return Game.Perspective!.Team.IsAllyTo(entity.Player.Team) ? -worth : worth;
    });

    public float WorthOfAttack(Actor attacker, Entity target, Data.AttackType type)
    {
        if (target.AimedAt.Vitals is not { } vitals || attacker.Stats.GetAttack(type) is null)
            return 0;

        var worth = WorthOf(vitals.PreviewAttack(attacker, type));
        // An ability standing in for it that does nothing at once (it aims, it heats up) hits later, maybe
        return worth == 0 && attacker.OverrideOf(type) is not null
            ? WorthOf([(target, PlainDamage(attacker, target, type), false)]) / 2
            : worth;
    }

    /// <summary>What the attack does by its numbers, whatever stands in for it.</summary>
    public static int PlainDamage(Actor attacker, Entity target, Data.AttackType type)
    {
        if (attacker.Stats.GetAttack(type) is not { } attack)
            return 0;

        var bonus = attack.BonusTo is { } trait && target is Actor { Blueprint: var hit } && hit.ActorAttributes.Contains(trait)
            ? attack.BonusDamage
            : 0;
        var armour = type.Equals(Data.AttackType.Melee) ? target.Stats?.MeleeArmour : target.Stats?.RangedArmour;
        return Math.Max(1, (int)(attack.Damage + bonus - (armour?.MaxAmount ?? 0)));
    }

    /// <summary>
    /// What the foes could take from the unit if it stood there until it acts again: each foe that reaches it strikes
    /// once, at any of those it reaches.
    /// </summary>
    public float Danger(Unit unit, Vector2Int at)
    {
        if (_threats.TryGetValue(unit, out var threats) is false)
            _threats[unit] = threats = Foes.Where(foe => foe.ActionHoldsNothing is false).Select(foe =>
            {
                var strike = -AttackTypes.Select(type => WorthOfAttack(foe, unit, type)).Min();
                var reach = ReachOf(foe);
                var others = Friends.Count(friend => friend.Equals(unit) is false
                                                     && Gap(AreaOf(friend), AreaOf(foe)) <= reach);
                return (AreaOf(foe), reach, strike / (1 + others));
            }).ToList();

        var place = AreaAt(unit, at);
        var danger = 0f;
        foreach (var (from, reach, strike) in threats)
            if (Gap(place, from) <= reach)
                danger += strike;
        return danger;
    }

    /// <summary>What each foe could take from a unit, and from how far.</summary>
    private readonly Dictionary<Unit, List<(Area From, int Reach, float Strike)>> _threats = [];

    #endregion
}
