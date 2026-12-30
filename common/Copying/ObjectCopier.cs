namespace LowAgeCommon.Copying;

/// <summary>
/// <para>
/// Copies an object with everything it refers to, by its rules (<see cref="CopyRules"/>): the copy's objects refer to each
/// other as the original's do, listen to each other alike, and change on their own from then on. It works for any class
/// as it stands, so a new field or class is copied without anyone writing it down.
/// </para>
/// <para>
/// A delegate is copied with the object it is called on; one called on an object the rules neither copy nor share (e.g. a
/// view listening) is left out. Anything else unknown is refused with an exception that names it.
/// </para>
/// </summary>
public sealed class ObjectCopier(CopyRules rules)
{
    private readonly Dictionary<object, object?> _copies = new(ReferenceEqualityComparer.Instance);
    private readonly Dictionary<object, object?> _replacements = new(ReferenceEqualityComparer.Instance);
    private readonly Stack<(TypeCopier Copier, object Copy)> _unfinished = new();
    private readonly List<Action> _afterwards = [];

    /// <summary>The copy refers to this object wherever the original refers to the other (call it before copying).</summary>
    public void Replace(object original, object? by) => _replacements[original] = by;

    public T Copy<T>(T original) where T : class
    {
        var copy = CopyOf(original)!;
        while (_unfinished.TryPop(out var next))
            next.Copier.Finish(next.Copy, this);

        // Only now does every key have its fields, which its hash may need
        foreach (var fill in _afterwards)
            fill();
        _afterwards.Clear();
        return copy;
    }

    /// <summary>The object's copy, the same one each time (its own references follow later).</summary>
    public T? CopyOf<T>(T? original) where T : class => (T?)CopyObject(original);

    internal object? CopyObject(object? original)
    {
        if (original is null)
            return null;

        if (_replacements.Count > 0 && _replacements.TryGetValue(original, out var replacement))
            return replacement;

        var copier = rules.CopierOf(original.GetType());
        if (copier.IsShared)
            return original;

        if (_copies.TryGetValue(original, out var known))
            return known;

        if (original is ICopiesItself itself)
            return _copies[original] = itself.CopyItself(this);

        if (original is Delegate listeners)
            return _copies[original] = CopyListeners(listeners);

        var copy = copier.Start(original, this);
        _copies[original] = copy;
        if (copier.HasReferences)
            _unfinished.Push((copier, copy));
        return copy;
    }

    internal void Afterwards(Action fill) => _afterwards.Add(fill);

    private Delegate? CopyListeners(Delegate original)
    {
        Delegate? copy = null;
        foreach (var listener in original.GetInvocationList())
        {
            var target = listener.Target;
            if (target is null)
            {
                copy = Delegate.Combine(copy, listener);
                continue;
            }

            if (_replacements.ContainsKey(target) is false && rules.CopierOf(target.GetType()).IsUnknown)
            {
                if (listener.Method.ReturnType != typeof(void))
                    throw new NotSupportedException($"{listener.Method.DeclaringType}.{listener.Method.Name} answers the " +
                                                    "object to copy, but isn't copied with it: give it a replacement.");
                continue;
            }

            var copiedTarget = CopyObject(target);
            copy = Delegate.Combine(copy, ReferenceEquals(copiedTarget, target)
                ? listener
                : Delegate.CreateDelegate(listener.GetType(), copiedTarget, listener.Method));
        }

        return copy;
    }
}
