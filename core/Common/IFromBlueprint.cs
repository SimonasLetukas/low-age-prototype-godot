namespace LowAgeCore.Common;

/// <summary>
/// Core runtime object whose configurable data is a data blueprint (from <c>data/</c>): the core counterpart of
/// <c>INodeFromBlueprint</c>. The blueprint is the object's immutable configuration and stays available as
/// <see cref="Blueprint"/>; the object holds only the runtime state on top of it. By convention the blueprint is the
/// first constructor parameter (core objects take it at construction instead of the nodes' <c>SetBlueprint</c>).
/// Subclasses configured by a more specific blueprint implement the interface again with it (covariant).
/// </summary>
public interface IFromBlueprint<out TBlueprint>
{
    TBlueprint Blueprint { get; }
}
