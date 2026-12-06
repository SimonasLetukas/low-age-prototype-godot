using System;
using System.Collections.Generic;
using Godot;
using LowAgeCommon;
using LowAgeData.Domain.Common;
using LowAgeData.Domain.Researches;
using LowAgeData.Domain.Resources;
using MultipurposePathfinding;

/// <summary>
/// Transitional façade over the current game's <see cref="GameContext"/> (core refactor step 2b). The members keep
/// their old names and delegate types so existing callers work unchanged; every call resolves against the context at
/// call time. New code should take the <see cref="GameContext"/> (or the specific service interface) explicitly
/// instead — this class goes away once all callers do.
/// </summary>
public partial class GlobalRegistry : Node
{
    public static GlobalRegistry Instance = null!;
    
    public override void _EnterTree()
    {
        base._EnterTree();
        
        // In _EnterTree (not _Ready): autoloads enter the tree before the main scene, but are readied after it, and
        // Game._EnterTree already needs this instance.
        // ReSharper disable once NullCoalescingConditionIsAlwaysNotNullAccordingToAPIContract
        Instance ??= this;
    }

    /// <summary>
    /// The context of the game currently in the scene tree. Throws outside of a game.
    /// </summary>
    public GameContext Context => _context 
        ?? throw new InvalidOperationException($"No game is running: {nameof(GameContext)} is not available.");

    private GameContext? _context;

    public void SetContext(GameContext context) => _context = context;

    public void ClearContext(GameContext context)
    {
        if (ReferenceEquals(_context, context))
            _context = null;
    }

    #region Resolvers (forwarding to Context)

    public Guid GameId => Context.Session.GameId;
    public Vector2Int MapSize => Context.Session.MapSize;
    public Func<bool> GetLoadingSavedGame => () => Context.Session.LoadingSavedGame;
    public Func<Guid, EntityNode?> GetEntityById => id => Context.Entities.GetEntityById(id);
    public Func<IEnumerable<EntityNode>> GetEntities => () => Context.Entities.GetEntities();
    public Func<TurnPhase> GetCurrentPhase => () => Context.Turns.CurrentPhase;
    public Func<ActorNode?> GetActorInAction => () => Context.Turns.ActorInAction;
    public Func<Vector2Int, Vector2> GetGlobalPositionFromMapPosition 
        => position => Context.Map.GetGlobalPositionFromMapPosition(position);
    public Func<IList<Vector2Int>, bool, IList<Tiles.TileInstance?>> GetTiles 
        => (at, isHighGround) => Context.Map.GetTiles(at, isHighGround);
    public Func<IList<Vector2Int>, IList<Tiles.TileInstance?>> GetHighestTiles => at => Context.Map.GetHighestTiles(at);
    public Func<Vector2Int, bool, Tiles.TileInstance?> GetTile 
        => (at, isHighGround) => Context.Map.GetTile(at, isHighGround);
    public Func<Point, Tiles.TileInstance?> GetTileFromPoint => point => Context.Map.GetTile(point);
    public Func<ICollection<Tiles.TileInstance>> GetRevealedTilesByAllPlayers => () => Context.Map.RevealedTilesByAllPlayers;
    public Func<IList<Payment>, string> StringifyResources => resources => Context.Resources.StringifyResources(resources);
    public Func<IList<Payment>, IList<Payment>> GetConsumableResources 
        => resources => Context.Resources.GetConsumableResources(resources);
    public Func<IList<Payment>, IList<Payment>> GetNonConsumableResources 
        => resources => Context.Resources.GetNonConsumableResources(resources);
    public Func<Player, IList<Payment>> GetCurrentPlayerStockpile 
        => player => Context.Resources.GetCurrentPlayerStockpile(player);
    public Func<Player, IList<Payment>> GetMaximumPlayerIncome 
        => player => Context.Resources.GetMaximumPlayerIncome(player);
    public Func<Player, float, int, IList<Payment>> GetActualPlayerIncome 
        => (player, efficiencyFactor, helpers) => Context.Resources.GetActualPlayerIncome(player, efficiencyFactor, helpers);
    public Func<ResourceId, IList<Payment>, IList<Payment>> GetResourcesStoredAs 
        => (resource, stockpile) => Context.Resources.GetResourcesStoredAs(resource, stockpile);
    public Func<IList<Payment>, IList<Payment>, IList<Payment>, float, int> SimulateProductionLength 
        => (cost, stockpile, paidSoFar, efficiencyFactor) 
            => Context.Resources.SimulateProductionLength(cost, stockpile, paidSoFar, efficiencyFactor);
    public Func<IList<Payment>, IList<Payment>, IList<Payment>, float, (IList<Payment> ResourcesSpent, IList<Payment> UpdatedPayment)> SimulatePayment 
        => (cost, stockpile, paidSoFar, efficiencyFactor) 
            => Context.Resources.SimulatePayment(cost, stockpile, paidSoFar, efficiencyFactor);
    public Func<IList<Payment>, IList<Payment>, bool> IsPaymentComplete 
        => (cost, paidSoFar) => Context.Resources.IsPaymentComplete(cost, paidSoFar);
    public Func<IList<Payment>, IList<Payment>, bool> CanSubtractResources 
        => (from, amount) => Context.Resources.CanSubtractResources(from, amount);
    public Func<IList<Payment>, IList<Payment>, bool, IList<Payment>> SubtractResources 
        => (from, amount, subtractNonConsumable) => Context.Resources.SubtractResources(from, amount, subtractNonConsumable);
    public Func<Player, HashSet<ResearchId>> GetResearchByPlayer => player => Context.Research.GetResearchByPlayer(player);
    public Func<ResearchId, Research> GetResearchById => id => Context.Research.GetResearchById(id);
    public Dictionary<PassiveNode, HashSet<EntityNode>> TrackedEntitiesByPassiveAbility 
        => Context.TrackedEntitiesByPassiveAbility;
    
    #endregion Resolvers (forwarding to Context)
}
