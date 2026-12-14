using System.Collections.Frozen;

namespace EffectSystem.Testing.Callees;

/// <summary>コンパイル済みアセンブリから呼び出してよい外部の名前空間、型、メンバーの指定</summary>
public sealed record MetadataCalleeLedger
{
    /// <summary>外部メンバー呼び出しの許可リストの構築</summary>
    /// <param name="namespaces">すべての型とメンバーを許可する名前空間。完全一致で照合</param>
    /// <param name="uniformTypes">すべてのメンバーを許可する型のメタデータ名</param>
    /// <param name="mixedTypes">一部のメンバーだけを許可する型のメタデータ名</param>
    /// <param name="mixedTypeMembers"><paramref name="mixedTypes"/> のうち許可するメンバーを <c>型::member</c> 形式で表したキー</param>
    public MetadataCalleeLedger(
        IEnumerable<string>? namespaces = null,
        IEnumerable<string>? uniformTypes = null,
        IEnumerable<string>? mixedTypes = null,
        IEnumerable<string>? mixedTypeMembers = null
    )
    {
        Namespaces = (namespaces ?? []).ToFrozenSet(StringComparer.Ordinal);
        UniformTypes = (uniformTypes ?? []).ToFrozenSet(StringComparer.Ordinal);
        MixedTypes = (mixedTypes ?? []).ToFrozenSet(StringComparer.Ordinal);
        MixedTypeMembers = (mixedTypeMembers ?? []).ToFrozenSet(StringComparer.Ordinal);
    }

    /// <summary>C# コンパイラーが生成するコードから参照される、決定的なメンバーの既定許可リスト</summary>
    /// <remarks>
    /// <c>System.Runtime.CompilerServices</c> namespace の一括許可は恒久的に禁止
    /// <c>TaskAwaiter</c> と <c>Task</c> は raw Task await を既定拒否するため掲載しない
    /// <c>Action</c> は副作用を実行できるデリゲートとして別の検査が扱うため掲載しない
    /// </remarks>
    /// <value><c>EffectSystem.Domain</c>、<c>TypeModeling.Domain</c> と、コンパイラー生成コードに必要な型およびメンバー</value>
    public static MetadataCalleeLedger CompilerScaffolding { get; } =
        new(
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
            ]
        );

    /// <summary>すべての型とメンバーを許可する名前空間</summary>
    /// <value>完全一致で照合する名前空間の集合</value>
    public IReadOnlySet<string> Namespaces { get; }

    /// <summary>すべてのメンバーを許可する型</summary>
    /// <value>メタデータ名で照合する型の集合</value>
    public IReadOnlySet<string> UniformTypes { get; }

    /// <summary>一部のメンバーだけを許可する型</summary>
    /// <value>メタデータ名で照合する型の集合</value>
    public IReadOnlySet<string> MixedTypes { get; }

    /// <summary><see cref="MixedTypes"/> のうち許可するメンバー</summary>
    /// <value><c>型::member</c> 形式で照合するキーの集合</value>
    public IReadOnlySet<string> MixedTypeMembers { get; }

    /// <summary>現在の許可リストへ指定された項目を追加した新しい値の生成</summary>
    /// <param name="namespaces">すべての型とメンバーを許可する名前空間</param>
    /// <param name="uniformTypes">すべてのメンバーを許可する型</param>
    /// <param name="mixedTypes">一部のメンバーだけを許可する型</param>
    /// <param name="mixedTypeMembers"><paramref name="mixedTypes"/> のうち許可するメンバー</param>
    /// <returns>現在の値を変更せず、各集合の和集合を持つ <see cref="MetadataCalleeLedger"/></returns>
    public MetadataCalleeLedger Add(
        IEnumerable<string>? namespaces = null,
        IEnumerable<string>? uniformTypes = null,
        IEnumerable<string>? mixedTypes = null,
        IEnumerable<string>? mixedTypeMembers = null
    ) =>
        new(
            Union(Namespaces, namespaces),
            Union(UniformTypes, uniformTypes),
            Union(MixedTypes, mixedTypes),
            Union(MixedTypeMembers, mixedTypeMembers)
        );

    /// <summary>既存の許可項目と追加項目をまとめた列挙</summary>
    /// <param name="basis">既存の許可項目</param>
    /// <param name="additions">追加する許可項目</param>
    /// <returns>既存値と追加値を含む列挙</returns>
    private static IEnumerable<string> Union(
        IEnumerable<string> basis,
        IEnumerable<string>? additions
    ) => additions is null ? basis : basis.Concat(additions);
}
