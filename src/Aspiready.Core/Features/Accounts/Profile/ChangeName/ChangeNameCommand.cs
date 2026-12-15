namespace Aspiready.Core.Features.Accounts.Profile.ChangeName;

public sealed record ChangeNameCommand(Guid AccountId, string Name, int? ExpectedVersion, string? ClientAddress);