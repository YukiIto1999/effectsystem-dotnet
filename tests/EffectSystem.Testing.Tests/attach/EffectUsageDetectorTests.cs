using EffectSystem.Testing.Attach;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using TUnit.Assertions;
using TUnit.Assertions.Extensions;
using TUnit.Core;

namespace EffectSystem.Testing.Tests.Attach;

/// <summary>Effect 使用の semantic 検出</summary>
public sealed class EffectUsageDetectorTests
{
    /// <summary>Effect 型を定義する metadata assembly の source</summary>
    private const string EffectDefinitionSource = """
        namespace EffectSystem.Domain
        {
            public interface IEffectRequirements;
            public sealed class NoRequirements : IEffectRequirements;

            public readonly struct Effect<TRequirements, TFailure, TValue>
                where TRequirements : IEffectRequirements
            {
            }

            public readonly struct EffectContext<TRequirements, TFailure>
                where TRequirements : IEffectRequirements
            {
                public Effect<TRequirements, TFailure, TValue> Sync<TValue>(
                    System.Func<TValue> compute) => default;
            }
        }
        """;

    /// <summary>platform metadata reference の固定集合</summary>
    private static readonly MetadataReference[] PlatformReferences =
        ((string?)AppContext.GetData("TRUSTED_PLATFORM_ASSEMBLIES") ?? "")
        .Split(Path.PathSeparator, StringSplitOptions.RemoveEmptyEntries)
        .Where(path => !string.Equals(
            Path.GetFileNameWithoutExtension(path),
            "EffectSystem",
            StringComparison.Ordinal))
        .Select(path => MetadataReference.CreateFromFile(path))
        .ToArray();

    /// <summary>Effect 定義 assembly の metadata reference</summary>
    private static readonly MetadataReference EffectReference =
        CreateReference("EffectSystem", EffectDefinitionSource);

    /// <summary>Effect 返し facade assembly の metadata reference</summary>
    private static readonly MetadataReference FacadeReference = CreateReference(
        "EffectFacade",
        """
        using EffectSystem.Domain;

        namespace Probe;

        public static class Facade
        {
            public static Effect<NoRequirements, string, int> Build() => default;
        }
        """,
        EffectReference);

    /// <summary>factory 戻り値から推論された Effect 使用の検出</summary>
    [Test]
    public async Task Factory_inference_counts_as_effect_use()
    {
        var compilation = ConsumerCompilation("""
            using EffectSystem.Domain;

            var effect = new EffectContext<NoRequirements, string>().Sync(() => 1);
            """);

        var usesEffect = new EffectUsageDetector().UsesGuardedFeature(compilation);

        await Assert.That(usesEffect).IsTrue();
    }

    /// <summary>facade 戻り値から推論された Effect 使用の検出</summary>
    [Test]
    public async Task Facade_return_type_inference_counts_as_effect_use()
    {
        var compilation = ConsumerCompilation(
            """
            using Probe;

            var effect = Facade.Build();
            """,
            FacadeReference);

        var usesEffect = new EffectUsageDetector().UsesGuardedFeature(compilation);

        await Assert.That(usesEffect).IsTrue();
    }

    /// <summary>別 namespace にある同名型の除外</summary>
    [Test]
    public async Task Unrelated_type_named_effect_does_not_count_as_effect_use()
    {
        var compilation = ConsumerCompilation("""
            namespace Other
            {
                public sealed class Effect;
            }

            namespace Probe
            {
                using Other;

                internal static class Consumer
                {
                    internal static Effect Build() => new();
                }
            }
            """);

        var usesEffect = new EffectUsageDetector().UsesGuardedFeature(compilation);

        await Assert.That(usesEffect).IsFalse();
    }

    /// <summary>consumer source の semantic compilation 構築</summary>
    /// <param name="source">consumer の C# source</param>
    /// <param name="additionalReferences">Effect 定義以外の metadata reference</param>
    /// <returns>Effect 定義を参照する consumer compilation</returns>
    private static CSharpCompilation ConsumerCompilation(
        string source,
        params MetadataReference[] additionalReferences) =>
        CSharpCompilation.Create(
            "EffectUsageConsumer",
            [CSharpSyntaxTree.ParseText(source, path: "consumer.cs")],
            PlatformReferences
                .Append(EffectReference)
                .Concat(additionalReferences),
            new CSharpCompilationOptions(OutputKind.ConsoleApplication));

    /// <summary>C# source からの metadata reference 構築</summary>
    /// <param name="assemblyName">出力 assembly 名</param>
    /// <param name="source">metadata image へ compile する C# source</param>
    /// <param name="additionalReferences">platform 以外の metadata reference</param>
    /// <returns>出力 image を保持する metadata reference</returns>
    private static PortableExecutableReference CreateReference(
        string assemblyName,
        string source,
        params MetadataReference[] additionalReferences)
    {
        var compilation = CSharpCompilation.Create(
            assemblyName,
            [CSharpSyntaxTree.ParseText(source)],
            PlatformReferences.Concat(additionalReferences),
            new CSharpCompilationOptions(OutputKind.DynamicallyLinkedLibrary));
        using var image = new MemoryStream();
        var result = compilation.Emit(image);
        if (!result.Success)
        {
            throw new InvalidOperationException(
                assemblyName + " の metadata fixture を構築できない:\n" +
                string.Join("\n", result.Diagnostics));
        }

        return MetadataReference.CreateFromImage(image.ToArray());
    }
}
