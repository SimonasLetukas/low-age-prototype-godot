using System.Collections.Generic;
using System.Linq;

namespace LowAgeCore;

/// <summary>
/// Modifies the owners of the entity targets: player flags (e.g. losing the game) and resources gained.
/// </summary>
public class ModifyPlayer : Effect, IClassFromBlueprint<Data.ModifyPlayer>
{
    public new Data.ModifyPlayer Blueprint { get; }

    public ModifyPlayer(Data.ModifyPlayer blueprint, EffectChain history, IList<ITarget> initialTargets,
        Player initiatorPlayer, Entity? initiatorEntity)
        : base(blueprint, history, initialTargets, initiatorPlayer, initiatorEntity)
    {
        Blueprint = blueprint;
    }

    public override bool Execute()
    {
        if (IsValidated is false)
            return false;

        var players = new HashSet<Player>();
        foreach (var target in FoundTargets)
        {
            if (target is not Entity entity)
                continue;

            players.Add(entity.Player);
        }

        foreach (var player in players)
        {
            ResolveFlagFor(player);
            ResolveResourceModificationFor(player);
        }

        return true;
    }

    protected override IList<IFilterItem> GetFilters() => [];

    private void ResolveFlagFor(Player player)
    {
        foreach (var flag in Blueprint.ModifyFlags)
        {
            if (flag.Equals(PlayerModificationFlag.GameLost))
                Context.Host.RaiseGameLost(player);
        }
    }

    private void ResolveResourceModificationFor(Player player)
    {
        var resourcesGained = Blueprint.ResourceModifications
            .Select(r => new Payment(r.Resource, (int)r.Amount))
            .ToList();

        Context.Resources.RequestGain(player, resourcesGained);
    }
}
