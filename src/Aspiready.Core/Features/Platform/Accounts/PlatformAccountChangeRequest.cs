namespace Aspiready.Core.Features.Platform.Accounts;

internal sealed record PlatformAccountChangeRequest(
    PlatformAccountChange Change,
    Guid AccountId,
    Guid TargetAccountId,
    int? ExpectedVersion,
    Guid? GrantId,
    string? ClientAddress);