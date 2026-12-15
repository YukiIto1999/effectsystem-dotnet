using System.Collections.Immutable;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.Diagnostics;
using TUnit.Assertions;
using TUnit.Assertions.Extensions;
using TUnit.Core;
using static EffectSystem.Analyzers.Tests.DisciplineAnalyzerTestHarness;

namespace EffectSystem.Analyzers.Tests.Diagnostics.Effsys001;

/// <summary>Dapper 呼出しの原始効果診断</summary>
public sealed class Effsys001DapperTests
{
    /// <summary>純粋核の SqlMapper 拡張呼出しに対する EFFSYS001 発火</summary>
    [Test]
    public async Task Effsys001_detects_dapper_sql_mapper_extension_methods_in_pure_layers()
    {
        var diagnostics = await RunAnalyzer(
            """
            namespace Dapper
            {
                internal static class SqlMapper
                {
                    internal static System.Threading.Tasks.Task<System.Collections.Generic.IEnumerable<T>> QueryAsync<T>(
                        this System.Data.IDbConnection connection,
                        string sql) => throw new System.NotImplementedException();

                    internal static System.Threading.Tasks.Task<int> ExecuteAsync(
                        this System.Data.IDbConnection connection,
                        string sql) => throw new System.NotImplementedException();
                }
            }

            namespace Probe.Application
            {
                using Dapper;

                internal static class Queries
                {
                    internal static System.Threading.Tasks.Task<System.Collections.Generic.IEnumerable<int>> Query(
                        System.Data.IDbConnection connection) => connection.QueryAsync<int>("select 1");

                    internal static System.Threading.Tasks.Task<int> Execute(System.Data.IDbConnection connection) =>
                        Dapper.SqlMapper.ExecuteAsync(connection, "update records");
                }
            }
            """
        );

        await AssertIds(diagnostics, "EFFSYS001", "EFFSYS001");
    }

    /// <summary>adapter 内の Dapper 呼出しに対する EFFSYS001 非発火</summary>
    [Test]
    public async Task Effsys001_allows_dapper_in_adapters_and_unrelated_extension_methods()
    {
        var diagnostics = await RunAnalyzer(
            """
            namespace Dapper
            {
                internal static class SqlMapper
                {
                    internal static System.Threading.Tasks.Task<int> ExecuteAsync(
                        this System.Data.IDbConnection connection,
                        string sql) => throw new System.NotImplementedException();
                }
            }

            namespace Probe.Application
            {
                internal static class PureExtensions
                {
                    internal static int Count(this string value) => value.Length;
                }

                internal static class PureUse
                {
                    internal static int Count(string value) => PureExtensions.Count(value);
                }
            }

            namespace Probe.Infrastructure
            {
                using Dapper;

                internal static class Adapter
                {
                    internal static System.Threading.Tasks.Task<int> Execute(System.Data.IDbConnection connection) =>
                        connection.ExecuteAsync("update records");
                }
            }
            """
        );

        await AssertIds(diagnostics);
    }
}
