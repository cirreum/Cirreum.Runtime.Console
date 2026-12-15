# Cirreum.Runtime.Console

[![NuGet Version](https://img.shields.io/nuget/v/Cirreum.Runtime.Console.svg?style=flat-square&labelColor=1F1F1F&color=003D8F)](https://www.nuget.org/packages/Cirreum.Runtime.Console/)
[![NuGet Downloads](https://img.shields.io/nuget/dt/Cirreum.Runtime.Console.svg?style=flat-square&labelColor=1F1F1F&color=003D8F)](https://www.nuget.org/packages/Cirreum.Runtime.Console/)
[![GitHub Release](https://img.shields.io/github/v/release/cirreum/Cirreum.Runtime.Console?style=flat-square&labelColor=1F1F1F&color=FF3B2E)](https://github.com/cirreum/Cirreum.Runtime.Console/releases)
[![License](https://img.shields.io/badge/license-MIT-F2F2F2?style=flat-square&labelColor=1F1F1F)](https://github.com/cirreum/Cirreum.Runtime.Console/blob/main/LICENSE)
[![.NET](https://img.shields.io/badge/.NET-10.0-003D8F?style=flat-square&labelColor=1F1F1F)](https://dotnet.microsoft.com/)

**The Cirreum runtime for headless .NET applications**

## Overview

**Cirreum.Runtime.Console** hosts a Cirreum application that has no HTTP surface: a job host, a daemon, a migration or maintenance tool. It is a trusted, server-side process that runs its work as the host itself.

## Features

- **`DomainApplication.CreateBuilder(args)`** over the .NET generic host: domain registration, Conductor dispatch, validation, authorization, the startup pipeline, deferred-log validation and OpenTelemetry, with no ASP.NET Core
- **Runs as the host**: work runs inside a host invocation, as a machine subject named for the application, with the roles it is given
- **Three ways to run**: until stopped, once, or the command named on the command line
- **Verbs mapped to operations**: a verb's options come from the operation's own constructor parameters and properties
- **Made for automation**: standard output carries only the result, every log line goes to standard error, and the exit code reports the outcome

## Usage

The package adds global usings for `Cirreum.Runtime` and the `Microsoft.Extensions` configuration, dependency injection, hosting and logging namespaces, so `Program.cs` needs no `using` for the builder. They apply when the project has `ImplicitUsings` enabled.

### Run until stopped

For a job host or daemon built from hosted services.

```csharp
var builder = DomainApplication.CreateBuilder(args);
builder.Services.AddHostedService<JobPump>();

await using var app = builder.Build<Marker>();
await app.RunAsync();
```

### Run once

The work receives a host invocation and returns the exit code.

```csharp
await using var app = builder.Build<Marker>();

return await app.RunAsync(async (invocation, cancellationToken) => {
    var dispatcher = invocation.Services.GetRequiredService<IDispatcher>();
    var result = await dispatcher.DispatchAsync(new RebuildIndex(), cancellationToken);
    return result.IsSuccess ? ConsoleExitCodes.Success : ConsoleExitCodes.Failure;
});
```

### Run a command

```csharp
await using var app = builder.Build<Marker>();

app.MapCommand<RebuildIndex>("rebuild-index", "Rebuilds the search index");
app.MapCommand<ImportRaces, ImportSummary>("import-races", "Imports a results file");

return await app.RunAsync(args);
```

```text
jobs import-races --file-path results.csv --batch-size 500
```

The verb is parsed, the application is started, the operation is bound from the options and dispatched through Conductor inside a host invocation, and the application is stopped. A command line that does not parse never starts the application.

#### Options

| Member | Option |
|---|---|
| Constructor parameter or settable property `BatchSize` | `--batch-size` |
| Constructor parameter with no default, not nullable | required |
| `required` property | required |
| `bool` | a switch: `--dry-run` |
| Array or list | repeat the option, or give several values |
| `[Description("...")]` | the help text |

Strings, numbers, booleans, enums, `Guid`, `Uri` and the date and time types can be given on a command line, with their nullable forms and collections of them. A constructor parameter or `required` property of any other type cannot be mapped, and `MapCommand` throws. Other properties of such types are left out.

#### Output and exit codes

| Outcome | Standard output | Exit code |
|---|---|---|
| Success | The result value as JSON, or the `report` line | `0` |
| Failed result, or an unhandled exception | | `1` |
| Arguments that do not parse, or a validation failure | | `2` |

Errors are written to standard error.

#### Roles

A command runs with the roles bound from `Cirreum:Invocation:Host:DefaultRoles`, none by default. A verb can name its own:

```csharp
app.MapCommand<PurgeTenant>("purge-tenant").WithRoles("app:system");
```

### Runtime Extensions

Persistence, storage, secrets, messaging and communications register on this builder as they do on the server's. Their extension methods are in the `Cirreum.Runtime` namespace, the same one `DomainApplication` is in:

```csharp
builder.AddPersistence();
```

## Documentation


## Contribution Guidelines

1. **Be conservative with new abstractions**  
   The API surface must remain stable and meaningful.

2. **Limit dependency expansion**  
   Only add foundational, version-stable dependencies.

3. **Favor additive, non-breaking changes**  
   Breaking changes ripple through the entire ecosystem.

4. **Include thorough unit tests**  
   All primitives and patterns should be independently testable.

5. **Document architectural decisions**  
   Context and reasoning should be clear for future maintainers.

6. **Follow .NET conventions**  
   Use established patterns from Microsoft.Extensions.* libraries.

## Versioning

Cirreum.Runtime.Console follows [Semantic Versioning](https://semver.org/):

- **Major** - Breaking API changes
- **Minor** - New features, backward compatible
- **Patch** - Bug fixes, backward compatible

## License

This project is licensed under the MIT License - see the [LICENSE](LICENSE) file for details.

---

**Cirreum Foundation Framework**  
*Layered simplicity for modern .NET*