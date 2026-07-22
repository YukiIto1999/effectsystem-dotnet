namespace EffectSystem.Testing.Tests.Callees;

/// <summary>C# lowering の metadata surface を固定する probe source</summary>
internal static class MetadataCalleeProbeSources
{
    internal const string UnlistedMetadata =
        """
        using System;

        namespace Probe.Application;

        internal static class UnlistedMetadataCalleeProbe
        {
            internal static System.IO.Stream OpenPipe() =>
                new System.IO.Pipes.NamedPipeClientStream(".", "pipe");

            internal static System.IO.MemoryMappedFiles.MemoryMappedFile OpenMapping(string path) =>
                System.IO.MemoryMappedFiles.MemoryMappedFile.CreateFromFile(path);

            internal static string ResolveHostName() => System.Net.Dns.GetHostName();

            internal static Func<string, bool> ExistsMethodGroup() => System.IO.File.Exists;

            internal static int Benign(int left, int right) =>
                Math.Abs(left) + Math.Max(left, right);
        }
        """;

    internal const string StaticEvent =
        """
        using System;

        namespace Probe.Application
        {
            internal static class StaticEventSubscriptionProbe
            {
                internal static void Subscribe()
                {
                    System.Console.CancelKeyPress += static (_, _) => { };
                    System.Threading.Tasks.TaskScheduler.UnobservedTaskException += static (_, _) => { };
                }

                internal static void Unsubscribe(ConsoleCancelEventHandler handler) =>
                    System.Console.CancelKeyPress -= handler;
            }
        }

        namespace Probe.Domain
        {
            internal sealed class LocalPublisher
            {
                internal event EventHandler? Changed;
            }

            internal static class DeclaredEventSubscriptionProbe
            {
                internal static void Subscribe(LocalPublisher publisher, EventHandler handler) =>
                    publisher.Changed += handler;
            }
        }
        """;

    internal const string Foreach =
        """
        namespace Probe.Application;

        internal static class ForeachEnumerableProbe
        {
            internal static int Count(System.Data.Common.DbDataReader reader)
            {
                var total = 0;
                foreach (var record in reader)
                    total++;
                return total;
            }
        }
        """;

    internal const string Using =
        """
        namespace Probe.Application;

        internal static class UsingDisposeProbe
        {
            internal static void Consume(System.IO.Stream stream)
            {
                using (stream) { }
            }
        }
        """;

    internal const string Await =
        """
        using System.Threading.Tasks;

        namespace Probe.Application;

        internal static class AwaitProbe
        {
            internal static async Task<int> Run(Task<int> pending) => await pending;
        }
        """;

    internal const string Deconstruct =
        """
        namespace Probe.Application;

        internal static class DeconstructionProbe
        {
            internal static int Sum(System.Collections.Generic.KeyValuePair<int, int> pair)
            {
                var (key, value) = pair;
                return key + value;
            }
        }
        """;

    internal const string CollectionExpression =
        """
        namespace Probe.Application;

        internal static class CollectionExpressionProbe
        {
            internal static System.Collections.Immutable.ImmutableArray<int> Pair(int a, int b) => [a, b];
        }
        """;

    internal const string Lock =
        """
        namespace Probe.Application;

        internal static class LockProbe
        {
            private static readonly object Gate = new object();

            internal static int Guarded(int value)
            {
                lock (Gate)
                    return value + 1;
            }
        }
        """;

    internal const string MixedTypeMembers =
        """
        using System;

        namespace Probe.Application;

        internal static class MixedTypeMemberProbe
        {
            internal static Guid VersionSeven() => Guid.CreateVersion7();
            internal static string RandomName() => System.IO.Path.GetRandomFileName();
            internal static string TempPath() => System.IO.Path.GetTempPath();
            internal static Guid EmptyGuid() => Guid.Empty;
            internal static string Extension(string path) => System.IO.Path.GetExtension(path);
        }
        """;

    internal const string WalkedRegionSkip =
        """
        namespace Probe.Application
        {
            internal static class PureCaller
            {
                internal static int Run() => Probe.Infrastructure.Adapter.Persist(1);
            }
        }

        namespace Probe.Infrastructure
        {
            internal static class Adapter
            {
                internal static int Persist(int value) => value + 1;
            }
        }
        """;

    internal const string AdditionalWalkedNamespace =
        """
        namespace Probe.Application
        {
            internal static class PureCaller
            {
                internal static int Run() => Probe.Shared.Helper.Guarded(1);
            }
        }

        namespace Probe.Shared
        {
            internal static class Helper
            {
                private static readonly object Gate = new object();

                internal static int Guarded(int value)
                {
                    lock (Gate)
                        return value + 1;
                }
            }
        }
        """;
}
