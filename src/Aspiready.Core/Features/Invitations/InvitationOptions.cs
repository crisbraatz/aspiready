namespace Aspiready.Core.Features.Invitations;

public sealed class InvitationOptions
{
    public const string SectionName = "Invitations";

    public TimeSpan InstallerValidity { get; set; } = TimeSpan.FromHours(24);

    public TimeSpan OrganizationValidity { get; set; } = TimeSpan.FromHours(24);

    public TimeSpan MemberValidity { get; set; } = TimeSpan.FromHours(24);
}