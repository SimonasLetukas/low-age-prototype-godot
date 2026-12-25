using System;
using System.Linq;

namespace LowAgeCore;

/// <summary>
/// Gives its player resources every planning phase (optionally at a cost), registered as an
/// <see cref="IncomeProvider"/> while the behaviour lasts; with <see cref="Data.Income.Payouts"/>, it ends once it has
/// given them that many times (counted when the ledger pays it out, on every peer alike).
/// </summary>
public class Income : Behaviour, IClassFromBlueprint<Data.Income>
{
    public new Data.Income Blueprint { get; }

    public Income(Data.Income blueprint) : base(blueprint)
    {
        Blueprint = blueprint;
    }

    /// <summary>The income provider registered for the game (once started in it).</summary>
    public IncomeProvider? Provider { get; private set; }

    /// <summary>How many times it has given its resources.</summary>
    public int PaidOut { get; private set; }

    /// <summary>Registers its income provider for the owner's player (and counts its payouts).</summary>
    public override void StartInGame(GameNotifications notifications)
    {
        Provider = CreateProvider(Guid.NewGuid(), Owner.InstanceId, Owner.Player);
        notifications.Resources.IncomePaidOut += OnIncomePaidOut;
        notifications.Resources.RegisterIncomeProvider(Provider);
    }

    /// <summary>Its income provider is unregistered, then it stops listening.</summary>
    protected override void LeaveGame(GameNotifications notifications)
    {
        notifications.Resources.IncomePaidOut -= OnIncomePaidOut;
        if (Provider is not null)
            notifications.Resources.UnregisterIncomeProvider(Provider);
        base.LeaveGame(notifications);
    }

    private void OnIncomePaidOut(IncomeProvider provider)
    {
        if (provider.Equals(Provider) is false || IsBeingDestroyed)
            return;

        PaidOut++;
        if (PaidOut >= Blueprint.Payouts)
            OnDurationEnded();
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
