using LowAgeCommon;
using Newtonsoft.Json;

namespace LowAgeCore;

/// <summary>
/// A deterministic description of a game's state as JSON (sorted and rounded, so the same state gives the same text):
/// turn, phase, actor in action, initiative queue, players (resources, research, defeat), entities (owner, state,
/// position, stats, actions, behaviours with their counts, a closing path's lock and whether a mask's provider
/// provides, abilities with their toggles' modes, work, build progress) and reserved tiles. Used to compare peers and
/// replays.
/// </summary>
public static class GameSnapshot
{
    /// <summary>Bump it whenever the format changes.</summary>
    public const int FormatVersion = 5;

    /// <param name="sharedOnly">
    /// Leave out what only a player's own peer knows: during the planning phase the ability action, "working on"
    /// entries and build helpers reserved by queued planning abilities, and always the entities being placed and the
    /// candidates (they exist on their owner's peer only). So are the stockpiles of a game that ended in a planning phase
    /// (a resignation): each player's own peer took what their plans cost, which nobody hears of any more. What is left
    /// must be the same on every peer.
    /// </param>
    public static string Capture(Game game, bool sharedOnly = false)
    {
        var hidePlanningIntent = sharedOnly && game.Turns.CurrentPhase.Equals(TurnPhase.Planning);
        var hideStockpiles = hidePlanningIntent && game.Defeat.IsGameOver;
        var snapshot = new
        {
            FormatVersion,
            Turn = game.Turns.CurrentTurn,
            Phase = game.Turns.CurrentPhase.ToString(),
            ActorInAction = game.Turns.ActorInAction?.InstanceId,
            InitiativeQueue = game.Turns.CurrentInitiativeQueue.Select(actor => actor.InstanceId).ToList(),
            Players = game.Players
                .OrderBy(player => player.StableId)
                .Select(player => new
                {
                    player.StableId,
                    Team = player.Team.Value,
                    Faction = player.Faction.ToString(),
                    Defeated = game.Defeat.IsDefeated(player),
                    Stockpile = hideStockpiles ? null : Payments(game.Resources.GetCurrentPlayerStockpile(player)),
                    MaximumIncome = Payments(game.Resources.GetMaximumPlayerIncome(player)),
                    Research = game.Research.GetResearchByPlayer(player).Select(r => r.ToString()).Order().ToList(),
                    StartedResearch = game.Research.GetStartedByPlayer(player)
                        .OrderBy(id => id.ToString())
                        .Select(id => new { Id = id.ToString(), Paid = Payments(game.Research.GetPaidSoFar(player, id)!) })
                        .ToList()
                })
                .ToList(),
            Entities = game.Entities.All
                .Where(entity => sharedOnly is false
                                 || entity.Lifecycle.State is not (EntityLifecycleState.InPlacement
                                     or EntityLifecycleState.Candidate))
                .OrderBy(entity => entity.InstanceId)
                .Select(entity => Entity(entity, hidePlanningIntent))
                .ToList(),
            Reservations = (game.Map?.Reservations ?? [])
                .Select(reservation => new
                {
                    Tile = Position(reservation.Tile.Position),
                    reservation.Tile.IsHighGroundTile,
                    reservation.Size,
                    For = reservation.For.InstanceId,
                    reservation.Passable,
                    HoverTarget = reservation.HoverTarget.InstanceId
                })
                .OrderBy(reservation => reservation.For)
                .ThenBy(reservation => reservation.Tile.ToString())
                .ToList()
        };

        return JsonConvert.SerializeObject(snapshot, Formatting.Indented).Replace("\r\n", "\n") + "\n";
    }

    private static object Entity(Entity entity, bool hidePlanningIntent)
    {
        var actor = entity as Actor;
        var unit = entity as Unit;

        return new
        {
            Id = entity.InstanceId,
            Blueprint = entity.Blueprint.Id.ToString(),
            Kind = entity switch { Unit => "unit", Structure => "structure", Actor => "actor", _ => "doodad" },
            Owner = entity.Player.StableId,
            entity.CreationToken,
            State = entity.Lifecycle.State.ToString(),
            Position = Position(entity.PrimaryPosition),
            Size = Position(entity.Size),
            Rotation = actor?.Rotation.ToString(),
            OnHighGround = unit?.IsPointOnHighGround,
            Flags = entity.ModificationFlags.Select(flag => flag.ToString()).Order().ToList(),
            Stats = entity.Stats?.Combat
                .Select(stat => new { Type = stat.StatType.ToString(), Current = Round(stat.CurrentAmount),
                    Max = stat.MaxAmount })
                .OrderBy(stat => stat.Type)
                .ToList(),
            Attacks = entity.Stats?.Attacks
                .Select(attack => new
                {
                    Type = attack.IsMelee ? "melee" : "ranged",
                    attack.Damage, attack.MinimumDistance, attack.MaximumDistance, attack.BonusDamage
                })
                .OrderBy(attack => attack.Type)
                .ToList(),
            ActionEconomy = actor is null ? null : new
            {
                Melee = actor.ActionEconomy.MeleeAttackActions,
                Ranged = actor.ActionEconomy.RangedAttackActions,
                Ability = hidePlanningIntent ? (int?)null : actor.ActionEconomy.AbilityActions,
                actor.ActionEconomy.CanMove
            },
            Behaviours = entity.Behaviours
                .Select(behaviour => new
                {
                    Id = behaviour.Blueprint.Id.ToString(),
                    behaviour.Count,
                    EndsAt = behaviour.Duration.GetText(),
                    Opened = behaviour is Ascendable { Blueprint.ClosingEnabled: true } ascendable
                        ? ascendable.Opened
                        : (bool?)null,
                    (behaviour as MaskProvider)?.Provides
                })
                .OrderBy(behaviour => behaviour.Id).ThenBy(behaviour => behaviour.EndsAt)
                .ToList(),
            Abilities = actor?.Abilities
                .Select(ability => new
                {
                    Id = ability.Blueprint.Id.ToString(),
                    Cooldown = ability.Cooldown.HasCompleted() ? null : ability.Cooldown.GetText(),
                    ability.Disabled,
                    On = ability is Toggle toggle ? toggle.IsOn : (bool?)null
                })
                .OrderBy(ability => ability.Id)
                .ToList(),
            WorkingOn = actor?.WorkingOn
                .Where(work => hidePlanningIntent is false || work.Timing.Equals(TurnPhase.Planning) is false)
                .Select(work => $"{work.Ability.Blueprint.Id} ({work.Timing}, consumes action: {work.ConsumesAction})")
                .Order()
                .ToList(),
            Creation = entity.CreationProgress is not { } progress ? null : new
            {
                Paid = Payments(progress.PaidSoFar),
                Total = Payments(progress.TotalCost),
                Helpers = hidePlanningIntent ? (int?)null : progress.Helpers.Count
            }
        };
    }

    private static object Position(Vector2Int v) => new { v.X, v.Y };

    private static double Round(float value) => Math.Round(value, 3);

    private static IList<object> Payments(IEnumerable<Payment> payments) => payments
        .GroupBy(payment => payment.Resource.ToString())
        .OrderBy(group => group.Key)
        .Select(group => (object)new { Resource = group.Key, Amount = group.Sum(payment => payment.Amount) })
        .ToList();
}
