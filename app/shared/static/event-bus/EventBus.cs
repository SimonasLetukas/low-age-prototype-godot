using System;
using System.Collections.Generic;
using Godot;
using LowAgeCommon;
using MultipurposePathfinding;

/// <summary>
/// Used to pass around events globally when wiring them directly is not an option
/// </summary>
public partial class EventBus : Node
{
    #region Singleton

    public static EventBus Instance = null!;
    
    public override void _Ready()
    {
        base._Ready();
        
        // ReSharper disable once ConditionIsAlwaysTrueOrFalseAccordingToNullableAPIContract
        if (Instance is null)
        {
            Instance = this;
        }
    }

    #endregion Singleton

    #region Events

    public event Action<UnitNode, float> UnitMoved = delegate { };
    public void RaiseUnitMoved(UnitNode unit, float movementSpent) => UnitMoved(unit, movementSpent);

    #endregion Events
}