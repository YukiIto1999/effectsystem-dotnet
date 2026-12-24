namespace EffectSystem.Analysis.Tests;

/// <summary>build の出力を持たない、EffectSystem と TypeModeling の checkout の写し</summary>
internal static class CheckoutCopy
{
    /// <summary>EffectSystem の checkout の root にある、build が読む file</summary>
    private static readonly string[] EffectSystemRootFiles =
    [
        "EffectSystem.Analysis.props",
        "EffectSystem.Solution.targets",
        "Directory.Build.props",
        "Directory.Packages.props",
        "BannedSymbols.txt",
        "SonarLint.xml",
        ".editorconfig",
    ];

    /// <summary>TypeModeling の checkout の root にある、build が読む file</summary>
    private static readonly string[] TypeModelingRootFiles =
    [
        "TypeModeling.Analysis.props",
        "TypeModeling.Solution.targets",
        "Directory.Build.props",
        "Directory.Packages.props",
        "BannedSymbols.txt",
        "BannedSymbols.TypeModeling.txt",
        "SonarLint.xml",
        ".editorconfig",
    ];

    /// <summary>EffectSystem の analyzer の directory の、root からの相対 path</summary>
    private static readonly string EffectSystemAnalyzer = Path.Combine(
        "src",
        "EffectSystem.Analyzers"
    );

    /// <summary>TypeModeling.Analysis.props が analyzer として参照する project の directory の、root からの相対 path</summary>
    private static readonly string[] TypeModelingAnalysisProjects =
    [
        Path.Combine("src", "TypeModeling.Analyzers"),
        Path.Combine("src", "TypeModeling.CodeFixes"),
    ];

    /// <summary>analyzer を build できる最小の EffectSystem の checkout を、その build が参照する TypeModeling と共に build の出力なしで写す</summary>
    /// <param name="effectSystem">写し元の EffectSystem の checkout の root</param>
    /// <param name="destination">写し先の親 directory。EffectSystem は effectsystem-dotnet、TypeModeling は typemodeling-dotnet の名前で置く</param>
    /// <returns>写した EffectSystem の checkout の root</returns>
    internal static string Create(string effectSystem, string destination) =>
        Create(
            effectSystem,
            destination,
            "effectsystem-dotnet",
            "typemodeling-dotnet",
            [EffectSystemAnalyzer],
            TypeModelingAnalysisProjects
        );

    /// <summary>analyzer と runtime の project を、指定した名前で隣り合う EffectSystem と TypeModeling の写しとして置く</summary>
    /// <remarks>写した file は変えない。利用側が libs の下へ機構の名前で置く写しに当たる</remarks>
    /// <param name="effectSystem">写し元の EffectSystem の checkout の root</param>
    /// <param name="destination">写し先の親 directory</param>
    /// <param name="effectSystemName">EffectSystem の写しの directory 名</param>
    /// <param name="typeModelingName">TypeModeling の写しの directory 名</param>
    /// <returns>写した EffectSystem の checkout の root</returns>
    internal static string CreateWithRuntime(
        string effectSystem,
        string destination,
        string effectSystemName,
        string typeModelingName
    ) =>
        Create(
            effectSystem,
            destination,
            effectSystemName,
            typeModelingName,
            [EffectSystemAnalyzer, Path.Combine("src", "EffectSystem")],
            [.. TypeModelingAnalysisProjects, Path.Combine("src", "TypeModeling")]
        );

    /// <summary>EffectSystem と、この test の checkout の build が参照する TypeModeling の checkout の写し</summary>
    /// <param name="effectSystem">写し元の EffectSystem の checkout の root</param>
    /// <param name="destination">写し先の親 directory</param>
    /// <param name="effectSystemName">EffectSystem の写しの directory 名</param>
    /// <param name="typeModelingName">TypeModeling の写しの directory 名</param>
    /// <param name="effectSystemDirectories">写す EffectSystem の directory の、root からの相対 path</param>
    /// <param name="typeModelingDirectories">写す TypeModeling の directory の、root からの相対 path</param>
    /// <returns>写した EffectSystem の checkout の root</returns>
    private static string Create(
        string effectSystem,
        string destination,
        string effectSystemName,
        string typeModelingName,
        string[] effectSystemDirectories,
        string[] typeModelingDirectories
    )
    {
        var typeModeling = ConsumerFixture.CurrentTypeModelingCheckout();
        var copiedEffectSystem = Path.Combine(destination, effectSystemName);
        Copy(effectSystem, copiedEffectSystem, EffectSystemRootFiles, effectSystemDirectories);
        Copy(
            typeModeling,
            Path.Combine(destination, typeModelingName),
            TypeModelingRootFiles,
            typeModelingDirectories
        );
        return copiedEffectSystem;
    }

    /// <summary>root の file と、指定した directory の写し</summary>
    /// <param name="source">写し元の checkout の root</param>
    /// <param name="destination">写し先の root。無ければ作る</param>
    /// <param name="rootFiles">写す root の file</param>
    /// <param name="directories">写す directory の、root からの相対 path</param>
    private static void Copy(
        string source,
        string destination,
        string[] rootFiles,
        string[] directories
    )
    {
        Directory.CreateDirectory(destination);
        foreach (var file in rootFiles)
            File.Copy(Path.Combine(source, file), Path.Combine(destination, file));

        foreach (var directory in directories)
            CopyDirectory(Path.Combine(source, directory), Path.Combine(destination, directory));
    }

    /// <summary>bin と obj を除いた directory の再帰的な写し</summary>
    /// <param name="source">写し元の directory</param>
    /// <param name="destination">写し先の directory</param>
    private static void CopyDirectory(string source, string destination)
    {
        Directory.CreateDirectory(destination);
        foreach (var file in Directory.EnumerateFiles(source))
            File.Copy(file, Path.Combine(destination, Path.GetFileName(file)));

        foreach (var directory in Directory.EnumerateDirectories(source))
        {
            var name = Path.GetFileName(directory);
            if (name is not ("bin" or "obj"))
                CopyDirectory(directory, Path.Combine(destination, name));
        }
    }
}
