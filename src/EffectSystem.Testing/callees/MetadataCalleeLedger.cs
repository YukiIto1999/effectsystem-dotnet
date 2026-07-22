using System.Collections.Frozen;

namespace EffectSystem.Testing.Callees;

/// <summary>metadata callee の閉世界許可台帳</summary>
public sealed record MetadataCalleeLedger
{
    /// <summary>metadata callee の閉世界許可台帳の構築</summary>
    /// <param name="namespaces">一様に許可する namespace</param>
    /// <param name="uniformTypes">全 member を一様に許可する型</param>
    /// <param name="mixedTypes">member ごとに許可を判定する混在型</param>
    /// <param name="mixedTypeMembers">混在型で許可する member key</param>
    public MetadataCalleeLedger(
        IEnumerable<string>? namespaces = null,
        IEnumerable<string>? uniformTypes = null,
        IEnumerable<string>? mixedTypes = null,
        IEnumerable<string>? mixedTypeMembers = null)
    {
        Namespaces = (namespaces ?? []).ToFrozenSet(StringComparer.Ordinal);
        UniformTypes = (uniformTypes ?? []).ToFrozenSet(StringComparer.Ordinal);
        MixedTypes = (mixedTypes ?? []).ToFrozenSet(StringComparer.Ordinal);
        MixedTypeMembers = (mixedTypeMembers ?? []).ToFrozenSet(StringComparer.Ordinal);
    }

    /// <summary>コンパイラ lowering が所有する足場の基準台帳</summary>
    /// <remarks>
    /// <c>System.Runtime.CompilerServices</c> namespace の一括許可は恒久的に禁止する
    /// <c>TaskAwaiter</c> と <c>Task</c> は raw Task await を既定拒否するため掲載しない
    /// <c>Action</c> は effect-shaped delegate の別規律が管轄するため掲載しない
    /// </remarks>
    /// <value>各 entry の根拠を固定した共有台帳</value>
    public static MetadataCalleeLedger CompilerScaffolding { get; } = new(
        namespaces:
        [
            // 同じ床で自己監査済みの EffectSystem 純粋核
            "EffectSystem.Domain",
            // 同じ床で自己監査済みの型モデリング純粋核
            "TypeModeling.Domain",
        ],
        uniformTypes:
        [
            // 組み込み参照型の決定的な構築と比較
            "System.Object",
            // 不変文字列の決定的な構築と比較
            "System.String",
            // 一要素 tuple の決定的な値集約
            "System.ValueTuple`1",
            // 二要素 tuple の決定的な値集約
            "System.ValueTuple`2",
            // 三要素 tuple の決定的な値集約
            "System.ValueTuple`3",
            // 四要素 tuple の決定的な値集約
            "System.ValueTuple`4",
            // 五要素 tuple の決定的な値集約
            "System.ValueTuple`5",
            // 六要素 tuple の決定的な値集約
            "System.ValueTuple`6",
            // 七要素 tuple の決定的な値集約
            "System.ValueTuple`7",
            // 八要素 tuple の決定的な値集約
            "System.ValueTuple`8",
            // 非 generic ValueTask state machine の lowering 足場
            "System.Runtime.CompilerServices.AsyncValueTaskMethodBuilder",
            // generic ValueTask state machine の lowering 足場
            "System.Runtime.CompilerServices.AsyncValueTaskMethodBuilder`1",
            // 非 generic ValueTask の ConfigureAwait lowering 足場
            "System.Runtime.CompilerServices.ConfiguredValueTaskAwaitable",
            // 非 generic ValueTask awaiter の lowering 足場
            "System.Runtime.CompilerServices.ConfiguredValueTaskAwaitable+ConfiguredValueTaskAwaiter",
            // generic ValueTask の ConfigureAwait lowering 足場
            "System.Runtime.CompilerServices.ConfiguredValueTaskAwaitable`1",
            // generic ValueTask awaiter の lowering 足場
            "System.Runtime.CompilerServices.ConfiguredValueTaskAwaitable`1+ConfiguredValueTaskAwaiter",
            // 補間文字列の決定的な in-memory 構築
            "System.Runtime.CompilerServices.DefaultInterpolatedStringHandler",
            // コンパイラ発行の配列初期化と型 helper
            "System.Runtime.CompilerServices.RuntimeHelpers",
            // 非網羅 switch expression の決定的な制御フロー
            "System.Runtime.CompilerServices.SwitchExpressionException",
            // async state machine の例外再送出の足場
            "System.Runtime.ExceptionServices.ExceptionDispatchInfo",
            // using lowering の解放契約
            "System.IDisposable",
            // 非 generic foreach lowering の列挙契約
            "System.Collections.IEnumerable",
            // 非 generic foreach lowering の反復契約
            "System.Collections.IEnumerator",
            // collection expression 合成型の collection 契約
            "System.Collections.ICollection",
            // collection expression 合成型の list 契約
            "System.Collections.IList",
            // ImmutableArray collection expression の zero-copy lowering
            "System.Runtime.InteropServices.ImmutableCollectionsMarshal",
            // collection expression 合成型の範囲外制御フロー
            "System.IndexOutOfRangeException",
            // 読み取り専用 collection 合成型の変更拒否制御フロー
            "System.NotSupportedException",
            // 純粋核で宣言する attribute の基底構築
            "System.Attribute",
            // 非 generic ValueTask の非同期 lowering 足場
            "System.Threading.Tasks.ValueTask",
            // generic ValueTask の非同期 lowering 足場
            "System.Threading.Tasks.ValueTask`1",
            // 引数なし値返し delegate のトランポリン
            "System.Func`1",
            // 一引数値返し delegate のトランポリン
            "System.Func`2",
            // 二引数値返し delegate のトランポリン
            "System.Func`3",
            // 三引数値返し delegate のトランポリン
            "System.Func`4",
            // 四引数値返し delegate のトランポリン
            "System.Func`5",
            // 五引数値返し delegate のトランポリン
            "System.Func`6",
            // 六引数値返し delegate のトランポリン
            "System.Func`7",
            // 七引数値返し delegate のトランポリン
            "System.Func`8",
            // 八引数値返し delegate のトランポリン
            "System.Func`9",
            // 九引数値返し delegate のトランポリン
            "System.Func`10",
            // 十引数値返し delegate のトランポリン
            "System.Func`11",
            // 十一引数値返し delegate のトランポリン
            "System.Func`12",
            // 十二引数値返し delegate のトランポリン
            "System.Func`13",
            // 十三引数値返し delegate のトランポリン
            "System.Func`14",
            // 十四引数値返し delegate のトランポリン
            "System.Func`15",
            // 十五引数値返し delegate のトランポリン
            "System.Func`16",
            // 十六引数値返し delegate のトランポリン
            "System.Func`17",
            // nullable 値の決定的な包みと読み取り
            "System.Nullable`1",
        ],
        mixedTypes:
        [
            // ambient 環境読みを持つため lowering member だけを許可する型
            "System.Environment",
            // reflection 面を持つため metadata 値 member だけを許可する型
            "System.Type",
        ],
        mixedTypeMembers:
        [
            // iterator lowering の thread-affinity 判定
            "System.Environment::get_CurrentManagedThreadId",
            // typeof lowering の決定的な metadata 型取得
            "System.Type::GetTypeFromHandle",
            // record lowering の決定的な型同一性比較
            "System.Type::op_Equality",
        ]);

    /// <summary>一様に許可する namespace</summary>
    /// <value>完全一致で照合する namespace の集合</value>
    public IReadOnlySet<string> Namespaces { get; }

    /// <summary>一様に許可する型</summary>
    /// <value>metadata 正規形で照合する型の集合</value>
    public IReadOnlySet<string> UniformTypes { get; }

    /// <summary>member ごとに判定する混在型</summary>
    /// <value>metadata 正規形で照合する型の集合</value>
    public IReadOnlySet<string> MixedTypes { get; }

    /// <summary>混在型で許可する member</summary>
    /// <value><c>型::member</c> 形式で照合する key の集合</value>
    public IReadOnlySet<string> MixedTypeMembers { get; }

    /// <summary>各区分を和集合で拡張した新しい台帳</summary>
    /// <param name="namespaces">追加する namespace</param>
    /// <param name="uniformTypes">追加する一様型</param>
    /// <param name="mixedTypes">追加する混在型</param>
    /// <param name="mixedTypeMembers">追加する混在型 member</param>
    /// <returns>元の台帳を変更せずに拡張した台帳</returns>
    public MetadataCalleeLedger Add(
        IEnumerable<string>? namespaces = null,
        IEnumerable<string>? uniformTypes = null,
        IEnumerable<string>? mixedTypes = null,
        IEnumerable<string>? mixedTypeMembers = null) =>
        new(
            Union(Namespaces, namespaces),
            Union(UniformTypes, uniformTypes),
            Union(MixedTypes, mixedTypes),
            Union(MixedTypeMembers, mixedTypeMembers));

    /// <summary>台帳区分の追加値を既存集合へ統合する列挙</summary>
    /// <param name="basis">既存の台帳区分</param>
    /// <param name="additions">追加する台帳区分</param>
    /// <returns>既存値と追加値を含む列挙</returns>
    private static IEnumerable<string> Union(
        IEnumerable<string> basis,
        IEnumerable<string>? additions) =>
        additions is null ? basis : basis.Concat(additions);
}
