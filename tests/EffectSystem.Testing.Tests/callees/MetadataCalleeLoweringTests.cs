using EffectSystem.Testing.Callees;
using TUnit.Assertions;
using TUnit.Assertions.Extensions;
using TUnit.Core;

namespace EffectSystem.Testing.Tests.Callees;

/// <summary>C# lowering が発行する metadata callee の検証</summary>
public sealed class MetadataCalleeLoweringTests
{
    /// <summary>consumer allow-list 外の metadata 型に対する既定拒否</summary>
    [Test]
    public async Task Unlisted_metadata_types_are_rejected_while_consumer_benign_types_are_allowed()
    {
        var ledger = MetadataCalleeLedger.CompilerScaffolding.Add(uniformTypes: ["System.Math"]);
        var violations = MetadataCalleeProbe.Violations(
            MetadataCalleeProbeSources.UnlistedMetadata,
            ledger
        );

        foreach (
            var type in new[]
            {
                "System.IO.Pipes.NamedPipeClientStream",
                "System.IO.MemoryMappedFiles.MemoryMappedFile",
                "System.Net.Dns",
                "System.IO.File",
            }
        )
            await Assert.That(MetadataCalleeProbe.ContainsType(violations, type)).IsTrue();
        await Assert.That(MetadataCalleeProbe.ContainsType(violations, "System.Math")).IsFalse();
        await Assert.That(MetadataCalleeProbe.ContainsType(violations, "System.Func`2")).IsFalse();
    }

    /// <summary>静的 event 操作における外部宣言型の surface 化</summary>
    [Test]
    public async Task Static_event_subscription_surfaces_external_containing_types_only()
    {
        var violations = MetadataCalleeProbe.Violations(MetadataCalleeProbeSources.StaticEvent);

        await Assert.That(MetadataCalleeProbe.ContainsType(violations, "System.Console")).IsTrue();
        await Assert
            .That(
                MetadataCalleeProbe.ContainsType(violations, "System.Threading.Tasks.TaskScheduler")
            )
            .IsTrue();
        await Assert
            .That(MetadataCalleeProbe.ContainsType(violations, "Probe.Domain.LocalPublisher"))
            .IsFalse();
    }

    /// <summary>foreach lowering に残る入力型の既定拒否</summary>
    [Test]
    public async Task Foreach_surfaces_the_implicit_enumerator_contract_and_rejects_the_source_type()
    {
        var surfaced = MetadataCalleeProbe.Violations(
            MetadataCalleeProbeSources.Foreach,
            new MetadataCalleeLedger()
        );
        var violations = MetadataCalleeProbe.Violations(MetadataCalleeProbeSources.Foreach);

        await Assert
            .That(MetadataCalleeProbe.ContainsType(surfaced, "System.Collections.IEnumerator"))
            .IsTrue();
        await Assert
            .That(MetadataCalleeProbe.ContainsType(violations, "System.Data.Common.DbDataReader"))
            .IsTrue();
        await Assert
            .That(MetadataCalleeProbe.ContainsType(violations, "System.Collections.IEnumerator"))
            .IsFalse();
    }

    /// <summary>using lowering の IDisposable に対する compiler floor 許可</summary>
    [Test]
    public async Task Using_surfaces_dispose_and_the_compiler_floor_allows_it()
    {
        var surfaced = MetadataCalleeProbe.Violations(
            MetadataCalleeProbeSources.Using,
            new MetadataCalleeLedger()
        );
        var violations = MetadataCalleeProbe.Violations(MetadataCalleeProbeSources.Using);

        await Assert
            .That(MetadataCalleeProbe.ContainsType(surfaced, "System.IDisposable"))
            .IsTrue();
        await Assert
            .That(MetadataCalleeProbe.ContainsType(violations, "System.IDisposable"))
            .IsFalse();
    }

    /// <summary>raw Task await lowering の関連型に対する既定拒否</summary>
    [Test]
    public async Task Raw_Task_await_keeps_Task_and_TaskAwaiter_default_denied()
    {
        var violations = MetadataCalleeProbe.Violations(MetadataCalleeProbeSources.Await);

        await Assert
            .That(
                MetadataCalleeProbe.ContainsType(
                    violations,
                    "System.Runtime.CompilerServices.TaskAwaiter`1"
                )
            )
            .IsTrue();
        await Assert
            .That(MetadataCalleeProbe.ContainsType(violations, "System.Threading.Tasks.Task`1"))
            .IsTrue();
    }

    /// <summary>位置分解 lowering の KeyValuePair に対する consumer 許可</summary>
    [Test]
    public async Task Positional_deconstruction_surfaces_KeyValuePair_and_consumer_namespace_can_allow_it()
    {
        var surfaced = MetadataCalleeProbe.Violations(
            MetadataCalleeProbeSources.Deconstruct,
            new MetadataCalleeLedger()
        );
        var ledger = MetadataCalleeLedger.CompilerScaffolding.Add(
            namespaces: ["System.Collections.Generic"]
        );
        var violations = MetadataCalleeProbe.Violations(
            MetadataCalleeProbeSources.Deconstruct,
            ledger
        );

        await Assert
            .That(
                MetadataCalleeProbe.ContainsType(
                    surfaced,
                    "System.Collections.Generic.KeyValuePair`2"
                )
            )
            .IsTrue();
        await Assert
            .That(
                MetadataCalleeProbe.ContainsType(
                    violations,
                    "System.Collections.Generic.KeyValuePair`2"
                )
            )
            .IsFalse();
    }

    /// <summary>collection expression builder に対する compiler floor 許可</summary>
    [Test]
    public async Task Collection_expression_surfaces_the_immutable_builder_and_the_compiler_floor_allows_it()
    {
        var surfaced = MetadataCalleeProbe.Violations(
            MetadataCalleeProbeSources.CollectionExpression,
            new MetadataCalleeLedger()
        );
        var ledger = MetadataCalleeLedger.CompilerScaffolding.Add(
            namespaces: ["System.Collections.Immutable"]
        );
        var violations = MetadataCalleeProbe.Violations(
            MetadataCalleeProbeSources.CollectionExpression,
            ledger
        );

        const string builder = "System.Runtime.InteropServices.ImmutableCollectionsMarshal";
        await Assert.That(MetadataCalleeProbe.ContainsType(surfaced, builder)).IsTrue();
        await Assert.That(MetadataCalleeProbe.ContainsType(violations, builder)).IsFalse();
    }

    /// <summary>lock lowering の Monitor に対する既定拒否</summary>
    [Test]
    public async Task Lock_surfaces_Monitor_as_default_denied()
    {
        var violations = MetadataCalleeProbe.Violations(MetadataCalleeProbeSources.Lock);

        await Assert
            .That(MetadataCalleeProbe.ContainsType(violations, "System.Threading.Monitor"))
            .IsTrue();
    }
}
