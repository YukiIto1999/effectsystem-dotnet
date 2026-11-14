using System.Linq;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.Operations;

namespace EffectSystem.Analyzers.Facts.LocalValueFlow;

/// <summary>構文の種類ごとに変数への書込みを集める索引</summary>
internal static partial class VariableWriteIndex
{
    /// <summary>本体の書込みと参照の別名による不確定な変更の収集</summary>
    private sealed partial class RootScanner
    {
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
            _declaring[operation.Symbol] = OperationTraversalFacts.EnclosingFunction(operation);
            if (operation.Initializer?.Value is { } initializer)
            {
                Add(
                    operation.Symbol,
                    new VariableWrite(
                        initializer,
                        operation,
                        flowable: operation.Symbol.RefKind == RefKind.None
                    )
                );
                if (operation.Symbol.RefKind == RefKind.Ref)
                    MarkReferenceExposure(initializer, operation);
            }

            base.VisitVariableDeclarator(operation);
        }

        /// <inheritdoc />
        public override void VisitSimpleAssignment(ISimpleAssignmentOperation operation)
        {
            if (VariableOf(operation.Target) is { } variable)
            {
                Add(
                    variable,
                    new VariableWrite(operation.Value, operation, flowable: !operation.IsRef)
                );
                if (
                    operation.IsRef
                    && variable
                        is ILocalSymbol { RefKind: RefKind.Ref }
                            or IParameterSymbol { RefKind: RefKind.Ref or RefKind.Out }
                )
                    MarkReferenceExposure(operation.Value, operation);
            }

            base.VisitSimpleAssignment(operation);
        }

        /// <inheritdoc />
        public override void VisitCoalesceAssignment(ICoalesceAssignmentOperation operation)
        {
            if (VariableOf(operation.Target) is { } variable)
                Add(variable, new VariableWrite(operation.Value, operation, flowable: true));

            base.VisitCoalesceAssignment(operation);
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

        /// <summary>参照の別名を通る変更を位置で追えない storage の記録</summary>
        /// <param name="target">参照の別名が指す storage</param>
        /// <param name="site">参照の別名の束縛か再束縛</param>
        private void MarkReferenceExposure(IOperation target, IOperation site)
        {
            target = OperationTraversalFacts.UnwrapConversionsAndParentheses(target);
            if (VariableOf(target) is { } variable)
            {
                Add(variable, new VariableWrite(null, site, flowable: false));
            }
            else if (
                target is IConditionalOperation
                {
                    IsRef: true,
                    WhenFalse: { } whenFalse
                } conditional
            )
            {
                MarkReferenceExposure(conditional.WhenTrue, site);
                MarkReferenceExposure(whenFalse, site);
            }
        }
    }
}
