# Changelog

All notable changes to this project will be documented in this file.

The format is based on [Keep a Changelog](https://keepachangelog.com/),
and this project adheres to [Semantic Versioning](https://semver.org/).

## [0.7.0] - 2026-12-24

### Changed

- The acceptance build uses TypeModeling `v0.6.0`, and the TypeModeling checkout should be that release: `EffectSystem.Testing` references its `TypeModeling.Analyzers` project, and `EffectSystem.Analysis.props` delivers its new diagnostics to the consuming projects. Follow the migration in the TypeModeling changelog, such as TYPMOD305 for `[ValueObject<T>]` records and TYPMOD031 for records that compare a member by reference. A repository that copies the TypeModeling checkout also copies `src/TypeModeling.CodeFixes`, which `TypeModeling.Analysis.props` references, and `src/TypeModeling.Testing.Host`, which `TypeModeling.Testing` references.
- `SequentialId` is a `[ValueObject]` `sealed class` instead of a record, as TypeModeling `v0.6.0` requires, and its factory is `SequentialId.Parse(Guid)` instead of `SequentialId.Create(Guid)`. This is a breaking change: rename the calls, and drop `with { }` copies and positional or record-only uses. Two identifiers are equal when their `Value` is equal, as before. JSON reads and writes the bare GUID string instead of an object with a `Value` property, so convert stored JSON that holds the object form.
- `PureCoreSourceScan` also runs the TypeModeling generators on the scanned source, so source that uses generated members, such as the constructor that the `Parse` of a `[ValueObject]` calls, resolves its symbols instead of failing the scan. The generated source itself is not scanned.
- `Deadline` measures the remaining time on the monotonic timestamps of the `TimeProvider` (`GetTimestamp` and `TimestampFrequency`) instead of comparing wall clock instants, so a wall clock correction (an NTP adjustment or a manual change, forward or backward) no longer brings the expiry earlier or later, and the runtime rearms its deadline timer against the same monotonic remainder. This holds only for a clock whose `GetTimestamp` is monotonic and independent of wall clock adjustments, as on `TimeProvider.System`; `FakeTimeProvider` returns the ticks of `GetUtcNow` as its timestamp, so its `AdjustTime` moves the remaining time, and on any clock whose timestamps step back or jump the remaining time stays defined but jumps with them. `Remaining` converts the timestamp difference to ticks with exact integer arithmetic instead of `GetElapsedTime`, whose floating point conversion could report one tick left at the deadline or no overrun after the maximum budget expired. This is a breaking change, so the next release raises the minor version to 0.7.0: `Deadline.At`, the public constructor `new Deadline(at)`, and the positional record's `Deconstruct(out DateTimeOffset at)` are removed, `Budget` returns the budget given to `Deadline.FromBudget`, and `Remaining` must receive the `TimeProvider` that created the deadline. Code that printed or deconstructed `deadline.At` reads `deadline.Budget` or `deadline.Remaining(timeProvider)` instead; a deadline sent to another process is sent as `Remaining(timeProvider)` and rebuilt there with `Deadline.FromBudget`, which does not count the time in transit or in a queue; where that time must count against the deadline, send an absolute expiry instant and convert it on receipt with `Deadline.FromBudget(timeProvider, expiresAt - timeProvider.GetUtcNow() - skew)`, where `skew` is the largest clock difference between sender and receiver; code that built `new Deadline(at)` from a local wall clock instant calls `Deadline.FromBudget(timeProvider, at - timeProvider.GetUtcNow())`. `Remaining` holds a remainder that `TimeSpan` cannot represent between `-TimeSpan.MaxValue` and `TimeSpan.MaxValue`, so a budget as low as `TimeSpan.MinValue` ends the run as an expired deadline instead of an overflow. EFFSYS014 follows delays derived from `Deadline.Budget` where it followed `Deadline.At`, and its message names `Deadline.Budget`.
- Domain and application code can open a resource scope with `AcquireRelease` without diagnostics when the release only returns `resource.DisposeAsync()` (the `IAsyncDisposable` implementation) and the use only passes the resource to `Provide` of the effect that works within the scope, as in `fx.AcquireRelease(scopes.Open(), static (scope, _) => scope.DisposeAsync(), scope => work.Provide(scope))`. EFFSYS011 no longer reports that call, EFFSYS013 no longer reports its release, and EFFSYS010 no longer reports the resource parameter of its release and use. Any other release or use, a `Provide` that is not EffectSystem's, or a resource captured by another callback in the use stays reported.

## [0.6.1] - 2026-12-17

### Fixed

- `EffectRuntime.Run` returns `Defected` with the original exception when a scheduling fault of its deadline timer stopped the effect and the parent token is also canceled, instead of reporting the cancellation and keeping the fault only in a `ResourceReleaseException`.
- `TraverseConcurrent` returns the exit of the first child that ended without success when the token it received is canceled only after that child stopped its siblings. It no longer reports `Canceled` because of children that the stop left unstarted or canceled.

## [0.6.0] - 2026-12-15

### Changed

- `Recover` takes a handler that returns an effect with any failure type, and the recovered effect has the handler's failure type. A handler that cannot fail returns an effect whose failure type is `TypeModeling.Domain.Never`, so the result needs no `MapFailure` to an unreachable value, as `WidenFailure` does for the opposite direction. This is a breaking change for callers that name the type arguments of `Recover`, which now has four: `TRequirements`, `TFailure`, `TFailureRecovered`, and `TValue`. Callers that let C# infer them build unchanged.
- The acceptance build uses TypeModeling `v0.5.0`; the adjacent `typemodeling-dotnet` checkout should be that release. That release adds TYPMOD023 and TYPMOD024 for value objects, so a repository that imports `EffectSystem.Analysis.props` follows the migration in the TypeModeling changelog.
- `EffectSystem.Analysis.Tests` builds its fixture repositories with one compiler server that it starts under a pipe name of its own for the run and stops at the end of the run, instead of starting a compiler process for every build (`UseSharedCompilation=false`). The server is not shared with the user's other builds and does not outlive the run.

## [0.5.0] - 2026-12-09

### Added

- The MSBuild property `TypeModelingCheckout` names the TypeModeling checkout, as an absolute path or a path relative to the root of the EffectSystem checkout. The default is `../typemodeling-dotnet`, so an adjacent checkout builds as before. The runtime and Testing projects reference TypeModeling through it, and `EffectSystem.Analysis.props` and `EffectSystem.Solution.targets` import the TypeModeling props and targets from it. To place unmodified copies under other names, such as `libs/effectsystem` and `libs/typemodeling`, declare the property in an `EffectSystem.Layout.props` beside the EffectSystem checkout; the props and targets import that file, so it also reaches the projects of the checkout, which build under the checkout's own `Directory.Build.props`. A value set before the import or as a global property takes precedence over the file.
- `EffectContext.TraverseConcurrent(items, maxConcurrency, body)` runs the effect of each item concurrently, at most `maxConcurrency` at once, and returns the success values in input order. Each run enumerates the items once and starts the children in input order; building the effect enumerates nothing, and a `maxConcurrency` below 1 throws `ArgumentOutOfRangeException` when the effect is built. Every child receives the same deadline and one cancellation token that the traversal owns and relays the received token into. When a child ends without success, the traversal starts no further child, cancels the running ones, and waits for every child before it returns. The exit is `Defected` if a child defected (an `AggregateException` in input order for several), otherwise `Canceled` if the received token was canceled and a child was interrupted, otherwise the exit of the first child that ended without success, otherwise `Succeeded`. An unrequested cancellation exception of that first child is rethrown for the runtime to report as `UnattributedCancellationException`, and a cancellation callback that throws yields `Defected(ResourceReleaseException<TFailure, IReadOnlyList<TValue>>)` that keeps the traversal's exit.

### Changed

- `verify:push` is the acceptance entry and runs once on the content to be handed over; `verify` is for checking work in progress. `verify:push` now also runs the complete `EffectSystem.Testing.Tests` suite, which only `verify:full` ran before, and reuses its result while the test binaries are unchanged. `tiergate.json` keeps only the per-run limit of each entry.
- `mutation:select` and `mutation:full` start at the lowest CPU priority (`nice -n 19`), so they do not slow down verification on the same machine.

### Removed

- The `verify:full` entry (`regression-full`), which reran every test suite without the cache. Acceptance now runs every suite, so the rerun added no new result.

### Fixed

- The runtime, analyzer, and Testing API test results are no longer reused from the Nx cache after the test binaries change. The `build` target declared its outputs with a wildcard, which Nx does not hash for `dependentTasksOutputFiles`; it now names each test output directory literally, and `SelfAuditTests` checks that every such input is named by a dependency's outputs without a wildcard.
- `EffectSystem.Solution.targets` no longer fails a solution build with EFFSYS203 when the solution lists a project of the TypeModeling checkout. Such a project imports only `TypeModeling.Analysis.props`, which TYPMOD204 checks; EFFSYS203 already skipped it when a project referenced it, and now skips it in the solution list too.
- Canceling a long `Bind` chain, such as a loop that an effect writes by binding to itself, no longer takes memory and time proportional to the square of the chain's depth. A cancellation exception thrown in a `Try` body, or a cancellation that `Try`, `Sync`, `Access`, or the next step of a `Bind` observed before it started, was rethrown at every step of the chain and copied its growing stack trace each time, so canceling a chain about 10,000 steps deep exceeded 8 GB. The cancellation now travels up the chain as a value, and the exit, its attribution to the parent, the deadline, or `UnattributedCancellationException` with the original exception as `InnerException`, and the `ResourceUseOutcome<TFailure, TValue>.Threw` of a failed release are unchanged.

## [0.4.0] - 2026-11-16

### Added

- `EffectSystem.Analysis.props` attaches `EffectSystem.Analyzers` and `TypeModeling.Analyzers` to every C# project with one import from the consumer's `Directory.Build.props`, so a project no longer declares an analyzer reference of its own. It imports `TypeModeling.Analysis.props` from the adjacent `typemodeling-dotnet` checkout. The build fails with EFFSYS201 when the analyzer project is missing from the checkout and with EFFSYS202 when the analyzer is not among the project's analyzers; the TypeModeling props fail it with TYPMOD202 when `RunAnalyzers` or `RunAnalyzersDuringBuild` stops the analyzers.
- EFFSYS016 reports a setting that lowers or hides an EffectSystem diagnostic: a lower severity in `.editorconfig` or a global config, `NoWarn`, an unrestored `#pragma warning disable`, and an assembly-wide `SuppressMessage`. It is `NotConfigurable`, so `NoWarn`, `.editorconfig`, a ruleset, and `#pragma` cannot suppress it.
- `EffectSystem.Solution.targets` fails a solution build with EFFSYS203 before it builds anything, and names every C# project that `EffectSystem.Analysis.props` does not reach: a project of the solution that sets `ImportDirectoryBuildProps` to `false`, a project under a nested `Directory.Build.props` that does not import its parent, and every project when `ImportDirectoryBuildProps=false` is a global property. The check starts at the C# projects that the solution lists and follows their `ProjectReference` items, in each target framework that a project builds, through every project that the props reach, so a project that the solution does not list but that a listed project references, directly or through other projects, is checked too, and the error names it with the project that references it. A reference that only attaches an analyzer (`OutputItemType="Analyzer"`) is not followed, and neither is a project of the adjacent TypeModeling checkout, which the TypeModeling props reach. It imports `TypeModeling.Solution.targets` from the adjacent checkout, which fails the same projects with TYPMOD204. The solution imports it from a `Directory.Solution.targets`. A build of a single `.csproj` and a project that no listed project references are not checked.
- `EffectSystem.Analysis.Tests` builds repositories that import the props with each weakening in turn, and checks that the build fails with the diagnostic or error above. It runs in `verify-push` and `verify-full`.

### Changed

- The `verify` and `verify-push` time budgets are declared in `tiergate.json` at the repository root. The declaration file was renamed and its keys are unchanged.
- The adjacent `typemodeling-dotnet` checkout must be TypeModeling `v0.4.0`, because `EffectSystem.Analysis.props` and `EffectSystem.Solution.targets` import its `TypeModeling.Analysis.props` and `TypeModeling.Solution.targets`, which TypeModeling `v0.3.0` does not have. TypeModeling `v0.4.0` also makes TYPMOD204 follow the references that EFFSYS203 follows, and lets the closure check read a project that contract-generator emits.

### Removed

- The runtime analyzer attachment check is removed from `EffectSystem.Testing`: `EffectUsageDetector` in `EffectSystem.Testing.Attach`, with its tests. It was a detector for the attachment engine of `TypeModeling.Testing`, which no longer exists. A missing, stopped, or weakened analyzer is now a build error from `EffectSystem.Analysis.props`, `TypeModeling.Analysis.props`, EFFSYS016, and TYPMOD022. The closure and ledger checks are unchanged.

### Migration

1. Import `EffectSystem.Analysis.props` once from the `Directory.Build.props` that covers every project of the repository. It imports `TypeModeling.Analysis.props`, so do not import that file as well.
2. Remove the `EffectSystem.Analyzers` and `TypeModeling.Analyzers` `ProjectReference` items (`OutputItemType="Analyzer"`) from every project. Keep the `ProjectReference` to the runtime libraries.
3. Delete the test that calls `AnalyzerAttachmentConformance.ViolationsAsync` with `EffectUsageDetector`, with its requirement and its list of expected projects.
4. Build once, and build each configuration that you ship: the build judges the configuration it builds. Fix an EFFSYS201, EFFSYS202, EFFSYS016, TYPMOD201, TYPMOD202, TYPMOD203, or TYPMOD022 error by removing the cause it names.
5. A project that opts out of `Directory.Build.props` or has a nested `Directory.Build.props` that does not import its parent is not reached by the import. Add a `Directory.Solution.targets` that imports `EffectSystem.Solution.targets` so that the solution build fails with EFFSYS203 (TYPMOD204 for TypeModeling) for such a project.

## [0.3.0] - 2026-11-14

### Added

- EFFSYS014 rejects additional framework timeouts derived from a `Deadline` across non-test layers, including generated code. It follows reaching definitions, helper arguments and return values, member writes, and delegates with their actual invocation arguments and reassignments. Known callbacks that discard an input do not carry its origin into the result. Source-visible factories, record positional delegate properties, and user-defined operators and conversions preserve the same flow analysis. Only the runtime notification owner and an outer entry using its own `Deadline` and proven not to reach `EffectRuntime.Run` are exempt. That proof includes compiler-selected await continuations, foreach conversions and disposal, and using disposal with a proven receiver type. Custom async builders, unresolved dispatch, external calls, and framework members outside the explicit Run-free list withhold the exemption. Independent adapter limits remain legal; a clean build is not proof of whole-program conformance.
- EFFSYS015 rejects replacing a received `Deadline` in a downstream argument or rebuilding one from a relative duration through helpers and delegates. Every reaching definition must preserve the incoming value. A known callback can preserve it through its actual argument or capture; a constructed, `default`, `with`, `FromBudget`, or different value cannot. Missing nullable values, unrelated type-parameter values, unresolved callback results, unknown awaited results, and external operators and conversions do not establish identity.

### Changed

- Verification is split into acceptance entries `devenv shell verify` (T1) and `devenv shell verify-push` (T2), and the separate analysis entry `devenv shell verify-full` (T3). T2 includes the repository's `SelfAuditTests`; T3 runs the complete `EffectSystem.Testing.Tests` suite.
- Mutation analysis runs separately through `mutation-changed-lines` or `verify-full`, preserving raw reports and exit statuses. Surviving or uncovered mutants, scores, unclassified findings, and missing analysis are not commit, push, merge, or release gates.
- mutation-dotnet is built from the v0.4.1 release commit pinned in `devenv.yaml` instead of an adjacent checkout. `mutation-changed-lines` generates mutants only on changed lines, and the `changed-lines` command reports the undetected ones.
- Mutation testing runs with two workers to bound memory use on the workstation.
- The build fails on any method whose cognitive complexity (S3776) exceeds 15.
- The repository self-audit now ignores Git-excluded development-environment and build projects when checking the solution's project inventory.
- `EffectExit` and `SequentialIdFailure` are declared with TypeModeling's `[Closed]`. `SequentialId.Create` returns the TypeModeling `Result` whose cases are `Succeeded<T>` and `Failed<T>`, so callers match `result.Value` against those cases instead of the removed nested `Result<,>.Succeeded` and `Result<,>.Failed`.
- EFFSYS012 treats a class marked with `TypeModeling.Domain.ClosedAttribute` as a closed hierarchy. The removed `ClosedUnionAttribute` is no longer recognized.
- `EffectSystem.Testing` and `EffectSystem.Testing.Tests` reference Microsoft.CodeAnalysis.CSharp 5.9.0, the version `TypeModeling.Testing` requires. The analyzers stay on 4.14.0.
- Composing or running a `default(Effect)` throws the dedicated `UninitializedEffectException` instead of `InvalidOperationException`, and `EffectRuntime.Run` returns it as `Defected`.
- A failing `AcquireRelease` release no longer overwrites the outcome of the use. It returns `Defected` with the new `ResourceReleaseException<TFailure, TValue>`. Its typed `UseOutcome` distinguishes `ResourceUseOutcome<TFailure, TValue>.Returned` from `.Threw`, retaining the original exit or exception instance, including cancellation exceptions; `InnerException` retains the release exception. Match the type arguments from the `AcquireRelease` call, not from any later `Map` or `MapFailure`. A successful release returns the original exit or rethrows the original exception with its stack trace preserved.
- Execution now requires one absolute `Deadline`, an explicit `TimeProvider`, and an `IDeadlineDiagnostics` implementation. Construct `EffectRuntime` with all three dependencies and call `Run(effect, deadline, onDeadlineExceeded, cancellationToken)`. `Try` callbacks now receive `(requirements, deadline, cancellationToken)`; `AcquireRelease` release callbacks receive `(resource, deadline)` without a cancellation token.
- The relative `EffectTimeout.Timeout` combinator is removed. Create the boundary deadline once with `Deadline.FromBudget(timeProvider, budget)` or `new Deadline(at)` and pass it unchanged through the effect. Long deadlines use rearmed timer slices rather than a restricted validity range.
- Cancellation attribution belongs to the runtime: parent cancellation wins over deadline cancellation, the runtime's deadline maps to the caller's expected failure, and unrelated cancellation becomes `UnattributedCancellationException`. `Try` no longer replaces thrown cancellation exceptions with a canceled exit.
- Late cancellation or expiry does not replace a completed success, expected failure, or defect. Positive overrun is reported through `IDeadlineDiagnostics.RecordOverrun`; a throwing final clock observation or diagnostics sink produces `DeadlineDiagnosticsException<TFailure, TValue>`, retaining the original exit in `CompletedExit` and the observation or sink exception in `InnerException`.
- EFFSYS001 now rejects direct `TimeProvider.CreateTimer` and `ITimer.Change` calls from consumer Domain code. The library's deadline clock reads and timer scheduling have exact owner-method exemptions rather than a Domain-wide allowance.
- Parent cancellation now shares the deadline's runtime-owned notification source. Throwing effect callbacks no longer escape parent `Cancel`, `CancelAsync`, or `CancelAfter`, and their faults are retained with the original exit in `ResourceReleaseException<TFailure, TValue>`. Teardown stops the parent relay, joins notifications, and releases owned resources before returning; late parent cancellation does not notify a completed effect.

### Fixed

- EFFSYS008 no longer reports class instance fields and auto-properties assigned by every constructor before use or instance publication on all normal exits. Constructor delegation, record copy constructors, and generic field reads share the same proof. Missing branches, early returns, writes to another instance, use through a local function before assignment, and overridable setters remain unproven. A constructor assignment to a get-only auto-property remains a direct backing-field write, even when the getter is virtual.
- Initialization and deadline provenance now follow `break`, `continue`, `goto`, loop back edges, short-circuit expressions, and `finally` before pending returns and jumps. Skipped assignments no longer prove initialization, and values written later in a loop remain visible on the next iteration.
- Higher-order deadline analysis now keeps invocation arguments distinct from closure-creation bindings across composed helpers, nested factories, and curried callbacks. Captured results retain their origin, and unresolved returned delegates retain known argument origins without proving incoming-deadline identity.
- EFFSYS014's outer-entry exemption now follows the compiler-selected disposal member, the actual property accessors and increment operators, and the origin of awaited `ValueTask`-family values. Without origin proof, the exemption is withheld instead of trusting only the framework awaiter type.
- Reaching-value analysis now preserves both paths of `??=` when the target's null state is unresolved, and the state changes made before a call, constructor, or enumeration step throws. Constructor initialization and deadline-derived timeout checks no longer miss these paths; captured conditional assignments are included in the write index.
- `ValueTask` origin proof no longer treats an overwritten `ref` or `out` parameter as independent storage. Reading through a by-reference parameter or local withholds the outer-entry exemption even after an assignment of `default`; ordinary by-value copies and producers that do not read the alias remain provable.
- Native-call conformance now checks both accessors of a `??=` property target. A conditional extern setter is no longer missed when the getter has a different native primitive; an ordinary read still checks only the getter.
- Conditional assignments now preserve their expression results, member writes, and delegate targets through direct calls, helper arguments, and returned callbacks. `??` and `??=` use proven null state: a present value excludes the unevaluated right operand and its exception edges, while a null value keeps the replacement. Stored reads retain the non-null refinement of each copied nullable definition. Run-free proof excludes lambdas in a skipped right operand; unresolved targets, captured-local null state, and untracked writes remain conservative.
- Returned callbacks retain proven-null and proven-present actual arguments through flow-tracked local copies, forwarding helpers, source factories, and closure-creation bindings. A copied, unwritten captured parameter retains the call-time condition. A known-null argument selects the right operand's state changes, including writes to other locals, without an impossible skipped-assignment path.
- Loop references now use the shared reaching-definition analysis instead of merging every write in the enclosing body. A value reinitialized within each iteration no longer inherits a later write, while values carried across iterations remain tracked. Untracked writes and cross-function flows retain conservative handling.
- Reaching values now follow compiler-inserted disposal when `using` or `foreach` exits through `break`, `return`, or `goto`, including an inner `finally` and an outer disposal exception. Indexed array, string, and core-library span loops do not invent disposal paths. Iterator suspension retains both resumption and disposal paths.
- Declared the documented two-minute `verify` and fifteen-minute `verify-push` budgets in `verification-budget.json`, allowing the global pre-push hook to run the repository's verification entrypoint.
- Documented the restore prerequisite for initial setup and dependency changes before the `--no-restore` verification commands.

## [0.2.0] - 2026-08-25

### Added

- `WidenFailure`, which composes a never-failing `Effect<..., Never, TValue>` into an `Effect` with the consumer's failure type.
- `PurePolicyConformance`, which checks that consumer-defined comparison and value-conversion interfaces are implemented and used only within the allowed scope.

### Changed

- EFFSYS003, EFFSYS004, EFFSYS010, and EFFSYS012 no longer report interfaces used for enumeration, comparison, or synchronous value conversion as dependencies.
- EFFSYS010 no longer rejects `IOrderedEnumerable<T>` or .NET `IComparer<T>` implementations.
- The mutation-testing gate in `devenv shell verify` now runs [mutation-dotnet](../mutation-dotnet) instead of Stryker.NET.

## [0.1.0] - 2026-07-24

First release after becoming independent from tcs-ocr-beta.

### Added

- `Effect` and the execution API, expressing dependencies, failures, and success values as type parameters.
- Roslyn analyzers that check the usage rules of `Effect`.
- The Testing API that checks project structure the analyzers alone cannot confirm.
