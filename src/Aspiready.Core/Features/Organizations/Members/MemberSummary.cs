namespace Aspiready.Core.Features.Organizations.Members;

public sealed record MemberSummary(Guid AccountId, string Name, string Email, bool IsSelf, Guid? PhotoVersion);