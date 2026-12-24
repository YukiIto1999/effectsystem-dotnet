[English](README.md) | [日本語](README.ja.md)

# EffectSystem

EffectSystem is a C# library that expresses the dependencies a computation needs, its expected failures, and its success value in types. Nothing runs until the effect is handed to `EffectRuntime`.

## Problem

In plain C#, a method signature does not show which dependencies it reaches, which failures the caller must handle, or when the work actually runs. Time and I/O sneak in anywhere, failure handling scatters into conventions, and tests depend on hidden state.

## What it provides

- `Effect<TRequirements, TFailure, TValue>` — a description of work whose dependencies, expected failures, and success value are all type parameters. It is assembled first and executed at the application's entry point, so dependencies and failure handling are visible from the method type.
- `EffectRuntime` — the executor. Failure, unexpected exception, and cancellation are separate exit states of `EffectExit`, so `TFailure` never has to mix in exceptions or cancellation.
- Roslyn analyzers — build-time checks for rules that types alone cannot express: direct use of time or I/O, dependency bypasses, and execution sites.
- `EffectSystem.Testing` — architecture tests for what analyzers cannot see: compiled references and the solution-wide type hierarchy.

## Requirements and distribution

The runtime and the Testing API target .NET 10; the analyzers target `netstandard2.0`. The current release is `v0.6.1`. The library is not published to a package registry: check out the release tag into the same workspace as the consuming repository and reference it with `ProjectReference`.
Use TypeModeling `v0.6.0` in the adjacent `typemodeling-dotnet` checkout, or in another place named by `TypeModelingCheckout` (see [Placing TypeModeling under another name](#placing-typemodeling-under-another-name)).

## Installation

Import the analysis props once, from the `Directory.Build.props` that covers every project of the repository, adjusting the relative path to your layout:

```xml
<Project>
  <Import Project="../effectsystem-dotnet/EffectSystem.Analysis.props" />
</Project>
```

The import attaches `EffectSystem.Analyzers` and `TypeModeling.Analyzers` to every C# project under that `Directory.Build.props`, so no project declares an analyzer reference of its own.
`EffectSystem.Analysis.props` imports `TypeModeling.Analysis.props` from the TypeModeling checkout, the adjacent `typemodeling-dotnet` by default; do not import it again.
A project that uses `Effect` references the runtime as usual:

```xml
<ItemGroup>
  <ProjectReference Include="../effectsystem-dotnet/src/EffectSystem/EffectSystem.csproj" />
</ItemGroup>
```

`EffectSystem.Analyzers` checks the usage rules of `Effect`. `TypeModeling.Analyzers` checks exhaustive `switch` over closed hierarchies such as `EffectExit`.
The build fails with an error when the analysis is missing or weakened:

| ID | Cause |
|---|---|
| EFFSYS201 | The `EffectSystem.Analyzers` project is not in the checkout |
| EFFSYS202 | `EffectSystem.Analyzers` is not among the project's analyzers, for example because a `ProjectReference` or an `Analyzer` item was removed |
| EFFSYS016 | A setting lowers the severity of an EffectSystem diagnostic or suppresses it |
| EFFSYS203 | A C# project of the solution, or a C# project that a project of the solution references, does not import `EffectSystem.Analysis.props` (see below) |
| TYPMOD201, TYPMOD202, TYPMOD203, TYPMOD204, TYPMOD022 | The same conditions for TypeModeling, including `RunAnalyzers=false` |

EFFSYS016 reports a lower severity in an `.editorconfig` or a global config, `dotnet_analyzer_diagnostic.severity` or `dotnet_analyzer_diagnostic.category-Effect.severity` set to `none`, `silent`, or `suggestion`, `NoWarn`, an unrestored `#pragma warning disable`, and an assembly-wide `SuppressMessage`.
It is `NotConfigurable`, so `NoWarn`, `.editorconfig`, a ruleset, and `#pragma` cannot suppress it.

The build judges the configuration it builds. A defect that exists only in `Release` is found when `Release` is built, and a `Release` build of any project passes these checks only if the analyzers are attached and not stopped or weakened in `Release`. Build each configuration that you ship.

A project that opts out of `Directory.Build.props` (`ImportDirectoryBuildProps` set to `false` before the SDK props or as a global property), or whose nearest `Directory.Build.props` does not import its parent, is not reached by the import, and the project itself cannot detect that.
To make the solution build detect it, add a `Directory.Solution.targets` next to the solution that imports the solution check; it also imports the TypeModeling solution check from the adjacent checkout, so do not import that one as well:

```xml
<Project>
  <Import Project="../effectsystem-dotnet/EffectSystem.Solution.targets" />
</Project>
```

Before it builds anything, `dotnet build` of the solution fails with EFFSYS203 (TYPMOD204 for the TypeModeling props) and names each C# project that the props did not reach.
The check starts at the C# projects that the solution lists and follows their `ProjectReference` items, in each target framework that a project builds, through every project that the props reach.
A project that the solution does not list but that a listed project references, directly or through other projects, is therefore checked too, and the error names it with the project that references it.
A reference that only attaches an analyzer (`OutputItemType="Analyzer"`) is not followed.
A project of the TypeModeling checkout, whether the solution lists it or a project references it, is neither followed nor counted as unreached, because it is not your code and the TypeModeling props reach it.
A build of a single `.csproj` instead of the solution is not checked, and neither is a project that no listed project references.

### Placing TypeModeling under another name

EffectSystem finds TypeModeling through the MSBuild property `TypeModelingCheckout`: an absolute path, or a path relative to the root of the EffectSystem checkout.
The default is `../typemodeling-dotnet`, the adjacent checkout, so that layout needs no setting.
The runtime and Testing projects reference TypeModeling through it, `EffectSystem.Analysis.props` imports `TypeModeling.Analysis.props` from it, and `EffectSystem.Solution.targets` imports `TypeModeling.Solution.targets` from it.

When the two are placed under other names, for example as unmodified copies in `libs/effectsystem` and `libs/typemodeling`, declare the property in a file named `EffectSystem.Layout.props` in the directory that holds the EffectSystem checkout:

```xml
<!-- libs/EffectSystem.Layout.props -->
<Project>
  <PropertyGroup>
    <TypeModelingCheckout>$(MSBuildThisFileDirectory)typemodeling</TypeModelingCheckout>
  </PropertyGroup>
</Project>
```

The projects of the EffectSystem checkout build under its own `Directory.Build.props`, which your `Directory.Build.props` does not reach.
`EffectSystem.Analysis.props` and `EffectSystem.Solution.targets` therefore import this file themselves, and the checkout stays unmodified.
A `TypeModelingCheckout` set before the import or as a global property takes precedence over the file.

## Minimal example

The program below builds a succeeding effect, transforms the success value with `Map`, and then runs it, handling all four results of `EffectExit` without `default` or discard patterns:

```csharp
using EffectSystem.Domain;

var context = new EffectContext<NoRequirements, string>();
Effect<NoRequirements, string, int> effect =
    context.Succeed(20).Map(value => value + 1);

var timeProvider = TimeProvider.System;
var deadline = Deadline.FromBudget(timeProvider, TimeSpan.FromSeconds(10));
var runtime = new EffectRuntime<NoRequirements>(
    NoRequirements.Shared, timeProvider, new ConsoleDeadlineDiagnostics());
EffectExit<string, int> exit =
    await runtime.Run(effect, deadline, _ => "deadline exceeded", CancellationToken.None);

var message = exit switch
{
    EffectExit<string, int>.Succeeded succeeded =>
        $"success: {succeeded.Value}",
    EffectExit<string, int>.Failed failed =>
        $"expected failure: {failed.Failure}",
    EffectExit<string, int>.Defected defected =>
        $"unexpected exception: {defected.Exception.Message}",
    EffectExit<string, int>.Canceled =>
        "canceled",
};

Console.WriteLine(message);

sealed class ConsoleDeadlineDiagnostics : IDeadlineDiagnostics
{
    public void RecordOverrun(Deadline deadline, TimeSpan overrun) =>
        Console.Error.WriteLine($"Deadline of {deadline.Budget} exceeded by {overrun}.");
}
```

`Succeed` and `Map` only return a description; the work runs when `runtime.Run` is called.

## Type parameters of Effect

| Type parameter | Meaning |
| --- | --- |
| `TRequirements` | Dependencies needed at run time, expressed as a type implementing `IEffectRequirements` |
| `TFailure` | Expected failures the caller handles |
| `TValue` | The value returned on success |

Use `NoRequirements` for work with no dependencies. Failure, unexpected exception, and cancellation are separate exit states, so `TFailure` never needs to include them.

## Passing requirements at run time

Define an interface extending `IEffectRequirements` for each dependency and constrain the effect-returning method with it. The example requests the current time through existing `IClock` and `IRequireClock`:

```csharp
using EffectSystem.Application;
using EffectSystem.Domain;

var requirements = new ClockRequirements(
    new FixedClock(new DateTimeOffset(
        2026, 7, 29, 12, 0, 0, TimeSpan.Zero)));
var timeProvider = TimeProvider.System;
var deadline = Deadline.FromBudget(timeProvider, TimeSpan.FromSeconds(10));
var runtime = new EffectRuntime<ClockRequirements>(
    requirements, timeProvider, new ConsoleDeadlineDiagnostics());

Effect<ClockRequirements, string, string> effect =
    CurrentTime<ClockRequirements>();
EffectExit<string, string> exit =
    await runtime.Run(effect, deadline, _ => "deadline exceeded", CancellationToken.None);

static Effect<TRequirements, string, string> CurrentTime<TRequirements>()
    where TRequirements : IRequireClock =>
    Clock.Now<TRequirements, string>()
        .Map(value => value.ToString("O"));

sealed class ClockRequirements(IClock clock) : IRequireClock
{
    public IClock Clock { get; } = clock;
}

sealed class FixedClock(DateTimeOffset value) : IClock
{
    public DateTimeOffset Now() => value;
}

sealed class ConsoleDeadlineDiagnostics : IDeadlineDiagnostics
{
    public void RecordOverrun(Deadline deadline, TimeSpan overrun) =>
        Console.Error.WriteLine($"Deadline of {deadline.Budget} exceeded by {overrun}.");
}
```

`Clock.Now` does not call `IClock.Now` when the effect is built. `EffectRuntime` obtains `IClock` from `ClockRequirements` when it runs the effect, so production passes `SystemClock` and tests pass a fixed-value `IClock`.

## Widening Never to a consumer failure type

An effect with no expected failure uses `TypeModeling.Domain.Never` as its failure type. To compose it with another effect, convert it with `WidenFailure`:

```csharp
using EffectSystem.Domain;
using TypeModeling.Domain;

var sourceContext = new EffectContext<NoRequirements, Never>();
Effect<NoRequirements, Never, int> source =
    sourceContext.Succeed(42);

var targetContext = new EffectContext<NoRequirements, string>();
Effect<NoRequirements, string, int> widened =
    source.WidenFailure(targetContext);
```

`WidenFailure` changes neither the requirement type nor the execution timing. The `EffectContext` argument only lets C# infer the widened failure type.

In the opposite direction, `Recover` returns an effect with the failure type of its handler. A handler that handles every failure returns an effect whose failure type is `Never`:

```csharp
var context = new EffectContext<NoRequirements, string>();
Effect<NoRequirements, Never, int> recovered =
    context.Fail<int>("missing").Recover(failure =>
        new EffectContext<NoRequirements, Never>().Succeed(failure.Length));
```

## Deadlines and cancellation

Construct one `Deadline` at the request, message, or job boundary with `Deadline.FromBudget(timeProvider, budget)`.
The deadline records the clock's monotonic timestamp (`TimeProvider.GetTimestamp`) and keeps `budget` as `Budget`; `Remaining(timeProvider)` subtracts the time elapsed since then and returns a signed duration, zero or negative from the moment of expiry.
The elapsed time is converted from the timestamp difference and `TimestampFrequency` with exact integer arithmetic and rounded down to a tick, so at any timestamp frequency the remainder reaches zero exactly at the deadline.
A remainder that `TimeSpan` cannot represent is held between `-TimeSpan.MaxValue` and `TimeSpan.MaxValue`, so negating it never overflows.
Pass the same `TimeProvider` that created the deadline, because a monotonic timestamp means nothing to another clock.
That clock's `GetTimestamp` must be monotonic and independent of wall clock adjustments, as on `TimeProvider.System`; then wall clock corrections such as an NTP adjustment or a manual clock change move neither the remaining time nor the moment of expiry.
A clock whose timestamps follow its wall clock does not meet this requirement: `FakeTimeProvider` of `Microsoft.Extensions.TimeProvider.Testing` returns the ticks of `GetUtcNow` as its timestamp, so its `AdjustTime` moves the remaining time too.
On a clock whose timestamps step back or jump, `Remaining` stays defined within the bounds above but jumps with the clock: a backward step lengthens the remainder, and a forward jump shortens it or expires the deadline.
A deadline holds no wall clock instant: to hand it across a process boundary, send `Remaining(timeProvider)` and let the receiver call `Deadline.FromBudget` with its own clock.
That relative budget excludes the time the message spends in transit or in a queue, so the receiver's deadline ends that much later than the sender's.
Where delivery or queueing time must count against the deadline, carry an absolute expiry instant instead and convert it to a budget on receipt with `Deadline.FromBudget(timeProvider, expiresAt - timeProvider.GetUtcNow() - skew)`, where `skew` is the largest clock difference between sender and receiver.
`Deadline.At`, the constructor `new Deadline(at)`, and the positional record's `Deconstruct(out DateTimeOffset at)` were removed in 0.7.0.
Code that read the instant reads `Budget` or `Remaining(timeProvider)` instead, and code that built a deadline from an instant `at` calls `Deadline.FromBudget(timeProvider, at - timeProvider.GetUtcNow())`.
The runtime requires the clock and an `IDeadlineDiagnostics` implementation explicitly; neither has a default.
Pass the same deadline into `Run(effect, deadline, onDeadlineExceeded, cancellationToken)`, with the cancellation token last.

The runtime owns the deadline's timer and the single cancellation source that the effect observes, relays the parent token into that source, and does not start an already-expired effect.
Long deadlines are rearmed in native-timer-sized slices without changing the deadline or imposing a maximum budget.
Deadline and parent notifications both use that source's owned `CancelAsync` task, so a throwing effect callback never reaches the caller of the parent's `Cancel` or `CancelAsync`, nor the native timer thread that delivers its `CancelAfter`.
Runtime teardown stops relaying the parent token and waits for owned notifications and resource release before returning. A callback fault is returned as `Defected(ResourceReleaseException<TFailure, TValue>)`, whose `UseOutcome` retains the original exit.
Parent cancellation requested after teardown begins does not notify the completed effect.
Clock and timer operations run outside the owner's lock; a scheduling fault stops the effect as a defect, not as an expired deadline, and stays a defect even when the parent is also canceled.
All combinators forward that same deadline.
`Try` receives `(requirements, deadline, cancellationToken)` and returns a `ValueTask<TValue>`; it checks cancellation before calling the body and leaves thrown `OperationCanceledException` for runtime attribution.
Adapters must classify dependency-local time limits themselves rather than treating every cancellation exception as caller cancellation.

For canceled exits or thrown cancellation exceptions, a scheduling fault of the runtime wins as `Defected` with the original exception; otherwise a canceled parent wins even when the deadline also expired.
Otherwise the runtime maps its own deadline cancellation to `Failed(onDeadlineExceeded(deadline))`.
If neither source requested cancellation, the result is `Defected(UnattributedCancellationException)`, retaining the original exception when one was thrown.
A returned `Succeeded`, `Failed`, or `Defected` is not replaced by a late cancellation or expiry; completion beyond the deadline is reported through `RecordOverrun`.
If the final clock observation or diagnostics call throws, the runtime returns `Defected(DeadlineDiagnosticsException<TFailure, TValue>)`; `CompletedExit` preserves the original exit instance and `InnerException` preserves the observation or sink exception.
The relative `EffectTimeout.Timeout` combinator is removed: create the boundary deadline once instead of renewing a timeout at each hop.

## Releasing resources

`EffectContext.AcquireRelease` acquires a resource, runs the effect that uses it, and calls `release` exactly once after the use finishes.
If acquisition does not succeed, neither use nor release runs.
The release receives `(resource, deadline)` and returns `ValueTask`, with no `CancellationToken`, so a canceled use cannot interrupt it, and execution waits for release to finish.

When release succeeds, the original `EffectExit` is returned unchanged, or the original thrown exception is rethrown with its stack trace preserved; a thrown cancellation exception reaches the runtime's attribution as the same instance.
When release throws, the result is `Defected` carrying a `ResourceReleaseException<TFailure, TValue>`.
Its typed `UseOutcome` is a `ResourceUseOutcome<TFailure, TValue>.Returned` containing the original `EffectExit` instance, or a `.Threw` containing the original exception instance, including `OperationCanceledException`.
Its `InnerException` is the release exception.
The diagnostic outcome is allocated only when release fails; resource handling does not reinterpret a thrown cancellation exception.
The exception's type arguments are those at the `AcquireRelease` call, even if a later `Map` or `MapFailure` changes the enclosing effect's types.

Domain and application code may open a scope this way when the resource is an `IAsyncDisposable` requirement, the release only returns `resource.DisposeAsync()`, and the use only passes the resource to `Provide` of the effect that works within the scope:

```csharp
fx.AcquireRelease(
    requirements.Scopes.Open(),
    static (scope, _) => scope.DisposeAsync(),
    scope => SaveAndCommit(order).Provide(scope));
```

The analyzers report any other `AcquireRelease` in that code (EFFSYS011), its release delegate (EFFSYS013), and its callback parameters that hold a capability (EFFSYS010).

The runtime uses the same exception for failures while releasing its owned deadline timer or cancellation notification.
Here the type arguments come from `Run`, and `UseOutcome.Returned` preserves the completed execution exit.
Independent notification and disposal faults are retained together in an `AggregateException`; callback exceptions remain the original instances within that aggregate.
An owner fault already represented by the same `Defected` exit is not wrapped a second time unless teardown reports an additional fault.

## Traversing items concurrently

`EffectContext.Traverse(items, body)` runs the effect of each item in turn and stops at the first result that is not a success.
`EffectContext.TraverseConcurrent(items, maxConcurrency, body)` runs them concurrently, at most `maxConcurrency` at once, and returns the success values in input order, not in completion order:

```csharp
var context = new EffectContext<NoRequirements, string>();
int[] pages = [1, 2, 3, 4, 5];
Effect<NoRequirements, string, IReadOnlyList<int>> doubled =
    context.TraverseConcurrent(pages, 2, page => context.Succeed(page * 2));
```

Like every combinator it only returns a description: building it neither enumerates `items` nor calls `body`.
A `maxConcurrency` below 1 throws `ArgumentOutOfRangeException` when the effect is built.
Each run enumerates `items` once and starts the children in input order, a new one whenever a running child ends; with no items it succeeds with an empty list.
The limit bounds outstanding asynchronous work, not threads: the traversal schedules nothing itself, and a child runs on the thread that starts it until its first incomplete `await`.
Every child receives the same deadline and one cancellation token that the traversal owns; the token the traversal receives is relayed into it.

As soon as a child ends with anything but success, the traversal starts no further child, cancels the running children through that token, and waits for them.
It returns only after every child it started has ended, and then decides its exit in this order:

1. `Defected` if a child defected, with that exception, or with an `AggregateException` of every such exception in input order.
2. Otherwise `Canceled` if the token the traversal received was canceled before the first child that ended without success stopped its siblings, and a child was interrupted; the runtime attributes it to the caller or to the deadline, as for any other effect. A cancellation received after the siblings were stopped interrupts no child, so it does not count children that the stop left unstarted or canceled.
3. Otherwise, if a child did not succeed, the exit of the first child that ended without success, which a later failure of a canceled sibling does not replace.
4. Otherwise `Succeeded` with every value in input order.

A child that throws counts as defected, except that an `OperationCanceledException` counts as canceled.
When the traversal ends canceled for a reason that neither its caller nor the traversal requested, it passes the cancellation exception of the first child that ended without success on to the runtime, so the runtime reports `Defected(UnattributedCancellationException)` with the original exception, as it does for `Traverse`.
The traversal cancels its children with `CancelAsync`, so a throwing callback reaches neither the child that failed nor the caller that canceled the received token.
It waits for that notification before returning; if a callback threw, the result is `Defected(ResourceReleaseException<TFailure, IReadOnlyList<TValue>>)`, whose `UseOutcome` keeps the traversal's exit, as for the runtime's own notification.

## Uninitialized effects

A `default(Effect<...>)`, an unset array element, and a field that was never assigned have no run function.
Composing or running one throws `UninitializedEffectException`, and `EffectRuntime.Run` returns it as `Defected`.
The analyzers report the cases they can see at build time; this exception is the runtime guard for the rest.

EFFSYS008 accepts a class instance field or auto-property without a declaration initializer when it can prove that every constructor assigns it before use or publication of the instance, on every normally completing path.
The proof follows constructor delegation and compiler-generated record copies; reads of generic fields through getters and methods use the same initialization facts.
Assignments skipped by `break`, `continue`, `goto`, or short-circuit evaluation do not initialize storage; an assignment in `finally` counts on the exit paths that execute it.
Writing another instance's field does not initialize the current one.
An overridable setter does not establish a direct storage write; constructor assignment to a get-only auto-property writes its backing field without calling the getter.
Constructor-only initialization of structs, static storage, and assignments hidden in helper methods or other assemblies are not proven by this check.

## Analyzers and architecture tests

The analyzers scope their checks by the `Domain`, `Application`, `Infrastructure`, and `Composition` namespace segments. The composition root is where dependencies are assembled and the application starts; place `EffectRuntime.Run` there.
`TimeProvider.CreateTimer` and `ITimer.Change` are primitive effects too: consumer Domain code cannot use them directly.
Clock reads and timer scheduling inside this library are permitted only in the exact deadline-owner methods, not throughout `Domain`.
EFFSYS014 rejects a timeout built from a `Deadline`: a delay derived from `Deadline.Remaining` or `Deadline.Budget` that reaches `CancellationTokenSource` construction or `CancelAfter`, `Task.WaitAsync`/`Delay`/`Wait`, `TimeProvider.CreateTimer`, `ITimer.Change`, `Timer`, `PeriodicTimer`, `SemaphoreSlim`/`WaitHandle` timed waits, or `Thread.Sleep`.
The derivation is followed through the reaching definitions of locals and parameters (including reassignment and captured writes), arithmetic, `Math.Min`/`Math.Max`, source-visible helper arguments and return values with no limit on the number of parameters, fields and properties a helper writes, and known delegates. A helper's callback is resolved after delegate reassignment and called with its actual arguments; an input a known callback discards does not contribute to its result. Callback results are followed into return values, timeouts, member writes, and rebuilt `Deadline`s. A delegate stored in a field, a record positional property, or a primary-constructor parameter resolves from the arguments passed at its source-visible call sites. A delegate returned by a source-visible, non-virtual factory method or getter is followed with the factory's arguments bound to the caller's values, so a `Deadline` the entry created itself keeps its ownership through the factory; nested and repeated calls to the same factory are distinguished from real recursion without a depth cutoff.
Higher-order calls keep each invocation's actual arguments separate from a closure's creation bindings, including source-visible helpers and delegates that return other delegates.
A returned closure preserves those bindings through curried calls and results computed before the closure was created.
If a delegate invocation returns an unresolved delegate, its known arguments remain possible origins of the eventual result, but do not establish incoming `Deadline` identity.
Conditional assignments preserve both their stored values and expression results, including delegate values invoked directly, passed to helpers, or returned from factories.
For `??` and `??=`, a proven-present value excludes the unevaluated right operand and its exception edges; a proven-null value keeps the replacement. An unresolved value retains both alternatives.
Stored reads retain the non-null condition of the skipped-assignment path, including copies of nullable parameters and locals, rather than reintroducing their old absence. Untracked writes, aliases, and cross-function writes remain conservative.
Bound arguments retain proven-null and proven-present states in source-visible delegate-returning helpers, including flow-tracked local copies and unwritten captured parameters. A known-null operand selects the right operand's state changes without an extra skipped path. Null-state proof for captured locals remains conservative.
A user-defined operator or conversion with a source body is followed like a call to the method Roslyn selects, with its operands bound to the operator's parameters (return values, timeouts, member writes, and rebuilt `Deadline`s). Operators and conversions from other assemblies, and framework ones outside the trusted value types, produce an unknown result instead of passing the operand through; builtin operators and framework value arithmetic (`TimeSpan`, `DateTimeOffset`, `DateTime`, `Math`, `Nullable<T>`, and the primitive numeric types) keep operand propagation.
It checks every non-test layer, generated code included, and is independent of EFFSYS001. Only the runtime's own notification owner and an outer entry (a namespace without a `Domain`, `Application`, or `Infrastructure` segment) that builds the timeout from a `Deadline` it created itself and is proven not to reach `EffectRuntime.Run` are exempt; a `Deadline` received from a caller, stored in a field, or rebuilt from either does not count as created by the entry, and a limit an adapter owns independently of the deadline stays legal.
The Run-free proof follows source calls, compiler-selected `await` continuations, `foreach` element conversions and disposal, `using` disposal, `ToString` conversions in interpolated strings and string concatenation, and `dynamic` operations. Interface-based implicit calls require a resolved implementation and a proven runtime receiver type; an unsealed framework base type alone does not establish either. Async methods require a framework async method builder. Custom builders and extension `GetAwaiter` methods used by implicit awaits cannot be proven. A framework member counts as Run-free only when it is on an explicit list; members that invoke registered callbacks, such as `CancellationTokenSource.Cancel`, `TaskCompletionSource.SetResult`, and `Lazy<T>.Value`, are not. Ordinary calls through interfaces, virtual or abstract members, delegate parameters (including delegates known only from the arguments callers pass), `dynamic`, other assemblies, and constructors without a body cannot be proven and withhold the exemption. `Equals`, `GetHashCode`, and `ToString` invoked by framework collections and comparers are not followed.
The Run-free proof also excludes the unevaluated right operand of a proven-present `??` or `??=`, including a lambda that is never created there. Other nested function bodies retain conservative checking; this is not whole-program dead-code elimination.
Property reads, writes, read-modify-write operations, deconstruction assignments, and increments contribute the accessors and operator methods they actually invoke; ref-returning properties contribute their getter.
Disposal follows the compiler-selected pattern member or resolved interface implementation, not a different method with the same disposal name.
A `ValueTask`-family await also requires a proven value origin: an incoming value, field read, ref-alias read, or storage exposed through a writable ref alias does not establish that proof. This applies to the value produced by implicit `MoveNextAsync` and `DisposeAsync` calls as well as explicit awaits.
EFFSYS015 rejects replacing a received `Deadline` downstream. A downstream `Deadline` counts as the received one only when every reaching definition, including reassignments of the parameter and helper return values, is the parameter's incoming value. A known callback may preserve that value through its actual argument or capture; invoking a delegate parameter is not itself a replacement. A constructed, `default`, `with`, `FromBudget`, or different `Deadline`, one returned by an operator or conversion that rebuilds it, or one rebuilt from a relative duration through helpers or delegates, is rejected. A missing nullable value stays distinct from a value with no origin: `GetValueOrDefault()` of a possibly absent `Deadline?` yields a default `Deadline` and is rejected, while `GetValueOrDefault(deadline)`, a definitely present value, a guarded `.Value`, and `??` with the received `Deadline` are accepted. A generic helper such as `Id<T>(T value) => value` preserves the received `Deadline` only through the argument it is called with; an unrelated type-parameter value, the result of a callback whose target cannot be resolved from source, and the awaited result of an unknown task are unknown and rejected.
Reaching definitions follow control transfers and loop back edges, not just source order: a reassignment after a downstream call can reach that call on the next iteration.
A local reinitialized on each iteration does not inherit a later write from the preceding iteration. Untracked writes and cross-function flows still require a conservative whole-body approximation.
Exits from `using` and `foreach` preserve the state at compiler-inserted disposal, after any inner `finally`; disposal exceptions reach enclosing handlers rather than the body's handlers. Iterator suspension retains both resumption and disposal paths.
Both rules follow only source in the same compilation and signed framework timeout surfaces. Timeouts and replacements created inside other assemblies or behind dynamic dispatch are not seen, so a clean build is not proof of whole-program conformance.

Analyzers alone cannot verify referenced-library implementations or the solution-wide type hierarchy. Reference `EffectSystem.Testing` from an architecture-test project to check compiled code, source code, and solution structure. Start the allow lists empty and add only reviewed items, each with a reason.

## Development

Before the first verification, and whenever dependency declarations or the TypeModeling checkout change, restore from the repository root with `devenv shell -- dotnet restore EffectSystem.slnx`.
Verification uses `--no-restore`, so it requires an up-to-date restore result.

Run `devenv shell -- npm ci --ignore-scripts` once after checkout or a lockfile change.
Nx owns the task graph in `project.json`; devenv supplies .NET, Node.js, and the pinned mutation-tool sources. [mutation-dotnet](https://github.com/YukiIto1999/mutation-dotnet) is built from the release commit pinned in `devenv.yaml`.

The verification entries, the one that decides acceptance, the separate mutation analysis, and the branch and release conventions are in [CONTRIBUTING.md](./CONTRIBUTING.md).

## Architecture standard

The architecture standard is at `/home/nixos/environment/architecture-standard`.
Conformance is always judged against the current text of the standard.
Application follows the four rules of application and the usage procedures in the standard's README.

### System properties (architecture-standard vocabulary)

The values use the vocabulary of the standard's README.

- 利用者: 不特定
- 権限の差: なし
- 成果物の流通: 主体の外へ配る
- 到達範囲: 同じ計算機
- 呼び出し元: 同じプロセスだけ
- 永続データ: なし
- 保持の義務: なし
- 個人情報: なし
- 法令や契約の要求: なし
- 外の利用側: いる
- 寿命: 継続する

EffectSystem is a library without a process of its own; it runs inside the consumer's process and is distributed as release tags of this public repository.

### Deviations from the defaults

Each entry was written by an agent without the owner's confirmation and is a proposal.

- Test method naming: the default limits the naming suppression to test entry methods. Instead, each test project suppresses CA1707 as a whole, and the names of non-entry test methods are checked in review. Reason: neither this repository nor its dependencies provide a suppressor that selects test entry methods. Revisit when the TypeModeling or EffectSystem analyzers provide one.

## License

MIT
