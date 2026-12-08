namespace LowAgeCore.Common;

/// <summary>
/// Class whose configurable data is a data blueprint (a definition from the content data). The blueprint is the
/// class's immutable configuration and stays available as <see cref="Blueprint"/>; the class holds only the runtime
/// state on top of it. By convention the blueprint is the first constructor parameter. A subclass configured by a
/// more specific blueprint implements the interface again with it (the interface is covariant).
/// </summary>
public interface IClassFromBlueprint<out TBlueprint>
{
    TBlueprint Blueprint { get; }
}
