# RustFS operations

Sources:
- https://github.com/rustfs/rustfs
- https://docs.rustfs.com
- https://docs.rustfs.com/en/installation/container/docker
- https://docs.rustfs.com/en/administration/console
- https://docs.rustfs.com/en/administration/data/bucket/creation
- https://docs.rustfs.com/en/administration/data/bucket/policy
- https://docs.rustfs.com/en/operations/high-availability/node-healing
- https://docs.rustfs.com/en/administration/data/bucket/replication
- https://docs.rustfs.com/en/developer/integration/backup/kopia

## Container (documented)

```bash
docker run -d --name rustfs --restart unless-stopped \
  -p 9000:9000 -p 9001:9001 \
  -v rustfs-data:/data \
  -e RUSTFS_ACCESS_KEY="<access-key>" \
  -e RUSTFS_SECRET_KEY="<secret-key>" \
  -e RUSTFS_ADDRESS=":9000" \
  -e RUSTFS_CONSOLE_ADDRESS=":9001" \
  -e RUSTFS_CONSOLE_ENABLE=true \
  rustfs/rustfs:1.0.5 \
  /data
```

- Variables confirmed on the Docker page: `RUSTFS_ACCESS_KEY`, `RUSTFS_SECRET_KEY`, `RUSTFS_ADDRESS`, `RUSTFS_CONSOLE_ADDRESS`, `RUSTFS_CONSOLE_ENABLE`, `RUSTFS_OBS_LOGGER_LEVEL`, `RUSTFS_OBS_LOG_DIRECTORY`, `RUSTFS_VOLUMES` (multi-node), `RUSTFS_TLS_PATH` (certificates directory, e.g. `/certs`).
- The GitHub README lists `/data` and `/logs` volumes and default credentials `rustfsadmin`/`rustfsadmin`; the Docker page says to use unique credentials.
- Container user is `rustfs` UID/GID 10001. Bind mounts need `chown -R 10001:10001`.
- Health: `curl --fail http://localhost:9000/health`.
- Aspire mapping (project design, not from the docs): `AddContainer("rustfs", "rustfs/rustfs", "<pinned tag>")`, `.WithVolume("rustfs-data", "/data")`, `.WithHttpEndpoint(targetPort: 9000, name: "s3")`, console endpoint only in Development, environment from Aspire secret parameters, `.WithHttpHealthCheck("/health", endpointName: "s3")` (Aspire API usage UNVERIFIED here; see the project aspire skill). The container command argument `/data` must be passed (`WithArgs("/data")`).
- Single node without `RUSTFS_VOLUMES`. Multi-node needs host networking: out of scope.

## Console

On port 9001, sign in with the access/secret key (also STS and OIDC when configured). Use it to inspect buckets, not as a deployment mechanism.

## Buckets

Created via console, `rc bucket create rustfs/my-bucket`, or the S3 API `PUT /{bucketName}` (SigV4). Bootstrap in code with `PutBucketAsync` guarded by an existence check (SDK v4: `AmazonS3Util.DoesS3BucketExistV2Async` replaces removed `DoesS3BucketExist`, per the v4 migration page) or by catching the already-owned error (error code name UNVERIFIED). Bucket naming rules are not listed on the page read.

## Bucket policy (documented)

S3-compatible JSON; anonymous read of one prefix:

```json
{
  "Version": "2012-10-17",
  "Statement": [
    {
      "Sid": "PublicReadObjects",
      "Effect": "Allow",
      "Principal": "*",
      "Action": ["s3:GetObject"],
      "Resource": ["arn:aws:s3:::my-bucket/public/*"]
    }
  ]
}
```

Applied with `aws s3api put-bucket-policy --bucket B --policy file://p.json --endpoint-url http://localhost:9000` (region `us-east-1`). Caveats from the page: applying replaces the whole policy; an explicit Deny wins; `get-bucket-policy-status` is not a complete audit; `BlockPublicPolicy` can reject wildcard-principal allows; test an anonymous `curl` for an object inside and outside the prefix. Default for this project: no bucket policy, private buckets, reads through the Api.

## Backup

- Node healing is not a backup: it cannot recover beyond the redundancy and does not protect against deletion or corruption.
- Replication (bucket or site) is asynchronous and requires versioning for bucket replication; it is also not a backup against deletion.
- Independent backup options documented by RustFS: Kopia (snapshot and restore of data to an S3 target with checksum verification). Choose one; a minimum for this single-node deployment is a scheduled copy of the object data to a different host or provider, plus a periodic restore drill.
- Database and object storage must be restorable to a consistent pair: keys referenced in the database that are missing are acceptable (placeholder), objects without database rows are garbage.
- Backup specifics for a single-node volume snapshot (stopping the container vs live copy) are not documented on the pages read: UNVERIFIED.

## Compatibility

README: core S3 features (upload/download, versioning, Object Lock, SSE, lifecycle, replication) are listed as available; see the S3 compatibility matrix `docs/architecture/s3-compatibility-matrix.md` in the repository for operation-level detail (not read: UNVERIFIED for checksum headers and presigned URL behavior).
