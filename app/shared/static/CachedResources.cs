using System.Collections.Concurrent;
using Godot;

/// <summary>
/// Loads Godot resources (scenes, textures) once and keeps them for the lifetime of the process. Use it instead of
/// <see cref="GD.Load{T}"/> for anything loaded repeatedly, e.g. in scene factories:
/// <c>private static X Instance() => CachedResources.Instantiate&lt;X&gt;(ScenePath);</c>
/// </summary>
/// <remarks>
/// Works around a Godot .NET race: a resource loaded and dropped again (e.g. a <see cref="PackedScene"/> right after
/// <c>Instantiate()</c>) is only referenced by its managed wrapper, whose GC handle is then weak. When the .NET GC
/// collects that wrapper, the finalizer thread disposes it (freeing the GC handle) while the native resource can still
/// sit in Godot's resource cache. If the main thread loads the same path at that moment, Godot hands out the cached
/// resource, increments its reference count and swaps the wrapper's (already freed) GC handle back to strong, which
/// throws <c>InvalidOperationException: Handle is not initialized</c> from
/// <c>ScriptManagerBridge.SwapGCHandleForType</c>. Holding a strong managed reference here means the wrapper is never
/// collected, so its handle is never freed under the engine's feet. Content assets are few and small, so keeping them
/// loaded is cheap.
/// </remarks>
public static class CachedResources
{
    private static readonly ConcurrentDictionary<string, Godot.Resource> Loaded = new();

    public static T Load<T>(string path) where T : Godot.Resource
    {
        if (Loaded.TryGetValue(path, out var cached))
            return (T)cached;

        var resource = GD.Load<T>(path);
        if (resource is null)
            return resource!; // not cached, so a missing resource is reported (and retried) on every load

        return (T)Loaded.GetOrAdd(path, resource);
    }

    public static T Instantiate<T>(string scenePath) where T : Node
        => Load<PackedScene>(scenePath).Instantiate<T>();
}
