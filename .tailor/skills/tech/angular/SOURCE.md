# Source

- **Origin**: https://github.com/angular/skills (skill `angular-developer`)
- **Owner**: Google (angular organization)
- **License**: MIT per the skill frontmatter ("Copyright 2026 Google LLC"); the repository has no LICENSE
  file at the pinned commit, so `LICENSE` is copied from angular/angular at the commit the skill was
  generated from (99535e17870888c4060674cd5f9d1c49cc46e7b7).
- **Pinned commit**: cc8825d628a800d87cab7d7c7971f9d7f5d5c259
- **Date**: 2026-12-01
- **Stack version verified**: Angular `22.3.4` (`@angular/cli` / `@angular/build` `22.3.2`, verified `2026-12-18` against https://angular.dev and https://github.com/angular/angular/blob/main/CHANGELOG.md — patch stability release; Signal Forms, Resource APIs, and `OnPush` default stable)
- **Generated**: false

## Excluded

- `references/mcp.md` (Angular MCP server configuration launched with `npx -y`).

## Local modifications

- `angular-developer/SKILL.md`: removed the single line linking to `references/mcp.md`.

## Project precedence

- Forms use Signal Forms, as this skill recommends.
- End-to-end tests use Playwright directly (`@playwright/test`), not the community schematic mentioned in
  `references/e2e-testing.md`.
- Internationalization uses `@angular/localize`, which this skill does not cover.
