using System.Reflection;
using System.Runtime.Loader;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using TypeModeling.Testing.Closure;

namespace EffectSystem.Testing.Tests.Policies;

/// <summary>複数 assembly の純粋方針閉包 probe</summary>
internal sealed class PurePolicyClosureProbe : IDisposable
{
    private const string ContractsAssembly = "Probe.Policy.Contracts";
    private const string SecondContractsAssembly = "Probe.Policy.Contracts.Second";
    private const string ImplementationsAssembly = "Probe.Policy.Implementations";
    private const string MetadataAssembly = "Probe.Policy.MetadataImplementation";
    private readonly ProbeLoadContext loadContext;
    private readonly string root;

    private PurePolicyClosureProbe(
        PurePolicyImplementationProbe implementation,
        bool metadataFriend,
        bool includeMetadataTypes
    )
    {
        root = Path.Combine(
            Path.GetTempPath(),
            $"EffectSystem.Testing.PurePolicyProbe.{Guid.NewGuid():N}"
        );
        Directory.CreateDirectory(root);
        var contractSource = metadataFriend
            ? PurePolicyProbeSources.ContractsWithMetadataFriend
            : PurePolicyProbeSources.Contracts;
        var contractPath = Compile(ContractsAssembly, contractSource, []);
        var secondPath = Compile(
            SecondContractsAssembly,
            PurePolicyProbeSources.SecondContracts,
            []
        );
        var implementationPath = Compile(
            ImplementationsAssembly,
            ImplementationSource(implementation),
            [contractPath]
        );
        string? metadataPath = null;
        if (metadataFriend)
        {
            metadataPath = Compile(
                MetadataAssembly,
                PurePolicyProbeSources.MetadataImplementation,
                [contractPath]
            );
        }

        loadContext = new ProbeLoadContext(root);
        var assemblies = new[]
        {
            loadContext.LoadFromAssemblyPath(contractPath),
            loadContext.LoadFromAssemblyPath(secondPath),
            loadContext.LoadFromAssemblyPath(implementationPath),
        };
        var projects = assemblies.Select(Project).ToArray();
        var reflectionTypes = assemblies.SelectMany(assembly => assembly.GetTypes()).ToList();
        if (includeMetadataTypes && metadataPath is not null)
        {
            reflectionTypes.AddRange(loadContext.LoadFromAssemblyPath(metadataPath).GetTypes());
        }

        Closure = new LoadedSolutionClosure(
            projects.Select(project => project.ProjectPath).ToArray(),
            projects,
            reflectionTypes
        );
        ArtifactPaths = assemblies.Select(assembly => assembly.Location).ToArray();
        AssemblyNames = assemblies.Select(assembly => assembly.GetName().Name!).ToArray();
    }

    /// <summary>solution 閉包 probe の構築</summary>
    internal static PurePolicyClosureProbe Create(
        PurePolicyImplementationProbe implementation = PurePolicyImplementationProbe.Normal,
        bool metadataFriend = false,
        bool includeMetadataTypes = false
    ) => new(implementation, metadataFriend, includeMetadataTypes);

    /// <summary>ロード済み solution 閉包</summary>
    internal LoadedSolutionClosure Closure { get; }

    /// <summary>閉包 project の artifact path</summary>
    internal IReadOnlyList<string> ArtifactPaths { get; }

    /// <summary>閉包 project の assembly 名</summary>
    internal IReadOnlyList<string> AssemblyNames { get; }

    /// <summary>既知 contract の根拠付き台帳</summary>
    internal static IReadOnlyDictionary<string, string> ContractLedger() =>
        new Dictionary<string, string>(StringComparer.Ordinal)
        {
            ["Probe.Policy.Contracts::Probe.Domain.IBasePolicy"] = "継承元の値変換方針",
            ["Probe.Policy.Contracts::Probe.Domain.IPolicy`1"] = "generic 値変換方針",
            ["Probe.Policy.Contracts::Probe.Domain.Outer+INestedPolicy"] = "nested 値比較方針",
            ["Probe.Policy.Contracts.Second::Probe.Domain.IBasePolicy"] =
                "別 assembly が所有する同名方針",
        };

    private static string ImplementationSource(PurePolicyImplementationProbe implementation) =>
        implementation switch
        {
            PurePolicyImplementationProbe.Normal => PurePolicyProbeSources.Implementations,
            PurePolicyImplementationProbe.ImpureClass =>
                PurePolicyImplementationProbeSources.Impure,
            PurePolicyImplementationProbe.ApplicationDerivedInterface =>
                PurePolicyDerivedInterfaceProbeSources.Application,
            PurePolicyImplementationProbe.InfrastructureDerivedInterface =>
                PurePolicyDerivedInterfaceProbeSources.Infrastructure,
            PurePolicyImplementationProbe.DomainDerivedContractWithMetadataFriend =>
                PurePolicyDerivedInterfaceProbeSources.DomainWithMetadataFriend,
            PurePolicyImplementationProbe.ConstructedSurfaceInterfaces =>
                PurePolicyDerivedInterfaceProbeSources.ConstructedSurfaces,
            PurePolicyImplementationProbe.ZeroArgumentCapabilityParameter =>
                PurePolicyDerivedInterfaceProbeSources.ZeroArgumentCapabilityParameter,
            _ => throw new ArgumentOutOfRangeException(
                nameof(implementation),
                implementation,
                "未対応の implementer probe"
            ),
        };

    private string Compile(string assemblyName, string source, IEnumerable<string> dependencies)
    {
        var path = Path.Combine(root, assemblyName + ".dll");
        var platform = ((string?)AppContext.GetData("TRUSTED_PLATFORM_ASSEMBLIES") ?? "").Split(
            Path.PathSeparator,
            StringSplitOptions.RemoveEmptyEntries
        );
        var references = platform
            .Concat(dependencies)
            .Distinct(StringComparer.Ordinal)
            .Select(path => MetadataReference.CreateFromFile(path));
        var compilation = CSharpCompilation.Create(
            assemblyName,
            [CSharpSyntaxTree.ParseText(source, new CSharpParseOptions(LanguageVersion.Preview))],
            references,
            new CSharpCompilationOptions(
                OutputKind.DynamicallyLinkedLibrary,
                optimizationLevel: OptimizationLevel.Release
            )
        );
        using var stream = File.Create(path);
        var result = compilation.Emit(stream);
        if (!result.Success)
        {
            throw new InvalidOperationException(string.Join("\n", result.Diagnostics));
        }

        return path;
    }

    private static LoadedSolutionProject Project(Assembly assembly)
    {
        var name =
            assembly.GetName().Name
            ?? throw new InvalidOperationException("probe assembly 名がない");
        return new LoadedSolutionProject(
            $"src/{name}/{name}.csproj",
            name,
            assembly.Location,
            assembly.ManifestModule.ModuleVersionId,
            assembly
        );
    }

    public void Dispose()
    {
        loadContext.Unload();
        Directory.Delete(root, recursive: true);
    }

    private sealed class ProbeLoadContext(string rootPath) : AssemblyLoadContext(true)
    {
        protected override Assembly? Load(AssemblyName assemblyName)
        {
            var path = Path.Combine(rootPath, assemblyName.Name + ".dll");
            return File.Exists(path) ? LoadFromAssemblyPath(path) : null;
        }
    }
}
