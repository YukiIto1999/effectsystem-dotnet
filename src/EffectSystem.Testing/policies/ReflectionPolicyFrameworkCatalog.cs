using System.Collections.Immutable;

namespace EffectSystem.Testing.Policies;

/// <summary>reflection 型による正規 framework interface catalog</summary>
internal static class ReflectionPolicyFrameworkCatalog
{
    private static readonly HashSet<Type> DataCarriers =
    [
        typeof(System.Collections.ICollection),
        typeof(System.Collections.IDictionary),
        typeof(System.Collections.IEnumerable),
        typeof(System.Collections.IList),
        typeof(ICollection<>),
        typeof(IDictionary<,>),
        typeof(IEnumerable<>),
        typeof(IList<>),
        typeof(IReadOnlyCollection<>),
        typeof(IReadOnlyDictionary<,>),
        typeof(IReadOnlyList<>),
        typeof(IReadOnlySet<>),
        typeof(ISet<>),
        typeof(IImmutableDictionary<,>),
        typeof(IImmutableList<>),
        typeof(IImmutableQueue<>),
        typeof(IImmutableSet<>),
        typeof(IImmutableStack<>),
        typeof(IGrouping<,>),
        typeof(ILookup<,>),
        typeof(IOrderedEnumerable<>),
    ];

    private static readonly HashSet<Type> PurePolicies =
    [
        typeof(System.Collections.IComparer),
        typeof(System.Collections.IEqualityComparer),
        typeof(IComparer<>),
        typeof(IEqualityComparer<>),
        typeof(IComparable),
        typeof(IComparable<>),
        typeof(IConvertible),
        typeof(IEquatable<>),
        typeof(IFormattable),
        typeof(IFormatProvider),
        typeof(ISpanFormattable),
        typeof(IUtf8SpanFormattable),
    ];

    private static readonly HashSet<Type> AsynchronousValues =
    [
        typeof(Task),
        typeof(Task<>),
        typeof(ValueTask),
        typeof(ValueTask<>),
    ];

    internal static bool IsDataCarrier(Type type) => DataCarriers.Contains(Definition(type));

    internal static bool IsPurePolicy(Type type) => PurePolicies.Contains(Definition(type));

    internal static bool IsAsynchronousValue(Type type) =>
        AsynchronousValues.Contains(Definition(type));

    internal static bool HasReservedPurePolicyName(Type type) =>
        type.Name
            is "IComparer"
                or "IComparer`1"
                or "IEqualityComparer"
                or "IEqualityComparer`1"
                or "IComparable"
                or "IComparable`1"
                or "IConvertible"
                or "IEquatable`1"
                or "IFormattable"
                or "IFormatProvider"
                or "ISpanFormattable"
                or "IUtf8SpanFormattable";

    private static Type Definition(Type type) =>
        type.IsGenericType ? type.GetGenericTypeDefinition() : type;
}
