using Aspiready.Core.Features.Organizations;

namespace Aspiready.Api.Features.Organizations;

internal static class MembershipRoles
{
    public const string Administrator = "administrator";

    public const string Member = "member";

    public static string ToText(MembershipRole role)
    {
        return role switch
        {
            MembershipRole.Administrator => Administrator,
            MembershipRole.Member => Member,
            _ => throw new ArgumentOutOfRangeException(nameof(role), role, "Unknown membership role."),
        };
    }

    public static MembershipRole? Parse(string? text)
    {
        return text switch
        {
            Administrator => MembershipRole.Administrator,
            Member => MembershipRole.Member,
            _ => null,
        };
    }
}