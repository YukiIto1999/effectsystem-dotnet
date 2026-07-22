namespace EffectSystem.Testing.Tests.Delegates;

internal static partial class DelegateLedgerProbeSources
{
    /// <summary>constructed generic が公開する delegate 面</summary>
    internal const string ConstructedGenericUseSites =
        """
        using System;
        using EffectSystem.Domain;

        namespace Probe.Infrastructure
        {
            internal sealed class GenericSeams<T>
            {
                internal static T Field = default!;
                internal static T Property => default!;
                internal T this[int index] => default!;
            }

            internal static class GenericFactory
            {
                internal static T Make<T>() => default!;
            }
        }

        namespace Probe.Application
        {
            internal static class GenericConsumer
            {
                internal static void Use()
                {
                    _ = Infrastructure.GenericSeams<Func<int, bool>>.Field;
                    _ = Infrastructure.GenericSeams<Func<int, bool>>.Property;
                    var seams = new Infrastructure.GenericSeams<Func<int, bool>>();
                    _ = seams[0];
                    _ = Infrastructure.GenericFactory.Make<Func<int, bool>>();

                    _ = Infrastructure.GenericSeams<
                        Func<int, Effect<NoRequirements, string, int>>>.Field;
                    _ = Infrastructure.GenericSeams<
                        Func<int, Effect<NoRequirements, string, int>>>.Property;
                    var effectSeams = new Infrastructure.GenericSeams<
                        Func<int, Effect<NoRequirements, string, int>>>();
                    _ = effectSeams[0];
                    _ = Infrastructure.GenericFactory.Make<
                        Func<int, Effect<NoRequirements, string, int>>>();
                }
            }
        }
        """;

    /// <summary>escaped nameof method 内の delegate 参照</summary>
    internal const string EscapedNameOfUseSite =
        """
        using System;

        namespace Probe.Infrastructure
        {
            internal static class EscapedNameOfSeam
            {
                internal static Func<int, bool> PredicateField = value => value > 0;
            }
        }

        namespace Probe.Application
        {
            internal static class EscapedNameOfConsumer
            {
                internal static void Use() =>
                    @nameof(Infrastructure.EscapedNameOfSeam.PredicateField);

                private static void @nameof(Func<int, bool> value) { }
            }
        }
        """;

    /// <summary>非同期型と同名の通常値を返す method group</summary>
    internal const string TaskNameImpostorUseSites =
        """
        using System;

        namespace System.Threading.Tasks
        {
            internal static class Container
            {
                internal sealed class Task;
            }

            internal sealed class ValueTask<TLeft, TRight>;
        }

        namespace Probe.Infrastructure
        {
            internal static class TaskNameImpostorSeams
            {
                internal static System.Threading.Tasks.Container.Task FakeNestedTask() => new();
                internal static System.Threading.Tasks.ValueTask<int, int> FakeArityValueTask() => new();
                internal static System.Threading.Tasks.Task RealTask() =>
                    System.Threading.Tasks.Task.CompletedTask;
                internal static System.Threading.Tasks.ValueTask<int> RealValueTask() =>
                    System.Threading.Tasks.ValueTask.FromResult(1);
            }
        }

        namespace Probe.Application
        {
            internal static class TaskNameImpostorConsumer
            {
                internal static void Use()
                {
                    Func<System.Threading.Tasks.Container.Task> fakeNestedTask =
                        Infrastructure.TaskNameImpostorSeams.FakeNestedTask;
                    Func<System.Threading.Tasks.ValueTask<int, int>> fakeArityValueTask =
                        Infrastructure.TaskNameImpostorSeams.FakeArityValueTask;
                    Func<System.Threading.Tasks.Task> realTask =
                        Infrastructure.TaskNameImpostorSeams.RealTask;
                    Func<System.Threading.Tasks.ValueTask<int>> realValueTask =
                        Infrastructure.TaskNameImpostorSeams.RealValueTask;
                    _ = fakeNestedTask;
                    _ = fakeArityValueTask;
                    _ = realTask;
                    _ = realValueTask;
                }
            }
        }
        """;
}
