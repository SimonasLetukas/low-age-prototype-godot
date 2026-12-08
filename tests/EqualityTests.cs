using FluentAssertions;
using LowAgeData.Domain.Entities;

namespace LowAgeTests;

/// <summary>
/// Nodes created from blueprints (entities, abilities, behaviours, ...) are equal when their <c>InstanceId</c>s are equal
/// (<see cref="NodeFromBlueprint"/>), regardless of their concrete type. Uses plain fakes, because creating real
/// entity nodes needs a running game.
/// </summary>
public class EqualityTests
{
    private class FakeStructure : INodeFromBlueprint<Entity>
    {
        public Guid InstanceId { get; set; } = Guid.NewGuid();
        public void SetBlueprint(Entity blueprint) { }
        public override bool Equals(object? obj) => NodeFromBlueprint.Equals(this, obj);
        public override int GetHashCode() => NodeFromBlueprint.GetHashCode(this);
    }

    private class FakeUnit : INodeFromBlueprint<Entity>
    {
        public Guid InstanceId { get; set; } = Guid.NewGuid();
        public void SetBlueprint(Entity blueprint) { }
        public override bool Equals(object? obj) => NodeFromBlueprint.Equals(this, obj);
        public override int GetHashCode() => NodeFromBlueprint.GetHashCode(this);
    }

    [Fact]
    public void Equals_ShouldReturnTrue_WhenDifferentTypesOfEntitiesHaveTheSameInstanceId()
    {
        var id = Guid.NewGuid();
        var structure = new FakeStructure { InstanceId = id };
        var unit = new FakeUnit { InstanceId = id };

        structure.Should().Be(unit);
        structure.GetHashCode().Should().Be(unit.GetHashCode());
    }

    [Fact]
    public void Equals_ShouldReturnTrue_WhenSameTypeOfEntitiesHaveTheSameInstanceId()
    {
        var id = Guid.NewGuid();

        new FakeUnit { InstanceId = id }.Should().Be(new FakeUnit { InstanceId = id });
    }

    [Fact]
    public void Equals_ShouldReturnFalse_WhenDifferentTypeOfEntitiesHaveDifferentInstanceId()
    {
        new FakeStructure().Should().NotBe(new FakeUnit());
    }

    [Fact]
    public void Equals_ShouldReturnFalse_WhenSameTypeOfEntitiesHaveDifferentInstanceId()
    {
        new FakeUnit().Should().NotBe(new FakeUnit());
    }

    [Fact]
    public void Equals_ShouldReturnFalse_ForNullOrOtherTypes()
    {
        var unit = new FakeUnit();

        unit.Equals(null).Should().BeFalse();
        unit.Equals(unit.InstanceId).Should().BeFalse();
    }
}
