namespace LowAgeTests;

/// <summary>
/// A test which needs a running Godot (it creates nodes or resources): skipped under plain <c>dotnet test</c>, where
/// any call into the engine would crash the test host. Run through <see cref="GodotTestEntryPoint"/>.
/// </summary>
public sealed class GodotFactAttribute : FactAttribute
{
    public GodotFactAttribute()
    {
        if (Path.GetFileName(Environment.ProcessPath ?? "").StartsWith("godot", StringComparison.OrdinalIgnoreCase)
            is false)
            Skip = "Needs a running Godot (docs/claude/testing.md, \"Godot-hosted tests\").";
    }
}
