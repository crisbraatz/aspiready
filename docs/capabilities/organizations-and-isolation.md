# Organizations and isolation

Aspiready separates platform metadata from tenant business data at the database boundary (ADR 0004, ADR 0027): one `platform` PostgreSQL database stores accounts, memberships, invitations, sessions, and audit records, while each organization owns its own PostgreSQL database (`org_<32-hex>`).

## Platform database and per-organization databases

- **Two `DbContext`s, two migration lineages**:
  - `PlatformDbContext` (`"platform"` connection, `PlatformMaxPoolSize = 20`) owns identity, sessions, `Organizations`, `Memberships`, `Invitations`, `DatabaseLocations`, `PlatformAdministrators`, and `AuditEntries`.
  - `OrganizationDbContext` owns per-organization business tables (`OrganizationActivities` plus domain tables such as `Notes`). Every organization entity configuration carries `[OrganizationDatabase]`; `OrganizationDbContext` applies only marked configurations while `PlatformDbContext` excludes them.
  - All organizations share **one** `OrganizationDbContext` migration lineage (`src/Aspiready.Core/Infrastructure/Persistence/OrganizationDatabase/Migrations/`). `OrganizationSchema.CurrentVersion` reflects the latest EF Core migration ID.
- **Database naming and pooling**: `OrganizationDatabaseName.For(organizationId)` produces `org_<id:N>` (validated against `^org_[0-9a-f]{32}\z`, max 63 bytes). `OrganizationConnectionFactory` creates lazy per-database `NpgsqlDataSource` pools (`MaxPoolSize = 3`, `MinPoolSize = 0`, 60-second idle lifetime) plus a maintenance pool (`MaintenanceMaxPoolSize = 3`) against the `postgres` database.

## `DatabaseLocations` registry and per-organization failure isolation

The `DatabaseLocations` table in the platform database tracks each organization's `DatabaseName`, `SchemaVersion`, `LastMigratedAt`, and `LastFailure`.

- **Isolated migrations**: During `bootstrap`, `BootstrapRunner.MigrateOrganizationDatabasesAsync` migrates every provisioned organization database in turn. If one database fails, bootstrap records the exception type name in `LastFailure`, logs a warning, and continues migrating all other organizations.
- **Runtime failure isolation**: Before opening an organization database, `OrganizationWorkspace.IsDatabaseCurrentAsync` verifies `LastMigratedAt != null`, `LastFailure == null`, and `SchemaVersion == OrganizationSchema.CurrentVersion`. If that check fails, the API immediately returns `503 Service Unavailable` (`code: "organization.unavailable"`) without opening the tenant connection, while healthy organizations continue operating normally.

## `OrganizationWorkspace`

`OrganizationWorkspace.InvokeAsync` is the single entry point for running tenant-scoped commands and queries against an organization database:

1. Calls `OrganizationAccess.ResolveForMembersAsync` against `PlatformDbContext`, requiring an `Active` account, an `Active` membership in that organization, and an `Active` organization. Platform administrators without a membership are rejected. Failure returns `404 organization.notFound`.
2. Checks `IsDatabaseCurrentAsync` (`503 organization.unavailable` on failure or schema mismatch).
3. Maps `organizationId` to Wolverine tenant ID `organizationId.ToString("N")` (`OrganizationTenantSource`) and calls `IMessageBus.InvokeForTenantAsync`. Wolverine opens an eager transaction on that organization's `OrganizationDbContext`, committing business changes, `OrganizationActivities`, and organization outbox messages together.

## Single-organization vs multi-organization mode

`Organizations:AllowMultiple` (`OrganizationOptions`, env `Organizations__AllowMultiple`, C# default `false`; AppHost defaults to `true` locally and `false` in publish mode) controls whether the installation supports one organization or many:

- When `false`, `BootstrapRunner` fails fast if more than one organization exists, `POST /api/platform/organizations` rejects new organizations with `409 organization.multipleNotAllowed`, and the platform UI disables organization creation.
- When `true`, platform administrators can create additional organizations at any time.

## Initial organization and Worker provisioning

- **Bootstrap (initial organization)**: Running `Aspiready.Worker bootstrap` creates/migrates the platform database, ensures the initial organization (`IsInitial = true`, `Status = NeedsConfiguration`) and its `DatabaseLocation`, and synchronously runs `OrganizationDatabaseProvisioner.ProvisionAsync` (creating `org_<id:N>` with `TEMPLATE template0 ENCODING 'UTF8'` under a session advisory lock and applying EF migrations). Bootstrap also re-enqueues provisioning for any unmigrated non-initial organizations.
- **New organizations via Worker**: `POST /api/platform/organizations` creates the `Organization` (`NeedsConfiguration`), `DatabaseLocation` (`LastMigratedAt = null`), and pending `Organization` invitation, and publishes `ProvisionOrganizationDatabaseCommand` to RabbitMQ quorum queue `organization-provisioning`. `ProvisionOrganizationDatabaseHandler` provisions and migrates the database (retrying `NpgsqlException`/`TimeoutException` with cooldown and scheduled retries), stamps `SchemaVersion`/`LastMigratedAt`, sets the invitation expiry (24 hours), audits `OrganizationDatabaseProvisioned`, and cascades `SendInvitationEmailCommand`.
- **Status lifecycle**: Stored `OrganizationStatus` is `NeedsConfiguration`, `Active`, or `Suspended`. Platform views derive `PlatformOrganizationStatus` (`Preparing` while `LastMigratedAt == null`, otherwise `NeedsConfiguration`, `Active`, or `Suspended`).

## Configuration, name validation, logo upload, and suspension

- **Initial configuration and rename**: An organization administrator calls `POST /api/organizations/{id}/configuration` to name the organization and transition it from `NeedsConfiguration` to `Active` (`409 organization.preparing` while database provisioning is still running; `409 organization.name.taken` on duplicate normalized name). Later renames use `PUT /api/organizations/{id}/name` with optimistic concurrency (`If-Match` carrying row `Version`, `412 organization.versionMismatch`).
- **Name validation**: `OrganizationName` and `OrganizationNameRules` enforce max 100 characters, collapse whitespace, normalize with Unicode NFC + invariant uppercase for uniqueness, and reject all control characters (`char.IsControl`) and bidirectional formatting characters (`U+202A–U+202E`, `U+2066–U+2069`, `U+061C`, `U+200E`, `U+200F`) with `400 organization.name.invalid`.
- **Bounded logo upload**: `PUT /api/organizations/{id}/logo` enforces `If-Match` concurrency and a 1 MB ceiling (`ImageFormat.MaxBytes = 1_048_576`) via `ImageContent.ReadBoundedAsync`, verifies PNG/JPEG/WebP magic bytes, stores the object privately under `orgs/{orgId:N}/logo/{objectId:N}`, serves it through `GET /api/organizations/{id}/logo?v={version}` with sandboxed security headers, and deletes replaced or removed logos asynchronously via `object-storage-cleanup`. See [Storage](storage.md).
- **Suspension and reactivation**: Platform administrators suspend or reactivate an active organization via `POST`/`DELETE /api/platform/organizations/{id}/suspension`. Suspended organizations vanish from member lists and answer `404 organization.notFound` on member/workspace routes without deleting data or revoking user sessions; reactivation restores access immediately.

## Key files

| File | Role |
| --- | --- |
| `src/Aspiready.Core/Infrastructure/Persistence/OrganizationDbContext.cs` | Per-organization EF Core context and `[OrganizationDatabase]` filter |
| `src/Aspiready.Core/Infrastructure/Persistence/OrganizationSchema.cs` | Resolves current organization migration version |
| `src/Aspiready.Core/Infrastructure/Tenancy/DatabaseLocation.cs` | `DatabaseLocations` registry entity |
| `src/Aspiready.Core/Infrastructure/Tenancy/OrganizationDatabaseName.cs` | `org_<32-hex>` database naming and regex validation |
| `src/Aspiready.Core/Infrastructure/Tenancy/OrganizationConnectionFactory.cs` | Lazy per-organization pools (`MaxPoolSize = 3`) and maintenance pool |
| `src/Aspiready.Core/Infrastructure/Tenancy/OrganizationDatabaseProvisioner.cs` | Creates and migrates an organization database under advisory lock |
| `src/Aspiready.Core/Infrastructure/Tenancy/OrganizationTenantSource.cs` | Dynamic Wolverine tenant source backed by `DatabaseLocations` |
| `src/Aspiready.Core/Features/Organizations/Workspace/OrganizationWorkspace.cs` | Membership/schema gate (`503 organization.unavailable`) and tenant invoke |
| `src/Aspiready.Core/Features/Organizations/OrganizationOptions.cs` | `Organizations:AllowMultiple` setting |
| `src/Aspiready.Core/Features/Platform/Organizations/ProvisionOrganizationDatabase/ProvisionOrganizationDatabaseHandler.cs` | Worker handler provisioning new organization databases |
| `src/Aspiready.Core/Features/Organizations/OrganizationName.cs` | Whitespace collapse, NFC normalization, control & bidi character rejection |
| `src/Aspiready.Api/Features/Organizations/Logo/UploadOrganizationLogo/UploadOrganizationLogoEndpoint.cs` | Bounded 1 MB logo upload with `If-Match` and magic-byte validation |
