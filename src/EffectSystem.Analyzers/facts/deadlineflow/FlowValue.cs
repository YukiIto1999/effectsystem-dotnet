using Microsoft.CodeAnalysis;

namespace EffectSystem.Analyzers.Facts.DeadlineFlow;

/// <summary>式の値の由来を表す不変の記録</summary>
internal sealed record FlowValue
{
    /// <summary>何にも由来しない値</summary>
    /// <value>定数など Deadline にも引数にも依存せず欠如も表さない値</value>
    internal static FlowValue None { get; } = new();

    /// <summary>出所を特定できない Deadline の値</summary>
    /// <value>field・property・未解決の呼出しなどから得た Deadline</value>
    internal static FlowValue Opaque { get; } = new() { Foreign = true, Inexact = true };

    /// <summary>既定値として作られた Deadline の値</summary>
    /// <value>呼出し元に依存しない別の Deadline</value>
    internal static FlowValue DefaultDeadline { get; } = new() { Created = true, Inexact = true };

    /// <summary>nullable な Deadline の欠如</summary>
    /// <value>値を持たない欠如だけを表す値で既定値の代替とは区別する</value>
    internal static FlowValue AbsentValue { get; } = new() { Absent = true };

    /// <summary>出所の分からない状態から読んだ Deadline 由来の遅延</summary>
    /// <value>field か property に保存された Deadline 由来の値</value>
    internal static FlowValue DerivedForeign { get; } = new() { Derived = true, Foreign = true };

    /// <summary>Deadline の Remaining か At を通った遅延か時刻を含む真偽</summary>
    /// <value>Deadline 由来の遅延を含めば true</value>
    internal bool Derived { get; init; }

    /// <summary>導出元に呼出しの範囲で作られた Deadline を含む真偽</summary>
    /// <value>入口が自分で作った Deadline を含めば true</value>
    internal bool Created { get; init; }

    /// <summary>導出元に受け取った値・状態・出所不明の Deadline を含む真偽</summary>
    /// <value>入口が自分で作ったと言えない Deadline を含めば true</value>
    internal bool Foreign { get; init; }

    /// <summary>Deadline の値が呼出し時の値そのままとは限らない真偽</summary>
    /// <value>作り直した Deadline や既定値や出所不明の Deadline を含めば true</value>
    internal bool Inexact { get; init; }

    /// <summary>nullable な Deadline の欠如を含む真偽</summary>
    /// <value>null や既定値の代替を含めば true</value>
    internal bool Absent { get; init; }

    /// <summary>値が依存する呼出し先の引数の集合</summary>
    /// <value>実引数の値で置き換える引数</value>
    internal ParameterSet Depends { get; init; } = ParameterSet.Empty;

    /// <summary>呼出し時の値そのままである Deadline 引数の集合</summary>
    /// <value>同一性を保つ Deadline 型の引数</value>
    internal ParameterSet Exact { get; init; } = ParameterSet.Empty;

    /// <summary>戻り値へ結果が流れる delegate 引数の集合</summary>
    /// <value>呼出し側が渡した delegate の結果で置き換える引数</value>
    internal ParameterSet Invoked { get; init; } = ParameterSet.Empty;

    /// <summary>実引数の値をそのまま運ぶ型引数か待機結果の引数の集合</summary>
    /// <value>実引数に束縛されるまで同一性を証明できない引数</value>
    internal ParameterSet Carried { get; init; } = ParameterSet.Empty;

    /// <summary>実引数が欠如していれば欠如を運ぶ nullable な Deadline 引数の集合</summary>
    /// <value>実引数に束縛されるまで欠如の有無が決まらない引数</value>
    internal ParameterSet Optional { get; init; } = ParameterSet.Empty;

    /// <summary>値が受け取った Deadline そのものと言える真偽</summary>
    /// <value>いずれかの引数の呼出し時の値だけから成り未解決の delegate 引数と型引数の値を含まない場合に true</value>
    internal bool PreservesIdentity => Exact.Count > 0 && !Inexact && Invoked.Count == 0 && Carried.Count == 0;

    /// <summary>欠如し得る値の判定</summary>
    /// <value>欠如を含むか欠如し得る引数に依存すれば true</value>
    internal bool MayBeAbsent => Absent || Optional.Count > 0;

    /// <summary>引数の値の由来</summary>
    /// <param name="parameter">値が参照する引数</param>
    /// <param name="shape">引数の型が Deadline の値を運ぶ形</param>
    /// <returns>引数に依存し Deadline を運ぶ型なら呼出し時の値そのままである値</returns>
    internal static FlowValue OfParameter(IParameterSymbol parameter, ParameterShape shape)
    {
        var own = ParameterSet.Empty.Add(parameter);
        return new FlowValue
        {
            Depends = own,
            Exact = shape is ParameterShape.Deadline or ParameterShape.NullableDeadline ? own : ParameterSet.Empty,
            Carried = shape == ParameterShape.Carrier ? own : ParameterSet.Empty,
            Optional = shape == ParameterShape.NullableDeadline ? own : ParameterSet.Empty,
        };
    }

    /// <summary>delegate 引数を呼び出した結果の由来</summary>
    /// <param name="parameter">呼び出す delegate 引数</param>
    /// <returns>引数に依存し呼出し先の結果が流れる値</returns>
    internal static FlowValue OfInvokedParameter(IParameterSymbol parameter) =>
        new()
        {
            Depends = ParameterSet.Empty.Add(parameter),
            Invoked = ParameterSet.Empty.Add(parameter),
        };

    /// <summary>二つの値の由来の合流</summary>
    /// <param name="other">合流する値</param>
    /// <returns>どちらかの由来を持つ値</returns>
    internal FlowValue Join(FlowValue other)
    {
        if (ReferenceEquals(this, other) || ReferenceEquals(other, None))
            return this;

        if (ReferenceEquals(this, None))
            return other;

        return new FlowValue
        {
            Derived = Derived || other.Derived,
            Created = Created || other.Created,
            Foreign = Foreign || other.Foreign,
            Inexact = Inexact || other.Inexact,
            Absent = Absent || other.Absent,
            Depends = Depends.Union(other.Depends),
            Exact = Exact.Union(other.Exact),
            Invoked = Invoked.Union(other.Invoked),
            Carried = Carried.Union(other.Carried),
            Optional = Optional.Union(other.Optional),
        };
    }

    /// <summary>この Deadline の値から計算した遅延か時刻の値</summary>
    /// <returns>Deadline 由来で同一性を持たない値</returns>
    internal FlowValue AsDerived() =>
        new() { Derived = true, Created = Created, Foreign = Foreign, Depends = Depends, Invoked = Invoked };

    /// <summary>この値を材料に新しく作った Deadline の値</summary>
    /// <returns>呼出しの範囲で作られ材料の出所を引き継ぐ Deadline</returns>
    internal FlowValue AsCreation() =>
        new() { Created = true, Foreign = Foreign, Inexact = true, Depends = Depends, Invoked = Invoked };

    /// <summary>この Deadline の値を書き換えて複製した値</summary>
    /// <returns>元の出所を引き継ぎ同一性を失った Deadline</returns>
    internal FlowValue AsCopy() =>
        new() { Created = Created, Foreign = Foreign, Inexact = true, Depends = Depends, Invoked = Invoked };

    /// <summary>この値を引数として呼ばれた関数が返す結果の値</summary>
    /// <returns>引数の由来を引き継ぎ Deadline 引数の同一性だけを失った値</returns>
    internal FlowValue AsResult() =>
        new()
        {
            Derived = Derived,
            Created = Created,
            Foreign = Foreign,
            Inexact = Inexact || Exact.Count > 0 || Carried.Count > 0,
            Depends = Depends,
            Invoked = Invoked,
        };

    /// <summary>欠如を除いた値</summary>
    /// <returns>欠如の可能性を取り除き他の由来を保つ値</returns>
    internal FlowValue WithoutAbsent() =>
        MayBeAbsent ? this with { Absent = false, Optional = ParameterSet.Empty } : this;

    /// <summary>引数への依存だけを残した値</summary>
    /// <returns>呼出し先の要約に保存する引数と delegate 引数の依存だけを持つ値</returns>
    internal FlowValue DependenciesOnly() =>
        Depends.Count == 0 && Invoked.Count == 0
            ? None
            : new FlowValue { Depends = Depends, Invoked = Invoked };

    /// <summary>呼出し先の引数への依存から呼出し先自身の引数を除いた値</summary>
    /// <param name="own">呼出し先自身の引数</param>
    /// <returns>呼出し先の外側の引数への依存だけを残した値</returns>
    internal FlowValue WithoutOwn(ParameterSet own) =>
        this with
        {
            Depends = Depends.Except(own),
            Exact = Exact.Except(own),
            Invoked = Invoked.Except(own),
            Carried = Carried.Except(own),
            Optional = Optional.Except(own),
        };

    /// <summary>引数を実引数の値で置き換えるときの実引数の寄与</summary>
    /// <param name="parameter">置き換える呼出し先の引数</param>
    /// <param name="argument">実引数の値</param>
    /// <returns>実引数の由来を持ち引数が値の同一性を運ぶ場合だけ同一性と欠如も引き継ぐ値</returns>
    internal FlowValue Bind(IParameterSymbol parameter, FlowValue argument)
    {
        var carries = Exact.Contains(parameter) || Carried.Contains(parameter);
        return new FlowValue
        {
            Derived = argument.Derived,
            Created = argument.Created,
            Foreign = argument.Foreign,
            Inexact = carries && argument.Inexact,
            Absent = carries && argument.Absent,
            Depends = argument.Depends,
            Exact = carries ? argument.Exact : ParameterSet.Empty,
            Invoked = argument.Invoked,
            Carried = carries ? argument.Carried : ParameterSet.Empty,
            Optional = carries ? argument.Optional : ParameterSet.Empty,
        };
    }
}
