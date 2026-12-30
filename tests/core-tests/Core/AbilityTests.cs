using FluentAssertions;
using LowAgeCommon;
using EndsAt = LowAgeData.EndsAt;

namespace LowAgeTests.Core;

using Ability = LowAgeCore.Ability;

/// <summary>
/// Core ability state and the core ability validator items.
/// </summary>
public class AbilityTests
{
    private static readonly Data.ResearchDefinition PoisonedSlits = new(new ResearchId("test-poisoned-slits"),
        "Poisoned Slits", "", FactionId.Revelators);

    /// <summary>Revelators start with 3 scraps; the research needed below exists.</summary>
    private static readonly Blueprint Content = new TestContent()
        .With(new Data.Faction(FactionId.Revelators, "", "", [ResourceId.Scraps, ResourceId.Celestium],
            TestBlueprints.Start([], new Payment(ResourceId.Scraps, 3))))
        .With(PoisonedSlits)
        .Build();

    private readonly ResourceLedger _resources = new(Content, [CoreTestData.Revelators]);
    private readonly ResearchState _research = new(Content, [CoreTestData.Revelators]);

    private Ability Create(EndsAt? cooldown = null, IList<Payment>? cost = null) => new(
        new Data.Instant(new AbilityId("test-ability"), TurnPhase.Action, "Test", "", [],
            cooldown: cooldown, cost: cost),
        _resources);

    [Fact]
    public void New_ShouldSplitTheCost_AndHaveACompletedCooldown()
    {
        var sut = Create(EndsAt.EndOf.Next.ActionPhase,
            [new Payment(ResourceId.Scraps, 3), new Payment(ResourceId.Celestium, 2)]);

        sut.ConsumableCost.Should().ContainSingle().Which.Resource.Should().Be(ResourceId.Scraps);
        sut.NonConsumableCost.Should().ContainSingle().Which.Resource.Should().Be(ResourceId.Celestium);
        sut.Cooldown.HasCompleted().Should().BeTrue();
        sut.Blueprint.Id.Should().Be(new AbilityId("test-ability"));
    }

    [Fact]
    public void StartCooldown_ShouldBlockActivation_UntilItCompletes()
    {
        var sut = Create(EndsAt.EndOf.This.ActionPhase);
        var validator = new AbilityValidator.CooldownCompleted { Cooldown = sut.Cooldown };

        sut.StartCooldown();
        validator.Validate().IsValid.Should().BeFalse();
        validator.Validate().Message.Should().Contain("remaining: end of 1 action phases");

        sut.Cooldown.OnPhaseEnded(TurnPhase.Action);
        validator.Validate().IsValid.Should().BeTrue();
    }

    [Fact]
    public void SetDisabled_ShouldToggleDisabled()
    {
        var sut = Create();

        sut.SetDisabled(true);
        sut.Disabled.Should().BeTrue();
        sut.SetDisabled(false);
        sut.Disabled.Should().BeFalse();
    }

    [Fact]
    public void Validator_ShouldReturnTheFirstFailure()
    {
        var result = AbilityValidator.With([
            new AbilityValidator.CorrectTurnPhase
                { CurrentTurnPhase = TurnPhase.Action, RequiredTurnPhase = TurnPhase.Action, IsRequeued = false },
            new AbilityValidator.TargetWithinArea
                { AvailablePositions = [new Vector2Int(1, 1)], TargetPositions = [new Vector2Int(2, 2)] },
            new AbilityValidator.CorrectTurnPhase
                { CurrentTurnPhase = TurnPhase.Planning, RequiredTurnPhase = TurnPhase.Action, IsRequeued = false },
        ]).Validate();

        result.Message.Should().Be("Target must be within the allowed range.");
    }

    [Fact]
    public void CorrectTurnPhase_ShouldAllowRequeuedActivations_InAnyPhase()
    {
        new AbilityValidator.CorrectTurnPhase
                { CurrentTurnPhase = TurnPhase.Planning, RequiredTurnPhase = TurnPhase.Action, IsRequeued = true }
            .Validate().IsValid.Should().BeTrue();
    }

    [Fact]
    public void ActorHasEnoughAction_ShouldNeedAnAbilityAction_UnlessRequeuedOrNotNeeded()
    {
        var economy = new ActionEconomy();
        economy.Restore(TurnPhase.Action, false);
        economy.UsedAbilityAction();

        new AbilityValidator.ActorHasEnoughAction { ActionEconomy = economy, AllowedAfterMoving = false, ActionNeeded = true, IsRequeued = false }
            .Validate().IsValid.Should().BeFalse();
        new AbilityValidator.ActorHasEnoughAction { ActionEconomy = economy, AllowedAfterMoving = false, ActionNeeded = true, IsRequeued = true }
            .Validate().IsValid.Should().BeTrue();
        new AbilityValidator.ActorHasEnoughAction { ActionEconomy = economy, AllowedAfterMoving = false, ActionNeeded = false, IsRequeued = false }
            .Validate().IsValid.Should().BeTrue();
    }

    [Fact]
    public void HasEnoughConsumableResources_ShouldCheckTheStockpile()
    {
        IList<Payment> cost = [new Payment(ResourceId.Scraps, 3)];
        var validator = new AbilityValidator.HasEnoughConsumableResources
        {
            UseConsumableResources = true, ConsumableCost = cost, Player = CoreTestData.Revelators,
            Resources = _resources
        };

        validator.Validate().IsValid.Should().BeFalse();
        _resources.StartPlanningPhase(turn: 1);
        validator.Validate().IsValid.Should().BeTrue();
    }

    [Fact]
    public void PlayerHasResearch_ShouldNameTheMissingResearch()
    {
        var result = new AbilityValidator.PlayerHasResearch
        {
            Player = CoreTestData.Revelators, ResearchNeeded = [PoisonedSlits.Id],
            Research = _research
        }.Validate();

        result.IsValid.Should().BeFalse();
        result.Message.Should().Contain("Poisoned Slits");
    }

    [Fact]
    public void HelpApplicableAndAllowed_ShouldAllowStarting_AndRejectHelpingTwice()
    {
        var progress = new Buildable<string>(new Buildable(new BehaviourId("b"), "", ""), _resources);
        progress.SetTotalCost([new Payment(ResourceId.Celestium, 10)]);
        AbilityValidator.HelpApplicableAndAllowed<string> Validator(string helper) => new()
        {
            Progress = progress, Helper = helper, HelpingAllowed = true,
            NonConsumableStockpile = [new Payment(ResourceId.Celestium, 2)], IsRequeued = false
        };

        Validator("builder").Validate().IsValid.Should().BeTrue("nobody is building yet");
        progress.Helpers["builder"] = 1f;

        Validator("builder").Validate().Message.Should().Be("Already working on this.");
        Validator("helper").Validate().IsValid.Should().BeTrue();
        new AbilityValidator.HelpApplicableAndAllowed<string>
            {
                Progress = null, Helper = "x", HelpingAllowed = true, NonConsumableStockpile = [], IsRequeued = false
            }
            .Validate().Message.Should().Be("This entity cannot be built!");
    }

    [Fact]
    public void HelpApplicableAndAllowed_ShouldLetARequeuedBuilderGoOnAlone_AlsoWhereHelpingIsNotAllowed()
    {
        var progress = new Buildable<string>(new Buildable(new BehaviourId("b"), "", ""), _resources);
        progress.SetTotalCost([new Payment(ResourceId.Celestium, 10)]);
        progress.Helpers["builder"] = 1f; // building since an earlier turn
        AbilityValidator.HelpApplicableAndAllowed<string> Validator(string helper, bool requeued) => new()
        {
            Progress = progress, Helper = helper, HelpingAllowed = false,
            NonConsumableStockpile = [new Payment(ResourceId.Celestium, 2)], IsRequeued = requeued
        };

        Validator("builder", requeued: true).Validate().IsValid.Should()
            .BeTrue("the builder going on alone isn't helping anyone");
        Validator("helper", requeued: false).Validate().Message.Should()
            .Be("Helping to work on this is not allowed.");
        progress.Helpers["helper"] = 1f;
        Validator("builder", requeued: true).Validate().Message.Should()
            .Be("Helping to work on this is not allowed.", "someone else builds it too");
    }
}
