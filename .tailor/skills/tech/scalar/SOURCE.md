# Source

- **Origin**: https://github.com/scalar/scalar (skill `.agents/skills/scalar-api-reference`)
- **Owner**: Scalar
- **License**: MIT (see `LICENSE`)
- **Pinned commit**: c21a66e2880bb87fc7ee32140a6184c53fcbe6a8
- **Date**: 2026-12-01
- **Generated**: false

## Project precedence

- Scalar is served by `Scalar.AspNetCore` 3.4.0 with local assets (no CDN); the unpinned CDN HTML example
  does not apply.
- Route `/api/docs`, enabled only where `ApiReference:Enabled` is true (local and staging), with a
  route-specific CSP. Never enable `persistAuth`.
