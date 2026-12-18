# Source

- **Origin**: https://github.com/valkey-io/valkey-skills (skill `skills/valkey`)
- **Owner**: Valkey project (CODEOWNERS: @valkey-io/core-team, @valkey-io/skills-maintainers)
- **License**: BSD-3-Clause (see `LICENSE`, copied from `COPYING`)
- **Pinned commit**: c7f563970ae4702d1c83c9da27ac8cdbca15fa7b
- **Date**: 2026-12-01
- **Stack version verified**: Valkey `9.2.2` (verified `2026-12-18` against https://github.com/valkey-io/valkey/releases — security release fixing CVE-2026-125939 through CVE-2026-125947)
- **Generated**: false

## Included

The whole `skills/valkey` folder (router `SKILL.md` and 32 reference files). Repository governance files
are not included.

## Project precedence

- Clients use StackExchange.Redis `3.5.15` and Microsoft.Extensions.Caching.Hybrid (`10.11.1`, approved) on
  .NET 10; single Valkey `9.2.2` instance (cluster references apply only if an adopter scales out).
