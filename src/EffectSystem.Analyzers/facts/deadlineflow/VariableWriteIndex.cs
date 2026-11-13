using System.Collections.Generic;
using System.Linq;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.Operations;

namespace EffectSystem.Analyzers.Facts.DeadlineFlow;

/// <summary>本体の起点ごとに集めたローカル変数と引数への全ての書込みの索引</summary>
internal sealed class VariableWriteIndex
{
    /// <summary>本体の起点ごとの書込み</summary>
    private readonly Dictionary<IOperation, RootWrites> _roots = new();

    /// <summary>本体の中の一つの変数への全ての書込み</summary>
    /// <param name="root">変数を含む本体の起点</param>
    /// <param name="variable">ローカル変数か引数</param>
    /// <returns>入れ子の関数からの書込みを含む全ての書込み</returns>
    internal VariableWrites Of(IOperation root, ISymbol variable)
    {
        if (!_roots.TryGetValue(root, out var writes))
        {
            writes = RootWrites.Scan(root);
            _roots[root] = writes;
        }

        return writes.Of(variable);
    }

    /// <summary>一つの本体を一度だけ走査して集めた書込み</summary>
    private sealed class RootWrites : OperationWalker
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

        /// <summary>本体を一度だけ走査した書込みの作成</summary>
        /// <param name="root">走査する本体の起点</param>
        /// <returns>本体の中の全ての書込み</returns>
        internal static RootWrites Scan(IOperation root)
        {
            var writes = new RootWrites();
            writes.Visit(root);
            return writes;
        }

        /// <summary>変数への全ての書込み</summary>
        /// <param name="variable">ローカル変数か引数</param>
        /// <returns>書込みと宣言した関数の要約</returns>
        internal VariableWrites Of(ISymbol variable)
        {
            if (!_writes.TryGetValue(variable, out var items))
                return VariableWrites.NoWrites;

            return new VariableWrites(items, DeclaringFunctionOf(variable));
        }

        /// <inheritdoc />
        public override void VisitAnonymousFunction(IAnonymousFunctionOperation operation)
        {
            _functions[operation.Symbol] = operation;
            base.VisitAnonymousFunction(operation);
        }

        /// <inheritdoc />
        public override void VisitLocalFunction(ILocalFunctionOperation operation)
        {
            _functions[operation.Symbol] = operation;
            base.VisitLocalFunction(operation);
        }

        /// <inheritdoc />
        public override void VisitVariableDeclarator(IVariableDeclaratorOperation operation)
        {
            _declaring[operation.Symbol] = DeadlineOperationFacts.EnclosingFunction(operation);
            if (operation.Initializer?.Value is { } initializer)
                Add(operation.Symbol, new VariableWrite(initializer, operation, flowable: true));

            base.VisitVariableDeclarator(operation);
        }

        /// <inheritdoc />
        public override void VisitSimpleAssignment(ISimpleAssignmentOperation operation)
        {
            if (VariableOf(operation.Target) is { } variable)
                Add(variable, new VariableWrite(operation.Value, operation, flowable: true));

            base.VisitSimpleAssignment(operation);
        }

        /// <inheritdoc />
        public override void VisitCompoundAssignment(ICompoundAssignmentOperation operation)
        {
            if (VariableOf(operation.Target) is { } variable)
                Add(variable, new VariableWrite(operation.Value, operation, flowable: false));

            base.VisitCompoundAssignment(operation);
        }

        /// <inheritdoc />
        public override void VisitIncrementOrDecrement(IIncrementOrDecrementOperation operation)
        {
            if (VariableOf(operation.Target) is { } variable)
                Add(variable, new VariableWrite(null, operation, flowable: false));

            base.VisitIncrementOrDecrement(operation);
        }

        /// <inheritdoc />
        public override void VisitArgument(IArgumentOperation operation)
        {
            if (
                operation.Parameter is { RefKind: RefKind.Ref or RefKind.Out }
                && VariableOf(operation.Value) is { } variable
            )
            {
                Add(variable, new VariableWrite(null, operation, flowable: false));
            }

            base.VisitArgument(operation);
        }

        /// <inheritdoc />
        public override void VisitDeconstructionAssignment(
            IDeconstructionAssignmentOperation operation
        )
        {
            foreach (
                var variable in operation
                    .Target.DescendantsAndSelf()
                    .Select(VariableOf)
                    .OfType<ISymbol>()
            )
                Add(variable, new VariableWrite(null, operation, flowable: false));

            base.VisitDeconstructionAssignment(operation);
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
