# Object storage and backups

Aspiready stores uploaded user profile photos and organization logos in private S3-compatible object storage backed by RustFS (`rustfs/rustfs:1.0.7`) through `AWSSDK.S3` `4.1.100.1` (ADR 0010). Objects are never exposed via public bucket URLs or presigned links; all reads pass through authenticated API proxy endpoints.

## S3 client configuration and automatic bucket provisioning

`StorageHostingExtensions.AddObjectStorage` binds and validates `StorageOptions` (`Storage` section) at startup:

- `Storage:ServiceUrl` (`Storage__ServiceUrl`): required absolute `http` or `https` URL.
- `Storage:AccessKey` and `Storage:SecretKey`: required credentials.
- `Storage:Bucket`: default `"aspiready"`.
- `Storage:BootstrapTimeout` (default `00:01:00`) and `Storage:BootstrapRetryInterval` (default `00:00:02`).

The S3 client (`AmazonS3Config`) sets `ForcePathStyle = true`, `AuthenticationRegion = "us-east-1"`, `RequestChecksumCalculation = WHEN_REQUIRED`, `ResponseChecksumValidation = WHEN_REQUIRED`, `Timeout = 10s`, and `MaxErrorRetry = 2`. `ObjectStorage` wraps S3 and network errors into `ObjectStorageUnavailableException` (mapping `NoSuchKeyException` to `null` on reads).

- **Bootstrap provisioning**: `BootstrapRunner.EnsureBucketAsync` calls `ObjectStorage.EnsureBucketAsync` (`GetBucketLocationAsync`, creating the bucket with `PutBucketAsync` on `404`), retrying every 2 seconds until `BootstrapTimeout`. If RustFS stays unreachable, `bootstrap` exits with code `1` so API and Worker do not start.
- **Readiness degradation**: `StorageReadinessCheck` (`"storage"`, 2-second timeout) reports `Degraded` (HTTP `200`) during an outage. The application stays available using initials placeholders while image reads and uploads return `503 storage.unavailable`.

## Bounded uploads, magic-byte validation, and authenticated streaming

Both profile photo (`PUT /api/account/photo`, rate limit `PhotoUploads` 20 / 15m) and organization logo (`PUT /api/organizations/{id}/logo`, rate limit `LogoUploads` 20 / 15m) share the same bounded ingestion pipeline:

1. **Optimistic concurrency and size ceiling**: Both endpoints check `If-Match` before reading the request body (`412` on mismatch), apply `[RequestSizeLimit(ImageFormat.MaxBytes)]`, and buffer via `ImageContent.ReadBoundedAsync` in 16 KB chunks up to `ImageFormat.MaxBytes = 1_048_576` (1 MB; `400 account.photo.tooLarge` / `organization.logo.tooLarge`).
2. **Magic-byte detection**: `ImageFormat.Detect` inspects actual file signatures regardless of client `Content-Type`, accepting only PNG (`image/png`), JPEG (`image/jpeg`), and WebP (`image/webp`) (`400 account.photo.unsupported` / `organization.logo.unsupported`).
3. **Immutable versioned keys**: Uploads write to UUIDv7-versioned keys — `accounts/{accountId:N}/photo/{objectId:N}` (`AccountPhoto`) or `orgs/{organizationId:N}/logo/{objectId:N}` (`OrganizationLogo`).
4. **Authenticated API streaming**:
   - `GET /api/accounts/{accountId}/photo?v={version}` (`AccountPhotoAccess`) authorizes only the account owner, members sharing an active organization (plus org admins viewing blocked members), and active platform administrators; unauthorized callers or stale `v` values get `404 account.notFound`.
   - `GET /api/organizations/{organizationId}/logo?v={version}` authorizes active organization members (when not suspended) and active platform administrators; others get `404 organization.notFound`.
   - Both endpoints stream with `X-Content-Type-Options: nosniff`, `Content-Disposition: inline`, `Content-Security-Policy: default-src 'none'; sandbox`, `Cache-Control: private, max-age=31536000, immutable`, and the magic-byte-verified `Content-Type`.

## Asynchronous object deletion

Replacing an image, removing a photo or logo, or deleting an account never blocks the HTTP request on an S3 `DELETE`. Handlers commit the database change and atomically enqueue `DeletePhotoObjectCommand` or `DeleteLogoObjectCommand` to RabbitMQ quorum queue `object-storage-cleanup` via the Wolverine outbox. `DeletePhotoObjectHandler` and `DeleteLogoObjectHandler` in the worker delete the old object key asynchronously.

## Automated backups with `restic` and `rclone`

Published Docker Compose deployments include a dedicated non-root `backup` container (`src/backup/Dockerfile`, ADR 0029) bundling `postgres:19.0-alpine`, `restic 0.20.0`, `rclone 1.76.1`, and `supercronic v0.2.52` with no Docker socket and no exposed ports.

- On schedule (`BACKUP_SCHEDULE`, default daily `0 3 * * *`) or on demand (`aspiready-backup backup-now`), `aspiready-backup` dumps PostgreSQL cluster globals plus every non-template database (`platform` and all `org_*` databases) in uncompressed custom format, copies `STORAGE_BUCKET` from RustFS via `rclone copy` (`ForcePathStyle`), writes one client-side encrypted `restic` snapshot, and prunes to `14` daily / `8` weekly / `6` monthly snapshots.
- Weekly integrity verification runs on `BACKUP_CHECK_SCHEDULE` (`0 4 * * 0`), with optional healthcheck webhook pings (`BACKUP_HEALTHCHECK_URL`).
- For configuration, operator commands, and in-place or fresh-VPS restore procedures, see [Backups in the deploy guide](../deploy.md#5-backups).

## Key files

| File | Role |
| --- | --- |
| `src/Aspiready.Core/Infrastructure/Storage/StorageOptions.cs` | `Storage` configuration keys and bootstrap retry defaults |
| `src/Aspiready.Core/Infrastructure/Storage/StorageHostingExtensions.cs` | `AmazonS3Config` (`ForcePathStyle`, `WHEN_REQUIRED`) and readiness registration |
| `src/Aspiready.Core/Infrastructure/Storage/ObjectStorage.cs` | S3 wrapper (`EnsureBucketAsync`, `PutAsync`, `OpenReadAsync`, `DeleteAsync`) |
| `src/Aspiready.Core/Infrastructure/Storage/StorageReadinessCheck.cs` | 2-second bucket check returning `Degraded` on outage |
| `src/Aspiready.Core/Common/Images/ImageContent.cs` | `ReadBoundedAsync` 16 KB chunked buffering up to 1 MB |
| `src/Aspiready.Core/Common/Images/ImageFormat.cs` | `MaxBytes` (1 MB) and PNG/JPEG/WebP magic-byte verification |
| `src/Aspiready.Api/Features/Accounts/Profile/Photo/GetAccountPhoto/GetAccountPhotoEndpoint.cs` | Authenticated profile photo streaming proxy |
| `src/Aspiready.Api/Features/Organizations/Logo/GetOrganizationLogo/GetOrganizationLogoEndpoint.cs` | Authenticated organization logo streaming proxy |
| `src/Aspiready.Core/Features/Accounts/Profile/Photo/DeletePhotoObject/DeletePhotoObjectHandler.cs` | Worker handler deleting stale photos from `object-storage-cleanup` |
| `src/Aspiready.Core/Features/Organizations/Logo/DeleteLogoObject/DeleteLogoObjectHandler.cs` | Worker handler deleting stale logos from `object-storage-cleanup` |
| `src/backup/Dockerfile` | Non-root `restic` + `rclone` + `supercronic` backup image |
| `src/backup/scripts/aspiready-backup` | Backup, verification, healthcheck, and destructive restore CLI |
