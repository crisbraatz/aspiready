# Source

- **Origin**: https://github.com/dotnet/skills
- **Owner**: .NET Foundation / Microsoft (dotnet organization)
- **License**: MIT (see `LICENSE`)
- **Pinned commit**: 9eaf7c5a06c28df63e70268ea9c9363c20a7ca04
- **Date**: 2026-12-01
- **Stack version**: .NET SDK `10.0.405` / runtime `10.0.16` (LTS), `xunit.v3.mtp-v2` `4.0.4`
- **Generated**: false

## Included skills

| Skill | Upstream path |
|---|---|
| dotnet-webapi | plugins/dotnet-aspnetcore/skills/dotnet-webapi |
| optimizing-ef-core-queries | plugins/dotnet-data/skills/optimizing-ef-core-queries |
| run-tests, filter-syntax, platform-detection, assertion-quality, test-anti-patterns, test-smell-detection, test-tagging, scaffold-dotnet-test-project, detect-static-dependencies | plugins/dotnet-test/skills/<name> |

## Excluded

- `plugins/dotnet-test/agents/` (subagents with broad edit and execute tools).
- Skills that orchestrate those agents or install tools at runtime (code-testing*, coverage-analysis,
  find-untested-sources, crap-score, test-gap-analysis and related), MSTest-only skills and non-.NET
  language extensions.

## Local modifications

- `run-tests/SKILL.md` and `scaffold-dotnet-test-project/SKILL.md`: removed the "Repository overlay"
  section and the `binding: optional-overlay` metadata, so no repository file is loaded as instructions.
