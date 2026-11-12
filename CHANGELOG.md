# Changelog

All notable changes to this project will be documented in this file.

The format is based on [Keep a Changelog](https://keepachangelog.com/),
and this project adheres to [Semantic Versioning](https://semver.org/).

## [Unreleased]

### Changed

- Verification is split by time budget into `devenv shell verify` (T1), `devenv shell verify-push` (T2), and `devenv shell verify-full` (T3). The `EffectSystem.Testing.Tests` suite runs in `verify-full`.
- Mutation testing gates `verify-push` on the lines changed since the push base, fails on any surviving or uncovered mutant, and covers the analyzers and the Testing API as well as the runtime. The mutation-score threshold is removed, and the full run moves to `verify-full`, which is not a gate.
- mutation-dotnet is built from the v0.4.1 release commit pinned in `devenv.yaml` instead of an adjacent checkout. `verify-push` generates mutants only on changed lines, and the `changed-lines` command selects the undetected ones.
- Mutation testing runs with two workers to bound memory use on the workstation.
- The build fails on any method whose cognitive complexity (S3776) exceeds 15.
- The repository self-audit now ignores Git-excluded development-environment and build projects when checking the solution's project inventory.
- `EffectExit` and `SequentialIdFailure` are declared with TypeModeling's `[Closed]`. `SequentialId.Create` returns the TypeModeling `Result` whose cases are `Succeeded<T>` and `Failed<T>`, so callers match `result.Value` against those cases instead of the removed nested `Result<,>.Succeeded` and `Result<,>.Failed`.
- EFFSYS012 treats a class marked with `TypeModeling.Domain.ClosedAttribute` as a closed hierarchy. The removed `ClosedUnionAttribute` is no longer recognized.
- `EffectSystem.Testing` and `EffectSystem.Testing.Tests` reference Microsoft.CodeAnalysis.CSharp 5.9.0, the version `TypeModeling.Testing` requires. The analyzers stay on 4.14.0.
- Composing or running a `default(Effect)` throws the dedicated `UninitializedEffectException` instead of `InvalidOperationException`, and `EffectRuntime.Run` returns it as `Defected`.
- A failing `AcquireRelease` release no longer overwrites the outcome of the use. It returns `Defected` with the new `ResourceReleaseException<TFailure, TValue>`. Its typed `UseOutcome` distinguishes `ResourceUseOutcome<TFailure, TValue>.Returned` from `.Threw`, retaining the original exit or exception instance, including cancellation exceptions; `InnerException` retains the release exception. Match the type arguments from the `AcquireRelease` call, not from any later `Map` or `MapFailure`. A successful release returns the original exit or rethrows the original exception with its stack trace preserved.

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
