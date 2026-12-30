using LowAgeCommon.Extensions;
using LowAgeData;

namespace LowAgeCore;

/// <summary>
/// <para>
/// Resources of one game: each player's stockpile, the registered income providers (and how much of their cost has
/// been paid), payments, gains and the per-phase income. The caller forwards phase starts and executes the income
/// effects it is notified about.
/// </para>
/// <para>
/// All changes are synchronous and raised through the events below, in the same order they happen.
/// </para>
/// </summary>
public sealed class ResourceLedger : IResourceService
{
    public event Action<Player, IList<Payment>> PlayerResourcesUpdated = delegate { };
    public event Action<Player, IList<Payment>> ResourcesGained = delegate { };
    public event Action<Player, IList<Payment>, bool> ResourcesSpent = delegate { };
    public event Action<IncomeProvider, IList<Payment>> IncomeProviderPaymentUpdated = delegate { };
    public event Action<IncomeProvider> IncomePaidOut = delegate { };

    /// <summary>The providers that gave their resources in the phase's income, told once it is over.</summary>
    private readonly List<IncomeProvider> _paidOut = [];
    
    /// <summary>
    /// An income effect of a stockpiled resource should be executed for the player (see <see cref="StartActionPhase"/>).
    /// </summary>
    public event Action<Player, EffectId> IncomeEffectTriggered = delegate { };

    private readonly Blueprint _blueprint;
    private readonly IReadOnlyList<Player> _players;
    private readonly IGameOptions _options;
    
    public ResourceLedger(Blueprint blueprint, IEnumerable<Player> players, IGameOptions? options = null)
    {
        _blueprint = blueprint;
        _options = options ?? new GameOptions();
        _players = players.ToList();
        _resourceBlueprints = blueprint.Resources.ToDictionary(resource => resource.Id, resource => resource);
        
        InitializePlayers();
    }

    private readonly Dictionary<IncomeProvider, IReadOnlyDictionary<ResourceId, int>> _currentPaymentByIncomeProvider = new();
    private readonly Dictionary<Player, IReadOnlyDictionary<ResourceId, int>> _resourcesStockpiledByPlayer = new();
    private readonly Dictionary<ResourceId, Resource> _resourceBlueprints;
    public string StringifyResources(IList<Payment> resources)
    {
        if (resources.Count == 0)
            return "0 resources";
        
        var result = string.Empty;
        for (var i = 0; i < resources.Count; i++)
        {
            var resource = _resourceBlueprints[resources[i].Resource];
            result += $"{resources[i].Amount} {resource.DisplayName}";
            if (i < resources.Count - 1)
                result += ", ";
        }

        return result;
    }
    
    public IList<Payment> GetConsumableResources(IList<Payment> resources) => resources
        .Select(resource => new { resource, resourceBlueprint = _resourceBlueprints[resource.Resource] })
        .Where(r => r.resourceBlueprint.IsConsumable)
        .Select(r => r.resource)
        .ToList();

    public IList<Payment> GetNonConsumableResources(IList<Payment> resources) => resources
        .Select(resource => new { resource, resourceBlueprint = _resourceBlueprints[resource.Resource] })
        .Where(r => r.resourceBlueprint.IsConsumable is false)
        .Select(r => r.resource)
        .ToList();

    public IList<Payment> GetCurrentPlayerStockpile(Player player) => ResourceCalculator.ToList(
        _resourcesStockpiledByPlayer.GetValueOrDefault(player, new Dictionary<ResourceId, int>()));

    public IList<Payment> GetMaximumPlayerIncome(Player player)
    {
        var playerIncomeProviders = _currentPaymentByIncomeProvider.Keys
            .Where(p => p.Player.Equals(player));
        var result = new Dictionary<ResourceId, int>();
        foreach (var playerIncomeProvider in playerIncomeProviders)
        {
            foreach (var resourceGained in playerIncomeProvider.ResourcesGained)
            {
                result[resourceGained.Resource] = 
                    result.GetValueOrDefault(resourceGained.Resource) + resourceGained.Amount;
            }
        }
        
        return ResourceCalculator.ToList(result);
    }

    public IList<Payment> GetActualPlayerIncome(Player player, float efficiencyFactor, int helpers)
    {
        var playerPaymentByIncomeProvider = _currentPaymentByIncomeProvider
            .Where(p => p.Key.Player.Equals(player))
            .ToDictionary(p => p.Key, p => p.Value);
        
        var contributingIncomeProviders = ResourceCalculator
            .GetContributingIncomeProviders(playerPaymentByIncomeProvider);
        
        var summedResources = ResourceCalculator.GetSummedIncomeProviderResources(
            contributingIncomeProviders.Values, efficiencyFactor, helpers);

        return ResourceCalculator.ToList(summedResources);
    }

    public IList<Payment> GetResourcesStoredAs(ResourceId resource, IList<Payment> stockpile) =>
        ResourceCalculator.ToList(ResourceCalculator.GetResourcesStoredAs(resource, 
            ResourceCalculator.ToDictionary(stockpile), _resourceBlueprints));
    
    public int SimulateProductionLength(IList<Payment> cost, IList<Payment> stockpile, IList<Payment> paidSoFar, 
        float efficiencyFactor)
    {
        var nonConsumableCost = GetNonConsumableResources(cost);
        var turnsNeeded = ResourceCalculator.GetSimulatedProductionLength(
            ResourceCalculator.ToDictionary(nonConsumableCost),
            ResourceCalculator.ToDictionary(stockpile), 
            ResourceCalculator.ToDictionary(paidSoFar),
            efficiencyFactor);

        return turnsNeeded;
    }

    public (IList<Payment> ResourcesSpent, IList<Payment> UpdatedPayment) SimulatePayment(
        IList<Payment> cost, IList<Payment> stockpile, IList<Payment> paidSoFar, float efficiencyFactor)
    {
        var (resourcesSpent, updatedPayment) = ResourceCalculator
            .SimulatePayment(
                ResourceCalculator.ToDictionary(cost), 
                ResourceCalculator.ToDictionary(stockpile), 
                ResourceCalculator.ToDictionary(paidSoFar),
                efficiencyFactor);

        return (ResourceCalculator.ToList(resourcesSpent), 
            ResourceCalculator.ToList(updatedPayment));
    }

    public bool IsPaymentComplete(IList<Payment> cost, IList<Payment> paidSoFar) => ResourceCalculator
        .IsPaymentComplete(
            ResourceCalculator.ToDictionary(cost),
            ResourceCalculator.ToDictionary(paidSoFar));

    public bool CanSubtractResources(IList<Payment> from, IList<Payment> amount) => ResourceCalculator
        .CanSubtractResources(
            ResourceCalculator.ToDictionary(from),
            ResourceCalculator.ToDictionary(amount),
            _resourceBlueprints,
            false);
    
    public IList<Payment> SubtractResources(IList<Payment> from, IList<Payment> amount, bool subtractNonConsumable) => ResourceCalculator
        .ToList(ResourceCalculator.SubtractResources(
            ResourceCalculator.ToDictionary(from), 
            ResourceCalculator.ToDictionary(amount), 
            _resourceBlueprints,
            false,
            subtractNonConsumable));

    private void InitializePlayers()
    {
        var blueprint = _blueprint;
        
        foreach (var player in _players)
        {
            var faction = player.Faction;
            var factionBlueprint = blueprint.Factions.First(f => f.Id.Equals(faction));
            var factionResources = factionBlueprint.AvailableResources;
            var startingResources = new Dictionary<ResourceId, int>();
            
            foreach (var factionResource in factionResources)
            {
                startingResources[factionResource] = 0;
            }
            
            _resourcesStockpiledByPlayer[player] = startingResources;
        }
    }

    private void AddPlayerStartingResources()
    {
        var blueprint = _blueprint;
        foreach (var player in _players)
        {
            var faction = player.Faction;
            var factionBlueprint = blueprint.Factions.First(f => f.Id.Equals(faction));
            var currentPlayerStockpile = _resourcesStockpiledByPlayer[player];
            var newStockpile = new Dictionary<ResourceId, int>();

            foreach (var (resourceId, currentAmount) in currentPlayerStockpile)
            {
                var additionalAmount = GetStartingResourceAmount(factionBlueprint, resourceId);
                newStockpile[resourceId] = currentAmount + additionalAmount;
            }
            
            _resourcesStockpiledByPlayer[player] = newStockpile;
            RaisePlayerResourcesUpdated(player);
        }
    }

    private int GetStartingResourceAmount(Faction factionBlueprint, ResourceId factionResource)
    {
        var startingResource = factionBlueprint.GetStartingSetup(_options.StartingSetup).BonusResources
            .FirstOrDefault(r => r.Resource.Equals(factionResource));

        return startingResource?.Amount ?? 0;
    }

    private IReadOnlyDictionary<ResourceId, int> GetUpdatedStockpileAfterPayingForIncome(
        IEnumerable<IncomeProvider> providers, 
        IReadOnlyDictionary<ResourceId, int> stockpile)
    {
        foreach (var provider in providers)
        {
            var cost = ResourceCalculator.ToDictionary(provider.Cost);
            var paidSoFar = _currentPaymentByIncomeProvider[provider];

            if (ResourceCalculator.IsPaymentComplete(cost, paidSoFar))
                continue;

            var overflowableResources = provider.OverflowPayment 
                ? GetNonConsumableResources(provider.Cost).Select(x => x.Resource).ToHashSet()
                : [];
            var (resourcesSpent, updatedPayment) = ResourceCalculator
                .SimulatePayment(cost, stockpile, paidSoFar, 1, overflowableResources);

            if (ResourceCalculator.TrySubtractResources(stockpile, resourcesSpent, _resourceBlueprints, 
                    false, out var resultingStockpile) is false)
                continue; // Try to pay for the income provider next time

            stockpile = resultingStockpile;
            ResourcesSpent(provider.Player, ResourceCalculator.ToList(resourcesSpent), false);
            
            _currentPaymentByIncomeProvider[provider] = updatedPayment;
            IncomeProviderPaymentUpdated(provider, ResourceCalculator.ToList(updatedPayment));
        }

        return stockpile;
    }
    
    /// <param name="isPayout">The phase's income (the providers that gave are paid out), not a recount on a provider's
    /// change.</param>
    private IReadOnlyDictionary<ResourceId, int> GetUpdatedStockpileAfterIncome(IEnumerable<IncomeProvider> providers, 
        IReadOnlyDictionary<ResourceId, int> stockpile, bool isPayout, IEnumerable<ResourceId>? targetResources = null)
    {
        var paymentsByProviders = providers
            .ToDictionary(p => p, p => _currentPaymentByIncomeProvider[p]);
        
        var (updatedStockpile, usedIncomeProviders) = ResourceCalculator
            .AddResources(stockpile, paymentsByProviders, targetResources ?? stockpile.Keys, _resourceBlueprints);

        var gainedResources = ResourceCalculator.GetSummedIncomeProviderResources(
            usedIncomeProviders.Values, 1, 1);
        if (gainedResources.Any())
        {
            var player = usedIncomeProviders.Keys.First().Player;
            ResourcesGained(player, ResourceCalculator.ToList(gainedResources));
        }
        
        foreach (var usedIncomeProvider in usedIncomeProviders.Keys)
        {
            if (isPayout)
                _paidOut.Add(usedIncomeProvider);
            _currentPaymentByIncomeProvider[usedIncomeProvider] = usedIncomeProvider.OverflowPayment
                ? ResourceCalculator.SubtractResources(
                    _currentPaymentByIncomeProvider[usedIncomeProvider]
                        .Where(r => _resourceBlueprints[r.Key].IsConsumable is false)
                        .ToDictionary(),
                    ResourceCalculator.ToDictionary(usedIncomeProvider.Cost),
                    _resourceBlueprints,
                    false,
                    true)
                : new Dictionary<ResourceId, int>();
            IncomeProviderPaymentUpdated(usedIncomeProvider, 
                ResourceCalculator.ToList(_currentPaymentByIncomeProvider[usedIncomeProvider]));
        }

        return updatedStockpile;
    }
    
    private Dictionary<Player, List<IncomeProvider>> GetProvidersByPlayers() => _currentPaymentByIncomeProvider.Keys
        .OrderBy(p => p.Player.StableId) // Ensure determinism across clients
        .GroupBy(p => p.Player)
        .ToDictionary(g => g.Key, g => g
            .OrderBy(p => p.EntityId) // Ensure determinism across clients
            .ToList());

    private void UpdatePlayerResourcesOnProviderChange(IncomeProvider provider)
    {
        var player = provider.Player;
        var resources = provider.ResourcesGained.Select(r => r.Resource).ToHashSet();
        
        GetProvidersByPlayers().TryGetValue(player, out var providers);
        var affectedProviders = FilterProvidersByResources(providers ?? [], resources);
        
        _resourcesStockpiledByPlayer[player] = GetUpdatedStockpileAfterIncome(
            affectedProviders, _resourcesStockpiledByPlayer[player], false, resources);

        RaisePlayerResourcesUpdated(player);
    }

    private void RaisePaidOut()
    {
        var paidOut = _paidOut.ToList();
        _paidOut.Clear();
        foreach (var provider in paidOut)
            IncomePaidOut(provider);
    }
    
    private static HashSet<IncomeProvider> FilterProvidersByResources(IList<IncomeProvider> providers, 
        IEnumerable<ResourceId> resources)
    {
        var result = new HashSet<IncomeProvider>();

        foreach (var resource in resources)
        {
            foreach (var provider in providers)
            {
                if (provider.ResourcesGained.Any(r => r.Resource.Equals(resource)))
                {
                    result.Add(provider);
                }
            }
        }
        
        return result;
    }
    
    private void RaisePlayerResourcesUpdated(Player player)
    {
        var currentStockpile = ResourceCalculator.ToList(_resourcesStockpiledByPlayer[player]);
        PlayerResourcesUpdated(player, currentStockpile);
    }

    /// <summary>
    /// Pays for and collects income, and adds starting resources on turn 1. Call when a planning phase starts.
    /// </summary>
    public void StartPlanningPhase(int turn)
    {
        var providersByPlayer = GetProvidersByPlayers();

        foreach (var player in _players)
        {
            var providers = providersByPlayer.GetValueOrDefault(player, []);
            
            _resourcesStockpiledByPlayer[player] = GetUpdatedStockpileAfterPayingForIncome(
                providers, _resourcesStockpiledByPlayer[player]);
            
            _resourcesStockpiledByPlayer[player] = GetUpdatedStockpileAfterIncome(
                providers, _resourcesStockpiledByPlayer[player], true);

            RaisePlayerResourcesUpdated(player);
        }

        if (turn == 1)
            AddPlayerStartingResources();

        RaisePaidOut();
    }

    /// <summary>
    /// Raises <see cref="IncomeEffectTriggered"/> for each income effect of each player's stockpiled resources (in
    /// order). Call when an action phase starts.
    /// </summary>
    public void StartActionPhase()
    {
        foreach (var (player, stockpile) in _resourcesStockpiledByPlayer)
        {
            foreach (var (resourceId, amount) in stockpile)
            {
                if (amount == 0)
                    continue;
                
                var resource = _resourceBlueprints[resourceId];
                if (resource.PositiveIncomeEffects.IsEmpty() && resource.NegativeIncomeEffects.IsEmpty())
                    continue;
                
                var effects = amount > 0 
                    ? resource.PositiveIncomeEffects 
                    : resource.NegativeIncomeEffects;

                var count = resource.EffectAmountMultipliedByResourceAmount 
                    ? Math.Abs(amount)
                    : 1;

                for (var i = 0; i < count; i++)
                {
                    foreach (var effectId in effects)
                        IncomeEffectTriggered(player, effectId);
                }
            }
        }
    }

    public void RequestGain(Player player, IList<Payment> resourcesGained)
    {
        var stockpile = _resourcesStockpiledByPlayer[player];
        if (ResourceCalculator.TrySubtractResources(stockpile, 
                ResourceCalculator.ToDictionary(resourcesGained), _resourceBlueprints, true, 
                out var resultingStockpile) is false)
            return;

        ResourcesGained(player, resourcesGained);

        _resourcesStockpiledByPlayer[player] = resultingStockpile;
        RaisePlayerResourcesUpdated(player);
    }

    public void RequestPayment(Player player, IList<Payment> resourcesSpent, bool isRefund)
    {
        var stockpile = _resourcesStockpiledByPlayer[player];
        if (ResourceCalculator.TrySubtractResources(stockpile, 
                ResourceCalculator.ToDictionary(resourcesSpent), _resourceBlueprints, 
                isRefund, out var resultingStockpile) is false)
            return;

        ResourcesSpent(player, resourcesSpent, isRefund);

        _resourcesStockpiledByPlayer[player] = resultingStockpile;
        RaisePlayerResourcesUpdated(player);
    }

    public void RegisterIncomeProvider(IncomeProvider provider)
    {
        _currentPaymentByIncomeProvider[provider] = new Dictionary<ResourceId, int>();
        IncomeProviderPaymentUpdated(provider, 
            ResourceCalculator.ToList(_currentPaymentByIncomeProvider[provider]));
        
        if (provider.InstantUpdate)
            UpdatePlayerResourcesOnProviderChange(provider);
    }
    
    public void UnregisterIncomeProvider(IncomeProvider provider)
    {
        _currentPaymentByIncomeProvider.Remove(provider);
        
        if (provider.InstantUpdate)
            UpdatePlayerResourcesOnProviderChange(provider);
    }
}