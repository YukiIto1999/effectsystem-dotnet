namespace EffectSystem.Testing.Tests.Unsafe.Boundaries;

/// <summary>unsafe 境界終端規則の検査用ソース</summary>
internal static class UnsafeTerminationProbeSources
{
    /// <summary>escaped nameof 経由の native method group source</summary>
    internal const string EscapedNameOf =
        """
        using System;
        using System.Runtime.InteropServices;

        namespace Probe.Infrastructure
        {
            internal static class NativeMethods
            {
                [DllImport("probe")]
                internal static extern int Imported(int value);
            }
        }

        namespace Probe.Application
        {
            internal static class NativeUseSites
            {
                private static T @nameof<T>(T value) => value;

                internal static void Capture()
                {
                    _ = @nameof(new Func<string, IntPtr>(NativeLibrary.Load));
                    _ = @nameof(new Func<int, int>(Probe.Infrastructure.NativeMethods.Imported));
                }
            }

            internal static class GenuineNameof
            {
                internal static void Capture()
                {
                    _ = nameof(NativeLibrary.Load);
                    _ = nameof(Probe.Infrastructure.NativeMethods.Imported);
                }
            }
        }
        """;

    /// <summary>Infrastructure unsafe primitive の非発火 source</summary>
    internal const string InfrastructureUnsafePrimitives =
        """
        using System;
        using System.Runtime.CompilerServices;
        using System.Runtime.InteropServices;

        namespace Probe.Application
        {
            internal static class ManagedCode
            {
                internal static int Invoke(Func<int, int> callback, int value) => callback(value);
            }
        }

        namespace Probe.Infrastructure
        {
            internal static unsafe class NativeAdapter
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
        }
        """;
}
