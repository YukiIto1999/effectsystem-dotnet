using TUnit.Core;
using static EffectSystem.Analyzers.Tests.DisciplineAnalyzerTestHarness;

namespace EffectSystem.Analyzers.Tests.Diagnostics.Effsys001;

/// <summary>データベース入出力に似た呼出しの原始効果診断</summary>
public sealed class Effsys001DatabaseLookalikeTests
{
    /// <summary>掲げた名前でも database 型でない member、database 型でも掲げない method への EFFSYS001 非発火</summary>
    [Test]
    public async Task Effsys001_requires_both_a_database_type_and_a_listed_method_name()
    {
        var diagnostics = await RunAnalyzer(
            """
            namespace Probe.Application;

            internal sealed class Lookalike
            {
                internal void Open() { }
                internal void ExecuteScalar() { }
                internal void Commit() { }
                internal void Read() { }
            }

            internal static class LookalikeMembers
            {
                internal static void Use(
                    Lookalike lookalike,
                    System.Data.Common.DbConnection connection,
                    System.Data.Common.DbCommand command,
                    System.Data.IDbConnection interfaceConnection,
                    System.Data.IDbCommand interfaceCommand,
                    System.Data.Common.DbDataReader reader)
                {
                    lookalike.Open();
                    lookalike.ExecuteScalar();
                    lookalike.Commit();
                    lookalike.Read();
                    _ = connection.CreateCommand();
                    _ = command.CreateParameter();
                    _ = interfaceConnection.CreateCommand();
                    _ = interfaceCommand.CreateParameter();
                    _ = reader.GetOrdinal("id");
                }
            }
            """
        );

        await AssertIds(diagnostics);
    }

    /// <summary>SqlMapper の接続 extension への発火と、接続 extension でない Dapper 風 method への EFFSYS001 非発火</summary>
    [Test]
    public async Task Effsys001_requires_a_sql_mapper_extension_on_a_connection()
    {
        var diagnostics = await RunAnalyzer(
            """
            namespace Dapper
            {
                internal static class SqlMapper
                {
                    internal static int QueryFirst(this System.Data.Common.DbConnection connection) => 0;

                    internal static int Count(System.Data.IDbConnection connection) => 0;

                    internal static int Parse(this string sql) => 0;
                }
            }

            namespace Probe.Extensions
            {
                internal static class ConnectionExtensions
                {
                    internal static int Ping(this System.Data.IDbConnection connection) => 0;
                }
            }

            namespace Probe.Application
            {
                using Dapper;
                using Probe.Extensions;

                internal static class Queries
                {
                    internal static void Use(
                        System.Data.Common.DbConnection connection,
                        System.Data.IDbConnection interfaceConnection)
                    {
                        _ = connection.QueryFirst();
                        System.Func<int> query = connection.QueryFirst;
                        _ = SqlMapper.Count(interfaceConnection);
                        _ = "select 1".Parse();
                        _ = interfaceConnection.Ping();
                    }
                }
            }
            """
        );

        await AssertIds(diagnostics, "EFFSYS001", "EFFSYS001");
    }
}
