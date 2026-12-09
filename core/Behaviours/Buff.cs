using LowAgeCore.Common;
using LowAgeCore.Entities;
using Data = LowAgeData.Domain.Behaviours;

namespace LowAgeCore.Behaviours;

/// <summary>
/// Changes an actor's stats while it lasts (initial modifications, restored on end when configured) and/or when it
/// ends (final modifications).
/// </summary>
public class Buff : Behaviour, IClassFromBlueprint<Data.Buff>
{
    public new Data.Buff Blueprint { get; }

    public Buff(Data.Buff blueprint) : base(blueprint)
    {
        Blueprint = blueprint;
    }

    /// <param name="stats">Null when the entity has no stats; modifications then have no effect.</param>
    public void ApplyInitialModifications(ActorStats? stats)
    {
        var applier = new ModificationApplier(stats, Blueprint.RestoreChangesOnEnd);

        foreach (var modification in Blueprint.InitialModifications)
            modification.Accept(applier);
    }

    public void RestoreInitialModifications(ActorStats? stats)
    {
        var restorer = new ModificationRestorer(stats);

        foreach (var modification in Blueprint.InitialModifications)
            modification.Accept(restorer);
    }

    public void ApplyFinalModifications(ActorStats? stats)
    {
        var applier = new ModificationApplier(stats, false);

        foreach (var modification in Blueprint.FinalModifications)
            modification.Accept(applier);
    }
}
