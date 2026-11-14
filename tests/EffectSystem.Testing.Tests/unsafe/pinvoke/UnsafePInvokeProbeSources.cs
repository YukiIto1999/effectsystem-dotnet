namespace EffectSystem.Testing.Tests.Unsafe.PInvoke;

/// <summary>PInvoke 終端規則の検査用ソース</summary>
internal static class UnsafeTerminationProbeSources
{
    /// <summary>adapter 宣言 PInvoke use-site の発火 source</summary>
    internal const string PInvokeUseSites = """
        using System;
        using System.Runtime.InteropServices;

        namespace Probe.Infrastructure
        {
            internal static partial class NativeMethods
            {
                [DllImport("probe", EntryPoint = "imported")]
                internal static extern int Imported(int value);

                [LibraryImport("probe", EntryPoint = "generated")]
                internal static partial int Generated(int value);

                internal static partial int Generated(int value) => value;

            #pragma warning disable CS0626
                internal static extern int External(int value);
            #pragma warning restore CS0626
            }
        }

        namespace Probe.Application
        {
            internal static class NativeUseSites
            {
                internal static int Call(int value) =>
                    Probe.Infrastructure.NativeMethods.Imported(value) +
                    Probe.Infrastructure.NativeMethods.Generated(value) +
                    Probe.Infrastructure.NativeMethods.External(value);

                internal static void Capture()
                {
                    _ = new Func<int, int>(Probe.Infrastructure.NativeMethods.Imported);
                    _ = new Func<int, int>(Probe.Infrastructure.NativeMethods.Generated);
                    _ = new Func<int, int>(Probe.Infrastructure.NativeMethods.External);
                }
            }
        }
        """;

    /// <summary>PInvoke 暗黙呼び出しの発火 source</summary>
    internal const string PInvokeOperatorAccessorUseSites = """
        using System;
        using System.Runtime.InteropServices;

        namespace Probe.Infrastructure
        {
            internal sealed class NativeMembers
            {
                [DllImport("probe")]
                public static extern NativeMembers operator +(
                    NativeMembers left,
                    NativeMembers right);

                [DllImport("probe")]
                public static extern explicit operator int(NativeMembers value);

                [DllImport("probe")]
                public static extern NativeMembers operator ++(NativeMembers value);

                public static extern int Value
                {
                    [DllImport("probe")]
                    get;
                }

                [method: DllImport("probe")]
                public static extern event Action Changed;

            #pragma warning disable CS0626
                public extern int this[int index] { get; }
            #pragma warning restore CS0626
            }
        }

        namespace Probe.Application
        {
            internal static class NativeUseSites
            {
                internal static int Call(
                    Probe.Infrastructure.NativeMembers left,
                    Probe.Infrastructure.NativeMembers right,
                    Action callback)
                {
                    left += right;
                    left++;
                    var sum = left + right;
                    var converted = (int)sum;
                    var value = Probe.Infrastructure.NativeMembers.Value;
                    Probe.Infrastructure.NativeMembers.Changed += callback;
                    Probe.Infrastructure.NativeMembers.Changed -= callback;
                    return converted + value + left[0];
                }
            }
        }
        """;

    /// <summary>通常の読取りと条件付き書込みで異なる native accessor を起動する source</summary>
    internal const string CoalescingAccessorUseSites = """
        using System.Runtime.InteropServices;

        namespace Probe.Infrastructure
        {
            internal static class NativeMembers
            {
            #pragma warning disable CS0626
                public static extern int? Value
                {
                    [DllImport("probe")]
                    get;
                    set;
                }
            #pragma warning restore CS0626
            }
        }

        namespace Probe.Application
        {
            internal static class NativeUseSites
            {
                internal static void ReadAndAssign()
                {
                    _ = Probe.Infrastructure.NativeMembers.Value;
                    Probe.Infrastructure.NativeMembers.Value ??= 42;
                }
            }
        }
        """;

    /// <summary>extern member 宣言の発火 source</summary>
    internal const string ExternMembers = """
        using System;
        using System.Runtime.InteropServices;

        namespace Probe.Application;

        internal sealed class NativeMembers
        {
            [DllImport("probe")]
            public static extern NativeMembers operator +(
                NativeMembers left,
                NativeMembers right);

            [DllImport("probe")]
            public static extern explicit operator int(NativeMembers value);

            public static extern int Value
            {
                [DllImport("probe")]
                get;
            }

            [method: DllImport("probe")]
            public static extern event Action Changed;

        #pragma warning disable CS0626
            public extern int this[int index] { get; }
        #pragma warning restore CS0626
        }
        """;
}
