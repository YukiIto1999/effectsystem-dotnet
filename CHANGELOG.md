# Changelog

All notable changes to this project will be documented in this file.

The format is based on [Keep a Changelog](https://keepachangelog.com/),
and this project adheres to [Semantic Versioning](https://semver.org/).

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
