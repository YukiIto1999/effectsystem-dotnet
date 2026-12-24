using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using TypeModeling.Analyzers.Generation.ValueObject;

namespace EffectSystem.Testing.Scanning;

/// <summary>純粋核 source の semantic compilation</summary>
internal sealed class PureCoreSourceCompilation
{
    /// <summary>検査対象のソースコードに適用する C# 構文設定</summary>
    private static readonly CSharpParseOptions ParseOptions = new(LanguageVersion.Preview);

    /// <summary>TypeModeling の analyzer assembly が利用側の build で走らせる全ての generator</summary>
    private static readonly ISourceGenerator[] TypeModelingGenerators =
    [
        .. typeof(ValueObjectGenerator)
            .Assembly.GetTypes()
            .Where(type => type.IsDefined(typeof(GeneratorAttribute), inherit: false))
            .Select(type =>
                ((IIncrementalGenerator)Activator.CreateInstance(type)!).AsSourceGenerator()
            ),
    ];

    /// <summary>純粋核 source の semantic compilation の構築</summary>
    /// <param name="compilation">走査対象の Roslyn compilation</param>
    /// <param name="trees">走査対象の構文木</param>
    private PureCoreSourceCompilation(
        CSharpCompilation compilation,
        IReadOnlyList<SyntaxTree> trees
    )
    {
        Compilation = compilation;
        Trees = trees;
    }

    /// <summary>走査指定から semantic compilation を構築</summary>
    /// <param name="scan">純粋核の source 走査指定</param>
    /// <returns>走査対象の構文木を保持する compilation</returns>
    internal static PureCoreSourceCompilation Create(PureCoreSourceScan scan)
    {
        var trees = SourceFiles(scan)
            .Select(path => CSharpSyntaxTree.ParseText(File.ReadAllText(path), ParseOptions, path))
            .ToList();
        if (scan.GlobalUsings.Length > 0)
        {
            trees.Insert(
                0,
                CSharpSyntaxTree.ParseText(
                    scan.GlobalUsings,
                    ParseOptions,
                    Path.Combine(RepoRoot(scan), "PureCoreSourceScan.GlobalUsings.g.cs")
                )
            );
        }

        var compilation = WithTypeModelingGeneratedSource(
            CSharpCompilation.Create(
                scan.AssemblyName,
                trees,
                References(scan),
                new CSharpCompilationOptions(OutputKind.DynamicallyLinkedLibrary, allowUnsafe: true)
            )
        );
        var errors = compilation
            .GetDiagnostics()
            .Where(diagnostic => diagnostic.Severity == DiagnosticSeverity.Error)
            .ToArray();
        if (errors.Length > 0)
        {
            throw new InvalidOperationException(
                "純粋核 source の semantic compilation に失敗した:\n  "
                    + string.Join("\n  ", errors.Select(error => error.ToString()))
            );
        }

        return new PureCoreSourceCompilation(compilation, trees);
    }

    /// <summary>走査対象の Roslyn compilation</summary>
    internal CSharpCompilation Compilation { get; }

    /// <summary>global using を含み、生成 source を含まない走査構文木</summary>
    internal IReadOnlyList<SyntaxTree> Trees { get; }

    /// <summary>TypeModeling の generator が作る宣言を足した compilation</summary>
    /// <remarks>
    /// 値オブジェクトの構築子など、手書きの source が参照する生成 member のシンボル解決
    /// generator の診断は利用側の build の担当
    /// </remarks>
    /// <param name="compilation">手書きの source だけの compilation</param>
    /// <returns>生成 source を加えた compilation</returns>
    private static CSharpCompilation WithTypeModelingGeneratedSource(CSharpCompilation compilation)
    {
        CSharpGeneratorDriver
            .Create(TypeModelingGenerators, parseOptions: ParseOptions)
            .RunGeneratorsAndUpdateCompilation(compilation, out var generated, out _);
        return (CSharpCompilation)generated;
    }

    /// <summary>走査対象 C# source の安定列挙</summary>
    /// <param name="scan">純粋核の source 走査指定</param>
    /// <returns>重複と除外 path を除いた絶対 path</returns>
    private static IEnumerable<string> SourceFiles(PureCoreSourceScan scan) =>
        scan
            .SourceRoots.Select(root => ResolvePath(scan, root))
            .SelectMany(root => Directory.EnumerateFiles(root, "*.cs", SearchOption.AllDirectories))
            .Select(Path.GetFullPath)
            .Where(path => !IsExcluded(path, scan))
            .Distinct(StringComparer.Ordinal)
            .Order(StringComparer.Ordinal);

    /// <summary>除外 segment を含む source path の判定</summary>
    /// <param name="path">判定する source path</param>
    /// <param name="scan">純粋核の source 走査指定</param>
    /// <returns>除外対象の segment を含むなら true</returns>
    private static bool IsExcluded(string path, PureCoreSourceScan scan)
    {
        var relative = Path.GetRelativePath(RepoRoot(scan), path).Replace('\\', '/');
        return relative.Split('/').Any(scan.ExcludedPathSegments.Contains);
    }

    /// <summary>semantic compilation の metadata reference 列挙</summary>
    /// <param name="scan">純粋核の source 走査指定</param>
    /// <returns>path の重複を除いた metadata reference</returns>
    private static IEnumerable<MetadataReference> References(PureCoreSourceScan scan)
    {
        var platformPaths = (
            (string?)AppContext.GetData("TRUSTED_PLATFORM_ASSEMBLIES") ?? string.Empty
        ).Split(Path.PathSeparator, StringSplitOptions.RemoveEmptyEntries);
        return platformPaths
            .Concat(scan.ReferenceAssemblyPaths.Select(path => ResolvePath(scan, path)))
            .Distinct(StringComparer.Ordinal)
            .Select(path => MetadataReference.CreateFromFile(path));
    }

    /// <summary>repository root の絶対 path 解決</summary>
    /// <param name="scan">純粋核の source 走査指定</param>
    /// <returns>絶対 path に正規化した repository root</returns>
    private static string RepoRoot(PureCoreSourceScan scan) => Path.GetFullPath(scan.RepoRoot);

    /// <summary>repository root を基準とする path 解決</summary>
    /// <param name="scan">純粋核の source 走査指定</param>
    /// <param name="path">絶対または repository 相対の path</param>
    /// <returns>絶対 path に正規化した path</returns>
    private static string ResolvePath(PureCoreSourceScan scan, string path) =>
        Path.GetFullPath(Path.IsPathRooted(path) ? path : Path.Combine(RepoRoot(scan), path));
}
