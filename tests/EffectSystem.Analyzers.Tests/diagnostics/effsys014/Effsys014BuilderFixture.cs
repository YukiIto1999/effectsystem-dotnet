namespace EffectSystem.Analyzers.Tests.Diagnostics.Effsys014;

/// <summary>標準 framework ではない async method builder が Run を起動する fixture の共有 source</summary>
internal static class BuilderFixture
{
    /// <summary>型と method の属性で選ばれた builder の Start が Run に到達する fixture</summary>
    internal const string Source =
        TriggerFixture.Prelude
        + """


            [AsyncMethodBuilder(typeof(RunningBuilder))]
            internal struct RunningTask;

            internal struct RunningBuilder
            {
                public static RunningBuilder Create() => default;

                public RunningTask Task => default;

                public void Start<TStateMachine>(ref TStateMachine stateMachine)
                    where TStateMachine : IAsyncStateMachine
                {
                    Trigger.Fire();
                    stateMachine.MoveNext();
                }

                public void SetStateMachine(IAsyncStateMachine stateMachine)
                {
                }

                public void SetException(Exception exception)
                {
                }

                public void SetResult()
                {
                }

                public void AwaitOnCompleted<TAwaiter, TStateMachine>(ref TAwaiter awaiter, ref TStateMachine stateMachine)
                    where TAwaiter : INotifyCompletion
                    where TStateMachine : IAsyncStateMachine
                {
                }

                public void AwaitUnsafeOnCompleted<TAwaiter, TStateMachine>(ref TAwaiter awaiter, ref TStateMachine stateMachine)
                    where TAwaiter : ICriticalNotifyCompletion
                    where TStateMachine : IAsyncStateMachine
                {
                }
            }

            internal struct RunningTaskBuilder
            {
                public static RunningTaskBuilder Create() => default;

                public System.Threading.Tasks.Task Task => System.Threading.Tasks.Task.CompletedTask;

                public void Start<TStateMachine>(ref TStateMachine stateMachine)
                    where TStateMachine : IAsyncStateMachine
                {
                    Trigger.Fire();
                    stateMachine.MoveNext();
                }

                public void SetStateMachine(IAsyncStateMachine stateMachine)
                {
                }

                public void SetException(Exception exception)
                {
                }

                public void SetResult()
                {
                }

                public void AwaitOnCompleted<TAwaiter, TStateMachine>(ref TAwaiter awaiter, ref TStateMachine stateMachine)
                    where TAwaiter : INotifyCompletion
                    where TStateMachine : IAsyncStateMachine
                {
                }

                public void AwaitUnsafeOnCompleted<TAwaiter, TStateMachine>(ref TAwaiter awaiter, ref TStateMachine stateMachine)
                    where TAwaiter : ICriticalNotifyCompletion
                    where TStateMachine : IAsyncStateMachine
                {
                }
            }
            """;
}
