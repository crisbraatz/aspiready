# Source

- **Origin**: https://github.com/scalar/scalar (skill `.agents/skills/scalar-api-reference`)
- **Owner**: Scalar
- **License**: MIT (see `LICENSE`)
- **Pinned commit**: c21a66e2880bb87fc7ee32140a6184c53fcbe6a8
- **Date**: 2026-12-01
- **Stack version verified**: `Scalar.AspNetCore` `3.5.2` (verified `2026-12-18` against https://github.com/scalar/scalar and https://www.nuget.org/packages/Scalar.AspNetCore — native .NET 10 OpenAPI 3.1 support and upstream frontend sync)
- **Generated**: false

## Project precedence

- Scalar is served by `Scalar.AspNetCore` 3.5.2 with local assets (no CDN); the unpinned CDN HTML example
  does not apply.
- Route `/api/docs`, enabled only where `ApiReference:Enabled` is true (local and staging), with a
  route-specific CSP. Never enable `persistAuth`.
