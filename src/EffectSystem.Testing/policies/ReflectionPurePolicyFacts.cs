using System.Diagnostics.CodeAnalysis;
using System.Reflection;

namespace EffectSystem.Testing.Policies;

/// <summary>リフレクションで取得した型が、同期的な値変換インターフェースかの判定</summary>
[SuppressMessage(
    "Security",
    "S3011",
    Justification = "型を実行せず internal contract の宣言面を閉包検査するため"
)]
internal sealed class ReflectionPurePolicyFacts(IReadOnlySet<Assembly> sourceAssemblies)
{
    /// <summary>利用側で定義された型が Analyzer と同じ比較・値変換の条件を満たすかの判定</summary>
    internal bool IsPurePolicy(Type type) => IsPurePolicy(type, new Traversal());

    private bool IsPurePolicy(Type type, Traversal traversal)
    {
        var original = Definition(type);
        if (ReflectionPolicyFrameworkCatalog.IsPurePolicy(original))
            return true;
        if (
            !original.IsInterface
            || !IsInternal(original)
            || !sourceAssemblies.Contains(original.Assembly)
            || !PurePolicyNamespacePolicy.IsDomain(original.Namespace ?? string.Empty)
            || ReflectionPolicyFrameworkCatalog.HasReservedPurePolicyName(original)
        )
        {
            return false;
        }

        if (!traversal.Policies.Add(type))
            return true;

        var result =
            original.GetGenericArguments().All(argument => IsSynchronousValue(argument, traversal))
            && type.GetGenericArguments().All(argument => IsSynchronousValue(argument, traversal))
            && HasSynchronousContainingTypeSurface(type.DeclaringType, traversal)
            && HasSynchronousMembers(type, traversal)
            && type.GetInterfaces().All(inherited => IsPurePolicy(inherited, traversal))
            && HasValueTransformation(type, new HashSet<Type>());
        traversal.Policies.Remove(type);
        return result;
    }

    private bool HasSynchronousMembers(Type type, Traversal traversal)
    {
        const BindingFlags declared =
            BindingFlags.Public
            | BindingFlags.NonPublic
            | BindingFlags.Instance
            | BindingFlags.Static
            | BindingFlags.DeclaredOnly;
        if (
            type.GetEvents(declared).Length > 0
            || type.GetFields(declared).Length > 0
            || type.GetNestedTypes(declared).Length > 0
        )
        {
            return false;
        }

        var properties = type.GetProperties(declared);
        if (
            properties.Any(property =>
                property.SetMethod is not null
                || property.PropertyType.IsByRef
                || !IsSynchronousValue(property.PropertyType, traversal)
                || property
                    .GetIndexParameters()
                    .Any(parameter =>
                        parameter.ParameterType.IsByRef
                        || !IsSynchronousValue(parameter.ParameterType, traversal)
                    )
            )
        )
        {
            return false;
        }

        return type.GetMethods(declared)
            .All(method =>
                method.IsSpecialName
                    ? properties.Any(property => property.GetMethod == method)
                    : IsValueTransformation(method)
                        && IsSynchronousValue(method.ReturnType, traversal)
                        && method
                            .GetParameters()
                            .All(parameter =>
                                !parameter.ParameterType.IsByRef
                                && IsSynchronousValue(parameter.ParameterType, traversal)
                            )
                        && method
                            .GetGenericArguments()
                            .All(parameter => IsSynchronousValue(parameter, traversal))
            );
    }

    private bool IsSynchronousValue(Type type, Traversal traversal)
    {
        if (type == typeof(void) || type.IsByRef || type.IsPointer || type.IsFunctionPointer)
        {
            return false;
        }

        if (!traversal.Types.Add(type))
            return true;

        bool result;
        if (type.IsGenericParameter)
        {
            result = type.GetGenericParameterConstraints()
                .All(constraint => IsSynchronousValue(constraint, traversal));
        }
        else if (type.IsArray)
        {
            result = IsSynchronousValue(type.GetElementType()!, traversal);
        }
        else
        {
            var original = Definition(type);
            result =
                !IsEffectOrAsync(original)
                && (
                    !typeof(Delegate).IsAssignableFrom(original)
                    || DelegateSurfaceIsSynchronous(original, traversal)
                )
                && (
                    !original.IsInterface
                    || ReflectionPolicyFrameworkCatalog.IsDataCarrier(original)
                    || IsPurePolicy(original, traversal)
                )
                && original
                    .GetGenericArguments()
                    .All(parameter => IsSynchronousValue(parameter, traversal))
                && (
                    !type.IsGenericType
                    || type.GetGenericArguments()
                        .All(argument => IsSynchronousValue(argument, traversal))
                );
        }

        traversal.Types.Remove(type);
        return result;
    }

    private bool DelegateSurfaceIsSynchronous(Type type, Traversal traversal)
    {
        var invoke = type.GetMethod("Invoke");
        return invoke is not null
            && IsSynchronousValue(invoke.ReturnType, traversal)
            && invoke
                .GetParameters()
                .All(parameter =>
                    !parameter.ParameterType.IsByRef
                    && IsSynchronousValue(parameter.ParameterType, traversal)
                );
    }

    private bool HasSynchronousContainingTypeSurface(Type? type, Traversal traversal) =>
        type is null
        || (
            type.GetGenericArguments().All(argument => IsSynchronousValue(argument, traversal))
            && HasSynchronousContainingTypeSurface(type.DeclaringType, traversal)
        );

    private static bool HasValueTransformation(Type type, HashSet<Type> visited)
    {
        var original = Definition(type);
        if (ReflectionPolicyFrameworkCatalog.IsPurePolicy(original))
            return true;
        if (!visited.Add(original))
            return false;
        return original
                .GetMethods(
                    BindingFlags.Public
                        | BindingFlags.NonPublic
                        | BindingFlags.Instance
                        | BindingFlags.Static
                        | BindingFlags.DeclaredOnly
                )
                .Any(method => !method.IsSpecialName && IsValueTransformation(method))
            || original
                .GetInterfaces()
                .Any(inherited => HasValueTransformation(inherited, visited));
    }

    private static bool IsValueTransformation(MethodInfo method) =>
        method.ReturnType != typeof(void)
        && !method.ReturnType.IsByRef
        && method.GetParameters().Length > 0
        && method.GetParameters().All(parameter => !parameter.ParameterType.IsByRef);

    private static Type Definition(Type type) =>
        type.IsGenericType ? type.GetGenericTypeDefinition() : type;

    private static bool IsInternal(Type type) =>
        type.IsNested ? type.IsNestedAssembly : type.IsNotPublic;

    private static bool IsEffectOrAsync(Type type) =>
        type.FullName == "EffectSystem.Domain.Effect`3"
        || ReflectionPolicyFrameworkCatalog.IsAsynchronousValue(type);

    private sealed class Traversal
    {
        internal HashSet<Type> Policies { get; } = [];

        internal HashSet<Type> Types { get; } = [];
    }
}
