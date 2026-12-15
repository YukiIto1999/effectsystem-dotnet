using System;
using System.Collections.Immutable;
using Microsoft.CodeAnalysis;
using static EffectSystem.Analyzers.Facts.EffectTypeFacts;

namespace EffectSystem.Analyzers.Diagnostics.PrimitiveEffectCall;

/// <summary>データベースへの読み書きを行うメソッドの判定</summary>
internal static class DatabaseEffectClassifier
{
    /// <summary>接続状態を変更するデータベースメソッド名集合</summary>
    private static readonly ImmutableHashSet<string> ConnectionMethods = ImmutableHashSet.Create(
        StringComparer.Ordinal,
        "BeginDbTransaction",
        "BeginDbTransactionAsync",
        "BeginTransaction",
        "BeginTransactionAsync",
        "ChangeDatabase",
        "Close",
        "CloseAsync",
        "Open",
        "OpenAsync"
    );

    /// <summary>コマンドを発行するデータベースメソッド名集合</summary>
    private static readonly ImmutableHashSet<string> CommandMethods = ImmutableHashSet.Create(
        StringComparer.Ordinal,
        "ExecuteDbDataReader",
        "ExecuteDbDataReaderAsync",
        "ExecuteNonQuery",
        "ExecuteNonQueryAsync",
        "ExecuteReader",
        "ExecuteReaderAsync",
        "ExecuteScalar",
        "ExecuteScalarAsync",
        "Prepare",
        "PrepareAsync"
    );

    /// <summary>トランザクション状態を変更するメソッド名集合</summary>
    private static readonly ImmutableHashSet<string> TransactionMethods = ImmutableHashSet.Create(
        StringComparer.Ordinal,
        "Commit",
        "CommitAsync",
        "Release",
        "Rollback",
        "RollbackAsync",
        "Save",
        "SaveAsync"
    );

    /// <summary>データベース結果を読み進めるメソッド名集合</summary>
    /// <remarks>GetStream、GetTextReader は戻り値の型(Stream、TextReader)で OS resource の取得として判定する</remarks>
    private static readonly ImmutableHashSet<string> DataReaderMethods = ImmutableHashSet.Create(
        StringComparer.Ordinal,
        "Close",
        "CloseAsync",
        "GetBytes",
        "GetChars",
        "GetFieldValue",
        "GetFieldValueAsync",
        "IsDBNull",
        "IsDBNullAsync",
        "NextResult",
        "NextResultAsync",
        "Read",
        "ReadAsync"
    );

    /// <summary>メソッドがデータベース入出力を行うかの判定</summary>
    /// <param name="method">呼び出されたメソッド</param>
    /// <param name="name">定義上のメソッド名</param>
    /// <returns>データベース入出力を行うなら true</returns>
    internal static bool IsMethod(IMethodSymbol method, string name) =>
        (
            IsTypeOrBase(method.ContainingType, "System.Data.Common.DbConnection")
            && ConnectionMethods.Contains(name)
        )
        || (
            IsTypeOrBase(method.ContainingType, "System.Data.Common.DbCommand")
            && CommandMethods.Contains(name)
        )
        || (
            IsTypeOrBase(method.ContainingType, "System.Data.Common.DbTransaction")
            && TransactionMethods.Contains(name)
        )
        || (
            IsTypeOrBase(method.ContainingType, "System.Data.IDbConnection")
            && ConnectionMethods.Contains(name)
        )
        || (
            IsTypeOrBase(method.ContainingType, "System.Data.IDbCommand")
            && CommandMethods.Contains(name)
        )
        || (
            IsTypeOrBase(method.ContainingType, "System.Data.IDbTransaction")
            && TransactionMethods.Contains(name)
        )
        || (
            IsTypeOrBase(method.ContainingType, "System.Data.IDataReader")
            && DataReaderMethods.Contains(name)
        )
        || (
            IsTypeOrBase(method.ContainingType, "System.Data.Common.DbDataReader")
            && DataReaderMethods.Contains(name)
        )
        || IsDapperSqlMapperConnectionExtension(method);

    /// <summary>Dapper の接続 extension method かの判定</summary>
    /// <param name="method">定義を調べるメソッド</param>
    /// <returns>Dapper の接続 extension method なら true</returns>
    /// <remarks>extension method は拡張する対象の引数を必ず先頭に持つ</remarks>
    private static bool IsDapperSqlMapperConnectionExtension(IMethodSymbol method) =>
        method.IsExtensionMethod
        && method.ContainingType?.ToDisplayString() == "Dapper.SqlMapper"
        && (
            method.Parameters[0].Type.ToDisplayString() == "System.Data.IDbConnection"
            || IsTypeOrBase(method.Parameters[0].Type, "System.Data.Common.DbConnection")
        );
}
