---
name: angular-style
description: Style rules for TypeScript, HTML and SCSS/CSS in the Angular project. Use when writing or reviewing any Angular code, templates, styles or tests, and when configuring Prettier, ESLint or the TypeScript compiler.
---

# Angular style

Level 2 style skill. It complements `angular-developer` (technology skill) and does not repeat it.

## Rules in short

- Files are hyphenated and named after the main identifier, without role suffix (`user-profile.ts`, class `UserProfile`); component `.ts`, `.html` and `.css` share one base name; tests are `*.spec.ts` beside the code. If the project already uses suffixes, stay consistent.
- Organize by feature, never by file type; one concept per file; no `utils.ts` or `helpers.ts`.
- `inject()`, signal `input()`/`output()`/`model()`, `OnPush`, host metadata, `@if`/`@for` (with `track`)/`@switch`, `[class.x]`/`[style.x]` bindings, Signal Forms.
- `protected` for template-only members, `readonly` for injected and Angular-initialized members; Angular members first.
- Handlers named for the action, short lifecycle hooks, early returns, blank lines between blocks, full names. No comments at all in TypeScript, HTML, SCSS or tests: the frontend exposes no API documented in Scalar, so the project rule leaves no exception.
- No `::ng-deep`, no `any`, no warnings.
- Tests query by role or use harnesses.

## Contents

- `formatter/` : `.editorconfig`, `.prettierrc` (Angular CLI 22.3 templates, changes need user authorization) and README.
- `analyzers/` : `eslint.config.js`, `tsconfig.strict.json`, README. Every rule is an error.
- `idioms.md` : avoid / prefer pairs with sources.
- `references.md` : guides and owner repositories.
- `SOURCE.md` : origin, owners, versions.

## Tooling updates (2026-12-18)

- **ESLint 10.17.0**: `eslint --fix` no longer mutates code for rules suppressed in the suppressions config; faster flat-config merging, scope analysis, and token indexing.
- **Prettier 3.10.3** and **typescript-eslint 8.76.0**: patch stability releases with no rule or formatting contract changes.

## References

- [Angular Style Guide & Best Practices](https://angular.dev/style-guide) — Version: Angular 22.3.4 — Verified: 2026-12-18
- [Angular CLI Lint & Compiler Options](https://angular.dev/reference/configs/angular-compiler-options) — Version: Angular CLI 22.3.2 — Verified: 2026-12-01
- [ESLint Releases (v10.17.0)](https://eslint.org/blog/) — Version: ESLint 10.17.0 — Verified: 2026-12-18
- [typescript-eslint Shared Configs](https://typescript-eslint.io/users/configs) — Version: typescript-eslint 8.76.0 — Verified: 2026-12-18
- [Prettier Options & Releases (v3.10.3)](https://prettier.io/docs/options) — Version: Prettier 3.10.3 — Verified: 2026-12-18
- [angular-eslint](https://github.com/angular-eslint/angular-eslint) — Version: 22.8.0 — Verified: 2026-12-01
