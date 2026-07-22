using TypeModeling.Testing.Attach;

namespace EffectSystem.Testing.Tests.Attach;

/// <summary>Effect analyzer attachment 用の一時 repository fixture</summary>
internal sealed class TemporaryEffectAnalyzerAttachmentFixture : IDisposable
{
    private const string AnalyzerProjectFile =
            """
            <Project Sdk="Microsoft.NET.Sdk">
              <PropertyGroup>
                <TargetFramework>netstandard2.0</TargetFramework>
                <AssemblyName>Fixture.Analyzers</AssemblyName>
              </PropertyGroup>
            </Project>
            """;

    private const string AnalyzerProbeSource =
        "namespace Fixture.Analyzers { internal sealed class AnalyzerProbe { } }";

    private const string EffectProjectFile =
            """
            <Project Sdk="Microsoft.NET.Sdk">
              <PropertyGroup>
                <TargetFramework>net10.0</TargetFramework>
                <AssemblyName>EffectSystem</AssemblyName>
              </PropertyGroup>
            </Project>
            """;

    private const string EffectProbeSource =
            """
            namespace EffectSystem.Domain;

            public readonly struct Effect<TRequirements, TFailure, TValue>;
            """;

    private const string ConsumerProjectFile =
            """
            <Project Sdk="Microsoft.NET.Sdk">
              <PropertyGroup>
                <TargetFramework>net10.0</TargetFramework>
                <AssemblyName>Fixture.Consumer</AssemblyName>
              </PropertyGroup>
              <ItemGroup>
                <ProjectReference Include="../effect/Effect.csproj" />
                <ProjectReference Include="../analyzers/Fixture.Analyzers.csproj"
                                  OutputItemType="Analyzer"
                                  ReferenceOutputAssembly="false" />
              </ItemGroup>
            </Project>
            """;

    private const string ConsumerProbeSource =
            """
            using EffectSystem.Domain;

            namespace Fixture.Consumer;

            internal sealed class Consumer
            {
                private Effect<int, string, int> effect;
            }
            """;

    /// <summary>一時 repository の構築</summary>
    internal TemporaryEffectAnalyzerAttachmentFixture()
    {
        RepoRoot = Path.Combine(
            Path.GetTempPath(),
            $"EffectSystem.Testing.AnalyzerAttachment.{Guid.NewGuid():N}");
        CreateProjectFiles();
        Requirement = CreateRequirement();
    }

    private void CreateProjectFiles()
    {
        var analyzerDirectory = Path.Combine(RepoRoot, "analyzers");
        var effectDirectory = Path.Combine(RepoRoot, "effect");
        var consumerDirectory = Path.Combine(RepoRoot, "consumer");
        Directory.CreateDirectory(analyzerDirectory);
        Directory.CreateDirectory(effectDirectory);
        Directory.CreateDirectory(consumerDirectory);

        File.WriteAllText(Path.Combine(analyzerDirectory, "Fixture.Analyzers.csproj"), AnalyzerProjectFile);
        File.WriteAllText(
            Path.Combine(analyzerDirectory, "AnalyzerProbe.cs"),
            AnalyzerProbeSource);
        File.WriteAllText(Path.Combine(effectDirectory, "Effect.csproj"), EffectProjectFile);
        File.WriteAllText(Path.Combine(effectDirectory, "Effect.cs"), EffectProbeSource);
        File.WriteAllText(Path.Combine(consumerDirectory, "Consumer.csproj"), ConsumerProjectFile);
        File.WriteAllText(Path.Combine(consumerDirectory, "Consumer.cs"), ConsumerProbeSource);
    }

    private static AnalyzerAttachmentRequirement CreateRequirement() =>
        new(
            "analyzers/Fixture.Analyzers.csproj",
            new HashSet<string>(StringComparer.Ordinal),
            new HashSet<string>(StringComparer.Ordinal) { "EFFSYS" },
            new HashSet<string>(StringComparer.Ordinal) { "consumer/Consumer.csproj" },
            new HashSet<string>(StringComparer.Ordinal) { "Effect", "Effect.EarlyWarning" });

    /// <summary>一時 repository の絶対 path</summary>
    internal string RepoRoot { get; }

    /// <summary>attachment engine へ渡す Effect analyzer 要件</summary>
    internal AnalyzerAttachmentRequirement Requirement { get; }

    /// <summary>一時 repository の削除</summary>
    public void Dispose() => Directory.Delete(RepoRoot, recursive: true);
}
