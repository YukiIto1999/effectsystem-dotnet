using System.Collections.Immutable;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.Diagnostics;
using TUnit.Assertions;
using TUnit.Assertions.Extensions;
using TUnit.Core;
using static EffectSystem.Analyzers.Tests.DisciplineAnalyzerTestHarness;

namespace EffectSystem.Analyzers.Tests.Diagnostics.Effsys010;

/// <summary>値 interface 宣言の許容判定</summary>
public sealed class Effsys010ValueInterfaceTests
{
    /// <summary>domain 型の framework value interface に対する EFFSYS010 非発火</summary>
    [Test]
    public async Task Effsys010_allows_framework_value_interfaces_in_domain_types()
    {
        var diagnostics = await RunAnalyzer(
            """
            namespace Probe.Domain;

            internal sealed class DomainValue :
                System.IComparable,
                System.IComparable<DomainValue>,
                System.IEquatable<DomainValue>,
                System.IFormattable
            {
                private readonly System.IComparable _nonGenericComparable;
                private readonly System.IComparable<DomainValue> _comparable;
                private readonly System.IConvertible _convertible;
                private readonly System.IEquatable<DomainValue> _equatable;
                private readonly System.IFormattable _formattable;
                private readonly System.ISpanFormattable _spanFormattable;
                private readonly System.IUtf8SpanFormattable _utf8SpanFormattable;

                internal DomainValue(
                    System.IComparable nonGenericComparable,
                    System.IComparable<DomainValue> comparable,
                    System.IConvertible convertible,
                    System.IEquatable<DomainValue> equatable,
                    System.IFormattable formattable,
                    System.ISpanFormattable spanFormattable,
                    System.IUtf8SpanFormattable utf8SpanFormattable)
                {
                    _nonGenericComparable = nonGenericComparable;
                    _comparable = comparable;
                    _convertible = convertible;
                    _equatable = equatable;
                    _formattable = formattable;
                    _spanFormattable = spanFormattable;
                    _utf8SpanFormattable = utf8SpanFormattable;
                }

                public int CompareTo(object? other) => 0;

                public int CompareTo(DomainValue? other) => 0;

                public bool Equals(DomainValue? other) => other is not null;

                public string ToString(string? format, System.IFormatProvider? formatProvider) =>
                    string.Empty;
            }
            """
        );

        await Assert
            .That(diagnostics.Count(diagnostic => diagnostic.Id == "EFFSYS010"))
            .IsEqualTo(0);
    }

    /// <summary>LINQ data collection interface に対する EFFSYS010 非発火</summary>
    [Test]
    public async Task Effsys010_allows_linq_data_collection_interfaces()
    {
        var diagnostics = await RunAnalyzer(
            """
            namespace Probe.Domain;

            internal static class Collections
            {
                internal static int Count(
                    System.Linq.ILookup<string, int> lookup,
                    System.Linq.IGrouping<string, int> grouping)
                {
                    System.Linq.ILookup<string, int> localLookup = lookup;
                    System.Linq.IGrouping<string, int> localGrouping = grouping;
                    return localLookup.Count + System.Linq.Enumerable.Count(localGrouping);
                }
            }
            """
        );

        await Assert
            .That(diagnostics.Count(diagnostic => diagnostic.Id == "EFFSYS010"))
            .IsEqualTo(0);
    }
}
