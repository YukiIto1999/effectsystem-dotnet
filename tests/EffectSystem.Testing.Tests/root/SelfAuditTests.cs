using System.Diagnostics;

using EffectSystem.Testing.Attach;
using EffectSystem.Testing.Policies;
using System.Runtime.CompilerServices;
using TUnit.Core;
using TypeModeling.Testing.Attach;
using TypeModeling.Testing.Closure;

namespace EffectSystem.Testing.Tests;

/// <summary>EffectSystem library の Testing package 自己監査</summary>
[NotInParallel]
public sealed partial class SelfAuditTests
{
    /// <summary>Effect 使用 project と自 analyzer attachment の適合</summary>
    [Test]
    public async Task Effect_using_projects_attach_the_effect_system_analyzer()
    {
        var repoRoot = RepoRoot();
        var violations = await AnalyzerAttachmentConformance.ViolationsAsync(
            repoRoot,
            new AnalyzerAttachmentRequirement(
                "src/EffectSystem.Analyzers/EffectSystem.Analyzers.csproj",
                new HashSet<string>(StringComparer.Ordinal),
                new HashSet<string>(StringComparer.Ordinal) { "EFFSYS" },
                new HashSet<string>(StringComparer.Ordinal)
                {
                    "src/EffectSystem/EffectSystem.csproj",
                    "tests/EffectSystem.Testing.Tests/EffectSystem.Testing.Tests.csproj",
                    "tests/EffectSystem.Tests/EffectSystem.Tests.csproj",
                },
                new HashSet<string>(StringComparer.Ordinal)
                {
                    "Effect",
                    "Effect.EarlyWarning",
                }),
            new EffectUsageDetector(),
            CancellationToken.None);

        RequireNoViolations("Effect 使用 project の analyzer attachment", violations);
    }

    /// <summary>EffectSystem solution の閉じた階層規約と純粋方針 contract 閉包の適合</summary>
    [Test]
    public async Task EffectSystem_solution_conforms_to_the_closed_hierarchy_and_pure_policy_contract_closure()
    {
        var repoRoot = RepoRoot();
        var excludedProjects = new Dictionary<string, string>(StringComparer.Ordinal);
        var closure = await SolutionClosureLoader.LoadAsync(
            new SolutionClosureScan(
                repoRoot,
                "EffectSystem.slnx",
                "Debug",
                excludedProjects),
            CancellationToken.None);

        RequireNoViolations(
            "EffectSystem solution の project 棚卸し",
            SolutionClosureConformance.InventoryViolations(
                closure,
                RepoProjectPaths(repoRoot),
                excludedProjects));
        RequireNoViolations(
            "EffectSystem solution の閉じた階層",
            SolutionClosureConformance.ClosedHierarchyViolations(closure));
        RequireNoViolations(
            "EffectSystem 純粋方針 contract 閉包",
            PurePolicyConformance.ContractViolations(
                closure,
                new Dictionary<string, string>(StringComparer.Ordinal)));
    }

    /// <summary>git の除外規則に従う repository project の棚卸し</summary>
    /// <param name="repoRoot">EffectSystem repository root の絶対 path</param>
    /// <returns>repository が所有する project の相対 path</returns>
    private static string[] RepoProjectPaths(string repoRoot)
    {
        var gitPath = (Environment.GetEnvironmentVariable("PATH") ?? "")
            .Split(Path.PathSeparator, StringSplitOptions.RemoveEmptyEntries)
            .Select(directory => Path.Combine(directory, OperatingSystem.IsWindows() ? "git.exe" : "git"))
            .FirstOrDefault(File.Exists)
            ?? throw new InvalidOperationException("PATH から git を見つけられない");
        var start = new ProcessStartInfo(gitPath)
        {
            WorkingDirectory = repoRoot,
            RedirectStandardOutput = true,
            RedirectStandardError = true,
        };
        foreach (var name in start.Environment.Keys.Where(name =>
                     name.StartsWith("GIT_", StringComparison.Ordinal)).ToArray())
            start.Environment.Remove(name);
        foreach (var argument in new[]
                 { "ls-files", "--cached", "--others", "--exclude-standard", "-z", "--", "*.csproj" })
            start.ArgumentList.Add(argument);
        using var git = Process.Start(start)
            ?? throw new InvalidOperationException("git による project 棚卸しを開始できない");
        var paths = git.StandardOutput.ReadToEnd();
        var error = git.StandardError.ReadToEnd();
        git.WaitForExit();
        if (git.ExitCode != 0)
            throw new InvalidOperationException($"git による project 棚卸しに失敗した: {error}");

        return paths.Split('\0', StringSplitOptions.RemoveEmptyEntries)
            .Where(path => File.Exists(Path.Combine(repoRoot, path)))
            .Order(StringComparer.Ordinal)
            .ToArray();
    }

    /// <summary>test source path を基準にした repository root の解決</summary>
    /// <param name="sourcePath">呼び出し元 test source の絶対 path</param>
    /// <returns>EffectSystem repository root の絶対 path</returns>
    private static string RepoRoot([CallerFilePath] string sourcePath = "")
    {
        var testsDirectory = Path.GetDirectoryName(sourcePath) ??
            throw new InvalidOperationException("test source directory が見つからない");
        var repoRoot = Path.GetFullPath(Path.Combine(testsDirectory, "..", "..", ".."));
        if (File.Exists(Path.Combine(
                repoRoot,
                "src",
                "EffectSystem",
                "EffectSystem.csproj")))
        {
            return repoRoot;
        }

        throw new InvalidOperationException("EffectSystem repository root が見つからない");
    }

    /// <summary>自己監査 violations の空集合検証</summary>
    /// <param name="surface">検査面の表示名</param>
    /// <param name="violations">conformance engine が返した violations</param>
    private static void RequireNoViolations(
        string surface,
        IReadOnlyList<string> violations)
    {
        if (violations.Count > 0)
        {
            throw new InvalidOperationException(
                surface + " に違反がある:\n  " +
                string.Join("\n  ", violations));
        }
    }
}
