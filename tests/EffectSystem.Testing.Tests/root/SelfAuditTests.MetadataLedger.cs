using EffectSystem.Testing.Callees;

namespace EffectSystem.Testing.Tests;

/// <summary>EffectSystem の実行基盤に限定した外部呼び出し台帳</summary>
public sealed partial class SelfAuditTests
{
    /// <summary>出荷 IL の閉世界監査へ渡す許可対象</summary>
    private static readonly MetadataCalleeLedger LibraryMetadataLedger =
        MetadataCalleeLedger.CompilerScaffolding.Add(
            uniformTypes:
            [
                // record equality と hash code の決定的な lowering 足場
                "System.Collections.Generic.EqualityComparer`1",
                // generic foreach の列挙 lowering 契約
                "System.Collections.Generic.IEnumerable`1",
                // generic foreach の反復 lowering 契約
                "System.Collections.Generic.IEnumerator`1",
                // Traverse と TraverseConcurrent が結果を順序どおり集約し、TraverseConcurrent が開始と終了の記録を持つ in-memory list
                "System.Collections.Generic.List`1",
                // TraverseConcurrent が構築時に拒む、範囲外の同時実行数を表す決定的な例外
                "System.ArgumentOutOfRangeException",
                // 不正な制御分岐を表す決定的な例外
                "System.InvalidOperationException",
                // record の文字列表現を構築する決定的な lowering 足場
                "System.Text.StringBuilder",
                // 期限の時刻の差を tick へ桁あふれせず正確に換算する決定的な整数
                "System.Int128",
                // 値オブジェクトの生成 converter が、検証に落ちた値の読み取りを拒む決定的な例外
                "System.Text.Json.JsonException",
                // 値オブジェクトの生成 converter が、基底値を渡された reader と writer の上だけで読み書きする入口
                "System.Text.Json.JsonSerializer",
                // 値オブジェクトの生成 converter の基底型
                "System.Text.Json.Serialization.JsonConverter`1",
            ],
            mixedTypes:
            [
                // 例外の構築面だけを許可する型
                "System.Exception",
                // 採番を持つため値 member だけを許可する型
                "System.Guid",
                // 取り消しの伝播面だけを許可する型
                "System.Threading.CancellationToken",
                // 実行の前に通知された取り消しを、送出せずに取り消しの終了で運ぶ例外の構築面だけを許可する型
                "System.OperationCanceledException",
                // 取り消しの発火面を持つため signaling member だけを許可する型
                "System.Threading.CancellationTokenSource",
                "System.DateTimeOffset",
                "System.TimeSpan",
                "System.TimeProvider",
                "System.IAsyncDisposable",
                "System.Runtime.CompilerServices.ConfiguredAsyncDisposable",
                "System.Threading.Tasks.TaskAsyncEnumerableExtensions",
                "System.Threading.ITimer",
                "System.Threading.Monitor",
                "System.Threading.Timeout",
                "System.Threading.TimerCallback",
                "System.AggregateException",
                "System.Threading.Tasks.Task",
                "System.Threading.Tasks.TaskCompletionSource",
                "System.Runtime.CompilerServices.ConfiguredTaskAwaitable",
                "System.Runtime.CompilerServices.ConfiguredTaskAwaitable+ConfiguredTaskAwaiter",
                // 親の取り消しの中継 callback を static method group から構築する面だけを許可する型
                "System.Action`1",
                // 親の取り消しの中継登録の非取消な解放面だけを許可する型
                "System.Threading.CancellationTokenRegistration",
            ],
            mixedTypeMembers:
            [
                // 専用の欠陥型が message を渡して基底例外を構築する決定的な呼び出し
                "System.Exception::.ctor",
                // 通知された token を持つ取り消し例外の、送出しない決定的な構築
                "System.OperationCanceledException::.ctor",
                // 空識別子を表す決定的な値
                "System.Guid::Empty",
                // 識別子の決定的な値同一性比較
                "System.Guid::op_Equality",
                "System.TimeSpan::Zero",
                "System.TimeSpan::FromMilliseconds",
                // 残り時間と時間枠を tick で受け渡す決定的な変換
                "System.TimeSpan::FromTicks",
                "System.TimeSpan::get_Ticks",
                "System.TimeSpan::op_LessThan",
                "System.TimeSpan::op_LessThanOrEqual",
                "System.TimeSpan::op_GreaterThan",
                "System.TimeSpan::op_UnaryNegation",
                "System.TimeSpan::ToString",
                // 期限の起点と経過時間を壁時計の補正から切り離して計る単調な時刻と、その tick への換算に使う一秒あたりの時刻の数
                "System.TimeProvider::GetTimestamp",
                "System.TimeProvider::get_TimestampFrequency",
                "System.TimeProvider::CreateTimer",
                "System.IAsyncDisposable::DisposeAsync",
                "System.Runtime.CompilerServices.ConfiguredAsyncDisposable::DisposeAsync",
                "System.Threading.Tasks.TaskAsyncEnumerableExtensions::ConfigureAwait",
                "System.Threading.ITimer::Change",
                "System.Threading.Monitor::Enter",
                "System.Threading.Monitor::Exit",
                "System.Threading.Timeout::InfiniteTimeSpan",
                "System.Threading.TimerCallback::.ctor",
                "System.AggregateException::.ctor",
                "System.Threading.Tasks.Task::get_CompletedTask",
                "System.Threading.Tasks.Task::ConfigureAwait",
                "System.Threading.Tasks.TaskCompletionSource::.ctor",
                "System.Threading.Tasks.TaskCompletionSource::get_Task",
                "System.Threading.Tasks.TaskCompletionSource::TrySetResult",
                "System.Runtime.CompilerServices.ConfiguredTaskAwaitable::GetAwaiter",
                "System.Runtime.CompilerServices.ConfiguredTaskAwaitable+ConfiguredTaskAwaiter::get_IsCompleted",
                "System.Runtime.CompilerServices.ConfiguredTaskAwaitable+ConfiguredTaskAwaiter::GetResult",
                "System.Threading.CancellationToken::get_IsCancellationRequested",
                "System.Threading.CancellationTokenSource::.ctor",
                "System.Threading.CancellationTokenSource::CancelAsync",
                "System.Threading.CancellationTokenSource::Dispose",
                "System.Threading.CancellationTokenSource::get_Token",
                // 親の token の取り消しを所有する通知元へ中継する登録
                "System.Threading.CancellationToken::UnsafeRegister",
                // 中継 callback の static method group を delegate へ変換するコンパイラ発行の構築
                "System.Action`1::.ctor",
                // 解放の開始時に中継登録を実行中の callback の完了まで待って外す呼び出し
                "System.Threading.CancellationTokenRegistration::DisposeAsync",
            ]
        );
}
