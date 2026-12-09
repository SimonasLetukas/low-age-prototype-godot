using System;
using System.Linq;
using LowAgeCore.Common;
using LowAgeCore.Players;
using LowAgeCore.Resources;
using LowAgeData.Domain.Common;
using Data = LowAgeData.Domain.Behaviours;

namespace LowAgeCore.Behaviours;

/// <summary>
/// Gives its player resources every planning phase (optionally at a cost), registered as an
/// <see cref="IncomeProvider"/> while the behaviour lasts.
/// </summary>
public class Income : Behaviour, IClassFromBlueprint<Data.Income>
{
    public new Data.Income Blueprint { get; }

    public Income(Data.Income blueprint) : base(blueprint)
    {
        Blueprint = blueprint;
    }

    public IncomeProvider CreateProvider(Guid providerId, Guid entityId, Player player) => new()
    {
        Id = providerId,
        EntityId = entityId,
        Player = player,
        ProviderType = Blueprint.Id,
        ResourcesGained = Blueprint.Resources
            .Select(r => new Payment(r.Resource, (int)r.Amount))
            .ToList(),
        DiminishingReturn = Blueprint.DiminishingReturn,
        InstantUpdate = Blueprint.InstantUpdate,
        Cost = Blueprint.Cost,
        OverflowPayment = Blueprint.OverflowPayment,
        WaitForAvailableStorage = Blueprint.WaitForAvailableStorage
    };
}
