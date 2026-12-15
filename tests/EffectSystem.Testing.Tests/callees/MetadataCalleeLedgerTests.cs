using EffectSystem.Testing.Callees;
using TUnit.Assertions;
using TUnit.Assertions.Extensions;
using TUnit.Core;

namespace EffectSystem.Testing.Tests.Callees;

/// <summary>metadata callee 台帳の契約検証</summary>
public sealed class MetadataCalleeLedgerTests
{
    /// <summary>compiler lowering 専用 allow-list の固定</summary>
    [Test]
    public async Task Compiler_scaffolding_contains_only_the_owned_lowering_floor()
    {
        var ledger = MetadataCalleeLedger.CompilerScaffolding;
        var requiredUniformTypes = RequiredUniformTypes();

        await Assert
            .That(ledger.Namespaces)
            .IsEquivalentTo(["EffectSystem.Domain", "TypeModeling.Domain"]);
        await Assert.That(ledger.Namespaces.Contains("System.Runtime.CompilerServices")).IsFalse();
        await Assert.That(ledger.UniformTypes).IsEquivalentTo(requiredUniformTypes);

        await Assert.That(ledger.MixedTypes).IsEquivalentTo(["System.Environment", "System.Type"]);
        await Assert
            .That(ledger.MixedTypeMembers)
            .IsEquivalentTo([
                "System.Environment::get_CurrentManagedThreadId",
                "System.Type::GetTypeFromHandle",
                "System.Type::op_Equality",
            ]);
        await Assert.That(ledger.UniformTypes.Contains("System.Threading.Tasks.Task")).IsFalse();
        await Assert.That(ledger.UniformTypes.Contains("System.Threading.Tasks.Task`1")).IsFalse();
        await Assert
            .That(ledger.UniformTypes.Contains("System.Runtime.CompilerServices.TaskAwaiter`1"))
            .IsFalse();
        await Assert.That(ledger.UniformTypes.Contains("System.Action")).IsFalse();
        await Assert.That(ledger.UniformTypes.Contains("System.Action`1")).IsFalse();
    }

    private static string[] RequiredUniformTypes() =>
        [
            "System.Object",
            "System.String",
            "System.ValueTuple`1",
            "System.ValueTuple`2",
            "System.ValueTuple`3",
            "System.ValueTuple`4",
            "System.ValueTuple`5",
            "System.ValueTuple`6",
            "System.ValueTuple`7",
            "System.ValueTuple`8",
            "System.Runtime.CompilerServices.AsyncValueTaskMethodBuilder",
            "System.Runtime.CompilerServices.AsyncValueTaskMethodBuilder`1",
            "System.Runtime.CompilerServices.ConfiguredValueTaskAwaitable",
            "System.Runtime.CompilerServices.ConfiguredValueTaskAwaitable+ConfiguredValueTaskAwaiter",
            "System.Runtime.CompilerServices.ConfiguredValueTaskAwaitable`1",
            "System.Runtime.CompilerServices.ConfiguredValueTaskAwaitable`1+ConfiguredValueTaskAwaiter",
            "System.Runtime.CompilerServices.DefaultInterpolatedStringHandler",
            "System.Runtime.CompilerServices.RuntimeHelpers",
            "System.Runtime.CompilerServices.SwitchExpressionException",
            "System.Runtime.ExceptionServices.ExceptionDispatchInfo",
            "System.IDisposable",
            "System.Collections.IEnumerable",
            "System.Collections.IEnumerator",
            "System.Collections.ICollection",
            "System.Collections.IList",
            "System.Runtime.InteropServices.ImmutableCollectionsMarshal",
            "System.IndexOutOfRangeException",
            "System.NotSupportedException",
            "System.Attribute",
            "System.Threading.Tasks.ValueTask",
            "System.Threading.Tasks.ValueTask`1",
            "System.Func`1",
            "System.Func`2",
            "System.Func`3",
            "System.Func`4",
            "System.Func`5",
            "System.Func`6",
            "System.Func`7",
            "System.Func`8",
            "System.Func`9",
            "System.Func`10",
            "System.Func`11",
            "System.Func`12",
            "System.Func`13",
            "System.Func`14",
            "System.Func`15",
            "System.Func`16",
            "System.Func`17",
            "System.Nullable`1",
        ];

    /// <summary>基底 ledger を不変に保つ consumer 許可の追加</summary>
    [Test]
    public async Task Add_unions_each_consumer_partition_without_mutating_the_base_ledger()
    {
        var basis = MetadataCalleeLedger.CompilerScaffolding;
        var extended = basis.Add(
            namespaces: ["Probe.Values"],
            uniformTypes: ["Probe.Value"],
            mixedTypes: ["Probe.Mixed"],
            mixedTypeMembers: ["Probe.Mixed::Read"]
        );

        await Assert.That(extended.Namespaces.Contains("Probe.Values")).IsTrue();
        await Assert.That(extended.UniformTypes.Contains("Probe.Value")).IsTrue();
        await Assert.That(extended.MixedTypes.Contains("Probe.Mixed")).IsTrue();
        await Assert.That(extended.MixedTypeMembers.Contains("Probe.Mixed::Read")).IsTrue();
        await Assert.That(basis.Namespaces.Contains("Probe.Values")).IsFalse();
        await Assert.That(basis.UniformTypes.Contains("Probe.Value")).IsFalse();
        await Assert.That(basis.MixedTypes.Contains("Probe.Mixed")).IsFalse();
        await Assert.That(basis.MixedTypeMembers.Contains("Probe.Mixed::Read")).IsFalse();
    }

    /// <summary>異なる許可粒度間の重複拒否</summary>
    [Test]
    public async Task Ledger_consistency_rejects_uniform_and_mixed_overlap()
    {
        var ledger = new MetadataCalleeLedger(
            uniformTypes: ["Probe.Mixed"],
            mixedTypes: ["Probe.Mixed"]
        );

        var violations = MetadataCalleeConformance.LedgerConsistencyViolations(ledger);

        await Assert
            .That(violations.Any(item => item.Contains("Probe.Mixed", StringComparison.Ordinal)))
            .IsTrue();
    }

    /// <summary>親 type を欠く mixed member key の拒否</summary>
    [Test]
    public async Task Ledger_consistency_rejects_orphaned_mixed_member_keys()
    {
        var ledger = new MetadataCalleeLedger(mixedTypeMembers: ["Probe.Mixed::Read"]);

        var violations = MetadataCalleeConformance.LedgerConsistencyViolations(ledger);

        await Assert
            .That(
                violations.Any(item => item.Contains("Probe.Mixed::Read", StringComparison.Ordinal))
            )
            .IsTrue();
    }

    /// <summary>namespace 許可に包含される type key の拒否</summary>
    [Test]
    public async Task Ledger_consistency_rejects_types_subsumed_by_namespace_allowance()
    {
        var ledger = new MetadataCalleeLedger(
            namespaces: ["System"],
            uniformTypes: ["System.Object"],
            mixedTypes: ["System.Guid"],
            mixedTypeMembers: ["System.Guid::Empty"]
        );

        var violations = MetadataCalleeConformance.LedgerConsistencyViolations(ledger);

        await Assert
            .That(violations.Any(item => item.Contains("System.Object", StringComparison.Ordinal)))
            .IsTrue();
        await Assert
            .That(violations.Any(item => item.Contains("System.Guid", StringComparison.Ordinal)))
            .IsTrue();
    }
}
