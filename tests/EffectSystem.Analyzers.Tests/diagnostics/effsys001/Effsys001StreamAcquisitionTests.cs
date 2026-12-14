using System.Collections.Immutable;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.Diagnostics;
using TUnit.Assertions;
using TUnit.Assertions.Extensions;
using TUnit.Core;
using static EffectSystem.Analyzers.Tests.DisciplineAnalyzerTestHarness;

namespace EffectSystem.Analyzers.Tests.Diagnostics.Effsys001;

/// <summary>資源取得構造の原始効果診断</summary>
public sealed class Effsys001StreamAcquisitionTests
{
    /// <summary>外部資源 I/O に対する EFFSYS001 発火</summary>
    [Test]
    public async Task Effsys001_detects_persistence_and_stream_primitive_effects()
    {
        var diagnostics = await RunAnalyzer(
            """
            namespace Probe.Domain;

            internal static class PrimitiveEffects
            {
                internal static string ReadFile() => System.IO.File.ReadAllText("input.txt");

                internal static System.Collections.Generic.IEnumerable<string> ListFiles() =>
                    System.IO.Directory.EnumerateFiles(".");

                internal static int ReadStream(System.IO.Stream stream, byte[] buffer) =>
                    stream.Read(buffer, 0, buffer.Length);

                internal static string? ReadText(System.IO.StreamReader reader) => reader.ReadLine();

                internal static int ReadTextBlock(System.IO.StreamReader reader, char[] buffer) =>
                    reader.ReadBlock(buffer, 0, buffer.Length);

                internal static void WriteText(System.IO.StreamWriter writer) => writer.WriteLine("value");

                internal static void WriteNumber(System.IO.StreamWriter writer) => writer.WriteLine(42);
            }
            """
        );

        await AssertIds(
            diagnostics,
            "EFFSYS001",
            "EFFSYS001",
            "EFFSYS001",
            "EFFSYS001",
            "EFFSYS001",
            "EFFSYS001",
            "EFFSYS001"
        );
    }

    /// <summary>取得資源の基底型に基づく EFFSYS001 構造診断</summary>
    [Test]
    public async Task Effsys001_detects_acquisition_base_type_construction_and_factories_structurally()
    {
        var diagnostics = await RunAnalyzer(
            """
            namespace Probe.Domain
            {
                internal static class StructuralAcquisition
                {
                    internal static System.IO.Stream OpenPipe() =>
                        new System.IO.Pipes.NamedPipeClientStream(".", "pipe");

                    internal static System.IO.Stream OpenView(
                        System.IO.MemoryMappedFiles.MemoryMappedFile file) =>
                        file.CreateViewStream();
                }
            }

            namespace Probe.Infrastructure
            {
                internal static class AdapterAcquisition
                {
                    internal static System.IO.Stream OpenPipe() =>
                        new System.IO.Pipes.NamedPipeClientStream(".", "pipe");

                    internal static System.IO.Stream OpenView(
                        System.IO.MemoryMappedFiles.MemoryMappedFile file) =>
                        file.CreateViewStream();
                }
            }
            """
        );

        await AssertIds(diagnostics, "EFFSYS001", "EFFSYS001");
    }

    /// <summary>MemoryStream 構築に対する取得構造規則の非発火</summary>
    [Test]
    public async Task Effsys001_does_not_detect_in_memory_stream_construction_via_the_structural_rule()
    {
        var diagnostics = await RunAnalyzer(
            """
            namespace Probe.Domain;

            internal static class InMemoryBuffer
            {
                internal static System.IO.MemoryStream Buffer() => new();

                internal static System.IO.MemoryStream Copy(byte[] bytes) => new(bytes);
            }
            """
        );

        await AssertIds(diagnostics);
    }
}
