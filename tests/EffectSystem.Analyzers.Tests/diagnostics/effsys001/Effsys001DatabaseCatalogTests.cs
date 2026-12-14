using TUnit.Core;
using static EffectSystem.Analyzers.Tests.DisciplineAnalyzerTestHarness;

namespace EffectSystem.Analyzers.Tests.Diagnostics.Effsys001;

/// <summary>データベース入出力として掲げた method 一覧の原始効果診断</summary>
public sealed class Effsys001DatabaseCatalogTests
{
    /// <summary>掲げた DbConnection と DbTransaction の全 method への EFFSYS001 発火</summary>
    [Test]
    public async Task Effsys001_detects_every_listed_db_connection_and_db_transaction_method()
    {
        var diagnostics = await RunAnalyzer(
            """
            namespace Probe.Application;

            internal abstract class DerivedConnection : System.Data.Common.DbConnection
            {
                internal void Protected()
                {
                    _ = BeginDbTransaction(System.Data.IsolationLevel.Serializable);
                    _ = BeginDbTransactionAsync(System.Data.IsolationLevel.Serializable, default);
                }
            }

            internal static class ConnectionAndTransaction
            {
                internal static void Connection(System.Data.Common.DbConnection connection)
                {
                    _ = connection.BeginTransaction();
                    _ = connection.BeginTransactionAsync();
                    connection.ChangeDatabase("records");
                    connection.Close();
                    _ = connection.CloseAsync();
                    connection.Open();
                    _ = connection.OpenAsync();
                }

                internal static void Transaction(System.Data.Common.DbTransaction transaction)
                {
                    transaction.Commit();
                    _ = transaction.CommitAsync();
                    transaction.Release("point");
                    transaction.Rollback();
                    _ = transaction.RollbackAsync();
                    transaction.Save("point");
                    _ = transaction.SaveAsync("point");
                }
            }
            """
        );

        await AssertIds(diagnostics, Enumerable.Repeat("EFFSYS001", 2 + 7 + 7).ToArray());
    }

    /// <summary>掲げた DbCommand の全 method への EFFSYS001 発火</summary>
    [Test]
    public async Task Effsys001_detects_every_listed_db_command_method()
    {
        var diagnostics = await RunAnalyzer(
            """
            namespace Probe.Application;

            internal abstract class DerivedCommand : System.Data.Common.DbCommand
            {
                internal void Protected()
                {
                    _ = ExecuteDbDataReader(System.Data.CommandBehavior.Default);
                    _ = ExecuteDbDataReaderAsync(System.Data.CommandBehavior.Default, default);
                }
            }

            internal static class Commands
            {
                internal static void Execute(System.Data.Common.DbCommand command)
                {
                    _ = command.ExecuteNonQuery();
                    _ = command.ExecuteNonQueryAsync();
                    _ = command.ExecuteReader();
                    _ = command.ExecuteReaderAsync();
                    _ = command.ExecuteScalar();
                    _ = command.ExecuteScalarAsync();
                    command.Prepare();
                    _ = command.PrepareAsync();
                }
            }
            """
        );

        await AssertIds(diagnostics, Enumerable.Repeat("EFFSYS001", 2 + 8).ToArray());
    }

    /// <summary>掲げた DbDataReader の全 method への EFFSYS001 発火</summary>
    [Test]
    public async Task Effsys001_detects_every_listed_db_data_reader_method()
    {
        var diagnostics = await RunAnalyzer(
            """
            namespace Probe.Application;

            internal static class Readers
            {
                internal static void Read(System.Data.Common.DbDataReader reader, byte[] bytes, char[] chars)
                {
                    reader.Close();
                    _ = reader.CloseAsync();
                    _ = reader.GetBytes(0, 0, bytes, 0, bytes.Length);
                    _ = reader.GetChars(0, 0, chars, 0, chars.Length);
                    _ = reader.GetFieldValue<int>(0);
                    _ = reader.GetFieldValueAsync<int>(0);
                    _ = reader.GetStream(0);
                    _ = reader.GetTextReader(0);
                    _ = reader.IsDBNull(0);
                    _ = reader.IsDBNullAsync(0);
                    _ = reader.NextResult();
                    _ = reader.NextResultAsync();
                    _ = reader.Read();
                    _ = reader.ReadAsync();
                }
            }
            """
        );

        await AssertIds(diagnostics, Enumerable.Repeat("EFFSYS001", 14).ToArray());
    }

    /// <summary>掲げた database interface の全 method への EFFSYS001 発火</summary>
    [Test]
    public async Task Effsys001_detects_every_listed_database_interface_method()
    {
        var diagnostics = await RunAnalyzer(
            """
            namespace Probe.Application;

            internal static class Interfaces
            {
                internal static void Use(
                    System.Data.IDbConnection connection,
                    System.Data.IDbCommand command,
                    System.Data.IDbTransaction transaction,
                    System.Data.IDataReader reader)
                {
                    _ = connection.BeginTransaction();
                    connection.ChangeDatabase("records");
                    connection.Close();
                    connection.Open();
                    _ = command.ExecuteNonQuery();
                    _ = command.ExecuteReader();
                    _ = command.ExecuteScalar();
                    command.Prepare();
                    transaction.Commit();
                    transaction.Rollback();
                    reader.Close();
                    _ = reader.NextResult();
                    _ = reader.Read();
                }
            }
            """
        );

        await AssertIds(diagnostics, Enumerable.Repeat("EFFSYS001", 4 + 4 + 2 + 3).ToArray());
    }
}
