using System.Collections.Immutable;
using System.Linq;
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

    /// <summary>Deadline の Remaining か Budget を通った遅延を含む真偽</summary>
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

    /// <summary>戻り値へ結果が流れる delegate 呼出しの箇所の集合</summary>
    /// <value>呼出し側が渡した delegate の結果で置き換える呼出しの箇所</value>
    internal SiteSet Invoked { get; init; } = SiteSet.Empty;

    /// <summary>delegate 引数の呼出しの箇所ごとに呼出しへ渡した実引数の由来</summary>
    /// <value>箇所ごとの呼出す delegate 引数と位置順の実引数の由来を持つ表</value>
    internal CallSet Calls { get; init; } = CallSet.Empty;

    /// <summary>実引数の値をそのまま運ぶ型引数か待機結果の引数の集合</summary>
    /// <value>実引数に束縛されるまで同一性を証明できない引数</value>
    internal ParameterSet Carried { get; init; } = ParameterSet.Empty;

    /// <summary>実引数が欠如していれば欠如を運ぶ nullable な Deadline 引数の集合</summary>
    /// <value>実引数に束縛されるまで欠如の有無が決まらない引数</value>
    internal ParameterSet Optional { get; init; } = ParameterSet.Empty;

    /// <summary>値が受け取った Deadline そのものと言える真偽</summary>
    /// <value>いずれかの引数の呼出し時の値だけから成り未解決の delegate 引数と型引数の値を含まない場合に true</value>
    internal bool PreservesIdentity =>
        Exact.Count > 0 && !Inexact && Invoked.Count == 0 && Carried.Count == 0;

    /// <summary>欠如し得る値の判定</summary>
    /// <value>欠如を含むか欠如し得る引数に依存すれば true</value>
    internal bool MayBeAbsent => Absent || Optional.Count > 0;

    /// <summary>実引数で置き換える必要のある引数の集合</summary>
    /// <value>直接の依存と呼び出した delegate 引数と呼出しへ渡した実引数の依存を合わせた集合</value>
    internal ParameterSet ReferencedParameters => Depends.Union(Calls.ReferencedParameters);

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
            Exact = shape is ParameterShape.Deadline or ParameterShape.NullableDeadline
                ? own
                : ParameterSet.Empty,
            Carried = shape == ParameterShape.Carrier ? own : ParameterSet.Empty,
            Optional = shape == ParameterShape.NullableDeadline ? own : ParameterSet.Empty,
        };
    }

    /// <summary>delegate 引数を呼び出した結果の由来</summary>
    /// <param name="site">呼出しの箇所</param>
    /// <param name="callees">呼出す delegate 値が依存する引数</param>
    /// <param name="arguments">呼出しの位置順の実引数の由来</param>
    /// <param name="origin">実引数の式と式を含む本体を呼び出した文脈で特定できなければ <c>null</c> となる由来</param>
    /// <returns>引数に依存し呼出しの実引数の由来を持ち呼出し先の結果が流れる値</returns>
    internal static FlowValue OfInvokedCall(
        CallSite site,
        ParameterSet callees,
        ImmutableArray<FlowValue> arguments,
        CallOrigin? origin
    ) =>
        OfRecord(
            site,
            arguments,
            new CallRecord(callees, ArgumentsOnly(arguments), origin, false)
        ) with
        {
            Depends = callees,
            Invoked = SiteSet.Empty.Add(site),
        };

    /// <summary>呼出し先を特定できない呼出しの結果の由来</summary>
    /// <param name="site">呼出しの箇所</param>
    /// <param name="arguments">呼出しの位置順の実引数の由来</param>
    /// <returns>どの引数にも依存せず渡した実引数を結果へ運び得るものとして呼出しを記録した値</returns>
    internal static FlowValue OfOpaqueCall(CallSite site, ImmutableArray<FlowValue> arguments) =>
        OfRecord(
            site,
            arguments,
            new CallRecord(ParameterSet.Empty, ArgumentsOnly(arguments), null, true)
        ) with
        {
            Invoked = SiteSet.Empty.Add(site),
        };

    /// <summary>呼出しの記録を一つ持つ値の作成</summary>
    /// <param name="site">呼出しの箇所</param>
    /// <param name="arguments">呼出しの位置順の実引数の由来</param>
    /// <param name="record">箇所の呼出しの記録</param>
    /// <returns>実引数が持つ呼出しの記録と箇所の記録だけを持ち結果を表す箇所への参照を持たない値</returns>
    private static FlowValue OfRecord(
        CallSite site,
        ImmutableArray<FlowValue> arguments,
        CallRecord record
    ) =>
        new()
        {
            Calls = arguments
                .Aggregate(CallSet.Empty, (calls, argument) => calls.Union(argument.Calls))
                .Add(site, record),
        };

    /// <summary>実引数の由来から呼出しの記録を除いた配列</summary>
    /// <param name="arguments">呼出しの位置順の実引数の由来</param>
    /// <returns>各位置の呼出しの記録だけを空にした実引数の由来</returns>
    private static ImmutableArray<FlowValue> ArgumentsOnly(ImmutableArray<FlowValue> arguments) =>
        [.. arguments.Select(argument => argument.WithoutCalls())];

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
            Calls = Calls.Union(other.Calls),
            Carried = Carried.Union(other.Carried),
            Optional = Optional.Union(other.Optional),
        };
    }

    /// <summary>この Deadline の値から計算した遅延か時刻の値</summary>
    /// <returns>Deadline 由来で同一性を持たない値</returns>
    internal FlowValue AsDerived() =>
        new()
        {
            Derived = true,
            Created = Created,
            Foreign = Foreign,
            Depends = Depends,
            Invoked = Invoked,
            Calls = Calls,
        };

    /// <summary>この値を材料に新しく作った Deadline の値</summary>
    /// <returns>呼出しの範囲で作られ材料の出所を引き継ぐ Deadline</returns>
    internal FlowValue AsCreation() =>
        new()
        {
            Created = true,
            Foreign = Foreign,
            Inexact = true,
            Depends = Depends,
            Invoked = Invoked,
            Calls = Calls,
        };

    /// <summary>この Deadline の値を書き換えて複製した値</summary>
    /// <returns>元の出所を引き継ぎ同一性を失った Deadline</returns>
    internal FlowValue AsCopy() =>
        new()
        {
            Created = Created,
            Foreign = Foreign,
            Inexact = true,
            Depends = Depends,
            Invoked = Invoked,
            Calls = Calls,
        };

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
            Calls = Calls,
        };

    /// <summary>呼出しの記録を除いた値</summary>
    /// <returns>呼出しの実引数の由来の表だけを空にした値</returns>
    internal FlowValue WithoutCalls() =>
        Calls.Count == 0 ? this : this with { Calls = CallSet.Empty };

    /// <summary>追跡できない delegate 引数の呼出しを実引数の由来を結果へ運ぶものとして扱った値</summary>
    /// <returns>呼出しの記録が無ければ同じ値となる結果に届く全ての呼出しの実引数の由来を合流した値</returns>
    internal FlowValue Closed() =>
        Calls.Count == 0
            ? this
            : Join(
                Calls
                    .ArgumentsReachableFrom(Invoked)
                    .Aggregate(None, (value, argument) => value.Join(argument))
                    .AsResult()
            );

    /// <summary>欠如を除いた値</summary>
    /// <returns>欠如の可能性を取り除き他の由来を保つ値</returns>
    internal FlowValue WithoutAbsent() =>
        MayBeAbsent ? this with { Absent = false, Optional = ParameterSet.Empty } : this;

    /// <summary>引数への依存だけを残した値</summary>
    /// <returns>呼出し先の要約に保存する引数と delegate 引数の依存と呼出しの実引数の依存だけを持つ値</returns>
    internal FlowValue DependenciesOnly() =>
        Depends.Count == 0 && Invoked.Count == 0 && Calls.Count == 0
            ? None
            : new FlowValue
            {
                Depends = Depends,
                Invoked = Invoked,
                Calls = Calls.DependenciesOnly(),
            };

    /// <summary>呼出し先の引数への依存から呼出し先自身の引数を除いた値</summary>
    /// <param name="own">呼出し先自身の引数</param>
    /// <returns>呼出し先の外側の引数への依存だけを残し呼出しの記録を持たない値</returns>
    internal FlowValue WithoutOwn(ParameterSet own) =>
        this with
        {
            Depends = Depends.Except(own),
            Exact = Exact.Except(own),
            Invoked = SiteSet.Empty,
            Calls = CallSet.Empty,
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
            Calls = argument.Calls,
            Carried = carries ? argument.Carried : ParameterSet.Empty,
            Optional = carries ? argument.Optional : ParameterSet.Empty,
        };
    }
}
