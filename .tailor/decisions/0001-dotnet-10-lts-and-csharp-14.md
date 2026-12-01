# 1. Use .NET 10 LTS and C# 14

Status: Accepted · 2026-12-01

## Context
The backend needs a runtime that is supported for the life of a public template that other people adopt.
Both .NET 10 (LTS) and .NET 11 (STS) reach end of support on 2028-11-14. The messaging library chosen for
the project (Wolverine 6.66.1) and its Entity Framework Core integration target .NET 10 in their stable
releases, and the other dependencies have stable builds for it.

## Decision
Target .NET 10 LTS (SDK 10.0.404, runtime 10.0.15), C# 14, ASP.NET Core 10 and EF Core 10. `global.json`
pins the SDK with `rollForward: latestFeature`, and all projects target `net10.0`.

## Alternatives
- .NET 11 STS with C# 15: rejected because the messaging stack has no stable release for it.
- Staying on the previous LTS: rejected because it offers a shorter support window than .NET 10.

## Consequences
- Every package version is chosen from the stable releases that support `net10.0`.
- Adopters get a long-supported runtime and a predictable base image (`10.0.15-noble-chiseled`).
