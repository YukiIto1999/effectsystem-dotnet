using System.Collections.Generic;
using System.Runtime.CompilerServices;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.Operations;

namespace EffectSystem.Analyzers.Facts.LocalValueFlow;

/// <summary>本体の起点ごとに一度だけ集めたローカル変数と引数への全ての書込みの索引</summary>
/// <remarks>
/// 到達値の解析と Deadline 由来の遅延の解析が書込みを位置で追える範囲の規則を共有する唯一の所有者
/// 本体の起点を一度だけ走査して変数ごとの要約を確定し、走査だけが使う作業状態は確定後に手放す規則
/// 確定した要約は読取り専用で、同時に問い合わせても安全な規則
/// </remarks>
internal static partial class VariableWriteIndex
{
    /// <summary>本体の起点ごとに確定した変数の要約</summary>
    private static readonly ConditionalWeakTable<
        IOperation,
        Dictionary<ISymbol, VariableWrites>
    > Roots = new();

    /// <summary>本体の中の一つの変数への全ての書込み</summary>
    /// <param name="root">変数を含む本体の起点</param>
    /// <param name="variable">ローカル変数か引数</param>
    /// <returns>入れ子の関数からの書込みを含む全ての書込みで、書込みの無い変数なら書込みを持たない要約</returns>
    internal static VariableWrites Of(IOperation root, ISymbol variable) =>
        Roots.GetValue(root, RootScanner.Summarize).TryGetValue(variable, out var writes)
            ? writes
            : VariableWrites.NoWrites;

    /// <summary>変数が別の storage への参照の別名かの判定</summary>
    /// <param name="variable">ローカル変数か引数</param>
    /// <returns>ref・out・in・ref readonly の引数か ref・ref readonly のローカル変数の場合に true</returns>
    internal static bool IsAlias(ISymbol variable) =>
        variable
            is ILocalSymbol { RefKind: not RefKind.None }
                or IParameterSymbol { RefKind: not RefKind.None };

    /// <summary>引数が本体と入れ子の関数のどこでも書き換えられず、呼出し時の値のままである判定</summary>
    /// <param name="root">引数を含む本体の起点</param>
    /// <param name="parameter">調べる引数</param>
    /// <returns>別名でなく、入れ子の関数からの書込みと参照渡しを含めて書込みが無ければ、読む位置にも捕捉する関数にも依らず呼出し時の値を持つので true</returns>
    internal static bool IsUnwritten(IOperation root, IParameterSymbol parameter) =>
        !IsAlias(parameter) && Of(root, parameter).Items.Count == 0;

    /// <summary>一つの本体を一度だけ走査して書込みを集める作業状態</summary>
    private sealed partial class RootScanner : OperationWalker
    {
        /// <summary>変数ごとの書込み</summary>
        private readonly Dictionary<ISymbol, List<VariableWrite>> _writes = new(
            SymbolEqualityComparer.Default
        );

        /// <summary>ローカル変数を宣言した関数</summary>
        private readonly Dictionary<ISymbol, IOperation?> _declaring = new(
            SymbolEqualityComparer.Default
        );

        /// <summary>匿名関数と local function の symbol から operation への対応</summary>
        private readonly Dictionary<ISymbol, IOperation> _functions = new(
            SymbolEqualityComparer.Default
        );

        /// <summary>本体を一度だけ走査して確定した変数ごとの要約</summary>
        /// <param name="root">走査する本体の起点</param>
        /// <returns>書込みを持つ変数ごとの要約で、走査の作業状態を含まない読取り専用の表</returns>
        internal static Dictionary<ISymbol, VariableWrites> Summarize(IOperation root)
        {
            var scanner = new RootScanner();
            scanner.Visit(root);
            return scanner.Freeze();
        }

        /// <summary>集めた書込みから変数ごとの要約を一度だけ作る処理</summary>
        /// <returns>変数ごとの書込みと宣言した関数の要約</returns>
        private Dictionary<ISymbol, VariableWrites> Freeze()
        {
            var summaries = new Dictionary<ISymbol, VariableWrites>(
                _writes.Count,
                SymbolEqualityComparer.Default
            );
            foreach (var pair in _writes)
                summaries[pair.Key] = new VariableWrites(pair.Value, DeclaringFunctionOf(pair.Key));

            return summaries;
        }

        /// <summary>代入先の operation が指す変数</summary>
        /// <param name="operation">代入先か参照渡しの operation</param>
        /// <returns>変数でなければ <c>null</c> となるローカル変数か引数</returns>
        private static ISymbol? VariableOf(IOperation operation) =>
            OperationTraversalFacts.UnwrapConversionsAndParentheses(operation) switch
            {
                ILocalReferenceOperation local => local.Local,
                IParameterReferenceOperation parameter => parameter.Parameter,
                _ => null,
            };

        /// <summary>変数を宣言した関数</summary>
        /// <param name="variable">ローカル変数か引数</param>
        /// <returns>method の本体で宣言したなら <c>null</c> となる匿名関数か local function</returns>
        private IOperation? DeclaringFunctionOf(ISymbol variable)
        {
            if (variable is IParameterSymbol parameter)
                return _functions.TryGetValue(parameter.ContainingSymbol, out var function)
                    ? function
                    : null;

            return _declaring.TryGetValue(variable, out var declaring) ? declaring : null;
        }

        /// <summary>変数への書込みの追加</summary>
        /// <param name="variable">書込み先の変数</param>
        /// <param name="write">追加する書込み</param>
        private void Add(ISymbol variable, VariableWrite write)
        {
            if (!_writes.TryGetValue(variable, out var items))
            {
                items = [];
                _writes[variable] = items;
            }

            items.Add(write);
        }
    }
}
