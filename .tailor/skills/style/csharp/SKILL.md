---
name: csharp-style
description: C# and .NET style guide for this repository, enforced by the build. Use when writing, changing or reviewing any C# code (endpoints, services, tests, configuration of analyzers or .editorconfig) in this repository.
---

# C# style

Style for every C# file, following Microsoft's conventions and the code of dotnet/aspnetcore and dotnet/aspire.
The build enforces it: formatting and style rules fail the build as errors, and so does any other warning.

## Where things are

| Need | File |
|---|---|
| Formatter and style rules (EditorConfig) | `formatter/.editorconfig` (goes to the repository root) |
| MSBuild analyzer settings and the analyzer package | `analyzers/Directory.Build.props`, explained in `analyzers/README.md` |
| Avoid / prefer code pairs with sources | `idioms.md` |
| Official guides and owner repositories | `references.md` |
| Origin, version and regeneration notes | `SOURCE.md` |

## Rules in short

- Explicit types, no `var` (anonymous types and LINQ projections excepted). Braces always. Allman braces, one statement per line.
- File-scoped namespaces; usings outside the namespace, `System` first.
- One type per file, file name = type name. `sealed` unless designed for inheritance.
- Primary constructors for dependency injection. Records for DTOs. Collection expressions. Pattern matching.
- Early returns and guard clauses; a blank line between logical blocks; short methods.
- Names: no abbreviations; `_camelCase` private fields, `s_camelCase` private static fields, PascalCase constants and public members; `I` and `T` prefixes.
- Member order: constants, static fields, fields, constructors, properties, methods.
- `Async` suffix and `CancellationToken` propagated to every awaited call; `TimeProvider` instead of `DateTime.Now`/`UtcNow`.
- Minimal APIs: `TypedResults`, `Results<T1, T2>` return types, `ProblemDetails` for errors.
- No comments anywhere in code, in any project (Core, Api, Worker, Tests, AppHost). The only exception is XML documentation on Minimal API endpoint handlers and Api request/response contracts, because it becomes the OpenAPI description shown in Scalar. No commented-out or dead code.

## Rules for working with this skill

- Never edit `.editorconfig` or `Directory.Build.props` without explicit user authorization. This includes disabling a rule, lowering a severity,
  adding `#pragma warning disable`, `[SuppressMessage]` or `NoWarn`. Fix the code instead.
- The template part of `formatter/.editorconfig` is the SDK's `dotnet new editorconfig` output, kept byte-identical. Project policy lives below the
  banner `# ==== Project policy (aspiready) ====`.
- When the owner's repositories and the template disagree (for example `var`), the template wins.
- Run `dotnet build` (it runs style and analyzer rules) and `dotnet format --verify-no-changes` before finishing a task.

## References

- [Microsoft Learn — C# Coding Conventions & Identifier Names](https://learn.microsoft.com/en-us/dotnet/csharp/fundamentals/coding-style/coding-conventions) — Version: .NET 10 / C# 14 — Verified: 2026-12-01
- [Microsoft Learn — .NET Code Analysis Style Rules & Configuration](https://learn.microsoft.com/en-us/dotnet/fundamentals/code-analysis/style-rules/) — Version: .NET 10.0.16 — Verified: 2026-12-01
- [Microsoft Learn — Minimal APIs Responses](https://learn.microsoft.com/en-us/aspnet/core/fundamentals/minimal-apis/responses) — Version: ASP.NET Core 10 — Verified: 2026-12-01
- [Meziantou.Analyzer (NuGet & GitHub)](https://github.com/meziantou/Meziantou.Analyzer) — Version: 3.0.357 (patch analyzer/code-fix refinements) — Verified: 2026-12-18
