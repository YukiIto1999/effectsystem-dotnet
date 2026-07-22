namespace EffectSystem.Testing.Tests.Reflection.Receivers;

/// <summary>reflection 受信型終端規則の検査用ソース</summary>
internal static class ReflectionTerminationProbeSources
{
    /// <summary>Type 派生 receiver の発火 source</summary>
    internal const string DerivedReceiver =
        """
        using System;
        using System.ComponentModel;
        using System.Reflection;

        namespace Probe.Application;

        internal sealed class FutureType : TypeDelegator
        {
            internal FutureType(Type delegatedType) : base(delegatedType) { }

            internal object? InvokeMember(string name) => null;
        }

        internal static class ReceiverTypeProbe
        {
            internal static void Invoke(FutureType type)
            {
                _ = type.InvokeMember("Run");
                _ = new Func<string, object?>(type.InvokeMember);
                _ = TypeDescriptor.CreateInstance(
                    null, typeof(ReceiverTypeProbe), Type.EmptyTypes, Array.Empty<object>());
            }
        }
        """;

    /// <summary>IReflect 直接実装 receiver の発火 source</summary>
    internal const string InterfaceReceiver =
        """
        using System;
        using System.Globalization;
        using System.Reflection;

        namespace Probe.Application;

        internal sealed class DirectReflectImplementation : IReflect
        {
            public Type UnderlyingSystemType => throw new NotImplementedException();

            public FieldInfo? GetField(string name, BindingFlags bindingAttr) =>
                throw new NotImplementedException();

            public FieldInfo[] GetFields(BindingFlags bindingAttr) =>
                throw new NotImplementedException();

            public MemberInfo[] GetMember(string name, BindingFlags bindingAttr) =>
                throw new NotImplementedException();

            public MemberInfo[] GetMembers(BindingFlags bindingAttr) =>
                throw new NotImplementedException();

            public MethodInfo? GetMethod(string name, BindingFlags bindingAttr) =>
                throw new NotImplementedException();

            public MethodInfo? GetMethod(
                string name,
                BindingFlags bindingAttr,
                Binder? binder,
                Type[] types,
                ParameterModifier[]? modifiers) =>
                throw new NotImplementedException();

            public MethodInfo[] GetMethods(BindingFlags bindingAttr) =>
                throw new NotImplementedException();

            public PropertyInfo? GetProperty(string name, BindingFlags bindingAttr) =>
                throw new NotImplementedException();

            public PropertyInfo? GetProperty(
                string name,
                BindingFlags bindingAttr,
                Binder? binder,
                Type? returnType,
                Type[] types,
                ParameterModifier[]? modifiers) =>
                throw new NotImplementedException();

            public PropertyInfo[] GetProperties(BindingFlags bindingAttr) =>
                throw new NotImplementedException();

            public object? InvokeMember(
                string name,
                BindingFlags invokeAttr,
                Binder? binder,
                object? target,
                object?[]? args,
                ParameterModifier[]? modifiers,
                CultureInfo? culture,
                string[]? namedParameters) =>
                throw new NotImplementedException();
        }

        internal static class DirectReflectImplementationProbe
        {
            internal static object? Invoke(DirectReflectImplementation implementation) =>
                implementation.InvokeMember(
                    "Run", BindingFlags.InvokeMethod, null, null, null, null, null, null);

            internal static Func<
                string,
                BindingFlags,
                Binder?,
                object?,
                object?[]?,
                ParameterModifier[]?,
                CultureInfo?,
                string[]?,
                object?> Capture(DirectReflectImplementation implementation) =>
                implementation.InvokeMember;
        }
        """;

    /// <summary>Type 制約 receiver の発火 source</summary>
    internal const string ConstrainedReceiver =
        """
        using System;
        using System.Globalization;
        using System.Reflection;

        namespace Probe.Application;

        internal static class ConstrainedReceiverProbe
        {
            internal delegate object? MemberInvoker(
                string name,
                BindingFlags flags,
                Binder? binder,
                object? target,
                object?[]? arguments,
                ParameterModifier[]? modifiers,
                CultureInfo? culture,
                string[]? namedParameters);

            internal static object? Invoke<T>(T type) where T : Type =>
                type.InvokeMember(
                    "Run", BindingFlags.InvokeMethod, null, null, null, null, null, null);

            internal static MemberInvoker Capture<T>(T type) where T : Type =>
                type.InvokeMember;
        }
        """;
}
