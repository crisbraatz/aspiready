# AWS SDK for .NET v4 (S3)

Sources:
- https://docs.aws.amazon.com/sdk-for-net/v4/developer-guide/welcome.html
- https://docs.aws.amazon.com/sdk-for-net/v4/developer-guide/net-dg-v4.html
- https://docs.aws.amazon.com/sdk-for-net/v4/developer-guide/s3-apis-intro.html
- https://docs.aws.amazon.com/sdkref/latest/guide/feature-dataintegrity.html
- https://docs.aws.amazon.com/sdkfornet/v4/apidocs/items/S3/TS3Config.html
- https://docs.aws.amazon.com/sdkfornet/v4/apidocs/items/S3/TS3Client.html
- https://docs.aws.amazon.com/sdkfornet/v4/apidocs/items/S3/TGetPreSignedUrlRequest.html
- https://docs.aws.amazon.com/sdkfornet/v4/apidocs/items/Runtime/TRequestChecksumCalculation.html
- https://docs.aws.amazon.com/sdkfornet/v4/apidocs/items/Runtime/TResponseChecksumValidation.html

## Confirmed

- Package `AWSSDK.S3`. `AmazonS3Client : AmazonServiceClient, IAmazonS3, IAmazonService, ICoreAmazonS3, IDisposable`.
- `AmazonS3Config.ForcePathStyle`: "When true, requests will always use path style addressing." `ServiceURL`, `AuthenticationRegion`, `RequestChecksumCalculation`, `ResponseChecksumValidation`, `Timeout`, `MaxErrorRetry`, `UseHttp` appear in the config listing (inherited from `ClientConfig`).
- `Amazon.Runtime.RequestChecksumCalculation`: `WHEN_REQUIRED` (checksum only for operations that require it) and `WHEN_SUPPORTED` (all payloads of operations that support it). `ResponseChecksumValidation`: same two members; `WHEN_REQUIRED` validates only when the caller enabled checksum on the operation (for `GetObject`, `ChecksumMode`).
- Data-integrity guide: default `WHEN_SUPPORTED` for both settings; SDK for .NET 4.x default algorithm CRC32 (also CRC32C, SHA1, SHA256, SHA512). Settings can also come from environment `AWS_REQUEST_CHECKSUM_CALCULATION` and `AWS_RESPONSE_CHECKSUM_VALIDATION` or the shared config file.
- v4 migration, S3-specific: SigV4 always; `DoesS3BucketExist*` removed (use `DoesS3BucketExistV2*`); S3 encryption client moved to `Amazon.Extensions.S3.Encryption`; `TransferUtilityUploadRequest.CalculateContentMD5Header` removed because the SDK computes a checksum by default; `GetObjectResponse.Expires` removed (use `ExpiresString`).
- v4 general: value-type request/response properties are nullable; collections default to `null` (`AWSConfigs.InitializeCollections = true` restores V3 behavior); `RetryMode` default `Standard`; AOT-friendly client creation in `AWSSDK.Extensions.NETCore.Setup`; logging via `AWSSDK.Extensions.Logging.ILoggerAdaptor`.
- `GetPreSignedUrlRequest`: `BucketName` (required), `Key`, `Verb` (default GET), `Expires` (required), `ContentType`, `Protocol`. API reference sample: `string path = await client.GetPreSignedURLAsync(request);` with `Verb = HttpVerb.PUT`.

## Not confirmed on the pages read (UNVERIFIED)

- Exact v4 signatures of `PutObjectAsync`, `GetObjectAsync`, `DeleteObjectAsync`, `PutBucketAsync`, and the request property names (`PutObjectRequest.InputStream`, `.ContentType`). They are the standard S3 API names; verify in the API reference before use.
- Whether RustFS 1.0 rejects or accepts the default CRC32 checksum headers (including aws-chunked streaming payload signing). `WHEN_REQUIRED` is the documented opt-out; the AWS C++ docs and the data-integrity guide mention third-party services needing time to catch up.
- Maximum presigned URL lifetime for SigV4 (7 days is AWS general knowledge, not read here); this project uses minutes.

## Per-test check for third-party compatibility

Run, against the pinned RustFS image: PutObject (small and stream), GetObject, DeleteObject, GetPreSignedURL GET fetched with plain HttpClient, with the config as in SKILL.md. If it passes with `WHEN_SUPPORTED` too, still keep `WHEN_REQUIRED` for stability across RustFS upgrades.
