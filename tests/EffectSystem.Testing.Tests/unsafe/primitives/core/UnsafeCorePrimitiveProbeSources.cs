namespace EffectSystem.Testing.Tests.Unsafe.Primitives.Core;

/// <summary>unsafe 基本終端規則の検査用ソース</summary>
internal static class UnsafeTerminationProbeSources
{
    /// <summary>unsafe context の発火 source</summary>
    internal const string UnsafeContexts =
        """
        namespace Probe.Application;

        internal static unsafe class UnsafeModifierProbe
        {
            internal static int Identity(int value) => value;
        }

        internal static class UnsafeBlockProbe
        {
            internal static int Identity(int value)
            {
                unsafe
                {
                    return value;
                }
            }
        }
        """;

    /// <summary>unsafe 基本終端の発火 source</summary>
    internal const string UnsafeAsDllImportFunctionPointers =
        """
        using System;
        using System.Runtime.CompilerServices;
        using System.Runtime.InteropServices;

        namespace Probe.Application;

        internal static unsafe class UnsafeProbe
        {
            [DllImport("probe")]
            private static extern int Native(int value);

            internal static byte Reinterpret(ref int value) => Unsafe.As<int, byte>(ref value);

            internal static int Invoke(IntPtr pointer)
            {
                delegate* unmanaged<int, int> target = (delegate* unmanaged<int, int>)pointer;
                return target(1);
            }
        }
        """;

    /// <summary>native 低水準終端の発火 source</summary>
    internal const string TypedReferenceLibraryImportCalliMarshal =
        """
        using System;
        using System.Reflection.Emit;
        using System.Runtime.InteropServices;

        namespace Probe.Application;

        internal static partial class NativeProbe
        {
            [LibraryImport("probe")]
            private static partial int GeneratedNative(int value);

            private static partial int GeneratedNative(int value) => value;

            internal static int Read(ref int value)
            {
                TypedReference reference = __makeref(value);
                return __refvalue(reference, int);
            }

            internal static void Variadic(__arglist)
            {
                _ = new ArgIterator(__arglist);
            }

            internal static Delegate Bind(IntPtr pointer) =>
                Marshal.GetDelegateForFunctionPointer(pointer, typeof(Func<int>));

            internal static IntPtr Export(Delegate callback) =>
                Marshal.GetFunctionPointerForDelegate(callback);

            internal static void Emit(ILGenerator generator) =>
                generator.EmitCalli(
                    OpCodes.Calli,
                    CallingConvention.Cdecl,
                    typeof(void),
                    Type.EmptyTypes);
        }
        """;
}
