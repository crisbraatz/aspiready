# Configuration reference

This reference lists every application configuration section, environment variable, and deployment parameter across the API, Worker, Bootstrap, Proxy, Backup, and Aspire AppHost.

## Local development vs. staging and production

In .NET configuration, nested keys use `:` in JSON or user secrets (`Localization:Mode`) and `__` in environment variables (`Localization__Mode`).

- **Local development (`aspire run`)**: `src/Aspiready.AppHost/Program.cs` wires PostgreSQL, RabbitMQ, Valkey, RustFS, Mailpit, Caddy, the API, the Worker, `bootstrap`, and the Angular dev server with development defaults:
  - Generates and persists random secrets automatically (RustFS credentials, Mailpit UI password, Aspire Dashboard tokens, and a 32-byte `data-protection-key`) via Aspire parameters.
  - Configures Mailpit with `Smtp:SecureSocketOptions=None`, `Smtp:FromAddress=no-reply@aspiready.localhost`, `Site:PublicUrl=https://localhost`, `Passkeys:ServerDomain=localhost`, `Support:Email=support@aspiready.localhost`, `Support:Url=https://localhost/support`, and `Organizations:AllowMultiple=true`.
  - Enables the Scalar API reference via `src/Aspiready.Api/appsettings.Development.json` (`ApiReference:Enabled=true`).
  - Stores your `installer-email` in AppHost user secrets when prompted, or set it beforehand:

    ```bash
    dotnet user-secrets set "Parameters:installer-email" you@example.com --project src/Aspiready.AppHost
    ```

- **Staging and production**: `.github/workflows/deploy-environment.yml` validates GitHub Environment variables and secrets and renders them into `.env` on the VPS. The Aspire-generated `docker-compose.yaml` maps those `.env` values to service environment variables.
  - Keys not exposed by `deploy-environment.yml` (such as `Sessions:*`, `Invitations:*`, `Totp:Issuer`, `Maintenance:PurgeInterval`, `Support:Message:*`, or custom `RateLimiting:*` overrides) can be set in a `docker-compose.override.yaml` file inside `DEPLOY_PATH` on the VPS.
  - Every required option validates on startup (`ValidateOnStart`) and stops the service with a clear key name (never logging secret values) if misconfigured.

## Localization

Applies to: `api`, `bootstrap`, `worker`.

| .NET key | Deploy env / var | Values & validation | Default |
|---|---|---|---|
| `Localization:Mode` | `LOCALIZATION_MODE` | `multi` (shows language selector on signed-out pages and lets accounts choose language) or `single` (locks UI and e-mails to `Localization:Language`) | `multi` |
| `Localization:Language` | `LOCALIZATION_LANGUAGE` | `en`, `pt-BR`, or `es`; default language in `multi` mode and the only language in `single` mode | `en` |

## Organizations

Applies to: `api`, `bootstrap`, `worker`.

| .NET key | Deploy env / var | Values & validation | Default |
|---|---|---|---|
| `Organizations:AllowMultiple` | `ORGANIZATIONS_ALLOW_MULTIPLE` | `true` lets platform administrators create additional organizations; `false` restricts to one organization (bootstrap refuses to start with `false` if more than one organization already exists) | `false` (code and published Compose); `true` (local `aspire run`) |

## Bootstrap

Applies to: `bootstrap` (the Worker image started with the `bootstrap` argument).

| .NET key | Deploy env / var | Values & validation | Default |
|---|---|---|---|
| `Bootstrap:InstallerEmail` | Secret `BOOTSTRAP_INSTALLER_EMAIL` (`.env`: `INSTALLER_EMAIL`) | Valid e-mail address receiving the one-time installer invitation until the installer account exists | Required on first setup (local AppHost prompts or reads `Parameters:installer-email`) |
| `Bootstrap:InstallerLanguage` | `BOOTSTRAP_INSTALLER_LANGUAGE` (`.env`: `INSTALLER_LANGUAGE`) | `en`, `pt-BR`, `es`, or empty (falls back to `Localization:Language`) | `en` in AppHost/deploy; empty in `BootstrapOptions` |

## Invitations

Applies to: `api`, `bootstrap`, `worker`. Not exposed by `deploy-environment.yml`; override via `docker-compose.override.yaml` if needed.

| .NET key | Values & validation | Default |
|---|---|---|
| `Invitations:InstallerValidity` | `TimeSpan` (`> 0`). Lifetime of the installer invitation link | `1.00:00:00` (24 hours) |
| `Invitations:OrganizationValidity` | `TimeSpan` (`> 0`). Lifetime of an organization responsible invitation link | `1.00:00:00` (24 hours) |
| `Invitations:MemberValidity` | `TimeSpan` (`> 0`). Lifetime of an organization member invitation link | `1.00:00:00` (24 hours) |

## Authentication, sessions, passkeys, TOTP, Data Protection, and maintenance

| .NET key | Service | Deploy env / secret | Values & validation | Default |
|---|---|---|---|---|
| `Passkeys:ServerDomain` | `api` | `SITE_ADDRESS` | Public WebAuthn relying-party domain (host name only, no scheme/port). Required on startup | `localhost` locally; `SITE_ADDRESS` in deploy |
| `Sessions:IdleTimeout` | `api`, `worker` | Compose override | `TimeSpan` (`> 0`). Inactivity duration before a session expires. Keep identical on `api` and `worker` | `08:00:00` (8 hours) |
| `Sessions:AbsoluteLifetime` | `api`, `worker` | Compose override | `TimeSpan` (`>= Sessions:IdleTimeout`). Maximum session lifetime. Keep identical on `api` and `worker` | `1.00:00:00` (24 hours) |
| `Totp:Issuer` | `api` | Compose override | Non-empty issuer label displayed in authenticator apps | `ProductIdentity.Current.Display` (`aspiready`) |
| `DataProtection:KeyEncryptionKey` | `api` | Secret `DATA_PROTECTION_KEY` | Required. 32-byte Base64 AES-256-GCM master key (`openssl rand -base64 32`), non-zero, encrypting `DataProtectionKeys` at rest in strict mode | Auto-generated locally; required in staging/production |
| `DataProtection:PreviousKeyEncryptionKeys` | `api` | Secret `DATA_PROTECTION_PREVIOUS_KEYS` | Optional comma-separated list of previous 32-byte Base64 master keys for zero-downtime key rotation | Empty |
| `Maintenance:PurgeInterval` | `worker` | Compose override | `TimeSpan` (`>= 1s`). Interval for purging expired sessions, challenges, grants, used TOTP codes, pending TOTP keys, and abandoned recoveries | `00:15:00` (15 minutes) |

## Rate limiting

Applies to: `api` (backed by Valkey via `ConnectionStrings:valkey`). Override any key via `docker-compose.override.yaml` or `appsettings`.

### General middleware limits and Valkey timeout

Every request under `/api` (except `/health/*`, `/api/docs`, and `/api/openapi/*`) passes the general rate-limit middleware. If Valkey is unreachable, general limits fall back to per-instance in-memory counters; per-operation security policies fail closed with `503`.

| .NET key | Validation | Default |
|---|---|---|
| `RateLimiting:General:AnonymousPerClientAddress` | `> 0` | `120` |
| `RateLimiting:General:ClientAddressCeiling` | `>= AnonymousPerClientAddress` | `2400` |
| `RateLimiting:General:Account` | `> 0` | `600` |
| `RateLimiting:General:Organization` | `> 0` | `6000` |
| `RateLimiting:General:Window` | `>= 00:00:01` | `00:01:00` |
| `RateLimiting:CommandTimeout` | `> 0` | `00:00:00.500` (500 ms) |

### Per-operation policies

Each policy has two keys — `RateLimiting:<Policy>:PermitLimit` (`> 0`) and `RateLimiting:<Policy>:Window` (`>= 00:00:01`):

| Policy name | Partition | Default `PermitLimit` | Default `Window` |
|---|---|---|---|
| `TokenExchange` | Client address | `10` | `00:15:00` |
| `Invitations` | Client address | `30` | `00:15:00` |
| `SignIn` | Client address | `30` | `00:15:00` |
| `SignInOptions` | Client address | `120` | `00:15:00` |
| `TotpVerification` | Client address and account (client address only during recovery TOTP) | `10` | `00:15:00` |
| `Grants` | Client address and account | `20` | `00:15:00` |
| `RecoveryRequests` | Client address | `10` | `00:15:00` |
| `RecoveryEmail` | E-mail address (hashed) | `3` | `01:00:00` |
| `RecoveryVerification` | Client address | `10` | `00:15:00` |
| `RecoverySession` | Client address | `30` | `00:15:00` |
| `OrganizationCreation` | Account | `10` | `01:00:00` |
| `OrganizationInvitations` | Account | `10` | `00:15:00` |
| `OrganizationInvitationSending` | Organization (active administrators) | `50` | `01:00:00` |
| `OrganizationChanges` | Account | `20` | `00:15:00` |
| `LogoUploads` | Account | `20` | `00:15:00` |
| `MembershipChanges` | Account | `30` | `00:15:00` |
| `PlatformChanges` | Account | `30` | `00:15:00` |
| `ProfileChanges` | Account | `30` | `00:15:00` |
| `PhotoUploads` | Account | `20` | `00:15:00` |
| `EmailChangeRequests` | Account | `5` | `01:00:00` |
| `EmailChangeEmail` | E-mail address (hashed) | `3` | `01:00:00` |
| `EmailChangeVerification` | Account | `10` | `00:15:00` |
| `AccountDeletion` | Account | `5` | `00:15:00` |
| `NoteChanges` | Account (example feature) | `60` | `00:15:00` |

## Object storage (`Storage:*`)

Applies to: `api`, `bootstrap`, `worker` (S3-compatible private bucket in RustFS).

| .NET key | Deploy env / secret | Values & validation | Default |
|---|---|---|---|
| `Storage:ServiceUrl` | Fixed to RustFS service endpoint | Absolute `http://` or `https://` URL. Required | RustFS S3 endpoint from AppHost |
| `Storage:AccessKey` | Secret `RUSTFS_ACCESS_KEY` | Non-empty (20+ chars recommended) | Auto-generated locally |
| `Storage:SecretKey` | Secret `RUSTFS_SECRET_KEY` | Non-empty (40+ chars recommended) | Auto-generated locally |
| `Storage:Bucket` | `STORAGE_BUCKET` | Private bucket name (3–63 lowercase letters, digits, hyphens). Do not rename once objects exist | `aspiready` |
| `Storage:BootstrapTimeout` | Compose override | `TimeSpan` (`> 0`). How long `bootstrap` retries creating/checking the bucket before failing | `00:01:00` |
| `Storage:BootstrapRetryInterval` | Compose override | `TimeSpan` (`> 0`). Delay between `bootstrap` bucket retries | `00:00:02` |

## SMTP (`Smtp:*`)

Applies to: `bootstrap`, `worker`.

| .NET key | Deploy env / secret | Values & validation | Default |
|---|---|---|---|
| `Smtp:Host` | `SMTP_HOST` | SMTP host name. Required | Mailpit locally |
| `Smtp:Port` | `SMTP_PORT` | Integer `1`–`65535` | `587` (Mailpit `1025` locally) |
| `Smtp:SecureSocketOptions` | `SMTP_SECURE_SOCKET_OPTIONS` | `StartTls` or `SslOnConnect` (`None` is permitted in Development only) | `StartTls` (`None` locally) |
| `Smtp:UserName` | `SMTP_USERNAME` | Optional SMTP username | Empty |
| `Smtp:Password` | Secret `SMTP_PASSWORD` | Optional SMTP password (still create an empty secret in GitHub Environments when unused) | Empty |
| `Smtp:FromAddress` | `SMTP_FROM_ADDRESS` | Valid sender e-mail address. Required | `no-reply@aspiready.localhost` locally |
| `Smtp:FromName` | `SMTP_FROM_NAME` | Sender display name | `ProductIdentity.Current.Display` (`aspiready`) |
| `Smtp:Timeout` | Compose override | `TimeSpan` (`> 0`). SMTP network timeout | `00:00:30` |

## Site and support (`Site:*`, `Support:*`)

| .NET key | Service | Deploy env / var | Values & validation | Default |
|---|---|---|---|---|
| `Site:PublicUrl` | `bootstrap`, `worker` | Derived as `https://<SITE_ADDRESS>` | Base URL used to build invitation and e-mail links | `https://localhost` |
| `Support:Email` | `api`, `worker` | `SUPPORT_EMAIL` | Optional valid e-mail address (max 254 chars) shown on recovery help and e-mail change notices | `support@aspiready.localhost` locally; empty in deploy |
| `Support:Url` | `api`, `worker` | `SUPPORT_URL` | Optional absolute `http://` or `https://` URL shown on recovery help and e-mail change notices | `https://localhost/support` locally; empty in deploy |
| `Support:Message:en`, `Support:Message:pt-BR`, `Support:Message:es` | `api`, `worker` | Compose override | Optional localized support message, at most 500 characters each | Empty |

## Backups (`BACKUP_*`)

Applies to: the published Compose `backup` service (`src/backup/scripts/aspiready-backup`). See [Backups](deploy.md#5-backups) for setup, monitoring, and restore procedures.

| Variable | Kind in GitHub Environments | Values & validation | Default |
|---|---|---|---|
| `BACKUP_REPOSITORY` | Variable | Off-host `restic` repository URL (for example `s3:https://<endpoint>/<bucket>`). Required in `production`; optional in `staging` (empty disables backups cleanly; partial config fails deploy) | Empty |
| `BACKUP_ENCRYPTION_PASSWORD` | Secret | Client-side `restic` passphrase. Required whenever `BACKUP_REPOSITORY` is set | Empty |
| `BACKUP_S3_ACCESS_KEY` | Secret | S3 access key. Required when `BACKUP_REPOSITORY` starts with `s3:` | Empty |
| `BACKUP_S3_SECRET_KEY` | Secret | S3 secret key. Required when `BACKUP_REPOSITORY` starts with `s3:` | Empty |
| `BACKUP_S3_REGION` | Variable | S3 region sent to the backup endpoint | `us-east-1` |
| `BACKUP_SCHEDULE` | Variable | 5-field UTC cron schedule for backups | `0 3 * * *` |
| `BACKUP_CHECK_SCHEDULE` | Variable | 5-field UTC cron schedule for `restic check` | `0 4 * * 0` |
| `BACKUP_KEEP_DAILY` | Variable | Non-negative integer (sum of daily + weekly + monthly must be `>= 1`) | `14` |
| `BACKUP_KEEP_WEEKLY` | Variable | Non-negative integer | `8` |
| `BACKUP_KEEP_MONTHLY` | Variable | Non-negative integer | `6` |
| `BACKUP_HEALTHCHECK_URL` | Variable | Optional absolute `http://` or `https://` dead-man's-switch URL without whitespace | Empty |
| `BACKUP_STATE_DIR` | Internal container var | Directory for lockfile, status file, and restic cache (backed by `backup-state` volume) | `/var/lib/backup` |
| `BACKUP_TEMPORARY_DIR` | Internal container var | Temporary staging directory inside the container | `/tmp/backup` |

The published Compose file also passes `POSTGRES_HOST=postgres`, `POSTGRES_PORT=5432`, `POSTGRES_USER=postgres`, `POSTGRES_PASSWORD`, `STORAGE_SERVICE_URL`, `STORAGE_ACCESS_KEY`, `STORAGE_SECRET_KEY`, and `STORAGE_BUCKET` to `backup`.

## API reference, forwarded headers, health probes, and telemetry

| Key / variable | Service | Values & behavior | Default |
|---|---|---|---|
| `ApiReference:Enabled` | `api` | Exposes Scalar API reference at `/api/docs/` and OpenAPI JSON at `/api/openapi/*`. Deploy sets `API_REFERENCE_ENABLED=true` in `staging` and `false` in `production` | `false` (`true` in `appsettings.Development.json`) |
| `ForwardedHeaders:KnownNetworks` | `api` | Array of trusted proxy CIDR ranges (for example `ForwardedHeaders__KnownNetworks__0=172.30.0.0/24`). Required outside Development | Empty in `appsettings.json`; `172.30.0.0/24` in published Compose |
| `ForwardedHeaders:ForwardLimit` | `api` | Maximum proxy hops read from `X-Forwarded-*` headers | `1` |
| `HealthProbe:StatusFilePath` | `worker` | File path written by the Worker health publisher and checked by `Aspiready.Worker health` | `<temp>/aspiready-health.json` |
| `HealthProbe:MaxAge` | `worker` | Maximum age before the file health probe reports unhealthy | `00:01:00` |
| `HealthProbe:PublishPeriod` | `worker` | How often the Worker refreshes the health status file | `00:00:15` |
| `OTEL_EXPORTER_OTLP_ENDPOINT` | `api`, `worker`, `bootstrap` | Enables OpenTelemetry OTLP export for logs, traces, and metrics when non-empty (set automatically by Aspire and published Compose) | Unset (off) when running standalone |
| `OTEL_EXPORTER_OTLP_HEADERS` | `api`, `worker` | OTLP authentication header (`x-otlp-api-key=<DASHBOARD_OTLP_API_KEY>` in published Compose) | Unset locally |
| `Dashboard__Frontend__AuthMode`, `Dashboard__Frontend__BrowserToken` | `compose-dashboard` | Browser login authentication for the published Aspire Dashboard (`BrowserToken` + secret `DASHBOARD_BROWSER_TOKEN`) | Set by published Compose |
| `Dashboard__Otlp__AuthMode`, `Dashboard__Otlp__PrimaryApiKey` | `compose-dashboard` | OTLP ingest authentication (`ApiKey` + secret `DASHBOARD_OTLP_API_KEY`) | Set by published Compose |

## Deployment workflow and proxy settings

The deploy workflows (`.github/workflows/deploy.yml` and `.github/workflows/deploy-environment.yml`) also use environment-level SSH, host, and infrastructure credentials (`DEPLOY_HOST`, `DEPLOY_USER`, `DEPLOY_SSH_KEY`, `DEPLOY_KNOWN_HOSTS`, `DEPLOY_PATH`, `SITE_ADDRESS`, `DASHBOARD_ADDRESS`, `ACME_EMAIL`, `POSTGRES_PASSWORD`, `RABBITMQ_PASSWORD`, `VALKEY_PASSWORD`) plus the repository variable `STAGING_ENABLED`. See [Deploy guide — Credentials and secrets](deploy.md#2-credentials-and-secrets) for exact setup rules and formatting constraints.
