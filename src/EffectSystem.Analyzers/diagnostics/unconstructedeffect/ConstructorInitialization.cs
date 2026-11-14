using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Threading;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Microsoft.CodeAnalysis.Operations;

namespace EffectSystem.Analyzers.Diagnostics.UnconstructedEffect;

/// <summary>constructor の全ての正常終了経路で初期化される instance storage の判定</summary>
/// <param name="compilation">宣言と constructor を所有する compilation</param>
/// <param name="cancellationToken">解析の中断通知</param>
internal sealed class ConstructorInitialization(
    Compilation compilation,
    CancellationToken cancellationToken
)
{
    /// <summary>同じ compilation 内で共有する member ごとの初期化の判定</summary>
    private readonly ConcurrentDictionary<ISymbol, bool> _initialized = new(
        SymbolEqualityComparer.Default
    );

    /// <summary>constructor の operation を解決する tree ごとの semantic model</summary>
    private readonly ConcurrentDictionary<SyntaxTree, SemanticModel> _models = new();

    /// <summary>使用や公開より前に全 constructor が初期化する storage の判定</summary>
    /// <param name="member">初期化子を持たない field か自動 property</param>
    /// <returns>全 constructor で初期化を証明できた instance storage なら true</returns>
    internal bool IsInitialized(ISymbol member)
    {
        member = member.OriginalDefinition;
        if (_initialized.TryGetValue(member, out var initialized))
            return initialized;

        initialized = Analyze(member);
        _initialized.TryAdd(member, initialized);
        return initialized;
    }

    /// <summary>型の全 constructor による member の初期化の証明</summary>
    /// <param name="member">定義上の storage の symbol</param>
    /// <returns>既定構築で初期化を迂回できず全 constructor が初期化する場合に true</returns>
    private bool Analyze(ISymbol member)
    {
        if (member.IsStatic || member.ContainingType.IsValueType)
            return false;

        var constructors = member.ContainingType.InstanceConstructors;
        if (constructors.IsEmpty)
            return false;

        var visited = new HashSet<IMethodSymbol>(SymbolEqualityComparer.Default);
        for (var index = 0; index < constructors.Length; index++)
        {
            if (!AnalyzeConstructor(member, constructors[index], visited))
                return false;
        }

        return true;
    }

    /// <summary>constructor の委譲先を含む使用前の member 初期化の証明</summary>
    /// <param name="member">初期化を調べる storage</param>
    /// <param name="constructor">調べる constructor</param>
    /// <param name="visited">現在の委譲経路にある constructor</param>
    /// <returns>初期化前の使用や公開がなく正常終了前に初期化する場合に true</returns>
    private bool AnalyzeConstructor(
        ISymbol member,
        IMethodSymbol constructor,
        HashSet<IMethodSymbol> visited
    )
    {
        cancellationToken.ThrowIfCancellationRequested();
        if (!visited.Add(constructor))
            return false;

        try
        {
            if (IsSynthesizedRecordCopy(constructor))
                return true;

            var body = BodyOf(constructor);
            if (body is null)
                return false;

            var delegated =
                body.Initializer
                    is IExpressionStatementOperation { Operation: IInvocationOperation invocation }
                && SymbolEqualityComparer.Default.Equals(
                    invocation.TargetMethod.ContainingType,
                    member.ContainingType
                )
                    ? invocation.TargetMethod
                    : null;
            var initialized =
                delegated is not null && AnalyzeConstructor(member, delegated, visited);
            return new ConstructorMemberFlow(
                member,
                body,
                initialized,
                cancellationToken
            ).IsInitialized();
        }
        finally
        {
            visited.Remove(constructor);
        }
    }

    /// <summary>全 instance field を複写する compiler 生成の record constructor の判定</summary>
    /// <param name="constructor">判定する constructor</param>
    /// <returns>source の本体を持たない record の copy constructor なら true</returns>
    private static bool IsSynthesizedRecordCopy(IMethodSymbol constructor) =>
        constructor.IsImplicitlyDeclared
        && constructor.ContainingType.IsRecord
        && constructor.Parameters.Length == 1
        && SymbolEqualityComparer.Default.Equals(
            constructor.Parameters[0].Type,
            constructor.ContainingType
        );

    /// <summary>明示された constructor の本体 operation の取得</summary>
    /// <param name="constructor">本体を取得する constructor</param>
    /// <returns>source の本体を取得できなければ null となる constructor operation</returns>
    private IConstructorBodyOperation? BodyOf(IMethodSymbol constructor)
    {
        foreach (var reference in constructor.DeclaringSyntaxReferences)
        {
            if (
                reference.GetSyntax(cancellationToken)
                is not ConstructorDeclarationSyntax declaration
            )
                continue;

            if (!_models.TryGetValue(declaration.SyntaxTree, out var model))
            {
                model = compilation.GetSemanticModel(declaration.SyntaxTree);
                _models.TryAdd(declaration.SyntaxTree, model);
            }

            return model.GetOperation(declaration, cancellationToken) as IConstructorBodyOperation;
        }

        return null;
    }
}
