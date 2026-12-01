# 15. Use Angular 22 with Material and Tailwind

Status: Accepted · 2026-12-01

## Context
The web app needs an accessible component base, a brand-driven theme and fast layout work.

## Decision
Angular 22.3.0 (standalone, signals, zoneless, `@angular/build`), Angular Material and CDK 22.3.0 with M3
tokens derived from the brand, Tailwind CSS 4.3.5 for layout, spacing and responsive rules (preflight in a
layer, colors from theme CSS variables), TypeScript 6.0.3 and Node.js 26 LTS. Fonts are self-hosted Plus
Jakarta Sans and JetBrains Mono.

## Alternatives
- Other component libraries: rejected for weaker accessibility guarantees.
- Material alone without Tailwind: rejected for layout productivity.

## Consequences
- Two styling systems must stay layered correctly (checked in the first screens).
- Colors always come from theme variables, never hard-coded.
