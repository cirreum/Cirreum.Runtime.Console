# Changelog

All notable changes to **Cirreum.Runtime.Console** are documented in this file.

The format is based on [Keep a Changelog](https://keepachangelog.com/en/1.1.0/),
and this project adheres to [Semantic Versioning](https://semver.org/spec/v2.0.0.html).

For detailed migration steps on major version bumps, see the per-version migration
guides linked at the bottom of each entry.

---

## [Unreleased]

## [1.1.0] - 2026-12-14

### Added

- The package adds global usings to the consuming application for `Cirreum.Runtime`,
  `Microsoft.Extensions.Configuration`, `Microsoft.Extensions.DependencyInjection`,
  `Microsoft.Extensions.Hosting` and `Microsoft.Extensions.Logging`, so `Program.cs` needs no `using` for
  `DomainApplication`, the builder or its extension methods. They take effect when the application
  has `ImplicitUsings` enabled.

## [1.0.0] - 2026-12-14

### Added

- Initial release: the Cirreum runtime for console applications.
  - `DomainApplication.CreateBuilder(args)` over the .NET generic host, with
    `DomainRuntimeType.Console`: domain registration, Conductor dispatch, authorization, the
    startup pipeline, deferred-log validation and OpenTelemetry (OTLP and Azure Monitor
    exporters, bound from `Cirreum:Diagnostics`). No ASP.NET Core dependency.
  - `RunAsync()` runs the application until it is stopped.
  - `RunAsync(work)` starts the application, runs the work inside a host invocation, stops the
    application and returns the work's exit code.
  - `MapCommand<TOperation>` and `MapCommand<TOperation, TResult>` map a command-line verb to an
    operation; `RunAsync(args)` runs the verb named on the command line. Options are taken from
    the operation's constructor parameters and settable properties. `WithRoles` sets the roles
    a verb runs with.
  - `ConsoleExitCodes`: `0` success, `1` failure, `2` input that was rejected.
  - Console log output goes to standard error; standard output carries only a command's result.
