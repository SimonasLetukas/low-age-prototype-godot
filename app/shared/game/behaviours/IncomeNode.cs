using System.Collections.Generic;
using System.Linq;
using Godot;
using LowAgeCommon.Extensions;
using Income = LowAgeCore.Income;

public partial class IncomeNode : BehaviourNode
{
    private const string ScenePath = @"res://app/shared/game/behaviours/IncomeNode.tscn";
    public static IncomeNode InstantiateAsChild(Core.Income behaviour, Node parentNode, EntityNode parentEntity) 
        => InstantiateAsChild<IncomeNode>(ScenePath, behaviour, parentNode, parentEntity);

    private Data.Income Blueprint => ((Income)Behaviour).Blueprint;
    

    private IncomeProvider _provider = null!;
    private IList<Payment> _currentPayment = null!;

    public override void OnStarted()
    {
        _provider = ((Income)Behaviour).CreateProvider(InstanceId, Parent.InstanceId, Parent.Player);
        
        Context.Resources.RegisterIncomeProvider(_provider);

        Context.Resources.IncomeProviderPaymentUpdated += OnIncomeProviderPaymentUpdated;
    }

    public override void _ExitTree()
    {
        // Runs when the view is freed (end of the frame) on purpose; moves into the core's destruction processing, see
        // docs/claude/core-entity-model.md "Follow-ups".
        Context.Resources.UnregisterIncomeProvider(_provider);
        
        Context.Resources.IncomeProviderPaymentUpdated -= OnIncomeProviderPaymentUpdated;
        
        base._ExitTree();
    }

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
            var resource = ContentData.Instance.Blueprint.Resources.FirstOrDefault(r => 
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