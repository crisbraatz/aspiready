---
name: rustfs-s3
description: Use when adding or changing object storage with RustFS 1.0 (S3-compatible, Apache-2.0) and the AWS SDK for .NET v4 (AWSSDK.S3 4.x) - AppHost container with pinned image, credentials and persistent volume, AmazonS3Client with ServiceURL and ForcePathStyle, bucket bootstrap, per-organization key prefixes, upload size and content-type validation for avatars and logos, checksum behavior against third-party S3, presigned URLs, bucket policies, outage fallbacks (initials placeholder, localized errors) and backup.
---

# RustFS 1.0 (1.0.7) + AWS SDK for .NET v4 (AWSSDK.S3 4.1.100.1)

RustFS is an S3-compatible object store (port 9000 S3 API, 9001 console; pinned image `rustfs/rustfs:1.0.7`). The Api and Worker talk to it through `AWSSDK.S3` `4.1.100.1` like any S3 endpoint. Sources: see SOURCE.md. Depth in `references/`.

## Project rules

1. Image is pinned to an exact tag (`rustfs/rustfs:1.0.7`; never `:latest`).
2. Data lives on a persistent volume mounted at `/data`. The container runs as UID/GID 10001; named volumes need no setup, bind mounts must be `chown 10001:10001`.
3. Credentials come from `RUSTFS_ACCESS_KEY` / `RUSTFS_SECRET_KEY` (docs: set unique values, never the default `rustfsadmin`). Aspire parameters from the secret store, never committed. The application uses its own access key, not the admin key, when RustFS IAM allows it (see `references/rustfs-operations.md`).
4. Console (9001) is development and operator tooling only: never published to the internet; in production reach it through an SSH tunnel.
5. One `AmazonS3Client` per process, registered as a singleton (documented thread-safe, meant to be reused and is `IDisposable`).
6. Bucket names come from configuration. Buckets are created at bootstrap, idempotently, never on the request path.
7. Object keys are namespaced per organization: `orgs/{organizationId}/avatars/{userId}/{guid}.webp`, `orgs/{organizationId}/logo/{guid}.png`. The key is built by the server from ids, never from a client file name.
8. Never log keys, access keys, presigned URLs (they carry signature material) or file names (personal data).

## Client registration

```csharp
using Amazon.Runtime;
using Amazon.S3;

namespace Aspiready.Infrastructure.Storage;

public static class StorageRegistration
{
    public static IServiceCollection AddObjectStorage(
        this IServiceCollection services, StorageOptions options)
    {
        services.AddSingleton<IAmazonS3>(_ =>
        {
            AmazonS3Config config = new AmazonS3Config
            {
                ServiceURL = options.ServiceUrl,
                ForcePathStyle = true,
                AuthenticationRegion = "us-east-1",
                RequestChecksumCalculation = RequestChecksumCalculation.WHEN_REQUIRED,
                ResponseChecksumValidation = ResponseChecksumValidation.WHEN_REQUIRED,
                Timeout = TimeSpan.FromSeconds(10),
                MaxErrorRetry = 2,
            };

            return new AmazonS3Client(
                new BasicAWSCredentials(options.AccessKey, options.SecretKey), config);
        });

        return services;
    }
}
```

Facts from the docs: `ServiceURL`, `ForcePathStyle` ("requests will always use path style addressing"), `RequestChecksumCalculation`, `ResponseChecksumValidation` exist on `AmazonS3Config`; the enums are in `Amazon.Runtime` with members `WHEN_REQUIRED` / `WHEN_SUPPORTED`. The AWS data-integrity guide says the default for both is `WHEN_SUPPORTED`, so a v4 client sends CRC32 checksums by default; AWS C++ docs note some third-party S3 services do not yet support the new default and need `WHEN_REQUIRED`. Whether RustFS 1.0 accepts the default checksums is UNVERIFIED: keep `WHEN_REQUIRED` (safe on both) and run the integration test below against the pinned image. `AuthenticationRegion = "us-east-1"` follows the RustFS bucket-policy page (AWS CLI region `us-east-1`); the SDK property semantics were not described on the page read (UNVERIFIED). `Timeout`, `MaxErrorRetry` exist on `ClientConfig` per the API listing; descriptions UNVERIFIED. The SDK always uses SigV4 in v4.

Other v4 changes that bite: request/response value-type properties are nullable (`int?`, `bool?`, `DateTime?`), collections default to `null` (check before iterating), default retry mode is `Standard`.

## Upload flow (avatars, logos)

1. Authorize first (organization membership and role) before touching the stream.
2. Enforce size before reading: ASP.NET Core `RequestSizeLimit` / form limits plus a hard cap while copying (avatar 2 MB, logo 1 MB; values are product decisions).
3. Validate content by reading the first bytes (magic numbers for PNG, JPEG, WebP), not the client `Content-Type` or extension. Allow-list only; SVG is rejected (script risk).
4. Re-encode or strip metadata (EXIF location is personal data) with the project's image library before storing, so what is stored is known-good.
5. `PutObjectAsync` with server-chosen `Key` and `ContentType`.
6. Persist the key in the database; delete the previous object after the database update succeeds.

```csharp
PutObjectRequest request = new PutObjectRequest
{
    BucketName = _options.Bucket,
    Key = key,
    InputStream = processedImage,
    ContentType = "image/webp",
};

await _s3.PutObjectAsync(request, cancellationToken);
```

`PutObjectRequest` / `GetObjectAsync` / `DeleteObjectAsync` names are standard S3 SDK API but their v4 signatures were not on the pages read: UNVERIFIED, confirm against the API reference when implementing. Stream uploads need a seekable or length-known stream so the SDK can compute the length.

## Reading

- Preferred: the Api streams the object (`GetObjectAsync`, dispose the response) behind an authorized endpoint with `Cache-Control` and ETag. The browser never needs to reach RustFS, so the container endpoint can stay internal.
- Presigned GET only when the browser must fetch directly. The URL host is signed: it must be the public endpoint the browser reaches, not the internal container host. `GetPreSignedUrlRequest` has `BucketName`, `Key`, `Verb` (default GET), `Expires` (required, use `DateTime.UtcNow`-based, short, minutes), `ContentType`, `Protocol`; the API reference shows `await client.GetPreSignedURLAsync(request)`.
- Public bucket policy (anonymous read) only for a deliberately public prefix, see `references/rustfs-operations.md`.

## Outages

Storage is non-critical for sign-in and core flows. Wrap reads in a short timeout and fall back:

- Avatar missing or storage down: render initials placeholder from the display name (no object needed).
- Upload while storage is down: fail with a localized, retryable error (en, pt-BR, es), status 503 problem details, no partial database change.
- Orphans: upload, then database; on database failure delete the new object best effort; a periodic Worker job removes unreferenced keys under `orgs/`.
- Do not retry in a tight loop; the SDK already retries (`MaxErrorRetry`). Health check: `GET http://rustfs:9000/health` (documented with `curl --fail`).

## Tests

Integration test against the real pinned RustFS image in Testcontainers (generic container, ports 9000, `/health` wait strategy): put, get, delete, content-type round trip, and a presigned GET. This test is the evidence for checksum compatibility.

## Checklist

- [ ] Image tag pinned, `/data` volume persistent, credentials from secrets.
- [ ] `ServiceURL` + `ForcePathStyle`; checksum settings decided and tested.
- [ ] Bucket bootstrap idempotent; org-prefixed keys built server-side.
- [ ] Size cap, magic-byte allow-list, metadata stripped, SVG rejected.
- [ ] Placeholder and localized failure paths covered by tests.
- [ ] Backup job and restore drill documented.

## Release notes (RustFS 1.0.7 & AWSSDK.S3 4.1.x)

- **AWSSDK.S3 4.1 (`4.1.100.1`)**: adds native `.NET 10` and `.NET 11` targets (dropping `.NET Core 3.1`) and replaces the native AWS CRT dependency with managed `System.IO.Hashing` for CRC32/CRC64NVME checksums (no `AWSSDK.Extensions.CrtIntegration` needed). Keep `RequestChecksumCalculation = WHEN_REQUIRED` and `ResponseChecksumValidation = WHEN_REQUIRED` for third-party S3 compatibility.
- **RustFS 1.0.7**: scanner durable progress and prefix cache fencing fixes, STS root-credential validation and inline session policy support, and S3 batch/bulk delete compatibility fixes.

## References

- [RustFS Documentation & GitHub Releases (1.0.7)](https://github.com/rustfs/rustfs/releases) — Version: RustFS 1.0.7 — Verified: 2026-12-18
- [RustFS Official Docs](https://docs.rustfs.com) — Version: 1.0.x — Verified: 2026-12-01
- [AWS SDK for .NET v4 Developer Guide & S3 API](https://docs.aws.amazon.com/sdk-for-net/v4/developer-guide/welcome.html) — Version: AWSSDK.S3 4.1.100.1 — Verified: 2026-12-18
- [AWS SDK Data Integrity / Checksums Reference](https://docs.aws.amazon.com/sdkref/latest/guide/feature-dataintegrity.html) — Version: AWS SDK for .NET 4.1 — Verified: 2026-12-18
