using System;
using LowAgeData.Domain.Common;
using Amount = LowAgeCore.Common.Amount;

/// <summary>
/// Adapter of a core <see cref="Amount"/>: resolves which actor a multiplier's target location refers to in the
/// effect chain, the core does the calculation.
/// </summary>
public class AmountNode
{
    public static AmountNode Build(LowAgeData.Domain.Common.Amount amount) => new(amount);

    private Amount Amount { get; }

    private AmountNode(LowAgeData.Domain.Common.Amount amount)
    {
        Amount = new Amount(amount);
    }

    public float GetResolvedAmount(float currentAmount, Effects history, EntityNode? initiatorEntity,
        EntityNode? targetEntity)
    {
        var result = Amount.Resolve(currentAmount, StatsAt(history, initiatorEntity, targetEntity));

        if (Log.DebugEnabled)
            Log.Info(nameof(AmountNode), nameof(GetResolvedAmount),
                $"Resolved {nameof(result)} '{result}', flat '{Amount.Blueprint.Flat}', " +
                $"{nameof(currentAmount)} '{currentAmount}', {nameof(initiatorEntity)} '{initiatorEntity}', " +
                $"{nameof(targetEntity)} '{targetEntity}'.");

        return result;
    }

    /// <summary>
    /// Stats of the actor a multiplier's target location refers to in the effect chain (null when it is no actor).
    /// </summary>
    public static Func<Location, ActorStats?> StatsAt(Effects history, EntityNode? initiatorEntity,
        EntityNode? targetEntity) => target =>
        GetEntity(target, history, initiatorEntity, targetEntity) is ActorNode actor ? actor.StatBlock : null;

    private static EntityNode? GetEntity(Location target, Effects history, EntityNode? initiatorEntity,
        EntityNode? targetEntity) => target switch
    {
        _ when target.Equals(Location.Self) => initiatorEntity ?? history.Last.InitiatorEntity,
        _ when target.Equals(Location.Entity) => targetEntity,
        _ when target.Equals(Location.Source) => history.SourceEntityOrNull ?? initiatorEntity,
        _ when target.Equals(Location.Origin) => history.OriginEntityOrNull ?? initiatorEntity,
        _ => targetEntity
    };
}
