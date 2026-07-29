# architecture testの導入

Roslyn Analyzerは、現在コンパイルしているソースを早い段階で検査します。参照先ライブラリのメソッド本体、ソリューション全体の型階層、Analyzerを参照していないプロジェクトは、Analyzerだけでは確認できません。`EffectSystem.Testing`と`TypeModeling.Testing`のAPIをテストプロジェクトから実行し、この範囲を補います。

以下の例では、アプリケーションのプロジェクト名を`App.Domain`、architecture testのプロジェクト名を`App.ArchitectureTests`とします。EffectSystemとTypeModelingは、利用するリポジトリと同じワークスペースの隣接ディレクトリにチェックアウトしているものとします。

## テストプロジェクトを参照する

`tests/App.ArchitectureTests/App.ArchitectureTests.csproj`を作成します。

```xml
<Project Sdk="Microsoft.NET.Sdk">
  <PropertyGroup>
    <OutputType>Exe</OutputType>
    <TargetFramework>net10.0</TargetFramework>
    <Nullable>enable</Nullable>
    <ImplicitUsings>enable</ImplicitUsings>
    <IsPackable>false</IsPackable>
    <BuildInParallel>false</BuildInParallel>
  </PropertyGroup>

  <ItemGroup>
    <ProjectReference Include="../../src/App.Domain/App.Domain.csproj" />
    <ProjectReference Include="../../../effectsystem-dotnet/src/EffectSystem/EffectSystem.csproj" />
    <ProjectReference Include="../../../effectsystem-dotnet/src/EffectSystem.Testing/EffectSystem.Testing.csproj" />
    <ProjectReference Include="../../../effectsystem-dotnet/src/EffectSystem.Analyzers/EffectSystem.Analyzers.csproj"
                      OutputItemType="Analyzer"
                      ReferenceOutputAssembly="false" />
    <ProjectReference Include="../../../typemodeling-dotnet/src/TypeModeling.Analyzers/TypeModeling.Analyzers.csproj"
                      OutputItemType="Analyzer"
                      ReferenceOutputAssembly="false" />
  </ItemGroup>

  <ItemGroup>
    <PackageReference Include="TUnit" Version="1.53.0" />
  </ItemGroup>
</Project>
```

`App.Domain`側にも`EffectSystem`と二つのAnalyzerへの参照が必要です。architecture testのプロジェクトをアプリケーションのsolutionへ追加してから、次の例を配置します。

## アセンブリとソースを検査する

次の2つのファイルで、例に使う型と変数をすべて定義しています。まず`src/App.Domain/DomainAssembly.cs`に、アセンブリの場所を取得するための型を置きます。

```csharp
using EffectSystem.Domain;

namespace App.Domain;

public static class DomainAssembly
{
}

public static class SampleUseCase
{
    public static Effect<NoRequirements, string, int> Answer() =>
        new EffectContext<NoRequirements, string>().Succeed(42);
}
```

次に`tests/App.ArchitectureTests/EffectArchitectureTests.cs`を作成します。

```csharp
using System.Runtime.CompilerServices;
using App.Domain;
using EffectSystem.Domain;
using EffectSystem.Testing.Callees;
using EffectSystem.Testing.Delegates;
using EffectSystem.Testing.Policies;
using EffectSystem.Testing.Reflection;
using EffectSystem.Testing.Scanning;
using EffectSystem.Testing.Unsafe;
using TUnit.Core;

namespace App.ArchitectureTests;

[NotInParallel]
public sealed class EffectArchitectureTests
{
    private static readonly string[] AllowedDelegateDeclarations = [];

    private static readonly IReadOnlyDictionary<string, string>
        AllowedDelegateUseSites =
            new Dictionary<string, string>(StringComparer.Ordinal);

    private static readonly IReadOnlyDictionary<string, string>
        AllowedPolicyDeclarations =
            new Dictionary<string, string>(StringComparer.Ordinal);

    private static readonly IReadOnlyDictionary<string, string>
        AllowedPolicyUseSites =
            new Dictionary<string, string>(StringComparer.Ordinal);

    [Test]
    public void Compiled_domain_uses_only_reviewed_external_apis()
    {
        var scan = new MetadataCalleeScan(
            [typeof(DomainAssembly).Assembly.Location],
            [typeof(DomainAssembly).Assembly.GetName().Name
                ?? throw new InvalidOperationException(
                    "App.Domainのassembly名がありません")]);

        var ledger = MetadataCalleeLedger.CompilerScaffolding;
        var violations = MetadataCalleeConformance.Violations(scan, ledger);

        RequireNoViolations("コンパイル済みコードの外部API", violations);
    }

    [Test]
    public void Domain_source_satisfies_termination_and_declaration_rules()
    {
        var repoRoot = RepoRoot();
        var scan = new PureCoreSourceScan(
            repoRoot,
            typeof(DomainAssembly).Assembly.GetName().Name
                ?? throw new InvalidOperationException(
                    "App.Domainのassembly名がありません"),
            [Path.Combine(repoRoot, "src", "App.Domain")],
            ["bin", "obj"],
            [typeof(Effect<,,>).Assembly.Location]);

        var violations =
            DelegateLedgerConformance.DeclarationViolations(
                scan,
                AllowedDelegateDeclarations)
            .Concat(DelegateLedgerConformance.UseSiteViolations(
                scan,
                AllowedDelegateUseSites))
            .Concat(PurePolicyConformance.DeclarationViolations(
                scan,
                AllowedPolicyDeclarations))
            .Concat(PurePolicyConformance.UseSiteViolations(
                scan,
                AllowedPolicyUseSites))
            .Concat(ReflectionTerminationConformance.Violations(scan))
            .Concat(UnsafeTerminationConformance.Violations(scan))
            .ToArray();

        RequireNoViolations("App.Domainのソース", violations);
    }

    private static string RepoRoot(
        [CallerFilePath] string sourcePath = "")
    {
        var testDirectory = Path.GetDirectoryName(sourcePath)
            ?? throw new InvalidOperationException(
                "テストファイルのディレクトリがありません");
        var repoRoot = Path.GetFullPath(
            Path.Combine(testDirectory, "..", ".."));

        if (File.Exists(Path.Combine(
                repoRoot,
                "src",
                "App.Domain",
                "App.Domain.csproj")))
        {
            return repoRoot;
        }

        throw new InvalidOperationException(
            "リポジトリのルートが見つかりません");
    }

    private static void RequireNoViolations(
        string inspection,
        IReadOnlyList<string> violations)
    {
        if (violations.Count == 0)
            return;

        throw new InvalidOperationException(
            inspection + "に違反があります:\n  " +
            string.Join("\n  ", violations));
    }
}
```

`MetadataCalleeConformance`は出荷アセンブリのILから呼び出し先を列挙します。`MetadataCalleeLedger.CompilerScaffolding`は、C#コンパイラが生成する処理とEffectSystemの中核APIに必要な基準項目を持ちます。違反が出た場合は、呼び出し先の決定性と状態変更を確認してから、対象を絞って`Add`で追加します。

```csharp
var ledger = MetadataCalleeLedger.CompilerScaffolding.Add(
    uniformTypes:
    [
        "System.Collections.Generic.List`1",
    ]);
```

namespace全体を許可すると、そのnamespaceへ後から追加されたAPIも検査を通ります。型またはメンバー単位で表せる場合は、より狭い項目を使ってください。

`PureCoreSourceScan`には、リポジトリのルート、対象アセンブリ名、ソースディレクトリ、除外するパス部分、型解決に必要な参照アセンブリを渡します。アセンブリ名を省略する古いコンストラクターでは`PurePolicyConformance`を実行できません。

許可リストに不要な項目が残ると、各検査は未使用項目として違反を返します。ポリシーと利用箇所の許可値には空でない理由が必要です。

## ソリューション全体を検査する

閉じた型階層と、同期的な値変換や比較を担うインターフェースの実装範囲は、コンパイル単位を越えて検査します。次のファイルでは`repoRoot`、除外設定、許可設定をすべて定義しています。

```csharp
using System.Runtime.CompilerServices;
using EffectSystem.Testing.Policies;
using TUnit.Core;
using TypeModeling.Testing.Closure;

namespace App.ArchitectureTests;

[NotInParallel]
public sealed class SolutionArchitectureTests
{
    private static readonly IReadOnlyDictionary<string, string>
        ExcludedProjects =
            new Dictionary<string, string>(StringComparer.Ordinal);

    private static readonly IReadOnlyDictionary<string, string>
        AllowedPolicyContracts =
            new Dictionary<string, string>(StringComparer.Ordinal);

    [Test]
    public async Task Solution_has_no_unregistered_projects_or_subtypes()
    {
        var repoRoot = RepoRoot();
        var scan = new SolutionClosureScan(
            repoRoot,
            "App.slnx",
            "Debug",
            ExcludedProjects);
        var closure = await SolutionClosureLoader.LoadAsync(
            scan,
            CancellationToken.None);

        var violations =
            SolutionClosureConformance.InventoryViolations(
                closure,
                SolutionClosureConformance.RepoProjectPaths(repoRoot),
                ExcludedProjects)
            .Concat(
                SolutionClosureConformance.ClosedHierarchyViolations(
                    closure))
            .Concat(PurePolicyConformance.ContractViolations(
                closure,
                AllowedPolicyContracts))
            .ToArray();

        RequireNoViolations("ソリューション構造", violations);
    }

    private static string RepoRoot(
        [CallerFilePath] string sourcePath = "")
    {
        var testDirectory = Path.GetDirectoryName(sourcePath)
            ?? throw new InvalidOperationException(
                "テストファイルのディレクトリがありません");
        var repoRoot = Path.GetFullPath(
            Path.Combine(testDirectory, "..", ".."));

        if (File.Exists(Path.Combine(repoRoot, "App.slnx")))
            return repoRoot;

        throw new InvalidOperationException(
            "リポジトリのルートが見つかりません");
    }

    private static void RequireNoViolations(
        string inspection,
        IReadOnlyList<string> violations)
    {
        if (violations.Count == 0)
            return;

        throw new InvalidOperationException(
            inspection + "に違反があります:\n  " +
            string.Join("\n  ", violations));
    }
}
```

`SolutionClosureLoader`はsolutionをビルドし、推移的な`ProjectReference`の範囲から型を読み込みます。このテストは他のビルドと出力を競合させないよう、`[NotInParallel]`を付けて実行してください。

`InventoryViolations`は、リポジトリ内の`.csproj`がsolutionまたは理由付きの除外設定に含まれるかを検査します。隣接ディレクトリにあるEffectSystemとTypeModelingは対象リポジトリの外なので、`ExcludedProjects`へ追加する必要はありません。

`ClosedHierarchyViolations`は、`ClosedUnion`とJSONの多相型に未登録の派生型がないかを検査します。`ContractViolations`は、プロジェクト内で定義した同期的な値変換や比較用インターフェースの実装がsolution内の許可範囲に収まるかを検査します。

## Analyzerの参照を検査する

`AnalyzerAttachmentConformance`は、Effectを使うプロジェクトの集合、Analyzerへの`ProjectReference`、EFFSYS診断の抑止を検査します。現在のAPIはAnalyzerプロジェクトのパスが検査対象リポジトリの内側にあることを要求します。EffectSystemを隣接ディレクトリから参照する前述の構成では、このAPIを利用できません。

この検査を使う場合は、EffectSystemとTypeModelingを検査対象リポジトリ内へ次のように配置します。EffectSystem.TestingがTypeModeling.Testingを相対参照するため、二つのリポジトリを同じ`vendor`ディレクトリに置く必要があります。

```text
App/
├── src/App.Domain/
├── tests/App.ArchitectureTests/
└── vendor/
    ├── effectsystem-dotnet/
    └── typemodeling-dotnet/
```

`App.Domain.csproj`と`App.ArchitectureTests.csproj`では、前述のEffectSystemとAnalyzerへの参照を次の三つへ置き換えます。

```xml
<ItemGroup>
  <ProjectReference Include="../../vendor/effectsystem-dotnet/src/EffectSystem/EffectSystem.csproj" />
  <ProjectReference Include="../../vendor/effectsystem-dotnet/src/EffectSystem.Analyzers/EffectSystem.Analyzers.csproj"
                    OutputItemType="Analyzer"
                    ReferenceOutputAssembly="false" />
  <ProjectReference Include="../../vendor/typemodeling-dotnet/src/TypeModeling.Analyzers/TypeModeling.Analyzers.csproj"
                    OutputItemType="Analyzer"
                    ReferenceOutputAssembly="false" />
</ItemGroup>
```

`App.ArchitectureTests.csproj`だけは、Testing APIへの参照も置き換えます。`App.Domain`への参照は変更しません。

```xml
<ProjectReference Include="../../vendor/effectsystem-dotnet/src/EffectSystem.Testing/EffectSystem.Testing.csproj" />
```

この配置と参照を使う場合は、次のテストでAnalyzerの導入を検査できます。`ExpectedProjectPaths`には、Effectを使うすべてのプロジェクトを列挙します。

```csharp
using System.Runtime.CompilerServices;
using EffectSystem.Testing.Attach;
using TUnit.Core;
using TypeModeling.Testing.Attach;

namespace App.ArchitectureTests;

[NotInParallel]
public sealed class AnalyzerAttachmentTests
{
    [Test]
    public async Task Effect_projects_attach_the_analyzer()
    {
        var repoRoot = RepoRoot();
        var requirement = new AnalyzerAttachmentRequirement(
            "vendor/effectsystem-dotnet/src/EffectSystem.Analyzers/" +
            "EffectSystem.Analyzers.csproj",
            new HashSet<string>(StringComparer.Ordinal),
            new HashSet<string>(StringComparer.Ordinal)
            {
                "EFFSYS",
            },
            new HashSet<string>(StringComparer.Ordinal)
            {
                "src/App.Domain/App.Domain.csproj",
                "tests/App.ArchitectureTests/" +
                "App.ArchitectureTests.csproj",
            },
            new HashSet<string>(StringComparer.Ordinal)
            {
                "Effect",
                "Effect.EarlyWarning",
            });

        var violations =
            await AnalyzerAttachmentConformance.ViolationsAsync(
                repoRoot,
                requirement,
                new EffectUsageDetector(),
                CancellationToken.None);

        RequireNoViolations("Analyzerの参照", violations);
    }

    private static string RepoRoot(
        [CallerFilePath] string sourcePath = "")
    {
        var testDirectory = Path.GetDirectoryName(sourcePath)
            ?? throw new InvalidOperationException(
                "テストファイルのディレクトリがありません");
        var repoRoot = Path.GetFullPath(
            Path.Combine(testDirectory, "..", ".."));

        if (Directory.Exists(Path.Combine(
                repoRoot,
                "vendor",
                "effectsystem-dotnet")))
        {
            return repoRoot;
        }

        throw new InvalidOperationException(
            "リポジトリ内のEffectSystemが見つかりません");
    }

    private static void RequireNoViolations(
        string inspection,
        IReadOnlyList<string> violations)
    {
        if (violations.Count == 0)
            return;

        throw new InvalidOperationException(
            inspection + "に違反があります:\n  " +
            string.Join("\n  ", violations));
    }
}
```

リポジトリ内へEffectSystemを置くと、その配下の`.csproj`もプロジェクト目録の検査対象になります。`SolutionClosureConformance.InventoryViolations`を併用する場合は、それらをsolutionに含めるか、`ExcludedProjects`へファイルごとの理由を記載してください。
