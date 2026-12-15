using System.Collections.Immutable;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.Diagnostics;
using TUnit.Assertions;
using TUnit.Assertions.Extensions;
using TUnit.Core;
using static EffectSystem.Analyzers.Tests.DisciplineAnalyzerTestHarness;

namespace EffectSystem.Analyzers.Tests.Diagnostics.Effsys001;

/// <summary>データベース interface 呼出しの原始効果診断</summary>
public sealed class Effsys001DatabaseInterfaceTests
{
    /// <summary>純粋核の database interface I/O に対する EFFSYS001 発火</summary>
    [Test]
    public async Task Effsys001_detects_interface_database_and_reader_io_in_pure_layers()
    {
        var diagnostics = await RunAnalyzer(
            """
            namespace Probe.Application;

            internal static class InterfacePersistence
            {
                internal static void Open(System.Data.IDbConnection connection) => connection.Open();

                internal static System.Data.IDbTransaction Begin(System.Data.IDbConnection connection) =>
                    connection.BeginTransaction();

                internal static int Execute(System.Data.IDbCommand command) => command.ExecuteNonQuery();

                internal static void Commit(System.Data.IDbTransaction transaction) => transaction.Commit();

                internal static bool Read(System.Data.IDataReader reader) => reader.Read();

                internal static System.Threading.Tasks.Task<bool> ReadAsync(
                    System.Data.Common.DbDataReader reader) => reader.ReadAsync();

                internal static System.Threading.Tasks.Task<bool> NextResultAsync(
                    System.Data.Common.DbDataReader reader) => reader.NextResultAsync();

                internal static long GetBytes(
                    System.Data.Common.DbDataReader reader,
                    byte[] buffer) => reader.GetBytes(0, 0, buffer, 0, buffer.Length);
            }
            """
        );

        await AssertIds(
            diagnostics,
            "EFFSYS001",
            "EFFSYS001",
            "EFFSYS001",
            "EFFSYS001",
            "EFFSYS001",
            "EFFSYS001",
            "EFFSYS001",
            "EFFSYS001"
        );
    }

    /// <summary>database interface の状態参照に対する EFFSYS001 非発火</summary>
    [Test]
    public async Task Effsys001_allows_interface_database_io_in_adapters_and_database_state_in_pure_layers()
    {
        var diagnostics = await RunAnalyzer(
            """
            namespace Probe.Application
            {
                internal static class DatabaseState
                {
                    internal static System.Data.ConnectionState Connection(System.Data.IDbConnection connection) =>
                        connection.State;

                    internal static string Command(System.Data.IDbCommand command) => command.CommandText;

                    internal static int Fields(System.Data.IDataReader reader) => reader.FieldCount;
                }
            }

            namespace Probe.Infrastructure
            {
                internal static class InterfacePersistence
                {
                    internal static void Open(System.Data.IDbConnection connection) => connection.Open();

                    internal static int Execute(System.Data.IDbCommand command) => command.ExecuteNonQuery();

                    internal static void Commit(System.Data.IDbTransaction transaction) => transaction.Commit();

                    internal static bool Read(System.Data.IDataReader reader) => reader.Read();

                    internal static System.Threading.Tasks.Task<bool> ReadAsync(
                        System.Data.Common.DbDataReader reader) => reader.ReadAsync();
                }
            }
            """
        );

        await AssertIds(diagnostics);
    }
}
