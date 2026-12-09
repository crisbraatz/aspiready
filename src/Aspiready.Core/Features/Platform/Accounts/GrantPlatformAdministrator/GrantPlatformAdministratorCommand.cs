namespace Aspiready.Core.Features.Platform.Accounts.GrantPlatformAdministrator;

public sealed record GrantPlatformAdministratorCommand(Guid AccountId, Guid TargetAccountId, int? ExpectedVersion, Guid? GrantId, string? ClientAddress);