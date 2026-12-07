using System.Collections.Generic;
using LowAgeData.Domain.Common;
using LowAgeData.Domain.Resources;
using LowAgeCore.Players;

namespace LowAgeCore.Resources;

/// <summary>
/// Resource stockpiles, income, payments and payment calculations. Implemented by <see cref="ResourceLedger"/>.
/// </summary>
public interface IResourceService
{
    // Commands
    void RequestPayment(Player player, IList<Payment> payment, bool isRefund);
    void RequestGain(Player player, IList<Payment> resourcesGained);
    void RegisterIncomeProvider(IncomeProvider provider);
    void UnregisterIncomeProvider(IncomeProvider provider);
    
    // Queries
    string StringifyResources(IList<Payment> resources);
    IList<Payment> GetConsumableResources(IList<Payment> resources);
    IList<Payment> GetNonConsumableResources(IList<Payment> resources);
    IList<Payment> GetCurrentPlayerStockpile(Player player);
    IList<Payment> GetMaximumPlayerIncome(Player player);
    IList<Payment> GetActualPlayerIncome(Player player, float efficiencyFactor, int helpers);
    IList<Payment> GetResourcesStoredAs(ResourceId resource, IList<Payment> stockpile);
    int SimulateProductionLength(IList<Payment> cost, IList<Payment> stockpile, IList<Payment> paidSoFar,
        float efficiencyFactor);
    (IList<Payment> ResourcesSpent, IList<Payment> UpdatedPayment) SimulatePayment(IList<Payment> cost,
        IList<Payment> stockpile, IList<Payment> paidSoFar, float efficiencyFactor);
    bool IsPaymentComplete(IList<Payment> cost, IList<Payment> paidSoFar);
    bool CanSubtractResources(IList<Payment> from, IList<Payment> amount);
    IList<Payment> SubtractResources(IList<Payment> from, IList<Payment> amount, bool subtractNonConsumable);
}
