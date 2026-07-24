using System.Collections.Immutable;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.Diagnostics;
using TUnit.Assertions;
using TUnit.Assertions.Extensions;
using TUnit.Core;
using static EffectSystem.Analyzers.Tests.DisciplineAnalyzerTestHarness;

namespace EffectSystem.Analyzers.Tests.Diagnostics.Effsys012;

/// <summary>framework 型の storage 可変性判定</summary>
public sealed class Effsys012FrameworkStorageTests
{
    private const string FrameworkStorageProbeSource =
            """
            namespace System.Collections.Immutable
            {
                internal sealed class ApplicationSnapshot
                {
                    internal sealed class Builder;
                }
            }

            namespace Probe.Domain
            {
                internal readonly struct ReadonlyValue
                {
                    private readonly int _value;
                }

                internal static class FrameworkStorage
                {
                    private static readonly int[] Array = null!;
                    private static readonly System.IO.Stream Stream = null!;
                    private static readonly System.Collections.ArrayList ArrayList = null!;
                    private static readonly System.Collections.BitArray BitArray = null!;
                    private static readonly System.Collections.Hashtable Hashtable = null!;
                    private static readonly System.Collections.Queue Queue = null!;
                    private static readonly System.Collections.SortedList SortedList = null!;
                    private static readonly System.Collections.Stack Stack = null!;
                    private static readonly System.Collections.Generic.Dictionary<string, int> Dictionary = null!;
                    private static readonly System.Collections.Generic.HashSet<int> HashSet = null!;
                    private static readonly System.Collections.Generic.LinkedList<int> LinkedList = null!;
                    private static readonly System.Collections.Generic.List<int> List = null!;
                    private static readonly System.Collections.Generic.PriorityQueue<int, int> PriorityQueue = null!;
                    private static readonly System.Collections.Generic.Queue<int> GenericQueue = null!;
                    private static readonly System.Collections.Generic.SortedDictionary<string, int> SortedDictionary = null!;
                    private static readonly System.Collections.Generic.SortedList<string, int> GenericSortedList = null!;
                    private static readonly System.Collections.Generic.SortedSet<int> SortedSet = null!;
                    private static readonly System.Collections.Generic.Stack<int> GenericStack = null!;
                    private static readonly System.Collections.Generic.ICollection<int> CollectionInterface = null!;
                    private static readonly System.Collections.Generic.IDictionary<string, int> DictionaryInterface = null!;
                    private static readonly System.Collections.Generic.IList<int> ListInterface = null!;
                    private static readonly System.Collections.Generic.ISet<int> SetInterface = null!;
                    private static readonly System.Collections.Concurrent.ConcurrentDictionary<string, int> Concurrent = null!;
                    private static readonly System.Collections.Immutable.ImmutableArray<int>.Builder ArrayBuilder = null!;
                    private static readonly System.Collections.Immutable.ImmutableDictionary<string, int>.Builder DictionaryBuilder = null!;
                    private static readonly System.Collections.Immutable.ImmutableHashSet<int>.Builder HashSetBuilder = null!;
                    private static readonly System.Collections.Immutable.ImmutableList<int>.Builder ListBuilder = null!;
                    private static readonly System.Collections.Immutable.ImmutableSortedDictionary<string, int>.Builder SortedDictionaryBuilder = null!;
                    private static readonly System.Collections.Immutable.ImmutableSortedSet<int>.Builder SortedSetBuilder = null!;
                    private static readonly System.Text.StringBuilder StringBuilder = null!;
                    private static readonly System.Text.Json.JsonSerializerOptions JsonSerializerOptions = null!;
                    private static readonly System.Net.Http.HttpClient HttpClient = null!;
                    private static readonly System.Diagnostics.Process Process = null!;
                    private static readonly System.Diagnostics.Stopwatch Stopwatch = null!;
                    private static readonly System.Threading.AsyncLocal<int> AsyncLocal = null!;
                    private static readonly System.Threading.ThreadLocal<int> ThreadLocal = null!;
                    private static readonly System.Lazy<int> Lazy = null!;
                    private static readonly System.Random Random = null!;

                    private static readonly System.Guid Guid;
                    private static readonly System.DateTime DateTime;
                    private static readonly System.Uri Uri = new("https://example.invalid");
                    private static readonly System.Version Version = new(1, 0);
                    private static readonly ReadonlyValue Value;
                    private static readonly System.Collections.Immutable.ImmutableArray<int> ImmutableArray = [];
                    private static readonly System.Collections.Immutable.ImmutableDictionary<string, int> ImmutableDictionary =
                        System.Collections.Immutable.ImmutableDictionary<string, int>.Empty;
                    private static readonly System.Collections.Immutable.ApplicationSnapshot.Builder ApplicationBuilder = new();
                }
            }
            """;

    /// <summary>framework storage 型に対する既知の可変性判定</summary>
    [Test]
    public async Task Effsys012_distinguishes_known_mutable_and_immutable_framework_storage()
    {
        var diagnostics = await RunAnalyzer(FrameworkStorageProbeSource);

        var names = diagnostics
            .Where(diagnostic => diagnostic.Id == "EFFSYS012")
            .Select(diagnostic => diagnostic.Location.SourceTree!.GetText()
                .ToString(diagnostic.Location.SourceSpan))
            .Order()
            .ToArray();
        await Assert.That(names).IsEquivalentTo([
            "Array",
            "ArrayBuilder",
            "ArrayList",
            "AsyncLocal",
            "BitArray",
            "CollectionInterface",
            "Concurrent",
            "Dictionary",
            "DictionaryBuilder",
            "DictionaryInterface",
            "GenericQueue",
            "GenericSortedList",
            "GenericStack",
            "HashSet",
            "HashSetBuilder",
            "Hashtable",
            "HttpClient",
            "JsonSerializerOptions",
            "Lazy",
            "LinkedList",
            "List",
            "ListBuilder",
            "ListInterface",
            "PriorityQueue",
            "Process",
            "Queue",
            "Random",
            "SetInterface",
            "SortedDictionary",
            "SortedDictionaryBuilder",
            "SortedList",
            "SortedSet",
            "SortedSetBuilder",
            "Stack",
            "Stopwatch",
            "Stream",
            "StringBuilder",
            "ThreadLocal",
        ]);
    }
}
