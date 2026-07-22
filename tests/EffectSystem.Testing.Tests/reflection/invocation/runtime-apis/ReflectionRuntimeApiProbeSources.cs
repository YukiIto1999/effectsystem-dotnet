namespace EffectSystem.Testing.Tests.Reflection.Invocation.RuntimeApis;

/// <summary>実行時 reflection API 終端規則の検査用ソース</summary>
internal static class ReflectionTerminationProbeSources
{
    /// <summary>runtime reflection invocation API の発火 source</summary>
    internal const string RuntimeApis =
        """
        using System;
        using System.Collections.Generic;
        using System.ComponentModel;
        using System.ComponentModel.Design.Serialization;
        using Microsoft.VisualBasic.CompilerServices;
        using System.Reflection.Emit;
        using System.Reflection;
        using System.Runtime.CompilerServices;
        using System.Runtime.Serialization;

        namespace Probe.Application
        {
            [Obsolete(nameof(RuntimeReflectionProbe))]
            internal static class RuntimeReflectionProbe
            {
                internal static object? Invoke(
                    MethodInfo method,
                    ConstructorInfo constructor,
                    PropertyInfo property,
                    FieldInfo field,
                    EventInfo @event,
                    Assembly assembly,
                    Type type,
                    Delegate callback,
                    IReflect reflect,
                    TypeDelegator typeDelegator,
                    DynamicMethod dynamicMethod,
                    InstanceDescriptor descriptor,
                    ParameterInfo parameter)
                {
                    _ = method.Invoke(null, Array.Empty<object>());
                    _ = method.CreateDelegate<Func<int>>();
                    _ = constructor.Invoke(Array.Empty<object>());
                    var methodInvoker = MethodInvoker.Create(method);
                    Span<object?> arguments = [];
                    _ = methodInvoker.Invoke(null);
                    _ = methodInvoker.Invoke(null, (object?)null);
                    _ = methodInvoker.Invoke(null, null, (object?)null);
                    _ = methodInvoker.Invoke(null, null, null, (object?)null);
                    _ = methodInvoker.Invoke(null, null, null, null, (object?)null);
                    _ = methodInvoker.Invoke(null, arguments);
                    var constructorInvoker = ConstructorInvoker.Create(constructor);
                    _ = constructorInvoker.Invoke();
                    _ = constructorInvoker.Invoke((object?)null);
                    _ = constructorInvoker.Invoke(null, (object?)null);
                    _ = constructorInvoker.Invoke(null, null, (object?)null);
                    _ = constructorInvoker.Invoke(null, null, null, (object?)null);
                    _ = constructorInvoker.Invoke(arguments);
                    _ = property.GetValue(null);
                    property.SetValue(null, null);
                    _ = field.GetValue(null);
                    field.SetValue(null, null);
                    object fieldTarget = new();
                    _ = field.GetValueDirect(__makeref(fieldTarget));
                    field.SetValueDirect(__makeref(fieldTarget), null);
                    @event.AddEventHandler(null, callback);
                    @event.RemoveEventHandler(null, callback);
                    _ = assembly.CreateInstance("Probe.Application.RuntimeReflectionProbe");
                    _ = type.GetMethod("Run");
                    _ = type.GetConstructor(Type.EmptyTypes);
                    _ = type.GetProperty("Value");
                    _ = type.GetField("Value");
                    _ = type.GetEvent("Changed");
                    _ = type.GetMember("Run");
                    _ = type.InvokeMember("Run", BindingFlags.InvokeMethod, null, null, null);
                    _ = reflect.InvokeMember(
                        "Run", BindingFlags.InvokeMethod, null, null, null, null, null, null);
                    _ = typeDelegator.InvokeMember(
                        "Run", BindingFlags.InvokeMethod, null, null, null, null, null, null);
                    _ = dynamicMethod.Invoke(
                        null, BindingFlags.Default, null, Array.Empty<object>(), null);
                    _ = dynamicMethod.CreateDelegate(typeof(Func<int>));
                    _ = Activator.CreateInstance(type);
                    _ = Activator.CreateInstance<List<int>>();
                    _ = Activator.CreateInstanceFrom("probe", "RuntimeReflectionProbe");
                    _ = TypeDescriptor.CreateInstance(
                        null, type, Type.EmptyTypes, Array.Empty<object>());
                    _ = AppDomain.CurrentDomain.CreateInstance("probe", "RuntimeReflectionProbe");
                    _ = AppDomain.CurrentDomain.CreateInstanceAndUnwrap(
                        "probe", "RuntimeReflectionProbe");
                    _ = AppDomain.CurrentDomain.CreateInstanceFrom(
                        "probe", "RuntimeReflectionProbe");
                    _ = AppDomain.CurrentDomain.CreateInstanceFromAndUnwrap(
                        "probe", "RuntimeReflectionProbe");
                    RuntimeHelpers.RunClassConstructor(type.TypeHandle);
                    RuntimeHelpers.RunModuleConstructor(type.Module.ModuleHandle);
                    RuntimeHelpers.ExecuteCodeWithGuaranteedCleanup(_ => { }, (_, _) => { }, null);
                    _ = RuntimeHelpers.GetUninitializedObject(type);
                    #pragma warning disable SYSLIB0050
                    _ = FormatterServices.GetUninitializedObject(type);
                    _ = FormatterServices.GetSafeUninitializedObject(type);
                    #pragma warning restore SYSLIB0050
                    _ = Attribute.GetCustomAttribute(type, typeof(ObsoleteAttribute));
                    _ = Attribute.GetCustomAttributes(type);
                    _ = CustomAttributeExtensions.GetCustomAttribute(
                        type, typeof(ObsoleteAttribute));
                    _ = CustomAttributeExtensions.GetCustomAttributes(type);
                    _ = type.GetCustomAttributes(false);
                    _ = assembly.GetCustomAttributes(false);
                    _ = type.Module.GetCustomAttributes(false);
                    _ = parameter.GetCustomAttributes(false);
                    ICustomAttributeProvider attributeProvider = type;
                    _ = attributeProvider.GetCustomAttributes(false);
                    _ = descriptor.Invoke();
                    _ = NewLateBinding.LateCall(
                        new object(), typeof(object), "ToString", [], [], [], [], false);
                    _ = Delegate.CreateDelegate(typeof(Func<int>), method);
                    _ = callback.DynamicInvoke();
                    _ = typeof(RuntimeReflectionProbe);
                    Func<int> ordinaryDelegate = () => 1;
                    _ = ordinaryDelegate();
                    return nameof(RuntimeReflectionProbe);
                }
            }
        }

        namespace Probe.Composition
        {
            internal static class RuntimeReflectionAdapter
            {
                internal static MethodInfo? Resolve(Type type) => type.GetMethod("Run");
            }
        }
        """;
}
