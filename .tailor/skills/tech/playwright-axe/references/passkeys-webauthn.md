# Passkeys (WebAuthn), setup project, TOTP

Sources: https://playwright.dev/docs/api/class-credentials, https://playwright.dev/docs/api/class-browsercontext, https://playwright.dev/docs/release-notes (1.61, 1.62, 1.64), https://playwright.dev/docs/api/class-cdpsession, https://chromedevtools.github.io/devtools-protocol/tot/WebAuthn/ (domain definition read from the protocol source `pdl/domains/WebAuthn.pdl` of the same project, because the viewer page is a client-side redirect).

## Key finding: use Playwright's native virtual authenticator first

Since Playwright 1.61 there is `browserContext.credentials` (class `Credentials`): a virtual WebAuthn authenticator per context that answers `navigator.credentials.create()` and `get()`. No CDP needed. Browser support: the Credentials page does not state it **(uncertain)**; assume Chromium and verify for other browsers before using them.

| API | Since | Purpose |
|---|---|---|
| `credentials.install()` | 1.61 | Override `navigator.credentials.create/get` on all current and future pages. Call before the page first accesses `navigator.credentials`. |
| `credentials.create(rpId, { id?, userHandle?, privateKey?, publicKey?, signCount? })` | 1.61 (`signCount` 1.64) | Seed a credential (keys base64url, PKCS#8 private, SPKI public). With only `rpId` it generates an ECDSA P-256 discoverable credential. |
| `credentials.get({ id?, rpId? })` | 1.61 | List credentials held, including ones the page registered itself. Returns `id, rpId, userHandle, privateKey, publicKey, signCount`. |
| `credentials.delete(id)` | 1.61 | Remove one credential. |
| `context.storageState({ path, credentials: true })` | 1.62 | Include virtual passkeys; restoring such state installs the virtual authenticator automatically and blocks real authenticators in that context. |

Not stated in the docs read: whether `credentials` reports user verification as performed. Our app requires user verification, so the first sign-in test must prove it works; if it does not, use the CDP fallback below.

### Register once in a setup project

```ts
// e2e/setup/auth.setup.ts
import { test as setup, expect } from '@playwright/test';
import { totp } from '../fixtures/totp';

const authFile = '.auth/user.json';

setup('register passkey and sign in', async ({ page, context, baseURL }) => {
  await context.credentials.install();

  await page.goto('/en/');
  // Drive the real UI. Names below are placeholders: use the app's actual accessible names.
  await page.getByRole('link', { name: 'Sign up' }).click();
  await page.getByLabel('Email').fill(process.env.E2E_USER_EMAIL!);
  await page.getByRole('button', { name: 'Create passkey' }).click();

  // Optional second factor after the passkey, if the test user enrolled TOTP
  const code = page.getByLabel('Authentication code');
  if (await code.isVisible()) {
    await code.fill(totp(process.env.E2E_TOTP_SECRET!));
    await page.getByRole('button', { name: 'Verify' }).click();
  }

  await page.waitForURL('**/en/dashboard');          // final URL, so redirect cookies exist
  await expect(page.getByRole('button', { name: 'Account menu' })).toBeVisible();

  await context.storageState({ path: authFile, credentials: true });
});
```

Caveat: `if (await code.isVisible())` is an instant check, not a wait. Prefer a deterministic test user: if the user always has TOTP, always fill it; if never, never. Branching on UI state hides regressions.

Reuse: projects set `storageState: '.auth/user.json'` (see configuration.md). A context created from that state has the passkey installed, so later tests can sign in again through the UI after `signOut` without re-registering.

### Alternative: seed a known credential (when the backend can be provisioned)

```ts
const context = await browser.newContext();
await context.credentials.create('localhost', { id, userHandle, privateKey, publicKey });
await context.credentials.install();
```
Use when the test environment seeds a user with a known public key. The server-side `signCount` must be compatible (`signCount` option, 1.64, continues from the counter the relying party saw).

### Sign out and sign in again in a spec

```ts
test('passkey sign-in', async ({ page }) => {
  await page.goto('/en/');
  await page.getByRole('button', { name: 'Sign in with passkey' }).click();
  await expect(page.getByRole('heading', { name: 'Dashboard' })).toBeVisible();
});
```
For a "fresh browser, not signed in" test use `test.use({ storageState: { cookies: [], origins: [] } })` (documented) and `context.credentials.install()` plus a seeded credential.

## Fallback: CDP WebAuthn domain (Chromium only)

`browserContext.newCDPSession(page)` (since 1.11) returns a `CDPSession`; only Chromium-based browsers support it. `CDPSession.send(method, params?, options?)` and `detach()`. The CDP WebAuthn domain is marked **experimental**.

Commands (from the domain definition): `enable({ enableUI? })`, `disable`, `addVirtualAuthenticator({ options }) -> { authenticatorId }`, `removeVirtualAuthenticator`, `addCredential`, `getCredential`, `getCredentials`, `removeCredential`, `clearCredentials`, `setUserVerified({ authenticatorId, isUserVerified })`, `setAutomaticPresenceSimulation({ authenticatorId, enabled })`, `setResponseOverrideBits`, `setCredentialProperties`. Events: `credentialAdded`, `credentialDeleted`, `credentialUpdated`, `credentialAsserted`.

`VirtualAuthenticatorOptions`: `protocol` (`u2f` | `ctap2`), `ctap2Version?` (`ctap2_0` | `ctap2_1` | `ctap2_2`), `transport` (`usb` | `nfc` | `ble` | `cable` | `hybrid` | `smart-card` | `internal`), `hasResidentKey?`, `hasUserVerification?`, `hasLargeBlob?`, `automaticPresenceSimulation?`, `isUserVerified?` and further optional capability flags.

```ts
const client = await context.newCDPSession(page);
await client.send('WebAuthn.enable');
const { authenticatorId } = await client.send('WebAuthn.addVirtualAuthenticator', {
  options: {
    protocol: 'ctap2',
    ctap2Version: 'ctap2_1',
    transport: 'internal',
    hasResidentKey: true,          // discoverable credentials (passkeys)
    hasUserVerification: true,     // the app requires UV
    isUserVerified: true,          // the authenticator reports UV as done
    automaticPresenceSimulation: true,
  },
});
// ...drive the UI...
const { credentials } = await client.send('WebAuthn.getCredentials', { authenticatorId });
await client.send('WebAuthn.removeVirtualAuthenticator', { authenticatorId });
await client.detach();
```

Limits of the fallback: the authenticator lives in the CDP session/page target and is lost with it; CDP state is not stored by `storageState`, so persist credentials yourself (`getCredentials` -> file -> `addCredential`, `Credential` fields: `credentialId`, `isResidentCredential`, `rpId`, `privateKey`, `userHandle`, `signCount`; binary values are base64 strings over the wire **(uncertain: encoding not stated in the page text read)**). Treat that file as a secret and gitignore it. Open question for CDP: whether a new page in the same context needs its own session **(uncertain)**.

## TOTP in tests (RFC 6238)

Use a test-only secret from `E2E_TOTP_SECRET` (the test user is enrolled with it by the seed or setup). No dependency is needed: implement with Node `crypto`. If the team prefers a library (for example `otplib`), that is a new dependency and needs approval; the helper below is small enough that it is not recommended.

```ts
// e2e/fixtures/totp.ts
import { createHmac } from 'node:crypto';

const ALPHABET = 'ABCDEFGHIJKLMNOPQRSTUVWXYZ234567';

function base32Decode(input: string): Buffer {
  const clean = input.replace(/=+$/, '').replace(/\s+/g, '').toUpperCase();
  let bits = 0;
  let value = 0;
  const out: number[] = [];
  for (const char of clean) {
    const index = ALPHABET.indexOf(char);
    if (index < 0) throw new Error('Invalid base32 character in TOTP secret');
    value = (value << 5) | index;
    bits += 5;
    if (bits >= 8) {
      out.push((value >>> (bits - 8)) & 0xff);
      bits -= 8;
    }
  }
  return Buffer.from(out);
}

/** RFC 6238 TOTP, HMAC-SHA1, 30 s step, 6 digits (the common authenticator-app defaults). */
export function totp(secretBase32: string, now = Date.now(), step = 30, digits = 6): string {
  const counter = Buffer.alloc(8);
  counter.writeBigUInt64BE(BigInt(Math.floor(now / 1000 / step)));
  const hmac = createHmac('sha1', base32Decode(secretBase32)).update(counter).digest();
  const offset = hmac[hmac.length - 1] & 0x0f;
  const binary = hmac.readUInt32BE(offset) & 0x7fffffff;
  return (binary % 10 ** digits).toString().padStart(digits, '0');
}
```

- The algorithm is from RFC 6238 / RFC 4226, not from Playwright docs; confirm the server's algorithm, digits and period match (**uncertain** until checked against the backend).
- Near a step boundary a code can expire between generation and submission: generate the code immediately before filling; on server rejection of a just-used code (replay protection), wait for the next step with a web-first assertion on the UI, not a fixed sleep.
- Server clock vs runner clock: both must be in sync (CI runners are NTP-synced).
