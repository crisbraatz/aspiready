using System.Net;
using System.Text.Json;

using Aspiready.Core.Common.Email;
using Aspiready.Core.Features.Invitations;
using Aspiready.Core.Features.Organizations;
using Aspiready.Core.Infrastructure.Persistence;
using Aspiready.Tests.Infrastructure;
using Aspiready.Tests.Support;

using Microsoft.EntityFrameworkCore;

namespace Aspiready.Tests.Features.Organizations.Members;

[Trait("Category", "Integration")]
public sealed class MembersPrivacyTests : IAsyncLifetime
{
    private const string AdministratorName = "Ana Administrator";

    private const string AdministratorEmail = "administrator@example.test";

    private const string TargetName = "Tiago Privatetarget";

    private const string TargetEmail = "privatetarget@example.test";

    private const string InviteeEmail = "privateinvitee@example.test";

    private const string ChangedEmail = "privatechanged@example.test";

    private const string CancelledEmail = "privatecancelled@example.test";

    private const string OrganizationName = "Acme";

    public async ValueTask InitializeAsync()
    {
        await MembershipChangeContract.InitializeAsync().ConfigureAwait(false);
    }

    public ValueTask DisposeAsync()
    {
        return ValueTask.CompletedTask;
    }

    [Fact]
    public async Task InvitingAndManagingMembersLeavesNoNamesOrAddressesInLogsTracesOrAuditRows()
    {
        CancellationToken cancellationToken = TestContext.Current.CancellationToken;
        IntegrationFixture fixture = await IntegrationFixture.GetSharedAsync().ConfigureAwait(true);
        using TraceCapture traces = new();
        using MemberScenario scenario = await MemberScenario.CreateAsync(fixture).ConfigureAwait(true);
        Guid target = await scenario.AddMemberAsync(TargetEmail, TargetName).ConfigureAwait(true);
        ApiSession session = scenario.Administrator.Session;

        using HttpResponseMessage invited = await session.PostAsync(scenario.InvitationsPath, new { email = InviteeEmail, role = "member", language = "en" }).ConfigureAwait(true);
        using HttpResponseMessage cancelledInvite = await session.PostAsync(scenario.InvitationsPath, new { email = CancelledEmail, role = "member", language = "en" }).ConfigureAwait(true);
        Invitation[] pending = await MemberInvitationSeed.ForOrganizationAsync(fixture, scenario.OrganizationId).ConfigureAwait(true);
        Guid inviteeId = pending.Single(invitation => string.Equals(invitation.Email, InviteeEmail, StringComparison.Ordinal)).Id;
        Guid cancelledId = pending.Single(invitation => string.Equals(invitation.Email, CancelledEmail, StringComparison.Ordinal)).Id;

        using HttpResponseMessage resent = await session.PostAsync($"{scenario.InvitationsPath}/{inviteeId}/resend", body: null).ConfigureAwait(true);
        Invitation[] afterResend = await MemberInvitationSeed.ForOrganizationAsync(fixture, scenario.OrganizationId).ConfigureAwait(true);
        Guid resentId = afterResend.Single(invitation => string.Equals(invitation.Email, InviteeEmail, StringComparison.Ordinal) && invitation.State == InvitationState.Pending).Id;
        using HttpResponseMessage changed = await session.RequestAsync(HttpMethod.Put, $"{scenario.InvitationsPath}/{resentId}", new { email = ChangedEmail }).ConfigureAwait(true);
        using HttpResponseMessage cancelled = await session.RequestAsync(HttpMethod.Delete, $"{scenario.InvitationsPath}/{cancelledId}").ConfigureAwait(true);
        using HttpResponseMessage listed = await session.GetAsync($"{scenario.InvitationsPath}").ConfigureAwait(true);

        Assert.Equal(HttpStatusCode.Created, invited.StatusCode);
        Assert.Equal(HttpStatusCode.Created, cancelledInvite.StatusCode);
        Assert.Equal(HttpStatusCode.NoContent, resent.StatusCode);
        Assert.Equal(HttpStatusCode.NoContent, changed.StatusCode);
        Assert.Equal(HttpStatusCode.NoContent, cancelled.StatusCode);
        Assert.Equal(HttpStatusCode.OK, listed.StatusCode);

        using HttpResponseMessage role = await Change(session, scenario, target, HttpMethod.Put, "/role", new { role = "administrator" }).ConfigureAwait(true);
        using HttpResponseMessage blocked = await Change(session, scenario, target, HttpMethod.Post, "/block", new { }).ConfigureAwait(true);
        using HttpResponseMessage unblocked = await Change(session, scenario, target, HttpMethod.Delete, "/block", body: null).ConfigureAwait(true);
        using HttpResponseMessage removed = await Change(session, scenario, target, HttpMethod.Delete, string.Empty, body: null).ConfigureAwait(true);

        Assert.Equal(HttpStatusCode.OK, role.StatusCode);
        Assert.Equal(HttpStatusCode.OK, blocked.StatusCode);
        Assert.Equal(HttpStatusCode.OK, unblocked.StatusCode);
        Assert.Equal(HttpStatusCode.NoContent, removed.StatusCode);

        await Eventually.HoldsAsync(() => GuaranteedEmailsDelivered(fixture), "the e-mails that no later change can supersede are delivered").ConfigureAwait(true);

        string[] personal = [AdministratorName, AdministratorEmail, TargetName, TargetEmail, InviteeEmail, ChangedEmail, CancelledEmail, OrganizationName];

        AssertNoneIn([.. fixture.Logs.Messages], personal);
        AssertNoneIn(traces.Values, personal);
        AssertNoneIn(await AuditTextAsync(fixture, cancellationToken).ConfigureAwait(true), personal);
        Assert.NotEmpty(traces.Values);
    }

    private static bool GuaranteedEmailsDelivered(IntegrationFixture fixture)
    {
        // The invitations to the first and the cancelled address are skipped when the change reaches them while still pending,
        // so only the last invitation and the four notifications to the member are certain.
        IReadOnlyList<EmailContent> delivered = fixture.Emails.Delivered;

        return delivered.Any(email => string.Equals(email.RecipientAddress, ChangedEmail, StringComparison.OrdinalIgnoreCase))
            && delivered.Count(email => string.Equals(email.RecipientAddress, TargetEmail, StringComparison.OrdinalIgnoreCase)) >= 4;
    }

    private static async Task<HttpResponseMessage> Change(ApiSession session, MemberScenario scenario, Guid target, HttpMethod method, string suffix, object? body)
    {
        Membership membership = await MembershipChangeSupport.ReadAsync(scenario.Fixture, scenario.OrganizationId, target).ConfigureAwait(false);

        return await session.RequestAsync(method, $"{scenario.MembersPath}/{target}{suffix}", body, ifMatch: MembershipChangeSupport.IfMatch(membership)).ConfigureAwait(false);
    }

    private static async Task<string[]> AuditTextAsync(IntegrationFixture fixture, CancellationToken cancellationToken)
    {
        PlatformDbContext platform = PlatformData.Open(fixture);
        await using (platform.ConfigureAwait(false))
        {
            List<Core.Features.Audit.AuditEntry> entries = await platform.AuditEntries.AsNoTracking().ToListAsync(cancellationToken).ConfigureAwait(false);

            return [.. entries.Select(entry => JsonSerializer.Serialize(entry))];
        }
    }

    private static void AssertNoneIn(IReadOnlyCollection<string> haystack, string[] needles)
    {
        foreach (string needle in needles)
        {
            Assert.DoesNotContain(haystack, text => text.Contains(needle, StringComparison.OrdinalIgnoreCase));
        }
    }
}