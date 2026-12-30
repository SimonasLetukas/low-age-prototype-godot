namespace LowAgeCore;

/// <summary>
/// One-way flow of an entity: <see cref="EntityLifecycleState.InPlacement"/> → <see cref="EntityLifecycleState.Candidate"/>
/// → <see cref="EntityLifecycleState.Placed"/> → <see cref="EntityLifecycleState.Completed"/>, plus whether it can be
/// placed, whether it still has to be paid for and whether it is being destroyed.
/// </summary>
public class EntityLifecycle
{
    public EntityLifecycleState State { get; private set; } = EntityLifecycleState.InPlacement;
    public bool CanBePlaced { get; private set; }
    public bool HasCost { get; private set; } = true;
    public bool IsBeingDestroyed { get; private set; }

    public bool IsCandidate => State is EntityLifecycleState.Candidate;
    public bool IsCompleted => State is EntityLifecycleState.Completed;

    /// <summary>
    /// Whether every peer has the entity: one being placed, or waiting for the server to confirm it, is only on its
    /// player's.
    /// </summary>
    public bool IsOnEveryPeer => State is EntityLifecycleState.Placed or EntityLifecycleState.Completed;

    /// <summary>
    /// A candidate, or any entity with a valid location, can be placed; anything else has to be destroyed.
    /// </summary>
    public bool IsReadyToBePlaced => State is EntityLifecycleState.Candidate || CanBePlaced;

    public void StartPlacement()
    {
        State = EntityLifecycleState.InPlacement;
        CanBePlaced = false;
    }

    public void SetPlacementValidity(bool canBePlaced) => CanBePlaced = canBePlaced;

    public CandidateResult TryBecomeCandidate()
    {
        if (State is not EntityLifecycleState.InPlacement)
            return CandidateResult.NotInPlacement;

        if (CanBePlaced is false)
            return CandidateResult.InvalidPlacement;

        State = EntityLifecycleState.Candidate;
        CanBePlaced = true;
        return CandidateResult.Accepted;
    }

    /// <summary>
    /// Placement confirmed by the server: the entity becomes a valid candidate regardless of its local state.
    /// </summary>
    public void ForceCandidate()
    {
        CanBePlaced = true;
        State = EntityLifecycleState.Candidate;
    }

    public void MarkPlaced() => State = EntityLifecycleState.Placed;

    public void MarkCompleted() => State = EntityLifecycleState.Completed;

    public void RemoveCost() => HasCost = false;

    /// <returns>False when the entity is already being destroyed.</returns>
    public bool TryBeginDestroy()
    {
        if (IsBeingDestroyed)
            return false;

        IsBeingDestroyed = true;
        return true;
    }

    public enum CandidateResult
    {
        Accepted,
        NotInPlacement,
        InvalidPlacement,
    }
}
