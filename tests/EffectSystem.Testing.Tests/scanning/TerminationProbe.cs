using EffectSystem.Domain;
using EffectSystem.Testing.Scanning;
using TypeModeling.Domain;

namespace EffectSystem.Testing.Tests.Scanning;

/// <summary>終端規則を実ファイルで走査する probe</summary>
internal sealed class TerminationProbe : IDisposable
{
    /// <summary>probe 用一時 repository の root path</summary>
    private readonly string repoRoot;

    /// <summary>終端規則 probe の構築</summary>
    /// <param name="source">走査対象の C# source</param>
    /// <param name="fileName">source を格納する file name</param>
    internal TerminationProbe(string source, string fileName)
    {
        repoRoot = Path.Combine(
            Path.GetTempPath(),
            $"EffectSystem.Testing.TerminationProbe.{Guid.NewGuid():N}"
        );
        var sourceRoot = Path.Combine(repoRoot, "probe");
        Directory.CreateDirectory(sourceRoot);
        File.WriteAllText(Path.Combine(sourceRoot, fileName), source);

        Scan = new PureCoreSourceScan(
            repoRoot,
            [sourceRoot],
            ["bin", "obj"],
            [typeof(Effect<,,>).Assembly.Location, typeof(Result<,>).Assembly.Location]
        );
    }

    /// <summary>probe に対応する source 走査指定</summary>
    internal PureCoreSourceScan Scan { get; }

    /// <summary>違反表示から終端規則名を抽出</summary>
    /// <param name="violations">公開 engine API が返した違反表示</param>
    /// <returns>違反表示順の終端規則名</returns>
    internal static IReadOnlyList<string> Primitives(IEnumerable<string> violations) =>
        violations.Select(Primitive).ToArray();

    /// <summary>違反表示から終端規則名を抽出</summary>
    /// <param name="violation">公開 engine API が返した違反表示</param>
    /// <returns>違反表示の末尾にある終端規則名</returns>
    private static string Primitive(string violation)
    {
        var separator = violation.LastIndexOf(": ", StringComparison.Ordinal);
        return separator < 0 ? violation : violation[(separator + 2)..];
    }

    /// <summary>probe 用一時 repository の破棄</summary>
    public void Dispose() => Directory.Delete(repoRoot, recursive: true);
}
