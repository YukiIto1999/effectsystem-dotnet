using System.Collections.Generic;
using System.Threading;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Microsoft.CodeAnalysis.Operations;
using static EffectSystem.Analyzers.Facts.LocalValueFlow.LocalValueFlowFacts;

namespace EffectSystem.Analyzers.Diagnostics.UnconstructedEffect;

/// <summary>constructor 内の初期化前の使用と公開を含む storage の到達状態の検査</summary>
/// <param name="member">初期化を調べる instance storage</param>
/// <param name="body">constructor の本体</param>
/// <param name="initializedByDelegation">委譲先が初期化済みの場合の true</param>
/// <param name="cancellationToken">解析の中断通知</param>
internal sealed class ConstructorMemberFlow(
    ISymbol member,
    IConstructorBodyOperation body,
    bool initializedByDelegation,
    CancellationToken cancellationToken
) : OperationWalker
{
    /// <summary>初期化前の使用や公開を検出していない状態</summary>
    private bool _safe = true;

    /// <summary>捕捉した this の公開を調べる最外側の呼出しか匿名関数の作成位置</summary>
    private IOperation? _captureSite;

    /// <summary>再帰を打ち切る現在の local function の呼出し経路</summary>
    private HashSet<IMethodSymbol>? _activeLocalFunctions;

    /// <summary>呼出し時に調べる local function の宣言を除く operation の走査</summary>
    /// <param name="operation">走査する operation</param>
    public override void Visit(IOperation? operation)
    {
        if (operation is not ILocalFunctionOperation)
            base.Visit(operation);
    }

    /// <summary>使用と公開より前の代入を含む全正常終了経路の初期化の判定</summary>
    /// <returns>初期化前の使用や公開がなく正常終了時に初期値が残らない場合に true</returns>
    internal bool IsInitialized()
    {
        Visit(body);
        return _safe
            && !InitialValueReaches(member, body, body.Syntax.Span.End, !initializedByDelegation);
    }

    /// <summary>constructor の早期正常終了時の初期値の検査</summary>
    /// <param name="operation">終了する return</param>
    public override void VisitReturn(IReturnOperation operation)
    {
        if (_captureSite is null)
            CheckBefore(operation);
        base.VisitReturn(operation);
    }

    /// <summary>初期化前の field の読取りの検査</summary>
    /// <param name="operation">読み書きされる field</param>
    public override void VisitFieldReference(IFieldReferenceOperation operation)
    {
        CheckRead(operation, operation.Field);
        base.VisitFieldReference(operation);
    }

    /// <summary>初期化前の自動 property の読取りの検査</summary>
    /// <param name="operation">読み書きされる property</param>
    public override void VisitPropertyReference(IPropertyReferenceOperation operation)
    {
        CheckRead(operation, operation.Property);
        base.VisitPropertyReference(operation);
    }

    /// <summary>初期化前の this の公開や未証明の instance 呼出しの検査</summary>
    /// <param name="operation">constructor の instance の参照</param>
    public override void VisitInstanceReference(IInstanceReferenceOperation operation)
    {
        if (
            operation.ReferenceKind == InstanceReferenceKind.ContainingTypeInstance
            && !IsStorageReceiver(operation)
        )
            CheckBefore(operation);
    }

    /// <summary>匿名関数による this の捕捉位置の保持</summary>
    /// <param name="operation">捕捉を調べる匿名関数</param>
    public override void VisitAnonymousFunction(IAnonymousFunctionOperation operation)
    {
        var previous = _captureSite;
        _captureSite ??= operation;
        base.VisitAnonymousFunction(operation);
        _captureSite = previous;
    }

    /// <summary>local function の呼出し位置での捕捉した this の検査</summary>
    /// <param name="operation">実行する呼出し</param>
    public override void VisitInvocation(IInvocationOperation operation)
    {
        VisitLocalFunctionUse(operation.TargetMethod, operation);
        base.VisitInvocation(operation);
    }

    /// <summary>delegate の作成位置での local function の捕捉した this の検査</summary>
    /// <param name="operation">delegate が参照する関数</param>
    public override void VisitMethodReference(IMethodReferenceOperation operation)
    {
        VisitLocalFunctionUse(operation.Method, operation);
        base.VisitMethodReference(operation);
    }

    /// <summary>local function の本体を実際の使用位置で評価する走査</summary>
    /// <param name="method">使用する関数</param>
    /// <param name="site">呼出しか delegate の作成位置</param>
    private void VisitLocalFunctionUse(IMethodSymbol method, IOperation site)
    {
        if (method.MethodKind != MethodKind.LocalFunction || !HasInitialValueBefore(site))
            return;

        var declaration = method
            .DeclaringSyntaxReferences.FirstOrDefault()
            ?.GetSyntax(cancellationToken);
        if (
            declaration is null
            || body.SemanticModel?.GetOperation(declaration, cancellationToken)
                is not ILocalFunctionOperation local
        )
        {
            _safe = false;
            return;
        }

        _activeLocalFunctions ??= new HashSet<IMethodSymbol>(SymbolEqualityComparer.Default);
        if (!_activeLocalFunctions.Add(method.OriginalDefinition))
            return;

        var previous = _captureSite;
        _captureSite ??= site;
        try
        {
            base.VisitLocalFunction(local);
        }
        finally
        {
            _captureSite = previous;
            _activeLocalFunctions.Remove(method.OriginalDefinition);
        }
    }

    /// <summary>代入先を除く対象 storage の参照の検査</summary>
    /// <param name="operation">参照の operation</param>
    /// <param name="referenced">参照された member</param>
    private void CheckRead(IMemberReferenceOperation operation, ISymbol referenced)
    {
        if (
            operation.Instance
                is IInstanceReferenceOperation
                {
                    ReferenceKind: InstanceReferenceKind.ContainingTypeInstance
                }
            && SymbolEqualityComparer.Default.Equals(referenced.OriginalDefinition, member)
            && !(
                operation.Parent is ISimpleAssignmentOperation assignment
                && ReferenceEquals(assignment.Target, operation)
            )
        )
        {
            CheckBefore(operation);
        }
    }

    /// <summary>使用を含む文の開始時点に残る初期値の検査</summary>
    /// <param name="operation">代入前に使用される可能性がある operation</param>
    private void CheckBefore(IOperation operation)
    {
        if (HasInitialValueBefore(operation))
            _safe = false;
    }

    /// <summary>使用を含む文の開始時点の初期値の到達の判定</summary>
    /// <param name="operation">代入前に使用される可能性がある operation</param>
    /// <returns>自身の storage の初期値が使用位置へ到達する場合に true</returns>
    private bool HasInitialValueBefore(IOperation operation)
    {
        var statement = _captureSite ?? operation;
        while (
            statement.Parent is not null
            && statement
                is not (
                    IExpressionStatementOperation
                    or IReturnOperation
                    or IVariableDeclarationGroupOperation
                )
        )
            statement = statement.Parent;

        return InitialValueReaches(
            member,
            body,
            statement.Syntax.SpanStart,
            !initializedByDelegation
        );
    }

    /// <summary>利用側のコードを呼ばず this を公開しない受信側の判定</summary>
    /// <param name="reference">this の参照</param>
    /// <returns>field か自動 property の直接参照か object の構築なら true</returns>
    private static bool IsStorageReceiver(IInstanceReferenceOperation reference) =>
        reference.Parent switch
        {
            IFieldReferenceOperation => true,
            IPropertyReferenceOperation property => IsAutoProperty(property.Property)
                && IsDirectPropertyAccess(property),
            IInvocationOperation { TargetMethod.MethodKind: MethodKind.Constructor } invocation =>
                invocation.TargetMethod.ContainingType.SpecialType == SpecialType.System_Object,
            _ => false,
        };

    /// <summary>実際に選ばれる accessor か backing field への直接参照の判定</summary>
    /// <param name="property">自動 property の読取りか書込み</param>
    /// <returns>override を経由しない accessor か get-only property の構築時の書込みなら true</returns>
    private static bool IsDirectPropertyAccess(IPropertyReferenceOperation property)
    {
        if (
            property.Parent is ISimpleAssignmentOperation assignment
            && ReferenceEquals(assignment.Target, property)
        )
            return property.Property.SetMethod is not { } setter || IsFixedAccessor(setter);

        return property.Property.GetMethod is { } getter && IsFixedAccessor(getter);
    }

    /// <summary>実行時の派生型で置き換わらない accessor の判定</summary>
    /// <param name="method">選ばれる getter か setter</param>
    /// <returns>sealed な型か method または仮想でない method なら true</returns>
    private static bool IsFixedAccessor(IMethodSymbol method) =>
        method.IsSealed
        || method.ContainingType.IsSealed
        || (!method.IsVirtual && !method.IsAbstract && !method.IsOverride);

    /// <summary>利用側の accessor 本体を持たない property の判定</summary>
    /// <param name="property">判定する property</param>
    /// <returns>source の全 accessor が本体を持たない場合に true</returns>
    private static bool IsAutoProperty(IPropertySymbol property) =>
        property.DeclaringSyntaxReferences.Any(reference =>
            reference.GetSyntax()
                is PropertyDeclarationSyntax { ExpressionBody: null, AccessorList: { } accessors }
            && accessors.Accessors.All(accessor =>
                accessor.Body is null && accessor.ExpressionBody is null
            )
        );
}
