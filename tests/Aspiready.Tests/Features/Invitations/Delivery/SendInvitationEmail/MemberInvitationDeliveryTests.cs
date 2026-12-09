using Aspiready.Core.Common.Email;
using Aspiready.Core.Features.Invitations;
using Aspiready.Core.Features.Invitations.Delivery.SendInvitationEmail;
using Aspiready.Core.Features.Organizations;
using Aspiready.Tests.Infrastructure;
using Aspiready.Tests.Support;
using Aspiready.Worker.Hosting;

using Microsoft.Extensions.Hosting;

using Wolverine;

namespace Aspiready.Tests.Features.Invitations.Delivery.SendInvitationEmail;

[Trait("Category", "Integration")]
public sealed class MemberInvitationDeliveryTests : IAsyncLifetime
{
    private const string Recipient = "recipient@example.test";

    public async ValueTask InitializeAsync()
    {
        IntegrationFixture fixture = await IntegrationFixture.GetSharedAsync().ConfigureAwait(false);
        _ = await fixture.GetWorkerAsync().ConfigureAwait(false);

        await fixture.ResetAsync().ConfigureAwait(false);
    }

    public ValueTask DisposeAsync()
    {
        return ValueTask.CompletedTask;
    }

    [Fact]
    public async Task MemberInvitationUsesTheMemberValidityTheLocalizedRoleAndNamesTheOrganization()
    {
        CancellationToken cancellationToken = TestContext.Current.CancellationToken;
        IntegrationFixture fixture = await IntegrationFixture.GetSharedAsync().ConfigureAwait(true);
        SeededOrganization seeded = await OrganizationSeed.SeedAsync(fixture, "Acme & Sons", "owner@example.test", status: OrganizationStatus.Active).ConfigureAwait(true);
        SeededInvitation member = await MemberInvitationSeed.AddAsync(fixture, seeded.Organization.Id, Recipient, MembershipRole.Administrator, language: "pt-BR", sent: false, validity: TimeSpan.FromHours(72)).ConfigureAwait(true);
        await fixture.DiscardWorkerAsync().ConfigureAwait(true);
        Dictionary<string, string?> settings = new(StringComparer.Ordinal) { ["Invitations:MemberValidity"] = "3.00:00:00" };
        HostApplicationBuilder builder = WorkerHostFactory.CreateBuilder(fixture, settings);
        _ = builder.AddWorkerServices(listenForMessages: false);
        _ = builder.Services.RunWolverineInSoloMode();

        using IHost host = builder.Build();
        await host.StartAsync(cancellationToken).ConfigureAwait(true);

        try
        {
            await host.MessageBus().InvokeAsync(new SendInvitationEmailCommand(member.Invitation.Id), cancellationToken).ConfigureAwait(true);
        }
        finally
        {
            await host.StopAsync(CancellationToken.None).ConfigureAwait(true);
        }

        EmailContent delivered = Assert.Single(fixture.Emails.Delivered);
        Invitation stored = await BootstrapTestSupport.ReadInvitationAsync(fixture, member.Invitation.Id, cancellationToken).ConfigureAwait(true);

        Assert.Contains("72", delivered.TextBody, StringComparison.Ordinal);
        Assert.Contains("administrador(a)", delivered.TextBody, StringComparison.Ordinal);
        Assert.Contains("Acme &amp; Sons", delivered.HtmlBody, StringComparison.Ordinal);
        Assert.Contains("/pt-BR/invitation#token=", delivered.TextBody, StringComparison.Ordinal);
        Assert.DoesNotContain("Acme", delivered.Subject, StringComparison.Ordinal);
        _ = Assert.NotNull(stored.SentAt);
        Assert.DoesNotContain(fixture.Logs.Messages, message => message.Contains("Acme", StringComparison.Ordinal) || message.Contains(Recipient, StringComparison.OrdinalIgnoreCase));
    }
}