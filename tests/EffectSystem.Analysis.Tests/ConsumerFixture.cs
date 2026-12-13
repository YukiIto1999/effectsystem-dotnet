using System.Diagnostics;
using System.Reflection;
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;
using System.Text.RegularExpressions;

namespace EffectSystem.Analysis.Tests;

/// <summary>EffectSystem.Analysis.props を Directory.Build.props から取り込む利用側 repository の一時 fixture</summary>
internal sealed partial class ConsumerFixture : IDisposable
{
    /// <summary>fixture の build に共通の引数。node を残さず、compile はこの走行の compiler server に任せ、audit の通信を避ける</summary>
    private static readonly string[] BuildArguments =
    [
        "-nologo",
        "-v:m",
        "-nodeReuse:false",
        $"-p:SharedCompilationId={CompilerServer.PipeName}",
        "-p:NuGetAudit=false",
    ];

    /// <summary>build の終了を待つ時間</summary>
    private static readonly TimeSpan BuildTimeout = TimeSpan.FromMinutes(5);

    /// <summary>TypeModeling の閉じた型の宣言と、規則に従う使い方。EffectSystem の規則にも従う</summary>
    internal const string CleanSource = """
        namespace TypeModeling.Domain
        {
            [System.AttributeUsage(System.AttributeTargets.Class | System.AttributeTargets.Enum)]
            public sealed class ClosedAttribute : System.Attribute;

            [System.AttributeUsage(System.AttributeTargets.Assembly, AllowMultiple = true)]
            public sealed class ClosedSubtypeCountAttribute(System.Type closedType, int directSubtypeCount) : System.Attribute
            {
                public System.Type ClosedType { get; } = closedType;
                public int DirectSubtypeCount { get; } = directSubtypeCount;
            }
        }

        namespace Fixture.Consumer.Domain
        {
            using TypeModeling.Domain;

            [Closed]
            public abstract class Shape
            {
                private Shape() { }

                public sealed class Circle : Shape;
            }

            internal static class Clean
            {
                internal static int Add(int left, int right) => left + right;
            }
        }
        """;

    /// <summary>domain の層から時刻を直に取る違反。EFFSYS001 になる</summary>
    internal const string ViolatingSource =
        CleanSource
        + """


            namespace Fixture.Consumer.Domain
            {
                internal static class Violation
                {
                    internal static System.DateTimeOffset Now() => System.DateTimeOffset.UtcNow;
                }
            }
            """;

    /// <summary>閉じた class を abstract で宣言しない違反。TypeModeling の TYPMOD003 になる</summary>
    internal const string TypeModelingViolatingSource =
        CleanSource
        + """


            namespace Fixture.Consumer.Domain
            {
                [TypeModeling.Domain.Closed]
                public class Concrete;
            }
            """;

    /// <summary>一時 repository の root</summary>
    private readonly string _root = Path.Combine(
        Path.GetTempPath(),
        "effectsystem-analysis-" + Guid.NewGuid().ToString("N")
    );

    /// <summary>利用側の repository を、取り込む props を指して構築する</summary>
    /// <param name="checkout">取り込む EffectSystem の checkout。省略すると、この test が属する checkout</param>
    internal ConsumerFixture(string? checkout = null)
    {
        Checkout = checkout ?? CurrentCheckout();
        TypeModelingCheckout = checkout is null
            ? CurrentTypeModelingCheckout()
            : Path.GetFullPath(Path.Combine(checkout, "..", "typemodeling-dotnet"));
        TypeModelingCheckoutVariable = checkout is null ? TypeModelingCheckout : null;
        Directory.CreateDirectory(Path.Combine(_root, "consumer"));
        File.WriteAllText(
            Path.Combine(_root, "Directory.Build.props"),
            $"""
            <Project>
              <Import Project="{Path.Combine(Checkout, "EffectSystem.Analysis.props")}" />
            </Project>
            """
        );
        WriteProject();
        WriteSource(CleanSource);
    }

    /// <summary>取り込む EffectSystem の checkout の root</summary>
    internal string Checkout { get; }

    /// <summary>取り込んだ checkout が参照する TypeModeling の checkout の root</summary>
    /// <remarks>この test が属する checkout なら、その build が解決した TypeModeling。写しなら、写しの隣の typemodeling-dotnet</remarks>
    internal string TypeModelingCheckout { get; }

    /// <summary>fixture の build に渡す環境変数 TypeModelingCheckout。null なら外し、写しの置き場の既定と宣言に任せる</summary>
    private string? TypeModelingCheckoutVariable { get; }

    /// <summary>取り込んだ checkout の EffectSystem の analyzer project の絶対 path</summary>
    internal string AnalyzerProject =>
        Path.Combine(Checkout, "src", "EffectSystem.Analyzers", "EffectSystem.Analyzers.csproj");

    /// <summary>取り込んだ checkout が参照する TypeModeling の analyzer project の絶対 path</summary>
    internal string TypeModelingAnalyzerProject =>
        Path.Combine(
            TypeModelingCheckout,
            "src",
            "TypeModeling.Analyzers",
            "TypeModeling.Analyzers.csproj"
        );

    /// <summary>利用側の project を書く</summary>
    /// <param name="body">PropertyGroup と ItemGroup などの本体。{Analyzer} は EffectSystem の、{TypeModelingAnalyzer} は TypeModeling の analyzer project の絶対 path に置き換える</param>
    /// <param name="frameworks">TargetFramework か TargetFrameworks の宣言</param>
    internal void WriteProject(
        string body = "",
        string frameworks = "<TargetFramework>net10.0</TargetFramework>"
    ) =>
        File.WriteAllText(
            Path.Combine(_root, "consumer", "Consumer.csproj"),
            $"""
            <Project Sdk="Microsoft.NET.Sdk">
              <PropertyGroup>
                {frameworks}
                <AssemblyName>Fixture.Consumer</AssemblyName>
                <ImplicitUsings>disable</ImplicitUsings>
                <Nullable>disable</Nullable>
                <TreatWarningsAsErrors>true</TreatWarningsAsErrors>
              </PropertyGroup>
              {Tokens(body)}
            </Project>
            """
        );

    /// <summary>利用側の source を書く</summary>
    /// <param name="source">C# source</param>
    internal void WriteSource(string source) => WriteFile("consumer/Source.cs", source);

    /// <summary>利用側の repository の中に file を書く</summary>
    /// <param name="relativePath">root からの相対 path</param>
    /// <param name="content">file の内容。{Analyzer} と {TypeModelingAnalyzer} は analyzer project の絶対 path に置き換える</param>
    internal void WriteFile(string relativePath, string content)
    {
        var path = Path.Combine(_root, relativePath);
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        File.WriteAllText(path, Tokens(content));
    }

    /// <summary>利用側の project を build する</summary>
    /// <param name="arguments">dotnet build に足す引数</param>
    /// <returns>終了 code と、build が報告した error</returns>
    internal Task<BuildResult> BuildAsync(params string[] arguments) =>
        RunAsync(
            Path.Combine(_root, "consumer"),
            "Consumer.csproj",
            arguments,
            TypeModelingCheckoutVariable
        );

    /// <summary>一時 repository の削除</summary>
    public void Dispose() => Directory.Delete(_root, recursive: true);

    /// <summary>この test が属する EffectSystem の checkout の root</summary>
    /// <param name="sourcePath">呼び出し元 source の絶対 path</param>
    /// <returns>checkout の root</returns>
    internal static string CurrentCheckout([CallerFilePath] string sourcePath = "") =>
        Path.GetFullPath(Path.Combine(Path.GetDirectoryName(sourcePath)!, "..", ".."));

    /// <summary>この test が属する checkout の build が TypeModelingCheckout から解決した TypeModeling の checkout の root</summary>
    /// <returns>checkout の root</returns>
    internal static string CurrentTypeModelingCheckout() =>
        Path.GetFullPath(
            typeof(ConsumerFixture)
                .Assembly.GetCustomAttributes<AssemblyMetadataAttribute>()
                .Single(attribute => attribute.Key == "TypeModelingCheckout")
                .Value!
        );

    /// <summary>build が報告する error の行</summary>
    /// <returns>error の ID と message を取る正規表現</returns>
    [GeneratedRegex(@"error [A-Za-z]+\d+: [^\[\r\n]*")]
    private static partial Regex ErrorPattern();

    /// <summary>text の中の analyzer project の token を絶対 path に置き換える</summary>
    /// <param name="text">置き換える text</param>
    /// <returns>置き換えた text</returns>
    private string Tokens(string text) =>
        text.Replace(
                "{TypeModelingAnalyzer}",
                TypeModelingAnalyzerProject,
                StringComparison.Ordinal
            )
            .Replace(
                "{TypeModelingProps}",
                Path.Combine(TypeModelingCheckout, "TypeModeling.Analysis.props"),
                StringComparison.Ordinal
            )
            .Replace("{Analyzer}", AnalyzerProject, StringComparison.Ordinal);

    /// <summary>dotnet host の実行 path の解決</summary>
    /// <returns>dotnet host の path。見つからなければ PATH で引く名前</returns>
    [System.Diagnostics.CodeAnalysis.SuppressMessage(
        "ApiDesign",
        "RS0030:Do not use banned APIs",
        Justification = "子の dotnet を起動する host の慣習の変数で、設定の値ではない"
    )]
    private static string DotnetExecutable()
    {
        var configured = Environment.GetEnvironmentVariable("DOTNET_HOST_PATH");
        if (!string.IsNullOrWhiteSpace(configured))
            return configured;

        var dotnetRoot = new DirectoryInfo(RuntimeEnvironment.GetRuntimeDirectory())
            .Parent
            ?.Parent
            ?.Parent;
        var host = dotnetRoot is null ? null : Path.Combine(dotnetRoot.FullName, "dotnet");
        return host is not null && File.Exists(host) ? host : "dotnet";
    }
}

/// <summary>build の結果</summary>
/// <param name="ExitCode">dotnet build の終了 code</param>
/// <param name="Errors">build が報告した error の ID と message</param>
internal sealed record BuildResult(int ExitCode, IReadOnlyList<string> Errors)
{
    /// <summary>build が成功したか</summary>
    internal bool Succeeded => ExitCode == 0;

    /// <summary>指定した ID の error があるか</summary>
    /// <param name="id">診断か build の error の ID</param>
    /// <returns>ある場合に true</returns>
    internal bool Reports(string id) =>
        Errors.Any(error => error.StartsWith($"error {id}:", StringComparison.Ordinal));

    /// <summary>失敗の説明に使う、error の一覧</summary>
    /// <returns>改行で区切った error</returns>
    internal string Describe() => $"exit {ExitCode}\n" + string.Join("\n", Errors);
}
