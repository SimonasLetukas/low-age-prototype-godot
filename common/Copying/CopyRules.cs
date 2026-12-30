using System.Collections.Concurrent;
using System.Reflection;

namespace LowAgeCommon.Copying;

/// <summary>
/// What an <see cref="ObjectCopier"/> copies, shares and leaves out, by type: objects of the assemblies and types given are
/// copied, those of the shared ones (what never changes) are the same in the copy, and listeners of any other type are
/// left out. It remembers how to copy each type, so keep one for many copies.
/// </summary>
/// <param name="copied">The assemblies whose objects are copied.</param>
/// <param name="copiedTypes">Other types whose objects are copied, with the types nested in them.</param>
/// <param name="shared">The assemblies whose objects never change.</param>
/// <param name="sharedTypes">Types whose objects never change while they are copied (or any type deriving from one).
/// </param>
public sealed class CopyRules(IEnumerable<Assembly> copied, IEnumerable<Type> copiedTypes, IEnumerable<Assembly> shared,
    IEnumerable<Type> sharedTypes)
{
    private readonly HashSet<Assembly> _copied = [..copied];
    private readonly HashSet<Type> _copiedTypes = [..copiedTypes];
    private readonly HashSet<Assembly> _shared = [..shared];
    private readonly List<Type> _sharedTypes = sharedTypes.ToList();
    private readonly ConcurrentDictionary<Type, TypeCopier> _copiers = new();

    internal TypeCopier CopierOf(Type type) => _copiers.GetOrAdd(type, each => TypeCopier.Create(each, this));

    internal bool IsCopied(Type type) => _copied.Contains(type.Assembly) || IsCopiedFrameworkType(type)
                                                                        || IsOfCopiedType(type);

    private bool IsOfCopiedType(Type type) => _copiedTypes.Contains(type.IsGenericType
                                                  ? type.GetGenericTypeDefinition() : type)
                                              || (type.DeclaringType is { } outer && IsOfCopiedType(outer));

    /// <summary>An array never is, whatever it holds (it counts as of its items' assembly).</summary>
    internal bool IsShared(Type type) => type.IsArray is false
                                         && (type.IsPrimitive || type.IsEnum || type.IsPointer
                                             || type == typeof(string)
                                             || typeof(MemberInfo).IsAssignableFrom(type)
                                             || _shared.Contains(type.Assembly)
                                             || _sharedTypes.Any(each => each.IsAssignableFrom(type))
                                             || IsComparer(type));

    /// <summary>Collections, sequences not evaluated yet, and the random source with its algorithms.</summary>
    private static bool IsCopiedFrameworkType(Type type)
        => type.Namespace?.StartsWith("System.Collections") is true || type.Namespace is "System.Linq"
           || type.IsValueType && type.Namespace?.StartsWith("System") is true
           || type == typeof(Random) || type.DeclaringType == typeof(Random);

    private static bool IsComparer(Type type) => type.Namespace?.StartsWith("System") is true
                                                 && type.GetInterfaces().Any(each => each.IsGenericType
                                                     && (each.GetGenericTypeDefinition() == typeof(IEqualityComparer<>)
                                                         || each.GetGenericTypeDefinition() == typeof(IComparer<>)));
}
