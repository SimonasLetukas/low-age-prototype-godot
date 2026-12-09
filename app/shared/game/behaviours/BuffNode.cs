using System.Collections.Generic;
using System.Linq;
using Godot;
using LowAgeData.Domain.Behaviours;
using LowAgeData.Domain.Effects;
using Newtonsoft.Json;
using Behaviour = LowAgeCore.Behaviours.Behaviour;
using Buff = LowAgeCore.Behaviours.Buff;

public partial class BuffNode : BehaviourNode, INodeFromBlueprint<LowAgeData.Domain.Behaviours.Buff>
{
    private const string ScenePath = @"res://app/shared/game/behaviours/BuffNode.tscn";
    private static BuffNode Instance() => CachedResources.Instantiate<BuffNode>(ScenePath);
    public static BuffNode InstantiateAsChild(LowAgeData.Domain.Behaviours.Buff blueprint, Node parentNode, Effects history, 
        EntityNode parentEntity)
    {
        var behaviour = Instance();
        parentNode.AddChild(behaviour);
        behaviour.History = history;
        behaviour.Parent = parentEntity;
        behaviour.SetBlueprint(blueprint);
        return behaviour;
    }
    
    private LowAgeData.Domain.Behaviours.Buff Blueprint { get; set; } = null!;

    public void SetBlueprint(LowAgeData.Domain.Behaviours.Buff blueprint)
    {
        Blueprint = blueprint;
        base.SetBlueprint(blueprint);

        AddModificationFlags();
        
        HandleInitialModifications();
        HandleEffects(Blueprint.InitialEffects);
    }

    protected override Behaviour CreateBehaviour() => new Buff(Blueprint);

    private Buff Buff => (Buff)Behaviour;

    private ActorStats? ParentStats => (Parent as ActorNode)?.StatBlock;

    protected override void EndBehaviour(bool triggersOnDeathBehaviours)
    {
        if (IsBeingDestroyed)
            return;
        
        if (Log.DebugEnabled)
            Log.Info(nameof(BuffNode), nameof(EndBehaviour), ToString());
        
        RemoveModificationFlags();
        
        if (Blueprint.RestoreChangesOnEnd)
            RestoreInitialModifications();

        if (triggersOnDeathBehaviours)
        {
            HandleFinalModifications();
            HandleEffects(Blueprint.FinalEffects);
        }
        
        base.EndBehaviour(triggersOnDeathBehaviours);
    }

    private void AddModificationFlags()
    {
        foreach (var flag in Blueprint.ModificationFlags)
        {
            Parent.AddModificationFlag(flag);
        }
    }

    private void RemoveModificationFlags()
    {
        foreach (var flag in Blueprint.ModificationFlags)
        {
            Parent.RemoveModificationFlag(flag);
        }
    }

    private void HandleInitialModifications()
    {
        Buff.ApplyInitialModifications(ParentStats);
    }

    private void RestoreInitialModifications()
    {
        if (Log.DebugEnabled)
            Log.Info(nameof(BuffNode), nameof(RestoreInitialModifications), 
                $"{this} restoring modifications '{JsonConvert.SerializeObject(Blueprint.InitialModifications)}'.");
        
        Buff.RestoreInitialModifications(ParentStats);
    }
    
    private void HandleFinalModifications()
    {
        if (Log.DebugEnabled)
            Log.Info(nameof(BuffNode), nameof(HandleFinalModifications), 
                $"{this} adding final modifications '{JsonConvert.SerializeObject(Blueprint.FinalModifications)}'.");
        
        Buff.ApplyFinalModifications(ParentStats);
    }
}