namespace EffectSystem.Analysis.Tests;

/// <summary>build の出力を持たない、analyzer だけの EffectSystem と TypeModeling の checkout の写し</summary>
internal static class CheckoutCopy
{
    /// <summary>EffectSystem の checkout の root にある、analyzer の build が読む file</summary>
    private static readonly string[] EffectSystemRootFiles =
    [
        "EffectSystem.Analysis.props",
        "Directory.Build.props",
        "Directory.Packages.props",
        "BannedSymbols.txt",
        "SonarLint.xml",
        ".editorconfig",
    ];

    /// <summary>TypeModeling の checkout の root にある、analyzer の build が読む file</summary>
    private static readonly string[] TypeModelingRootFiles =
    [
        "TypeModeling.Analysis.props",
        "Directory.Build.props",
        "Directory.Packages.props",
        "BannedSymbols.txt",
        "BannedSymbols.TypeModeling.txt",
        "SonarLint.xml",
        ".editorconfig",
    ];

    /// <summary>analyzer を build できる最小の EffectSystem の checkout を、隣の TypeModeling と共に build の出力なしで写す</summary>
    /// <param name="effectSystem">写し元の EffectSystem の checkout の root</param>
    /// <param name="destination">写し先の親 directory。EffectSystem は effectsystem-dotnet、TypeModeling は typemodeling-dotnet の名前で置く</param>
    /// <returns>写した EffectSystem の checkout の root</returns>
    internal static string Create(string effectSystem, string destination)
    {
        var typeModeling = Path.GetFullPath(
            Path.Combine(effectSystem, "..", "typemodeling-dotnet")
        );
        var copiedEffectSystem = Path.Combine(destination, "effectsystem-dotnet");
        Copy(
            effectSystem,
            copiedEffectSystem,
            EffectSystemRootFiles,
            Path.Combine("src", "EffectSystem.Analyzers")
        );
        Copy(
            typeModeling,
            Path.Combine(destination, "typemodeling-dotnet"),
            TypeModelingRootFiles,
            Path.Combine("src", "TypeModeling.Analyzers")
        );
        return copiedEffectSystem;
    }

    /// <summary>root の file と、analyzer の directory の写し</summary>
    /// <param name="source">写し元の checkout の root</param>
    /// <param name="destination">写し先の root。無ければ作る</param>
    /// <param name="rootFiles">写す root の file</param>
    /// <param name="analyzerDirectory">写す analyzer の directory の、root からの相対 path</param>
    private static void Copy(
        string source,
        string destination,
        string[] rootFiles,
        string analyzerDirectory
    )
    {
        Directory.CreateDirectory(destination);
        foreach (var file in rootFiles)
            File.Copy(Path.Combine(source, file), Path.Combine(destination, file));

        CopyDirectory(
            Path.Combine(source, analyzerDirectory),
            Path.Combine(destination, analyzerDirectory)
        );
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
