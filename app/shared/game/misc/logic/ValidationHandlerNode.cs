using System.Collections.Generic;
using System.Linq;

/// <summary>
/// Adapter of the core <see cref="ValidationHandler"/> for node targets and the app's effect chain: maps the targets
/// to core targets and runs result validators' search effects in the chain.
/// </summary>
public class ValidationHandlerNode
{
    public static ValidationHandlerNode Validate(IList<Validator> validators, GameContext context) 
        => new(validators, context);

    private readonly ValidationHandler _handler;
    private IList<ITargetable>? _targetSource;

    private ValidationHandlerNode(IList<Validator> validators, GameContext context)
    {
        _handler = ValidationHandler.Validate(validators, context.Resources, context.Research, 
            ContentData.Instance.Blueprint);
    }
    
    public ValidationHandlerNode With(Player playerSource)
    {
        _handler.With(playerSource);
        return this;
    }

    public ValidationHandlerNode With(IEnumerable<ITargetable> targetSource)
    {
        _targetSource = targetSource.ToList();
        _handler.With(_targetSource.ToCore());
        return this;
    }

    public ValidationHandlerNode With(Effects effectHistorySource)
    {
        _handler.With(effectHistorySource, validator => SearchResult(validator, effectHistorySource));
        return this;
    }

    public ValidationResult Handle() => _handler.Handle();

    public ValidationHandler ToCore() => _handler;

    /// <summary>
    /// Runs a result validator's search effect from the chain's latest effect; null when it is no search used for
    /// validators.
    /// </summary>
    public IList<ITarget>? SearchResult(ResultValidator validator, Effects effectHistory)
    {
        var effect = new Effects(
            effectHistory, 
            validator.SearchEffect, 
            _targetSource ?? [], 
            effectHistory.Last.InitiatorPlayer, 
            effectHistory.Last.InitiatorEntity).Last;
        
        if (effect is not SearchNode searchEffect || searchEffect.UsedForValidator is false)
            return null;

        return searchEffect.FoundTargets.ToCore();
    }
}
