# 3. Build a modular monolith with vertical slices

Status: Accepted · 2026-12-01

## Context
The template must stay understandable by humans as features accumulate, run on a single VPS and be cheap to
operate, while keeping boundaries clear enough for adopters to grow it.

## Decision
One solution with two deployables, Api and Worker, over a shared Core, composed by the AppHost. Code is
organized in vertical slices `Features/<area>/<capability>/<operation>`. Core has the roots `Features`,
`Infrastructure` and `Shared`; Api mirrors the slices for its endpoints. Slice internals are `internal`.
Tests mirror the same structure in a single project.

## Alternatives
- Clean Architecture layers: rejected because horizontal layers scatter one operation across many folders.
- Microservices: rejected as disproportionate for the reference volume and a single VPS.

## Consequences
- An operation is read and changed in one place.
- Boundaries between areas are enforced by visibility and by the readability review.
