# 30. Encrypt Data Protection keys at rest with AES-256-GCM

Status: Accepted · 2026-12-17 (supersedes ADR 22)

## Context

ADR 22 stored the ASP.NET Core Data Protection key ring in the `DataProtectionKeys` table of the `platform`
database without encrypting the XML key elements at rest. Because TOTP authenticator secrets (`AspNetUserTokens`
and pending recovery keys) are protected with Data Protection and live in the same `platform` database, an
isolated read-only copy or SQL dump of `platform` exposed both the encrypted TOTP secrets and the XML keys needed
to decrypt them, and allowed forging Data Protection cookies.

The template targets self-hosted Linux VPS deployments with Docker Compose and must stay cloud-agnostic, avoid
extra NuGet packages where the .NET 10 BCL suffices, and remain resistant to "Harvest Now, Decrypt Later"
post-quantum threats (AES-256 symmetric encryption retains ~128-bit post-quantum security under NIST and CNSA 2.0
guidance, unlike classical RSA X.509 certificates).

## Decision

- **Keep persistence in PostgreSQL (`DataProtectionKeys`)**: keys remain stored in `PlatformDbContext` via
  `PersistKeysToDbContext<PlatformDbContext>()` so multi-replica API instances share the key ring and survive
  container replacements without an extra stateful volume.
- **Authenticated encryption with AES-256-GCM (`IXmlEncryptor` / `IXmlDecryptor`)**: encrypt every persisted
  key XML descriptor using `System.Security.Cryptography.AesGcm` (96-bit random nonce per encryption, 128-bit
  authentication tag, associated data binding the application name, format version `1`, and a non-secret 8-byte
  SHA-256 key fingerprint `keyId`). Zero new NuGet dependencies.
- **Environment master key and zero-downtime rotation**:
  - `DataProtection:KeyEncryptionKey` (`DATA_PROTECTION_KEY`) holds the primary 32-byte Base64 master key and is
    mandatory in every environment (fail-closed at API startup via `ValidateOnStart`, rejecting missing,
    non-Base64, non-32-byte, or all-zero keys without logging key values).
  - `DataProtection:PreviousKeyEncryptionKeys` (`DATA_PROTECTION_PREVIOUS_KEYS`) optionally holds a
    comma-separated list of previous 32-byte Base64 master keys used to decrypt existing key-ring rows during
    rotation while newly generated keys are encrypted with the primary key.
  - Sensitive key and plaintext buffers are wiped with `CryptographicOperations.ZeroMemory` in `finally` blocks
    and on key-ring disposal.
- **Strict mode (no plaintext fallback)**: wrap `KeyManagementOptions.XmlRepository` in
  `StrictEncryptedXmlRepository`, which verifies on both store and load that every `<key>` element contains an
  `<encryptedSecret>` referencing `AesGcmXmlDecryptor` and contains no plaintext `<masterKey>` element. Any
  plaintext or downgraded key row fails explicitly. `<revocation>` elements continue to pass through normally.
- **Aspire, Deploy, and E2E integration**: `Aspiready.AppHost` generates and persists a random 32-byte Base64 key
  automatically for local development (`Base64KeyParameterDefault`) and publishes `DATA_PROTECTION_KEY` and
  `DATA_PROTECTION_PREVIOUS_KEYS` in `docker-compose.yaml`. `deploy-environment.yml` requires a valid 32-byte
  Base64 `DATA_PROTECTION_KEY` in both `staging` and `production` and validates `DATA_PROTECTION_PREVIOUS_KEYS`
  when set before touching the VPS.

## Alternatives

- **`ProtectKeysWithCertificate` (X.509 `.pfx`)**: uses the framework's built-in XML-ENC encryptor, but requires
  operators to generate, base64-encode, password-manage, and rotate X.509 certificates on every VPS environment,
  and relies on classical asymmetric RSA/ECC encryption.
- **External cloud KMS (Azure Key Vault / AWS KMS)**: keeps the master key out of VPS process memory, but couples
  an open-source self-hosted template to a specific cloud vendor and adds external SDK dependencies.
- **Allowing plaintext fallback for legacy rows**: weakens downgrade protection and is unnecessary before `v1.0.0`.

## Consequences

- An isolated copy or SQL dump of the `platform` database no longer reveals Data Protection keys or TOTP secrets,
  and cannot be used to forge cookies without `DATA_PROTECTION_KEY`.
- Operators must provision `DATA_PROTECTION_KEY` in both `staging` and `production` GitHub Environments and store
  a backup copy in a secret manager outside both the VPS and the backup bucket; losing `DATA_PROTECTION_KEY`
  prevents decrypting existing TOTP secrets (affected accounts must recover via their recovery key).
- Residual risk: an attacker with live root or process-memory access on the running VPS can read both the
  environment variable and the database. Environments needing hardware key isolation can swap in a KMS-backed
  `IXmlEncryptor` in the future.
