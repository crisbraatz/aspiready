namespace Aspiready.Core.Features.Platform.Accounts.RevokePlatformAdministrator;

public sealed record RevokePlatformAdministratorCommand(Guid AccountId, Guid TargetAccountId, int? ExpectedVersion, Guid? GrantId, string? ClientAddress);