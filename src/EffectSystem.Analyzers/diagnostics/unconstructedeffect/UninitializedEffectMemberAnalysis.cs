using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Microsoft.CodeAnalysis.Diagnostics;
using Microsoft.CodeAnalysis.Operations;
using static EffectSystem.Analyzers.Facts.EffectTypeFacts;

namespace EffectSystem.Analyzers.Diagnostics.UnconstructedEffect;

/// <summary>未初期化 Effect メンバの解析器</summary>
/// <param name="rule">未構築 Effect 診断の記述子</param>
/// <param name="initialization">constructor による初期化の compilation 内の判定</param>
internal sealed class UninitializedEffectMemberAnalysis(
    DiagnosticDescriptor rule,
    ConstructorInitialization initialization
)
{
    /// <summary>generic field から具体化された未構築 Effect 参照の検査</summary>
    /// <param name="context">field reference operation の解析文脈</param>
    internal void AnalyzeFieldReference(OperationAnalysisContext context)
    {
        var reference = (IFieldReferenceOperation)context.Operation;
        if (
            IsEffectType(reference.Type)
            && IsUninitializedGenericFieldStorage(reference.Field, initialization)
        )
        {
            context.ReportDiagnostic(Diagnostic.Create(rule, reference.Syntax.GetLocation()));
        }
    }

    /// <summary>initializer を持たない Effect member 宣言の検査</summary>
    /// <param name="context">member symbol の解析文脈</param>
    internal void AnalyzeUninitializedEffectMember(SymbolAnalysisContext context)
    {
        if (context.Symbol is IFieldSymbol field)
        {
            AnalyzeField(context, field);
            return;
        }

        if (
            context.Symbol is not IPropertySymbol property
            || property.IsAbstract
            || property.IsExtern
            || !IsEffectType(property.Type)
        )
        {
            return;
        }

        foreach (var syntaxReference in property.DeclaringSyntaxReferences)
        {
            if (
                syntaxReference.GetSyntax(context.CancellationToken)
                    is not PropertyDeclarationSyntax declaration
                || declaration.Initializer is not null
                || declaration.ExpressionBody is not null
                || declaration.AccessorList is null
                || declaration.AccessorList.Accessors.Any(accessor =>
                    accessor.Body is not null || accessor.ExpressionBody is not null
                )
                || initialization.IsInitialized(property)
            )
            {
                continue;
            }

            context.ReportDiagnostic(Diagnostic.Create(rule, declaration.Identifier.GetLocation()));
        }
    }

    /// <summary>field が未初期化の型 parameter storage から具体化されたかの判定</summary>
    /// <param name="field">検査する field symbol</param>
    /// <param name="initialization">constructor による初期化の判定</param>
    /// <returns>初期化子も constructor による初期化の証明もない場合に true</returns>
    internal static bool IsUninitializedGenericFieldStorage(
        IFieldSymbol field,
        ConstructorInitialization initialization
    )
    {
        if (field.OriginalDefinition is not { Type: ITypeParameterSymbol } definition)
            return false;

        return definition.DeclaringSyntaxReferences.Any(syntaxReference =>
                syntaxReference.GetSyntax() is VariableDeclaratorSyntax { Initializer: null }
            ) && !initialization.IsInitialized(definition);
    }

    /// <summary>initializer を持たない Effect field 宣言の診断</summary>
    /// <param name="context">field symbol の解析文脈</param>
    /// <param name="field">検査する field symbol</param>
    private void AnalyzeField(SymbolAnalysisContext context, IFieldSymbol field)
    {
        if (field.IsImplicitlyDeclared || !IsEffectType(field.Type))
            return;

        foreach (var syntaxReference in field.DeclaringSyntaxReferences)
        {
            if (
                syntaxReference.GetSyntax(context.CancellationToken)
                    is VariableDeclaratorSyntax { Initializer: null } declarator
                && !initialization.IsInitialized(field)
            )
            {
                context.ReportDiagnostic(
                    Diagnostic.Create(rule, declarator.Identifier.GetLocation())
                );
            }
        }
    }
}
