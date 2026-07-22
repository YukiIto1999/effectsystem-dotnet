namespace EffectSystem.Testing.Tests.Reflection.Invocation.MethodGroups;

/// <summary>reflection メソッドグループ終端規則の検査用ソース</summary>
internal static class ReflectionTerminationProbeSources
{
    /// <summary>runtime reflection method group の発火 source</summary>
    internal const string MethodGroups =
        """
        using System;
        using System.Collections.Generic;
        using System.ComponentModel;
        using System.ComponentModel.Design.Serialization;
        using System.Globalization;
        using Microsoft.VisualBasic.CompilerServices;
        using System.Reflection;
        using System.Reflection.Emit;
        using System.Runtime.CompilerServices;
        using System.Runtime.Remoting;
        using System.Runtime.Serialization;
        using static System.Activator;

        namespace Probe.Application;

        internal static class RuntimeReflectionMethodGroupProbe
        {
            private delegate object? FieldGetter(TypedReference reference);
            private delegate void FieldSetter(TypedReference reference, object? value);
            private delegate object? MemberInvoker(
                string name,
                BindingFlags flags,
                Binder? binder,
                object? target,
                object?[]? arguments,
                ParameterModifier[]? modifiers,
                CultureInfo? culture,
                string[]? namedParameters);
            private delegate object? DynamicMethodInvoker(
                object? target,
                BindingFlags flags,
                Binder? binder,
                object?[]? arguments,
                CultureInfo? culture);
            private delegate object? MethodInvokerSpan(
                object? target, Span<object?> arguments);
            private delegate object ConstructorInvokerSpan(Span<object?> arguments);
            private delegate object? TypeDescriptorCreator(
                IServiceProvider? provider,
                Type objectType,
                Type[]? argumentTypes,
                object?[]? arguments);
            private delegate object? LateCaller(
                object? instance,
                Type? type,
                string memberName,
                object?[] arguments,
                string?[] argumentNames,
                Type?[] typeArguments,
                bool[] copyBack,
                bool ignoreReturn);
            private delegate ObjectHandle? ActivatorFrom(string? assemblyName, string? typeName);
            private delegate ObjectHandle? DomainActivator(string? assemblyName, string? typeName);
            private delegate object? DomainActivatorAndUnwrap(string? assemblyName, string? typeName);

            internal static void Bind(
                MethodInfo method,
                ConstructorInfo constructor,
                PropertyInfo property,
                FieldInfo field,
                EventInfo @event,
                Delegate callback,
                IReflect reflect,
                TypeDelegator typeDelegator,
                DynamicMethod dynamicMethod,
                AppDomain domain,
                InstanceDescriptor descriptor,
                Assembly assembly,
                Type type,
                ParameterInfo parameter)
            {
                _ = new Func<object?, object?[]?, object?>(method.Invoke);
                _ = new Func<object?[]?, object>(constructor.Invoke);
                var methodInvoker = MethodInvoker.Create(method);
                _ = new Func<object?, object?>(methodInvoker.Invoke);
                _ = new Func<object?, object?, object?>(methodInvoker.Invoke);
                _ = new Func<object?, object?, object?, object?>(methodInvoker.Invoke);
                _ = new Func<object?, object?, object?, object?, object?>(methodInvoker.Invoke);
                _ = new Func<object?, object?, object?, object?, object?, object?>(methodInvoker.Invoke);
                _ = new MethodInvokerSpan(methodInvoker.Invoke);
                var constructorInvoker = ConstructorInvoker.Create(constructor);
                _ = new Func<object>(constructorInvoker.Invoke);
                _ = new Func<object?, object>(constructorInvoker.Invoke);
                _ = new Func<object?, object?, object>(constructorInvoker.Invoke);
                _ = new Func<object?, object?, object?, object>(constructorInvoker.Invoke);
                _ = new Func<object?, object?, object?, object?, object>(constructorInvoker.Invoke);
                _ = new ConstructorInvokerSpan(constructorInvoker.Invoke);
                _ = new FieldGetter(field.GetValueDirect);
                _ = new FieldSetter(field.SetValueDirect);
                _ = new Func<object?, object?>(property.GetValue);
                _ = new Action<object?, object?>(property.SetValue);
                _ = new Func<object?, object?>(field.GetValue);
                _ = new Action<object?, object?>(field.SetValue);
                _ = new Action<object?, Delegate?>(@event.AddEventHandler);
                _ = new Action<object?, Delegate?>(@event.RemoveEventHandler);
                _ = new Func<object?[]?, object?>(callback.DynamicInvoke);
                _ = new Func<Type, object?>(CreateInstance);
                _ = new Func<List<int>?>(Activator.CreateInstance<List<int>>);
                _ = new ActivatorFrom(CreateInstanceFrom);
                _ = new TypeDescriptorCreator(TypeDescriptor.CreateInstance);
                _ = new DomainActivator(domain.CreateInstance);
                _ = new DomainActivatorAndUnwrap(domain.CreateInstanceAndUnwrap);
                _ = new DomainActivator(domain.CreateInstanceFrom);
                _ = new DomainActivatorAndUnwrap(domain.CreateInstanceFromAndUnwrap);
                _ = new MemberInvoker(reflect.InvokeMember);
                _ = new MemberInvoker(typeDelegator.InvokeMember);
                _ = new MemberInvoker(type.InvokeMember);
                _ = new DynamicMethodInvoker(dynamicMethod.Invoke);
                _ = new Func<Type, Delegate>(dynamicMethod.CreateDelegate);
                _ = new Action<RuntimeTypeHandle>(RuntimeHelpers.RunClassConstructor);
                _ = new Action<ModuleHandle>(RuntimeHelpers.RunModuleConstructor);
                _ = new Action<RuntimeHelpers.TryCode, RuntimeHelpers.CleanupCode, object?>(
                    RuntimeHelpers.ExecuteCodeWithGuaranteedCleanup);
                _ = new Func<Type, object>(RuntimeHelpers.GetUninitializedObject);
                #pragma warning disable SYSLIB0050
                _ = new Func<Type, object>(FormatterServices.GetUninitializedObject);
                _ = new Func<Type, object>(FormatterServices.GetSafeUninitializedObject);
                #pragma warning restore SYSLIB0050
                _ = new Func<MemberInfo, Type, Attribute?>(Attribute.GetCustomAttribute);
                _ = new Func<MemberInfo, bool, Attribute[]>(Attribute.GetCustomAttributes);
                _ = new Func<MemberInfo, Type, Attribute?>(
                    CustomAttributeExtensions.GetCustomAttribute);
                _ = new Func<MemberInfo, bool, IEnumerable<Attribute>>(
                    CustomAttributeExtensions.GetCustomAttributes);
                _ = new Func<bool, object[]>(type.GetCustomAttributes);
                _ = new Func<bool, object[]>(assembly.GetCustomAttributes);
                _ = new Func<bool, object[]>(type.Module.GetCustomAttributes);
                _ = new Func<bool, object[]>(parameter.GetCustomAttributes);
                ICustomAttributeProvider attributeProvider = type;
                _ = new Func<bool, object[]>(attributeProvider.GetCustomAttributes);
                _ = new Func<object?>(descriptor.Invoke);
                _ = new Func<string, object?>(assembly.CreateInstance);
                _ = new LateCaller(NewLateBinding.LateCall);
                _ = method.Name;
                _ = nameof(method.Invoke);
                Func<int> ordinary = Ordinary;
                _ = ordinary;
            }

            private static int Ordinary() => 1;
        }
        """;
}
