using Aspiready.Core.Features.Organizations;

namespace Aspiready.Core.Features.Platform.Organizations.ListPlatformOrganizationMembers;

public sealed record PlatformOrganizationMember(Guid AccountId, string Name, string Email, MembershipRole Role, MembershipStatus Status);