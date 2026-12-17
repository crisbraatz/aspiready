# Data Protection key ring encryption at rest

Delivered: 2026-12-17

## Problem

Under ADR 0022, ASP.NET Core Data Protection stored its XML key ring in the `DataProtectionKeys` table of the
`platform` database in plaintext. Because encrypted TOTP authenticator secrets (`AspNetUserTokens` and pending
recovery keys) and Data Protection cookies are protected by that same key ring and live in the same `platform`
database, an isolated read-only copy, backup, or SQL dump of `platform` exposed both the ciphertext and the keys
needed to decrypt TOTP secrets or forge cookies.

## Solution

Encrypt every persisted ASP.NET Core Data Protection key element at rest in `DataProtectionKeys` with AES-256-GCM
using an out-of-band 32-byte Base64 environment master key (`DataProtection:KeyEncryptionKey` /
`DATA_PROTECTION_KEY`), implemented directly on the .NET 10 BCL (`System.Security.Cryptography.AesGcm`) with zero
new NuGet dependencies (ADR 0030, superseding ADR 0022). Enforce strict mode (no plaintext fallback), fail-closed
startup validation in every environment, zero-downtime master key rotation via
`DataProtection:PreviousKeyEncryptionKeys` (`DATA_PROTECTION_PREVIOUS_KEYS`), and full wiring across
`Aspiready.AppHost`, `deploy-environment.yml`, E2E, OpenAPI generation, and integration tests.

## Flow

1. **Startup validation (fail-closed)**: `AddApiDataProtection` binds `DataProtectionOptions` from the
   `DataProtection` section and runs `DataProtectionOptionsValidator` on startup (`ValidateOnStart`). It rejects
   missing, whitespace-containing, non-Base64, non-32-byte, or all-zero values for `DataProtection:KeyEncryptionKey`
   and any invalid entry in comma-separated `DataProtection:PreviousKeyEncryptionKeys`, naming only the
   configuration key and never printing secret values.
2. **Key ring construction**: `DataProtectionKeyRing` decodes the primary master key and optional previous keys
   into `DataProtectionKeyMaterial` instances indexed by a non-secret 8-byte SHA-256 fingerprint (`keyId`), and
   zeros temporary buffers and key material with `CryptographicOperations.ZeroMemory` in `finally` blocks and on
   disposal.
3. **Key encryption & strict persistence**: `AesGcmXmlEncryptor` serializes each key descriptor XML as UTF-8
   (without BOM), generates a fresh 96-bit random nonce, encrypts with AES-256-GCM (128-bit authentication tag)
   and associated data `aspiready:dataprotection:v1:<keyId>`, and emits an `<encryptedKey version="1" keyId="...">`
   element referencing `AesGcmXmlDecryptor`. `StrictEncryptedXmlRepository` wraps `PlatformDbContext`'s
   `IXmlRepository` and verifies on both `StoreElement` and `GetAllElements` that every `<key>` element contains no
   plaintext `<masterKey>` and only `<encryptedSecret>` entries referencing `AesGcmXmlDecryptor` (allowing
   `<revocation>` elements through untouched).
4. **Key decryption & zero-downtime rotation**: `AesGcmXmlDecryptor` validates element structure, version `1`,
   `keyId`, fixed-length nonce/tag, looks up `keyId` across primary and previous keys in `DataProtectionKeyRing`,
   verifies the GCM tag and AAD, parses plaintext XML with `DtdProcessing.Prohibit` and `XmlResolver = null`, and
   zeros plaintext buffers in `finally`. During rotation, operators move the current key to
   `DATA_PROTECTION_PREVIOUS_KEYS`, set a new `DATA_PROTECTION_KEY`, and deploy with zero downtime.
5. **Environment & deploy wiring**: `Aspiready.AppHost` generates and persists a random 32-byte Base64 parameter
   (`Base64KeyParameterDefault(32)`) for local development and publishes `DATA_PROTECTION_KEY` and
   `DATA_PROTECTION_PREVIOUS_KEYS` into `docker-compose.yaml`. `.github/workflows/deploy-environment.yml` validates
   `DATA_PROTECTION_KEY` (required, non-zero 32-byte Base64) and `DATA_PROTECTION_PREVIOUS_KEYS` (when set) before
   touching the VPS.

## Acceptance Criteria

- **AC-1**: Given a running API configured with a valid 32-byte Base64 `DataProtection:KeyEncryptionKey`, when
  Data Protection creates and persists keys in `DataProtectionKeys`, every persisted `<key>` row is encrypted at
  rest with AES-256-GCM (`<encryptedKey version="1" keyId="...">` referencing `AesGcmXmlDecryptor`), contains no
  plaintext `<masterKey>`, and multi-replica API instances sharing the key ring can decrypt cookies and TOTP
  secrets.
- **AC-2**: Given any environment, when `DataProtection:KeyEncryptionKey` is missing, contains whitespace, is not
  valid Base64, does not decode to 32 bytes, or is all zeros — or when `DataProtection:PreviousKeyEncryptionKeys`
  contains an empty or invalid entry — API startup fails closed (`ValidateOnStart`) with an error naming the
  setting and never the secret value.
- **AC-3**: Given `StrictEncryptedXmlRepository` and `AesGcmXmlDecryptor`, when loading or storing a `<key>`
  element with a plaintext `<masterKey>`, missing `<encryptedSecret>`, or an untrusted `decryptorType` (anything
  other than `AesGcmXmlDecryptor`), the operation fails with `CryptographicException`; `<revocation>` elements pass
  through; tampered ciphertext, nonce, tag, version, or `keyId`/AAD fails authenticated decryption.
- **AC-4**: Given a key ring containing rows encrypted under master key K1, when the API restarts with primary key
  K2 in `DataProtection:KeyEncryptionKey` and K1 in `DataProtection:PreviousKeyEncryptionKeys`, existing cookies
  and TOTP secrets protected by K1-encrypted keys still validate while newly generated keys are encrypted with K2.
- **AC-5**: Given `Aspiready.AppHost`, `.github/workflows/deploy-environment.yml`,
  `.github/e2e/write-environment.sh`, `OpenApiDocumentGeneration`, and `IntegrationFixture`, local Aspire runs
  auto-generate and persist a 32-byte Base64 key, `aspire publish` emits `DATA_PROTECTION_KEY` and
  `DATA_PROTECTION_PREVIOUS_KEYS` for `api`, `deploy-environment.yml` enforces valid non-zero 32-byte Base64 keys
  in both `staging` and `production` before SSH, and E2E/test/OpenAPI harnesses supply valid keys.
- **AC-6**: ADR 0030 documents the AES-256-GCM decision and post-quantum rationale (superseding ADR 0022),
  `docs/deploy.md` documents `DATA_PROTECTION_KEY`, `DATA_PROTECTION_PREVIOUS_KEYS`, strict-mode at-rest
  encryption, and the zero-downtime rotation runbook, and `.tailor/project.md` plus this feature record reflect the
  delivered capability.

## Threat Model Mitigations

- **T-1 (Offline database dump / backup exposure)**: Every persisted Data Protection key descriptor is encrypted
  with AES-256-GCM using an out-of-band environment master key (`DATA_PROTECTION_KEY`), so an isolated SQL dump or
  backup of `platform` alone cannot decrypt TOTP secrets or forge Data Protection cookies.
- **T-2 (Plaintext downgrade / tampering / XXE)**: `StrictEncryptedXmlRepository` rejects plaintext `<masterKey>`
  elements and untrusted `decryptorType` values on both store and load; AES-256-GCM (96-bit random nonce, 128-bit
  tag, AAD `aspiready:dataprotection:v1:<keyId>`) detects any modification to ciphertext, nonce, tag, version, or
  `keyId`; decrypted XML is parsed with `DtdProcessing.Prohibit` and `XmlResolver = null`.
- **T-3 (Misconfiguration / weak key / secret leakage)**: Fail-closed `ValidateOnStart` and pre-SSH validation in
  `deploy-environment.yml` reject missing, malformed, wrong-length, whitespace, or all-zero keys without logging
  values; `.env` is written under `umask 077`, `chmod 600` on the VPS, and removed in `always()`; key material and
  plaintext buffers are wiped via `CryptographicOperations.ZeroMemory` in `finally` blocks and on disposal.
- **T-4 (Key loss or rotation outage)**: `DataProtection:PreviousKeyEncryptionKeys` supports zero-downtime key
  rotation without breaking active sessions or TOTP secrets; `docs/deploy.md` instructs backing up
  `DATA_PROTECTION_KEY` in an external secret manager outside both the VPS and the backup bucket and documents
  recovery steps.
- **T-5 (Post-quantum "Harvest Now, Decrypt Later" & live host compromise)**: AES-256 symmetric encryption retains
  ~128-bit post-quantum security margin under NIST / CNSA 2.0 guidance without classical RSA/ECC X.509 wrapping;
  live VPS root/process-memory compromise is documented as an explicit residual risk, and the `IXmlEncryptor`
  abstraction permits swapping in an external KMS later.

## Affected Modules

- `src/Aspiready.Api/Infrastructure/DataProtection/DataProtectionOptions.cs`
- `src/Aspiready.Api/Infrastructure/DataProtection/DataProtectionOptionsValidator.cs`
- `src/Aspiready.Api/Infrastructure/DataProtection/DataProtectionKeyMaterial.cs`
- `src/Aspiready.Api/Infrastructure/DataProtection/DataProtectionKeyRing.cs`
- `src/Aspiready.Api/Infrastructure/DataProtection/AesGcmXmlEncryptor.cs`
- `src/Aspiready.Api/Infrastructure/DataProtection/AesGcmXmlDecryptor.cs`
- `src/Aspiready.Api/Infrastructure/DataProtection/StrictEncryptedXmlRepository.cs`
- `src/Aspiready.Api/Infrastructure/DataProtection/DataProtectionExtensions.cs`
- `src/Aspiready.Api/Infrastructure/IdentityExtensions.cs`
- `src/Aspiready.Api/Infrastructure/OpenApiDocumentGeneration.cs`
- `src/Aspiready.AppHost/Base64KeyParameterDefault.cs`
- `src/Aspiready.AppHost/Program.cs`
- `.github/workflows/deploy-environment.yml`
- `.github/e2e/write-environment.sh`
- `tests/Aspiready.Tests/Infrastructure/IntegrationFixture.cs`
- `tests/Aspiready.Tests/Api/Infrastructure/DataProtection/DataProtectionKeyEncryptionTests.cs`
- `tests/Aspiready.Tests/Api/Infrastructure/DataProtectionTests.cs`
- `docs/deploy.md`
- `.tailor/decisions/0030-encrypt-data-protection-keys-at-rest-with-aes-256-gcm.md`
- `.tailor/decisions/0022-data-protection-keys-in-platform-database.md`
- `.tailor/features/data-protection-key-encryption.md`
- `.tailor/project.md`
- `.tailor/state.json`

## Verification

| Criterion | Method | Evidence | Verdict |
|---|---|---|---|
| AC-1 | automated | `DataProtectionKeyEncryptionTests.RoundTripEncryptsWithUniqueNoncesAndHidesPlaintext` (7/7 unit passed), `DataProtectionTests.StoredKeyXmlIsEncryptedWithAesGcmAndContainsNoMasterKey`, and `AuthenticatorKeyProtectionTests` (11/11 integration passed via Podman) | passed |
| AC-2 | automated | `DataProtectionKeyEncryptionTests.ValidationRejectsMissingInvalidWrongLengthAllZeroAndMalformedPreviousKeys` and `DataProtectionTests.StartupFailsClosedWhenKeyEncryptionKeyIsMissingOrInvalid` (passed via Podman) | passed |
| AC-3 | automated | `DataProtectionKeyEncryptionTests` (`TamperingWithCiphertextNonceTagOrKeyIdFailsDecryption`, `StrictEncryptedXmlRepositoryAllowsEncryptedKeyAndRevocationElements`, `StrictEncryptedXmlRepositoryRejectsPlaintextOrUntrustedKeyOnStoreAndLoad`, `DisposingKeyRingZeroesKeyMaterialAndRejectsFurtherUse`) and `DataProtectionTests.StrictModeRejectsPlaintextKeyInsertedIntoDatabase` (passed via Podman) | passed |
| AC-4 | automated | `DataProtectionKeyEncryptionTests.RotationDecryptsKeysEncryptedWithPreviousKeyAndEncryptsNewKeysWithPrimary` and `DataProtectionTests.RotatingMasterKeyKeepsExistingTotpSecretAndCookiesReadableAndEncryptsNewKeysWithNewPrimary` (3-instance rotation + removal verification passed via Podman) | passed |
| AC-5 | automated | `dotnet build Aspiready.slnx -c Release` (0 warnings/errors, OpenAPI clean), `aspire publish` verified `DATA_PROTECTION_KEY` & `DATA_PROTECTION_PREVIOUS_KEYS`, `deploy-environment.yml` pre-SSH validation verified, `.github/e2e/write-environment.sh` (`bash -n` + dry-run 32-byte key), and `IntegrationFixture` verified across 11/11 integration tests | passed |
| AC-6 | automated + review | ADR 0030 created, ADR 0022 marked superseded by ADR 30, `docs/deploy.md` updated with secrets, `.env` mapping, strict-mode at-rest encryption, and rotation runbook, `.tailor/features/data-protection-key-encryption.md`, `.tailor/project.md`, and `.tailor/state.json` updated | passed |
