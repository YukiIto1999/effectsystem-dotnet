namespace EffectSystem.Testing.Tests.Reflection.Boundaries;

/// <summary>reflection 境界終端規則の検査用ソース</summary>
internal static class ReflectionTerminationProbeSources
{
    /// <summary>reflection producer の非発火 source</summary>
    internal const string Factories =
        """
        using System;
        using System.Linq.Expressions;
        using System.Reflection;
        using System.Reflection.Emit;

        namespace Probe.Application;

        internal static class ReflectionFactoryProbe
        {
            internal static void Capture(
                MethodInfo method,
                ConstructorInfo constructor,
                DynamicMethod dynamicMethod,
                Expression<Func<int>> expression,
                Type type)
            {
                _ = Delegate.CreateDelegate(typeof(Func<int>), method);
                _ = new Func<Type, MethodInfo, Delegate>(Delegate.CreateDelegate);
                _ = method.CreateDelegate<Func<int>>();
                _ = new Func<Func<int>>(method.CreateDelegate<Func<int>>);
                _ = dynamicMethod.CreateDelegate(typeof(Func<int>));
                _ = new Func<Type, Delegate>(dynamicMethod.CreateDelegate);
                _ = expression.Compile();
                _ = new Func<Func<int>>(expression.Compile);
                var handle = method.MethodHandle;
                _ = handle.GetFunctionPointer();
                _ = new Func<IntPtr>(handle.GetFunctionPointer);
                _ = MethodInvoker.Create(method);
                _ = new Func<MethodBase, MethodInvoker>(MethodInvoker.Create);
                _ = ConstructorInvoker.Create(constructor);
                _ = new Func<ConstructorInfo, ConstructorInvoker>(ConstructorInvoker.Create);
                _ = type.GetMethod("Run");
                _ = new Func<string, MethodInfo?>(type.GetMethod);
            }
        }
        """;

    /// <summary>escaped nameof 経由の reflection method group source</summary>
    internal const string EscapedNameOf =
        """
        using System;
        using System.Reflection;

        namespace Probe.Application;

        internal static class EscapedNameofProbe
        {
            internal static object? Invoke(MethodInfo method) =>
                @nameof((Func<object?, object?[]?, object?>)method.Invoke)(null, []);

            private static T @nameof<T>(T value) => value;
        }
        """;
}
