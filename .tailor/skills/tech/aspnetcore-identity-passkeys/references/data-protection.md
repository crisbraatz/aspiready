# Data Protection: key persistence, application name, replicas

Markers: **[docs]** stated in pages read; **[compose]** project composition; **[verify]** unconfirmed.

Source: https://learn.microsoft.com/aspnet/core/security/data-protection/configuration/overview?view=aspnetcore-10.0

## Why it matters here

Data Protection protects: the Identity cookies (application and two-factor), the passkey attestation/assertion state cookies, Identity e-mail/change-e-mail tokens (`DataProtectorTokenProvider`), antiforgery tokens, and any `IDataProtector` payload you create. Lost or divergent keys mean: every user is signed out, passkey ceremonies in flight fail, e-mail links sent earlier stop working, antiforgery fails until tokens are refreshed. [docs for the components; consequence is compose]

## Defaults and the container problem [docs]

- Defaults suit a single machine. Keys by default persist to a user-profile location; in a container that location dies with the container.
- "When hosting in a Docker container, keys should be maintained in a folder that's a Docker volume that persists beyond the container's lifetime ... or an external provider."
- Apps are isolated by default by content-root path (the application discriminator). In a container the path is stable, but set the name explicitly.

## Recommended configuration for this project [docs APIs, compose choice]

PostgreSQL via EF Core (package `Microsoft.AspNetCore.DataProtection.EntityFrameworkCore`):

```csharp
public sealed class AppDbContext(DbContextOptions<AppDbContext> options)
    : IdentityDbContext<ApplicationUser>(options), IDataProtectionKeyContext
{
    public DbSet<DataProtectionKey> DataProtectionKeys { get; set; } = null!;   // [docs]
}

services.AddDataProtection()
    .SetApplicationName("aspiready")                       // identical in all replicas and environments that share keys
    .PersistKeysToDbContext<AppDbContext>()                // [docs]
    .SetDefaultKeyLifetime(TimeSpan.FromDays(90));         // 90 days is the documented default; shown to set explicitly
```

- The context must implement `IDataProtectionKeyContext` and expose `DbSet<DataProtectionKey> DataProtectionKeys`. Create the table via migration. [docs]
- `SetApplicationName` "sets the unique name of this app within the data protection system. The value should match across deployments of the app." It sets `DataProtectionOptions.ApplicationDiscriminator`. Replicas of the same app must use the same name and the same Data Protection package/framework version. [docs]
- Different environments (test, prod) should have different databases, therefore different key rings. Do not point two environments at one key ring.
- Alternative: a mounted volume with `PersistKeysToFileSystem(new DirectoryInfo("/keys"))`. Backups and permissions then apply to the volume. [docs]
- Do not store keys in Valkey: the docs require a Redis with persistence enabled for that provider and warn about it; PostgreSQL is already durable here. [docs]

## Protect keys at rest [docs]

"If you change the key persistence location, the system no longer automatically encrypts keys at rest." Keys in the table are therefore plain XML unless you add a protector:

```csharp
.ProtectKeysWithCertificate(
    X509CertificateLoader.LoadCertificateFromFile(certPath))     // docs show the loader for 10.0
// rotation: .UnprotectKeysWithAnyCertificate(oldCertificate, newCertificate)
```

- `ProtectKeysWithCertificate(X509Certificate2)` or by thumbprint (`string`). Certificate password from configuration/secret store, never in source. [docs]
- Docs warning: encrypting keys does not stop an attacker with write access from creating new keys. Restrict database permissions: the app role may read/insert in the key table; nobody else. [docs, paraphrased]
- Treat a compromised application as having compromised the key ring regardless of encryption at rest. [docs]
- Azure Key Vault protection exists in the docs but is Azure specific; not used.

## Multi-replica [docs + compose]

- All replicas must read the same key ring (same database) and use the same application name.
- Keys roll automatically (about 90 days by default). Each replica reads new keys from the shared store. No manual sync needed. [docs: default lifetime; behavior of key refresh not detailed in the part read]
- `DisableAutomaticKeyGeneration()` is for primary/secondary setups where only one app creates keys. Not needed with a shared DB. [docs]
- Rate limiter counters are not shared by default; only keys are. See `SKILL.md` for Valkey counters.

## Operations checklist [compose]

- Back up the key table with the database. Test restore: after restore, an existing session cookie still works.
- Never delete rows from the key table casually; old keys decrypt old cookies and tokens until they expire.
- Log Data Protection at `Information` when diagnosing: `"Microsoft.AspNetCore.DataProtection": "Information"`. [docs]
- Add an integration test that starts two app instances with the same key ring and checks a cookie issued by one is accepted by the other.
- Add a startup check that logs the `ApplicationDiscriminator` (docs show reading `IOptions<DataProtectionOptions>.Value.ApplicationDiscriminator`).
- Separate purposes: any custom `IDataProtector` (for example for pending-ticket cookies) uses a unique, versioned purpose string such as `"Aspiready.Auth.PendingMfa.v1"` (the docs use `"Contoso.Passkeys.AttestationState.v1"` as the model). [docs]

## Interaction with other pieces

- Passkey state cookie and `MakePasskey*` options: protected by Data Protection; changing keys mid-ceremony fails the ceremony (user retries). [docs]
- `DataProtectionTokenProviderOptions.TokenLifespan` (default 1 day, e-mail confirmation and change tokens) is independent of key lifetime. [docs from accconfirm]
- A key ring reset invalidates all stored e-mail tokens; users must request new links.

## Uncertainties

- [verify] Exact default location behavior in the project's Linux container without a volume (documented generally as "keys should be maintained in a volume").
- [verify] Npgsql/EF Core specifics for the `DataProtectionKeys` table (migration naming); generic EF Core guidance only.
