namespace EffectSystem.Testing.Tests.Unsafe.Types.Interop;

/// <summary>interop 型終端規則の検査用ソース</summary>
internal static class UnsafeTerminationProbeSources
{
    /// <summary>未列挙 interop API の発火 source</summary>
    internal const string PreviouslyUnlistedInteropApis =
        """
        using System;
        using System.Runtime.CompilerServices;
        using System.Runtime.InteropServices;

        namespace Probe.Application;

        [StructLayout(LayoutKind.Sequential)]
        internal struct NativeShape
        {
            internal int Value;
        }

        internal static class PreviouslyUnlistedNativeApis
        {
            internal static void Use(RuntimeArgumentHandle arguments, SafeHandle? safeHandle)
            {
                var handle = GCHandle.Alloc(new object());
                handle.Free();
                _ = new Func<object, GCHandle>(GCHandle.Alloc);
                _ = RuntimeHelpers.AllocateTypeAssociatedMemory(
                    typeof(PreviouslyUnlistedNativeApis), 1);
                _ = new Func<Type, int, IntPtr>(
                    RuntimeHelpers.AllocateTypeAssociatedMemory);
                Span<int> values = [];
                _ = MemoryMarshal.AsBytes(values);
                _ = arguments;
                _ = safeHandle;
            }
        }
        """;

    /// <summary>adapter 由来 interop 型の発火 source</summary>
    internal const string InteropTypeUseSites =
        """
        using System.Runtime.InteropServices;

        namespace Probe.Infrastructure
        {
            internal delegate GCHandle NativeFactory();

            internal static class NativeAdapter
            {
                internal static GCHandle Acquire() => default;
            }
        }

        namespace Probe.Application
        {
            internal static class PureUseSite
            {
                internal static void Use()
                {
                    var handle = Probe.Infrastructure.NativeAdapter.Acquire();
                    Probe.Infrastructure.NativeFactory factory =
                        Probe.Infrastructure.NativeAdapter.Acquire;
                }
            }
        }
        """;

    /// <summary>wrapped interop 型の発火 source</summary>
    internal const string WrappedInteropTypeUseSites =
        """
        using System.Collections.Generic;
        using System.Runtime.InteropServices;

        namespace Probe.Infrastructure
        {
            internal sealed class Outer<T>
            {
                internal sealed class Inner { }
            }

            internal sealed class Constrained<T> where T : SafeHandle { }

            internal interface INativeMarshaler : ICustomMarshaler { }

            internal static class NativeAdapter
            {
                internal static GCHandle[] AcquireArray() => [];
                internal static List<GCHandle> AcquireList() => [];
                internal static Outer<GCHandle>.Inner AcquireNested() => new();
                internal static GCHandle? AcquireNullable() => null;
                internal static INativeMarshaler AcquireMarshaler() =>
                    throw new System.NotImplementedException();
            }
        }

        namespace Probe.Application
        {
            internal static class PureUseSite
            {
                internal static void Use()
                {
                    var array = Probe.Infrastructure.NativeAdapter.AcquireArray();
                    var list = Probe.Infrastructure.NativeAdapter.AcquireList();
                    var nested = Probe.Infrastructure.NativeAdapter.AcquireNested();
                    var nullable = Probe.Infrastructure.NativeAdapter.AcquireNullable();
                    var marshaler = Probe.Infrastructure.NativeAdapter.AcquireMarshaler();
                }
            }

            internal static class ConstrainedUseSite
            {
                internal static T Identity<T>(T value) where T : SafeHandle => value;
            }
        }
        """;

    /// <summary>SafeHandle 派生型の発火 source</summary>
    internal const string SafeHandleDerivedUseSite =
        """
        using System;
        using System.Runtime.InteropServices;

        namespace Probe.Infrastructure
        {
            internal sealed class NativeHandle : SafeHandle
            {
                internal NativeHandle() : base(IntPtr.Zero, ownsHandle: true) { }
                public override bool IsInvalid => false;
                protected override bool ReleaseHandle() => true;
            }

            internal static class NativeAdapter
            {
                internal static NativeHandle Acquire() => new();
            }
        }

        namespace Probe.Application
        {
            internal static class PureUseSite
            {
                internal static void Use()
                {
                    var handle = Probe.Infrastructure.NativeAdapter.Acquire();
                }
            }
        }
        """;
}
