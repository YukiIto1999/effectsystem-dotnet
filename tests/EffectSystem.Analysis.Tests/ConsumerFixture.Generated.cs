namespace EffectSystem.Analysis.Tests;

/// <summary>contract-generator が出す C# project の形を、利用側の repository へ書く fixture の部分</summary>
internal sealed partial class ConsumerFixture
{
    /// <summary>generator が出す project に共通の property</summary>
    private const string GeneratedProperties = """
        <TargetFramework>net10.0</TargetFramework>
        <LangVersion>14</LangVersion>
        <Nullable>enable</Nullable>
        <ImplicitUsings>enable</ImplicitUsings>
        <JsonSerializerIsReflectionEnabledByDefault>false</JsonSerializerIsReflectionEnabledByDefault>
        """;

    /// <summary>取り込んだ checkout の隣にある TypeModeling の実行時のライブラリの project の絶対 path</summary>
    internal string TypeModelingRuntimeProject =>
        Path.GetFullPath(
            Path.Combine(
                Checkout,
                "..",
                "typemodeling-dotnet",
                "src",
                "TypeModeling",
                "TypeModeling.csproj"
            )
        );

    /// <summary>generator が出す Types と Provider の project を書く</summary>
    /// <remarks>
    /// contract-generator の src/targets/csharp/project-files.ts が出す形に従う。
    /// Types は TypeModeling の実行時のライブラリを、Provider は Types と EffectSystem の実行時のライブラリを参照する。
    /// ライブラリの path は、利用側の repository が Directory.Build.props の property に 1 度だけ書く。
    /// analyzer への参照は書かない。
    /// </remarks>
    /// <param name="directory">生成 project を置く、root からの相対 directory</param>
    /// <param name="reached">
    /// true なら root の Directory.Build.props が届く位置に置く。
    /// false なら、property だけを持ち親を import しない Directory.Build.props の下に置く
    /// </param>
    internal void WriteGeneratedContractProjects(string directory = "generated", bool reached = true)
    {
        var typeModelingProject = TypeModelingRuntimeProject;
        var effectSystemProject = Path.Combine(
            Checkout,
            "src",
            "EffectSystem",
            "EffectSystem.csproj"
        );
        var runtimePaths = $"""
            <PropertyGroup>
              <TypeModelingProjectPath>{typeModelingProject}</TypeModelingProjectPath>
              <EffectSystemProjectPath>{effectSystemProject}</EffectSystemProjectPath>
            </PropertyGroup>
            """;
        WriteFile(
            "Directory.Build.props",
            $"""
            <Project>
              {runtimePaths}
              <Import Project="{Path.Combine(Checkout, "EffectSystem.Analysis.props")}" />
            </Project>
            """
        );
        if (!reached)
            WriteFile($"{directory}/Directory.Build.props", $"<Project>{runtimePaths}</Project>");

        WriteGeneratedProject(
            $"{directory}/types/Contract.Types.csproj",
            "Contract.Types",
            "$(TypeModelingProjectPath)"
        );
        WriteFile(
            $"{directory}/types/Order.cs",
            "namespace Contract.Types; public sealed record Order(string Id);"
        );
        WriteGeneratedProject(
            $"{directory}/provider/Contract.Provider.csproj",
            "Contract.Provider",
            "../types/Contract.Types.csproj",
            "$(EffectSystemProjectPath)"
        );
        WriteFile(
            $"{directory}/provider/Provider.cs",
            "namespace Contract.Provider; public static class Provider { public static Contract.Types.Order Make() => new(\"1\"); }"
        );
    }

    /// <summary>generator が出す形の project を書く</summary>
    /// <param name="relativePath">root からの project の相対 path</param>
    /// <param name="assemblyName">project の AssemblyName</param>
    /// <param name="references">ProjectReference の Include</param>
    private void WriteGeneratedProject(
        string relativePath,
        string assemblyName,
        params string[] references
    ) =>
        WriteFile(
            relativePath,
            $"""
            <Project Sdk="Microsoft.NET.Sdk">
              <PropertyGroup>
                {GeneratedProperties}
                <AssemblyName>{assemblyName}</AssemblyName>
              </PropertyGroup>
              <ItemGroup>
                {string.Join("\n    ", references.Select(include => $"<ProjectReference Include=\"{include}\" />"))}
              </ItemGroup>
            </Project>
            """
        );
}
