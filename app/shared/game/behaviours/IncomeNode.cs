using System.Collections.Generic;
using System.Linq;
using Godot;
using LowAgeCommon.Extensions;
using LowAgeData.Domain.Behaviours;
using LowAgeData.Domain.Common;
using Behaviour = LowAgeCore.Behaviours.Behaviour;
using Income = LowAgeCore.Behaviours.Income;

public partial class IncomeNode : BehaviourNode, INodeFromBlueprint<LowAgeData.Domain.Behaviours.Income>
{
    private const string ScenePath = @"res://app/shared/game/behaviours/IncomeNode.tscn";
    private static IncomeNode Instance() => CachedResources.Instantiate<IncomeNode>(ScenePath);
    public static IncomeNode InstantiateAsChild(LowAgeData.Domain.Behaviours.Income blueprint, Node parentNode, Effects history, 
        EntityNode parentEntity)
    {
        var behaviour = Instance();
        parentNode.AddChild(behaviour);
        behaviour.History = history;
        behaviour.Parent = parentEntity;
        behaviour.SetBlueprint(blueprint);
        return behaviour;
    }
    
    private LowAgeData.Domain.Behaviours.Income Blueprint { get; set; } = null!;
    
    private IncomeProvider _provider = null!;
    private IList<Payment> _currentPayment = null!;

    public void SetBlueprint(LowAgeData.Domain.Behaviours.Income blueprint)
    {
        Blueprint = blueprint;
        base.SetBlueprint(blueprint);
        
        _provider = ((Income)Behaviour).CreateProvider(InstanceId, Parent.InstanceId, Parent.Player);
        
        Context.Resources.RegisterIncomeProvider(_provider);

        EventBus.Instance.IncomeProviderPaymentUpdated += OnIncomeProviderPaymentUpdated;
    }

    public override void _ExitTree()
    {
        Context.Resources.UnregisterIncomeProvider(_provider);
        
        EventBus.Instance.IncomeProviderPaymentUpdated -= OnIncomeProviderPaymentUpdated;
        
        base._ExitTree();
    }

    protected override Behaviour CreateBehaviour() => new Income(Blueprint);

    private void UpdateDescription()
    {
        Description = _currentPayment.IsEmpty()
            ? Blueprint.Description
            : Blueprint.Description + GetCurrentPaymentDescription();
    }

    private string GetCurrentPaymentDescription()
    {
        var result = "\n\nCurrently paid: ";
        for (var i = 0; i < _currentPayment.Count; i++)
        {
            var amount = _currentPayment[i].Amount;
            var resource = Data.Instance.Blueprint.Resources.FirstOrDefault(r => 
                r.Id.Equals(_currentPayment[i].Resource));
            if (resource is null)
                continue;

            result += $"{amount} {resource.DisplayName}";
            if (i < _currentPayment.Count - 1)
                result += ", ";
        }

        return result + ".";
    }
    
    private void OnIncomeProviderPaymentUpdated(IncomeProvider incomeProvider, IList<Payment> updatedPayment)
    {
        if (incomeProvider.Equals(_provider) is false)
            return;

        _currentPayment = updatedPayment;
        UpdateDescription();
    }
}