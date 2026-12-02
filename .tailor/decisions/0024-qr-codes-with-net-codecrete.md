# 24. Render TOTP QR codes on the server with Net.Codecrete.QrCodeGenerator

Status: Accepted · 2026-12-02

## Context
Turning on TOTP shows a QR code that carries the `otpauth://` URI, which contains the account's authenticator
secret. The code must be generated without sending the secret to any third party and without adding a
browser-side dependency to every page. The server already holds the secret when it starts the enrollment.

## Decision
The Api renders the QR code with `Net.Codecrete.QrCodeGenerator` 3.2.1 (MIT, no dependencies) in
`TotpQrCode.RenderSvg`: error correction Medium, quiet zone of 4 modules, black on white. The enrollment
response carries it as a `data:image/svg+xml;base64,...` string that the page shows in an `<img>`, never through
`innerHTML`. The response is sent with `Cache-Control: no-store`.

## Alternatives
- QRCoder 1.9.0: rejected because it pulls System.Drawing.Common 6.0.0 into the dependency graph.
- Client-side qrcode-generator 2.0.4: rejected because it adds a browser dependency and runs the secret through
  more front-end code; the secret reaches the browser anyway, so the server-side choice keeps one place that
  handles it.

## Consequences
- The secret reaches the browser either way, through the QR code and through the manual key shown for people
  who cannot scan. It is never logged, e-mailed or audited.
- One new NuGet dependency, pinned in `Directory.Packages.props` and the lock files.
- The QR content is deterministic for a given input, which keeps tests simple.

## Supply-chain audit
The Trail of Bits supply-chain-risk-auditor does not support NuGet, so the audit was done by hand, with the
user's approval:

- nuget.org: version 3.2.1 is the latest of 19, published 2026-09-07, license MIT, owner manuelbl, about 7.4
  million downloads, no dependencies.
- Repository manuelbl/QrCodeGenerator is active; last push 2026-09-07.
- osv.dev API query for the package returned no advisories.
- `osv-scanner` on the four `packages.lock.json` files after adding the package: no issues found.
