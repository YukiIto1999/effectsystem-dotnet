using Microsoft.CodeAnalysis;

namespace EffectSystem.Analyzers.Facts.DeadlineFlow;

/// <summary>単位の走査が見つけた Deadline 由来の timeout と Deadline の置換の受け取り</summary>
internal interface IDeadlineFindings
{
    /// <summary>Deadline から導いた遅延を timeout の生成へ渡す呼出しの通知</summary>
    /// <param name="unit">呼出しを含む最上位の単位</param>
    /// <param name="operation">timeout の生成か生成先の helper への遅延の受け渡しを行う呼出し</param>
    /// <param name="origin">導出元の Deadline を呼出しの範囲で作ったか呼出し元から受け取ったかを含む timeout へ渡る遅延の由来</param>
    void TimeoutSink(DeadlineUnit unit, IOperation operation, FlowValue origin);

    /// <summary>受け取った Deadline を下流へ別の Deadline に置き換える箇所の通知</summary>
    /// <param name="unit">箇所を含む最上位の単位</param>
    /// <param name="operation">Deadline の置換が生じる引数式か相対時間から再構築する helper の呼出し</param>
    void Replacement(DeadlineUnit unit, IOperation operation);
}
