# 23. Add WolverineFx.RuntimeCompilation and generate handler code at startup

Status: Accepted · 2026-12-01

## Context
Wolverine 6 no longer includes the Roslyn based runtime code generator in the core package. Handler adapter
classes are either compiled at startup (dynamic mode) or generated ahead of time and committed or built into
the assembly (static mode). The first feature introduced the first real handlers and needs one of the two.

## Decision
Reference `WolverineFx.RuntimeCompilation` 6.66.1 from `Aspiready.Core`, in the same version as the rest of
the Wolverine family, and set `CodeGeneration.TypeLoadMode = TypeLoadMode.Dynamic` in the shared messaging
setup used by the Api and the Worker. Handler code is generated and compiled by Roslyn when each host
starts. Nothing generated is committed to the repository.

## Alternatives
- Static code generation (`TypeLoadMode.Static` with `codegen write`): rejected for now because it adds a
  generation step and a generated source folder to every handler change; it remains possible later without
  changing handlers.
- Replacing Wolverine with a library without code generation: rejected, ADR 0007 stands.

## Consequences
- The Api and Worker images carry the Roslyn assemblies, so they are larger and start more slowly.
- Startup compiles every handler, so a handler that cannot be compiled fails at startup (and in the
  integration tests), not at the first message.
- Switching to static mode later is a configuration and build change only.
