extern alias ApiAssembly;

using ApiAssembly::Aspiready.Api.Infrastructure.RateLimiting;

namespace Aspiready.Tests.Api.Infrastructure.RateLimiting;

public sealed class RateLimitingOptionsTests
{
    [Fact]
    [Trait("Category", "Unit")]
    public void DefaultsAreTenExchangesAndThirtyOtherRequestsEveryFifteenMinutes()
    {
        RateLimitingOptions options = new();

        Assert.Equal(10, options.TokenExchange.PermitLimit);
        Assert.Equal(TimeSpan.FromMinutes(15), options.TokenExchange.Window);
        Assert.Equal(30, options.Invitations.PermitLimit);
        Assert.Equal(TimeSpan.FromMinutes(15), options.Invitations.Window);
        Assert.Equal(30, options.SignIn.PermitLimit);
        Assert.Equal(10, options.TotpVerification.PermitLimit);
        Assert.Equal(20, options.Grants.PermitLimit);
        Assert.Equal(TimeSpan.FromMinutes(15), options.SignIn.Window);
        Assert.Equal(TimeSpan.FromMinutes(15), options.TotpVerification.Window);
        Assert.Equal(TimeSpan.FromMinutes(15), options.Grants.Window);
    }

    [Fact]
    [Trait("Category", "Unit")]
    public void RecoveryDefaultsLimitRequestsEmailsVerificationsAndSessions()
    {
        RateLimitingOptions options = new();

        Assert.Equal(10, options.RecoveryRequests.PermitLimit);
        Assert.Equal(TimeSpan.FromMinutes(15), options.RecoveryRequests.Window);
        Assert.Equal(3, options.RecoveryEmail.PermitLimit);
        Assert.Equal(TimeSpan.FromHours(1), options.RecoveryEmail.Window);
        Assert.Equal(10, options.RecoveryVerification.PermitLimit);
        Assert.Equal(TimeSpan.FromMinutes(15), options.RecoveryVerification.Window);
        Assert.Equal(30, options.RecoverySession.PermitLimit);
        Assert.Equal(TimeSpan.FromMinutes(15), options.RecoverySession.Window);
    }

    [Fact]
    [Trait("Category", "Unit")]
    public void OrganizationDefaultsLimitCreationPerHourAndInvitationManagementPerQuarterHour()
    {
        RateLimitingOptions options = new();

        Assert.Equal(10, options.OrganizationCreation.PermitLimit);
        Assert.Equal(TimeSpan.FromHours(1), options.OrganizationCreation.Window);
        Assert.Equal(10, options.OrganizationInvitations.PermitLimit);
        Assert.Equal(TimeSpan.FromMinutes(15), options.OrganizationInvitations.Window);
        Assert.Equal(20, options.LogoUploads.PermitLimit);
        Assert.Equal(TimeSpan.FromMinutes(15), options.LogoUploads.Window);
        Assert.Equal(20, options.OrganizationChanges.PermitLimit);
        Assert.Equal(TimeSpan.FromMinutes(15), options.OrganizationChanges.Window);
    }

    [Fact]
    [Trait("Category", "Unit")]
    public void MembershipDefaultsLimitChangesPerAccountAndInvitationSendingPerOrganization()
    {
        RateLimitingOptions options = new();

        Assert.Equal(30, options.MembershipChanges.PermitLimit);
        Assert.Equal(TimeSpan.FromMinutes(15), options.MembershipChanges.Window);
        Assert.Equal(50, options.OrganizationInvitationSending.PermitLimit);
        Assert.Equal(TimeSpan.FromHours(1), options.OrganizationInvitationSending.Window);
    }

    [Fact]
    [Trait("Category", "Unit")]
    public void PlatformChangesDefaultsToThirtyPerFifteenMinutes()
    {
        RateLimitingOptions options = new();

        Assert.Equal(30, options.PlatformChanges.PermitLimit);
        Assert.Equal(TimeSpan.FromMinutes(15), options.PlatformChanges.Window);
    }

    [Fact]
    [Trait("Category", "Unit")]
    public void ProfileChangesDefaultsToThirtyPerFifteenMinutes()
    {
        RateLimitingOptions options = new();

        Assert.Equal(30, options.ProfileChanges.PermitLimit);
        Assert.Equal(TimeSpan.FromMinutes(15), options.ProfileChanges.Window);
    }

    [Fact]
    [Trait("Category", "Unit")]
    public void PhotoUploadsDefaultsToTwentyPerFifteenMinutes()
    {
        RateLimitingOptions options = new();

        Assert.Equal(20, options.PhotoUploads.PermitLimit);
        Assert.Equal(TimeSpan.FromMinutes(15), options.PhotoUploads.Window);
    }

    [Fact]
    [Trait("Category", "Unit")]
    public void EmailChangeRequestsDefaultsToFivePerHour()
    {
        RateLimitingOptions options = new();

        Assert.Equal(5, options.EmailChangeRequests.PermitLimit);
        Assert.Equal(TimeSpan.FromHours(1), options.EmailChangeRequests.Window);
    }

    [Fact]
    [Trait("Category", "Unit")]
    public void EmailChangeEmailDefaultsToThreePerHour()
    {
        RateLimitingOptions options = new();

        Assert.Equal(3, options.EmailChangeEmail.PermitLimit);
        Assert.Equal(TimeSpan.FromHours(1), options.EmailChangeEmail.Window);
    }

    [Fact]
    [Trait("Category", "Unit")]
    public void EmailChangeVerificationDefaultsToTenPerFifteenMinutes()
    {
        RateLimitingOptions options = new();

        Assert.Equal(10, options.EmailChangeVerification.PermitLimit);
        Assert.Equal(TimeSpan.FromMinutes(15), options.EmailChangeVerification.Window);
    }

    [Fact]
    [Trait("Category", "Unit")]
    public void AccountDeletionDefaultsToFivePerFifteenMinutes()
    {
        RateLimitingOptions options = new();

        Assert.Equal(5, options.AccountDeletion.PermitLimit);
        Assert.Equal(TimeSpan.FromMinutes(15), options.AccountDeletion.Window);
    }

    [Fact]
    [Trait("Category", "Unit")]
    public void NoteChangesDefaultsToSixtyPerFifteenMinutes()
    {
        RateLimitingOptions options = new();

        Assert.Equal(60, options.NoteChanges.PermitLimit);
        Assert.Equal(TimeSpan.FromMinutes(15), options.NoteChanges.Window);
    }

    [Theory]
    [Trait("Category", "Unit")]
    [InlineData(RateLimitPolicies.TokenExchange)]
    [InlineData(RateLimitPolicies.Invitations)]
    [InlineData(RateLimitPolicies.SignIn)]
    [InlineData(RateLimitPolicies.TotpVerification)]
    [InlineData(RateLimitPolicies.Grants)]
    [InlineData(RateLimitPolicies.RecoveryRequests)]
    [InlineData(RateLimitPolicies.RecoveryEmail)]
    [InlineData(RateLimitPolicies.RecoveryVerification)]
    [InlineData(RateLimitPolicies.RecoverySession)]
    [InlineData(RateLimitPolicies.OrganizationCreation)]
    [InlineData(RateLimitPolicies.OrganizationInvitations)]
    [InlineData(RateLimitPolicies.LogoUploads)]
    [InlineData(RateLimitPolicies.OrganizationChanges)]
    [InlineData(RateLimitPolicies.MembershipChanges)]
    [InlineData(RateLimitPolicies.PlatformChanges)]
    [InlineData(RateLimitPolicies.OrganizationInvitationSending)]
    [InlineData(RateLimitPolicies.ProfileChanges)]
    [InlineData(RateLimitPolicies.PhotoUploads)]
    [InlineData(RateLimitPolicies.EmailChangeRequests)]
    [InlineData(RateLimitPolicies.EmailChangeEmail)]
    [InlineData(RateLimitPolicies.EmailChangeVerification)]
    [InlineData(RateLimitPolicies.AccountDeletion)]
    [InlineData(RateLimitPolicies.NoteChanges)]
    public void EveryPolicyResolvesItsOwnSettings(string policy)
    {
        RateLimitingOptions options = new();
        Dictionary<string, RateLimitPolicyOptions> expected = new(StringComparer.Ordinal)
        {
            [RateLimitPolicies.TokenExchange] = options.TokenExchange,
            [RateLimitPolicies.Invitations] = options.Invitations,
            [RateLimitPolicies.SignIn] = options.SignIn,
            [RateLimitPolicies.TotpVerification] = options.TotpVerification,
            [RateLimitPolicies.Grants] = options.Grants,
            [RateLimitPolicies.RecoveryRequests] = options.RecoveryRequests,
            [RateLimitPolicies.RecoveryEmail] = options.RecoveryEmail,
            [RateLimitPolicies.RecoveryVerification] = options.RecoveryVerification,
            [RateLimitPolicies.RecoverySession] = options.RecoverySession,
            [RateLimitPolicies.OrganizationCreation] = options.OrganizationCreation,
            [RateLimitPolicies.OrganizationInvitations] = options.OrganizationInvitations,
            [RateLimitPolicies.LogoUploads] = options.LogoUploads,
            [RateLimitPolicies.OrganizationChanges] = options.OrganizationChanges,
            [RateLimitPolicies.MembershipChanges] = options.MembershipChanges,
            [RateLimitPolicies.PlatformChanges] = options.PlatformChanges,
            [RateLimitPolicies.OrganizationInvitationSending] = options.OrganizationInvitationSending,
            [RateLimitPolicies.ProfileChanges] = options.ProfileChanges,
            [RateLimitPolicies.PhotoUploads] = options.PhotoUploads,
            [RateLimitPolicies.EmailChangeRequests] = options.EmailChangeRequests,
            [RateLimitPolicies.EmailChangeEmail] = options.EmailChangeEmail,
            [RateLimitPolicies.EmailChangeVerification] = options.EmailChangeVerification,
            [RateLimitPolicies.AccountDeletion] = options.AccountDeletion,
            [RateLimitPolicies.NoteChanges] = options.NoteChanges,
        };

        Assert.Same(expected[policy], options.For(policy));
    }

    [Fact]
    [Trait("Category", "Unit")]
    public void UnknownPolicyIsRejected()
    {
        _ = Assert.Throws<ArgumentOutOfRangeException>(() => new RateLimitingOptions().For("unknown"));
    }
}