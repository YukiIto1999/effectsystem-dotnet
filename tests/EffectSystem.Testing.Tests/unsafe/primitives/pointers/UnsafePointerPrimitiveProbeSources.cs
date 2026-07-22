namespace EffectSystem.Testing.Tests.Unsafe.Primitives.Pointers;

/// <summary>unsafe ポインター終端規則の検査用ソース</summary>
internal static class UnsafeTerminationProbeSources
{
    /// <summary>raw data pointer の発火 source</summary>
    internal const string RawDataPointers =
        """
        using unsafe IntPointer = int*;

        namespace Probe.Application;

        internal struct Cell
        {
            internal int Value;
        }

        internal static unsafe class PointerProbe
        {
            internal static int Use(IntPointer pointer)
            {
                var value = *pointer;
                pointer[0] = value + 1;
                IntPointer address = &value;
                Cell cell = default;
                Cell* cellPointer = &cell;
                cellPointer->Value = *address;
                return cellPointer->Value;
            }
        }
        """;

    /// <summary>raw pointer stackalloc の発火 source</summary>
    internal const string RawPointerStackalloc =
        """
        namespace Probe.Application;

        internal static unsafe class RawStackalloc
        {
            internal static int Use()
            {
                var pointer = stackalloc int[1];
                pointer[0] = 1;
                return pointer[0];
            }
        }
        """;

    /// <summary>Span stackalloc の非発火 source</summary>
    internal const string SpanStackalloc =
        """
        using System;

        namespace Probe.Application;

        internal static class SafeStackalloc
        {
            internal static int Use()
            {
                Span<int> values = stackalloc int[1];
                values[0] = 1;
                return values[0];
            }
        }
        """;

    /// <summary>function pointer alias の発火 source</summary>
    internal const string FunctionPointerAlias =
        """
        using unsafe Callback = delegate* unmanaged<int, int>;

        namespace Probe.Application;

        internal static unsafe class FunctionPointerAliasProbe
        {
            internal static Callback Identity(Callback callback) => callback;
        }
        """;
}
