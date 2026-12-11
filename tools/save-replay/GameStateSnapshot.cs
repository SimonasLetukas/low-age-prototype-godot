using System;
using System.Collections.Generic;
using System.Linq;
using Newtonsoft.Json;

/// <summary>
/// Deterministic, perspective-independent description of the shared game state at the end of a save replay. Used to
/// detect behaviour changes (baselines), non-determinism (replay twice) and perspective-dependent rules (replay as
/// each player — such differences would desync multiplayer games). Every collection is sorted and floats are rounded,
/// so the JSON is byte-for-byte stable when the state is the same. Only add fields that are shared between all peers
/// (no local UI/selection/visibility state).
/// </summary>
public static class GameStateSnapshot
{
    public const int FormatVersion = 1;

    /// <summary>
    /// Indented JSON with LF line endings and a trailing newline (baselines are committed; the repo normalizes to LF).
    /// </summary>
    public static string ToJson(object snapshot) =>
        JsonConvert.SerializeObject(snapshot, Formatting.Indented).Replace("\r\n", "\n") + "\n";

    /// <param name="game">The replayed game.</param>
    /// <param name="turns">Turn flow of the replayed game.</param>
    /// <param name="sharedOnly">
    /// Leave out state that is legitimately known only to the owning player: during the (simultaneous, hidden)
    /// planning phase, abilities queued by a player reserve an ability action, mark the actor as working on it and add
    /// build helpers only on that player's client until planning ends. Used to compare replays from different player
    /// perspectives.
    /// </param>
    public static object Capture(GameNode game, Turns turns, bool sharedOnly = false)
    {
        var context = game.Context;
        var hidePlanningIntent = sharedOnly && turns.CurrentPhase.Equals(TurnPhase.Planning);

        return new
        {
            FormatVersion,
            Turn = turns.CurrentTurn,
            Phase = turns.CurrentPhase.ToString(),
            ActorInAction = game.Game.Turns.ActorInAction?.InstanceId,
            InitiativeQueue = turns.CurrentInitiativeQueue.Select(a => a.InstanceId).ToList(),
            Players = Players.Instance.GetAll()
                .OrderBy(p => p.StableId)
                .Select(p => new
                {
                    p.StableId,
                    Team = p.Team.Value,
                    Faction = p.Faction.ToString(),
                    Defeated = game.Game.Defeat.IsDefeated(p),
                    Stockpile = Payments(context.Resources.GetCurrentPlayerStockpile(p)),
                    MaximumIncome = Payments(context.Resources.GetMaximumPlayerIncome(p)),
                    Research = context.Research.GetResearchByPlayer(p).Select(r => r.ToString()).Order().ToList()
                })
                .ToList(),
            Entities = context.Entities.GetEntities()
                // InPlacement/Candidate entities are transient and local to the placing client (with random IDs)
                .Where(e => sharedOnly is false || e.CurrentStateName is not ("InPlacement" or "Candidate"))
                .OrderBy(e => e.InstanceId)
                .Select(e => Entity(e, hidePlanningIntent))
                .ToList()
        };
    }

    private static object Entity(EntityNode entity, bool hidePlanningIntent)
    {
        var actor = entity as ActorNode;
        var unit = entity as UnitNode;

        return new
        {
            Id = entity.InstanceId,
            Blueprint = entity.BlueprintId.ToString(),
            Kind = entity switch { UnitNode => "unit", StructureNode => "structure", ActorNode => "actor", _ => "doodad" },
            Owner = entity.Player?.StableId,
            entity.CreationToken,
            State = entity.CurrentStateName,
            Position = Position(entity.EntityPrimaryPosition),
            Size = Position(entity.EntitySize),
            Rotation = actor?.ActorRotation.ToString(),
            OnHighGround = unit?.IsOnHighGround,
            Flags = entity.CurrentModificationFlags.Select(f => f.ToString()).Order().ToList(),
            Stats = actor?.Stats
                .Select(s => new { Type = s.StatType.ToString(), Current = Round(s.CurrentAmount), Max = s.MaxAmount })
                .OrderBy(s => s.Type)
                .ToList(),
            Attacks = actor?.Attacks
                .Select(a => new
                {
                    Type = a.IsMelee ? "melee" : "ranged",
                    a.Damage, a.MinimumDistance, a.MaximumDistance, a.BonusDamage
                })
                .OrderBy(a => a.Type)
                .ToList(),
            ActionEconomy = actor is null ? null : new
            {
                Melee = actor.ActionEconomy.MeleeAttackActions,
                Ranged = actor.ActionEconomy.RangedAttackActions,
                Ability = hidePlanningIntent ? (int?)null : actor.ActionEconomy.AbilityActions,
                actor.ActionEconomy.CanMove
            },
            Behaviours = entity.Behaviours.GetAll()
                .Select(b => new
                {
                    Id = b.BlueprintId.ToString(),
                    Stacks = b.Stack.Count,
                    EndsAt = b.CurrentDuration.GetText(),
                    b.OwnerActorId
                })
                .OrderBy(b => b.Id).ThenBy(b => b.EndsAt).ThenBy(b => b.OwnerActorId)
                .ToList(),
            Abilities = actor?.Abilities.GetAll()
                .Select(a => new
                {
                    Id = a.Id.ToString(),
                    Cooldown = a.RemainingCooldown.HasCompleted() ? null : a.RemainingCooldown.GetText(),
                    a.Disabled
                })
                .OrderBy(a => a.Id)
                .ToList(),
            WorkingOn = actor?.WorkingOn
                .Where(w => hidePlanningIntent is false || w.Timing.Equals(TurnPhase.Planning) is false)
                .Select(w => $"{w.Ability.Blueprint.Id} ({w.Timing}, consumes action: {w.ConsumesAction})")
                .Order()
                .ToList(),
            Creation = entity.CreationProgress is null ? null : new
            {
                Paid = Payments(entity.CreationProgress.PaidSoFar),
                Total = Payments(entity.CreationProgress.TotalCost),
                Helpers = hidePlanningIntent ? (int?)null : entity.CreationProgress.Helpers.Count
            }
        };
    }

    private static object Position(LowAgeCommon.Vector2Int v) => new { v.X, v.Y };

    private static double Round(float value) => Math.Round(value, 3);

    private static IList<object> Payments(IEnumerable<Payment> payments) => payments
        .GroupBy(p => p.Resource.ToString())
        .OrderBy(g => g.Key)
        .Select(g => (object)new { Resource = g.Key, Amount = g.Sum(p => p.Amount) })
        .ToList();
}
