using System.Reflection;
using System.Reflection.Emit;

namespace LowAgeCommon.Copying;

/// <summary>
/// How an <see cref="ObjectCopier"/> copies the objects of one type: first the object as it is (<see cref="Start"/>),
/// then each of its references is replaced by the copy of what it refers to (<see cref="Finish"/>), by code generated for
/// the type.
/// </summary>
internal sealed class TypeCopier
{
    private delegate void Finisher(object copy, ObjectCopier copier);

    private static readonly Func<object, object> Clone = typeof(object)
        .GetMethod(nameof(MemberwiseClone), BindingFlags.Instance | BindingFlags.NonPublic)!
        .CreateDelegate<Func<object, object>>();

    private static readonly MethodInfo CopyObject = typeof(ObjectCopier)
        .GetMethod(nameof(ObjectCopier.CopyObject), BindingFlags.Instance | BindingFlags.NonPublic)!;

    private readonly Func<object, ObjectCopier, object>? _start;
    private readonly Finisher? _finish;
    private readonly string? _refusal;

    /// <summary>The object itself is in the copy too.</summary>
    public bool IsShared { get; private init; }

    /// <summary>The rules don't say what to do with it.</summary>
    public bool IsUnknown => _refusal is not null;

    /// <summary>Whether there is something to <see cref="Finish"/>.</summary>
    public bool HasReferences => _finish is not null;

    private TypeCopier(Func<object, ObjectCopier, object>? start = null, Finisher? finish = null, string? refusal = null)
    {
        _start = start;
        _finish = finish;
        _refusal = refusal;
    }

    public object Start(object original, ObjectCopier copier)
    {
        if (_refusal is not null)
            throw new NotSupportedException(_refusal);

        return _start is null ? Clone(original) : _start(original, copier);
    }

    public void Finish(object copy, ObjectCopier copier) => _finish!(copy, copier);

    public static TypeCopier Create(Type type, CopyRules rules)
    {
        if (typeof(ICopiesItself).IsAssignableFrom(type) is false && rules.IsShared(type))
            return new TypeCopier { IsShared = true };

        if (type == typeof(object))
            return new TypeCopier(); // e.g. a lock: which object it is, is all there is to it

        if (type.IsArray)
            return type.GetArrayRank() == 1
                ? new TypeCopier(finish: ForArray(type.GetElementType()!, rules))
                : new TypeCopier(refusal: $"{type} has more than one dimension, which can't be copied yet.");

        if (typeof(Delegate).IsAssignableFrom(type) || rules.IsCopied(type))
            return HashedByIdentity(type) is { } rebuild
                ? new TypeCopier(start: rebuild)
                : FieldsOf(type).Any() || typeof(ICopiesItself).IsAssignableFrom(type)
                    ? new TypeCopier(finish: ForFields(type, rules))
                    : new TypeCopier { IsShared = true }; // nothing in it can change

        return new TypeCopier(refusal: $"{type} can't be copied: the rules neither copy nor share its assembly " +
                                       $"({type.Assembly.GetName().Name}).");
    }

    #region References

    /// <summary>Whether a value of the type (as declared) can hold a reference that isn't shared.</summary>
    private static bool MayRefer(Type type, CopyRules rules)
    {
        if (type.IsPrimitive || type.IsEnum || type.IsPointer || type.IsByRefLike)
            return false;
        if (type.IsValueType is false)
            return type != typeof(string) && (type.IsInterface || rules.IsShared(type) is false);
        return FieldsOf(type).Any(field => MayRefer(field.FieldType, rules));
    }

    private static IEnumerable<FieldInfo> FieldsOf(Type type)
    {
        for (var each = type; each is not null && each != typeof(object); each = each.BaseType)
            foreach (var field in each.GetFields(BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic
                                                 | BindingFlags.DeclaredOnly))
                yield return field;
    }

    private static Finisher? ForFields(Type type, CopyRules rules)
    {
        var fields = FieldsOf(type).Where(field => MayRefer(field.FieldType, rules)).ToList();
        if (fields.Count == 0)
            return null;

        var method = new DynamicMethod($"Finish{type.Name}", typeof(void), [typeof(object), typeof(ObjectCopier)],
            typeof(TypeCopier).Module, skipVisibility: true);
        var code = method.GetILGenerator();
        foreach (var field in fields)
            CopyField(code, () => code.Emit(OpCodes.Ldarg_0), field, rules);
        code.Emit(OpCodes.Ret);
        return method.CreateDelegate<Finisher>();
    }

    /// <param name="loadOwner">Loads the object, or the address of the value, that has the field.</param>
    private static void CopyField(ILGenerator code, Action loadOwner, FieldInfo field, CopyRules rules)
    {
        if (field.FieldType.IsValueType)
        {
            foreach (var inner in FieldsOf(field.FieldType).Where(inner => MayRefer(inner.FieldType, rules)))
                CopyField(code, () =>
                {
                    loadOwner();
                    code.Emit(OpCodes.Ldflda, field);
                }, inner, rules);
            return;
        }

        loadOwner();
        code.Emit(OpCodes.Ldarg_1);
        loadOwner();
        code.Emit(OpCodes.Ldfld, field);
        code.Emit(OpCodes.Call, CopyObject);
        code.Emit(OpCodes.Stfld, field);
    }

    private static Finisher? ForArray(Type element, CopyRules rules)
    {
        if (MayRefer(element, rules) is false)
            return null;

        if (element.IsValueType is false)
            return static (copy, copier) =>
            {
                var array = (object?[])copy;
                for (var i = 0; i < array.Length; i++)
                    if (array[i] is { } item)
                        array[i] = copier.CopyObject(item);
            };

        return typeof(TypeCopier).GetMethod(nameof(ForArrayOf), BindingFlags.Static | BindingFlags.NonPublic)!
            .MakeGenericMethod(element).CreateDelegate<Func<CopyRules, Finisher>>()(rules);
    }

    private delegate void ValueFinisher<T>(ref T value, ObjectCopier copier);

    private static Finisher ForArrayOf<T>(CopyRules rules) where T : struct
    {
        var method = new DynamicMethod($"Finish{typeof(T).Name}", typeof(void),
            [typeof(T).MakeByRefType(), typeof(ObjectCopier)], typeof(TypeCopier).Module, skipVisibility: true);
        var code = method.GetILGenerator();
        foreach (var field in FieldsOf(typeof(T)).Where(field => MayRefer(field.FieldType, rules)))
            CopyField(code, () => code.Emit(OpCodes.Ldarg_0), field, rules);
        code.Emit(OpCodes.Ret);
        var finish = method.CreateDelegate<ValueFinisher<T>>();
        return (copy, copier) =>
        {
            foreach (ref var item in ((T[])copy).AsSpan())
                finish(ref item, copier);
        };
    }

    #endregion

    #region Sets and dictionaries of objects hashed by which object they are

    /// <summary>
    /// A set or dictionary keeps its items where their hashes say. A copied key whose hash is that of the object itself has
    /// another one than the original, so the copy is filled anew, in the same order.
    /// </summary>
    private static Func<object, ObjectCopier, object>? HashedByIdentity(Type type)
    {
        if (type.IsGenericType is false)
            return null;

        var definition = type.GetGenericTypeDefinition();
        var arguments = type.GetGenericArguments();
        if (definition != typeof(Dictionary<,>) && definition != typeof(HashSet<>) || HashesByValue(arguments[0]))
            return null;

        return typeof(TypeCopier).GetMethod(
                definition == typeof(HashSet<>) ? nameof(RebuildSet) : nameof(RebuildDictionary),
                BindingFlags.Static | BindingFlags.NonPublic)!
            .MakeGenericMethod(arguments).CreateDelegate<Func<object, ObjectCopier, object>>();
    }

    private static bool HashesByValue(Type type)
    {
        if (type.IsPrimitive || type.IsEnum || type == typeof(string) || type == typeof(Guid))
            return true;
        if (type.IsInterface || type.IsAbstract && Hash(type).DeclaringType == typeof(object))
            return false;

        // Written by the compiler (a record, a tuple) or by the runtime: made of the fields' hashes
        var hash = Hash(type);
        var isMadeOfFields = type.Namespace == "System" || hash.DeclaringType == typeof(ValueType)
                             || hash.IsDefined(typeof(System.Runtime.CompilerServices.CompilerGeneratedAttribute));
        return isMadeOfFields
            ? FieldsOf(type).All(field => HashesByValue(field.FieldType))
            : hash.DeclaringType != typeof(object);
    }

    private static MethodInfo Hash(Type type) => type.GetMethod(nameof(GetHashCode), Type.EmptyTypes)!;

    private static object RebuildDictionary<TKey, TValue>(object original, ObjectCopier copier) where TKey : notnull
    {
        var from = (Dictionary<TKey, TValue>)original;
        var to = new Dictionary<TKey, TValue>(from.Count, from.Comparer);
        var items = new KeyValuePair<TKey, TValue>[from.Count];
        ((ICollection<KeyValuePair<TKey, TValue>>)from).CopyTo(items, 0);
        var copies = copier.CopyOf(items)!;
        copier.Afterwards(() =>
        {
            foreach (var (key, value) in copies)
                to.Add(key, value);
        });
        return to;
    }

    private static object RebuildSet<T>(object original, ObjectCopier copier)
    {
        var from = (HashSet<T>)original;
        var to = new HashSet<T>(from.Count, from.Comparer);
        var items = from.ToArray();
        var copies = copier.CopyOf(items)!;
        copier.Afterwards(() => to.UnionWith(copies));
        return to;
    }

    #endregion
}
