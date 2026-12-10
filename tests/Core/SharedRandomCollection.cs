namespace LowAgeTests.Core;

/// <summary>
/// Tests that set the global <see cref="SharedRandom"/> seed must not run in parallel with each other.
/// </summary>
[CollectionDefinition(Name, DisableParallelization = true)]
public class SharedRandomCollection
{
    public const string Name = "SharedRandom";
}
