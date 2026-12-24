namespace EffectSystem.Analyzers.Tests;

internal static partial class DisciplineAnalyzerTestHarness
{
    internal const string EffectSystemSource = """
        [assembly: System.Runtime.CompilerServices.InternalsVisibleTo("Probe.Tests")]

        namespace EffectSystem.Domain;

        public interface IEffectRequirements;

        public sealed class NoRequirements : IEffectRequirements;

        public readonly partial record struct Deadline
        {
            private readonly long _startTimestamp;

            private Deadline(long startTimestamp, System.TimeSpan budget)
            {
                _startTimestamp = startTimestamp;
                Budget = budget;
            }

            public System.TimeSpan Budget { get; }
        }

        public interface IDeadlineDiagnostics
        {
            void RecordOverrun(Deadline deadline, System.TimeSpan overrun);
        }

        public abstract record EffectExit<TFailure, TValue>
        {
            public sealed record Succeeded(TValue Value) : EffectExit<TFailure, TValue>;
        }

        public readonly struct Effect<TRequirements, TFailure, TValue>
            where TRequirements : IEffectRequirements
        {
            public Effect(bool constructed) { }

            internal Effect(System.Func<
                TRequirements,
                Deadline,
                System.Threading.CancellationToken,
                System.Threading.Tasks.ValueTask<EffectExit<TFailure, TValue>>> run) { }

            internal System.Threading.Tasks.ValueTask<EffectExit<TFailure, TValue>> Run(
                TRequirements requirements,
                Deadline deadline,
                System.Threading.CancellationToken cancellationToken) => default;

            public Effect<TRequirements, TFailure, TResult> Map<TResult>(
                System.Func<TValue, TResult> selector) => new(true);

            public Effect<TRequirements, TFailure, TResult> Bind<TResult>(
                System.Func<TValue, Effect<TRequirements, TFailure, TResult>> bind) => new(true);

            public Effect<NoRequirements, TFailure, TValue> Provide(TRequirements requirements) => new(true);

            public Effect<TRequirements, TFailure, TResult> SelectMany<TIntermediate, TResult>(
                System.Func<TValue, Effect<TRequirements, TFailure, TIntermediate>> bind,
                System.Func<TValue, TIntermediate, TResult> project) => new(true);

        }

        public readonly struct EffectContext<TRequirements, TFailure>
            where TRequirements : IEffectRequirements
        {
            public Effect<TRequirements, TFailure, TValue> Succeed<TValue>(
                TValue value) => new(true);

            public Effect<TRequirements, TFailure, TValue> Fail<TValue>(
                TFailure failure) => new(true);

            public Effect<TRequirements, TFailure, TValue> Defect<TValue>(
                System.Exception defect) => new(true);

            public Effect<TRequirements, TFailure, TValue> Sync<TValue>(
                System.Func<TValue> compute) => new(true);

            public static Effect<TRequirements, TFailure, TValue> Sync<TValue>(
                System.Func<TValue> compute,
                bool staticOverload) => new(true);

            public Effect<TRequirements, TFailure, TValue> Try<TValue>(
                System.Func<TRequirements, Deadline, System.Threading.CancellationToken, System.Threading.Tasks.ValueTask<TValue>> body,
                System.Func<System.Exception, TFailure> onError) => new(true);

            public Effect<TRequirements, TFailure, TValue> AcquireRelease<TResource, TValue>(
                Effect<TRequirements, TFailure, TResource> acquire,
                System.Func<TResource, Deadline, System.Threading.Tasks.ValueTask> release,
                System.Func<TResource, Effect<TRequirements, TFailure, TValue>> use) => new(true);

            public Effect<TRequirements, TFailure, TValue> Access<TValue>(
                System.Func<TRequirements, Effect<NoRequirements, TFailure, TValue>> read) => new(true);

            public static Effect<TRequirements, TFailure, TValue> Access<TValue>(
                System.Func<TRequirements, Effect<NoRequirements, TFailure, TValue>> read,
                bool staticOverload) => new(true);

            public Effect<TRequirements, TFailure, System.Collections.Generic.IReadOnlyList<TValue>>
                Traverse<TItem, TValue>(
                    System.Collections.Generic.IEnumerable<TItem> items,
                    System.Func<TItem, Effect<TRequirements, TFailure, TValue>> body) => new(true);

            public Effect<TRequirements, TFailure, System.Collections.Generic.IReadOnlyList<TValue>>
                TraverseConcurrent<TItem, TValue>(
                    System.Collections.Generic.IEnumerable<TItem> items,
                    int maxConcurrency,
                    System.Func<TItem, Effect<TRequirements, TFailure, TValue>> body) => new(true);
        }

        public sealed class EffectRuntime<TRequirements>
            where TRequirements : IEffectRequirements
        {
            private readonly IDeadlineDiagnostics _diagnostics;

            public EffectRuntime(
                TRequirements requirements,
                System.TimeProvider timeProvider,
                IDeadlineDiagnostics diagnostics)
            {
                _diagnostics = diagnostics;
            }

            public System.Threading.Tasks.ValueTask<EffectExit<TFailure, TValue>> Run<TFailure, TValue>(
                Effect<TRequirements, TFailure, TValue> effect,
                Deadline deadline,
                System.Func<Deadline, TFailure> onDeadlineExceeded,
                System.Threading.CancellationToken cancellationToken) => default;
        }

        [System.AttributeUsage(System.AttributeTargets.Class | System.AttributeTargets.Struct)]
        public sealed class EffectEnvironmentAttribute : System.Attribute;
        """;
}
