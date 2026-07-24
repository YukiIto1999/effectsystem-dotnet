using System.Collections.Immutable;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.Diagnostics;
using TUnit.Assertions;
using TUnit.Assertions.Extensions;
using TUnit.Core;
using static EffectSystem.Analyzers.Tests.DisciplineAnalyzerTestHarness;

namespace EffectSystem.Analyzers.Tests.Diagnostics.Effsys012;

/// <summary>primary constructor capture の書込診断</summary>
public sealed class Effsys012PrimaryConstructorTests
{
    private const string PrimaryConstructorWriteProbeSource =
            """
            namespace Probe.Application;

            internal sealed class Incremented(int incremented)
            {
                internal int Next() => ++incremented;
            }

            internal sealed class Decremented(int decremented)
            {
                internal int Previous() => decremented--;
            }

            internal sealed class Assigned(int assigned)
            {
                internal int Replace(int next) => assigned = next;
            }

            internal sealed class Compounded(int compounded)
            {
                internal int Add(int value) => compounded += value;
            }

            internal sealed class Coalesced(int? coalesced)
            {
                internal int Initialize() => coalesced ??= 0;
            }

            internal sealed class ByReference(int byReference)
            {
                internal void Update() => Increment(ref byReference);

                private static void Increment(ref int value) => value++;
            }

            internal sealed class ByOutput(int byOutput)
            {
                internal void Update() => Set(out byOutput);

                private static void Set(out int value) => value = 1;
            }

            internal struct StructCounter(int structValue)
            {
                internal int Next() => ++structValue;
            }
            """;

    /// <summary>primary constructor parameter の書込式を指す診断位置</summary>
    [Test]
    public async Task Effsys012_reports_primary_constructor_parameter_write_anchors_for_classes_and_structs()
    {
        var diagnostics = await RunAnalyzer(PrimaryConstructorWriteProbeSource);

        var names = diagnostics
            .Where(diagnostic => diagnostic.Id == "EFFSYS012")
            .Select(diagnostic => diagnostic.Location.SourceTree!.GetText()
                .ToString(diagnostic.Location.SourceSpan))
            .Order()
            .ToArray();
        await Assert.That(names).IsEquivalentTo([
            "assigned",
            "byOutput",
            "byReference",
            "coalesced",
            "compounded",
            "decremented",
            "incremented",
            "structValue",
        ]);
    }

    /// <summary>primary constructor parameter 読取りに対する EFFSYS012 非発火</summary>
    [Test]
    public async Task Effsys012_allows_read_only_primary_constructor_parameter_use_for_all_types()
    {
        var diagnostics = await RunAnalyzer(
            """
            namespace Probe.Application;

            internal sealed class ReadOnlyCounter(int count)
            {
                internal int Next() => count + 1;

                internal int Current => count;

                internal int Copy()
                {
                    var copy = count;
                    return copy;
                }

                internal int AssignAsSource()
                {
                    var destination = 0;
                    destination = count;
                    return destination;
                }

                internal int PassByIn() => Read(in count);

                private static int Read(in int value) => value;
            }

            internal struct ReadOnlyStructCounter(int count)
            {
                internal int Next() => count + 1;
            }

            internal sealed class ReadOnlyMutableClass(
                System.Runtime.InteropServices.GCHandle handle)
            {
                internal bool Current => handle.IsAllocated;
            }

            internal struct ReadOnlyMutableStruct(
                System.Runtime.InteropServices.GCHandle handle)
            {
                internal bool Current => handle.IsAllocated;
            }
            """);

        await Assert.That(diagnostics.Count(diagnostic => diagnostic.Id == "EFFSYS012")).IsEqualTo(0);
    }
}
