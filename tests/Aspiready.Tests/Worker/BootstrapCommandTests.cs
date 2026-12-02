using Aspiready.Core.Features.Invitations;
using Aspiready.Core.Infrastructure.Persistence;
using Aspiready.Tests.Infrastructure;
using Aspiready.Worker.Bootstrap;

using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Hosting;

namespace Aspiready.Tests.Worker;

[Trait("Category", "Integration")]
public sealed class BootstrapCommandTests : IAsyncLifetime
{
    private const string InstallerEmail = "installer@example.test";

    public async ValueTask InitializeAsync()
    {
        IntegrationFixture fixture = await IntegrationFixture.GetSharedAsync().ConfigureAwait(false);
        await fixture.DiscardWorkerAsync().ConfigureAwait(false);
        await fixture.ResetAsync().ConfigureAwait(false);
    }

    public ValueTask DisposeAsync()
    {
        return ValueTask.CompletedTask;
    }

    [Theory]
    [InlineData(null)]
    [InlineData("not-an-address")]
    public async Task ReturnsOneNamingTheSettingWhenTheInstallerEmailIsInvalid(string? installerEmail)
    {
        CancellationToken cancellationToken = TestContext.Current.CancellationToken;
        IntegrationFixture fixture = await IntegrationFixture.GetSharedAsync().ConfigureAwait(true);
        HostApplicationBuilder builder = WorkerHostFactory.CreateBuilder(fixture, installerEmail is null ? [] : [new("Bootstrap:InstallerEmail", installerEmail)]);

        int exitCode = await BootstrapCommand.RunAsync(builder, cancellationToken).ConfigureAwait(true);

        Assert.Equal(1, exitCode);
        Assert.Contains(fixture.Logs.Messages, message => message.Contains("Bootstrap__InstallerEmail", StringComparison.Ordinal));

        if (installerEmail is not null)
        {
            Assert.DoesNotContain(fixture.Logs.Messages, message => message.Contains(installerEmail, StringComparison.Ordinal));
        }
    }

    [Fact]
    public async Task ReturnsZeroAndTheRunningWorkerDeliversTheQueuedInvitationEmail()
    {
        CancellationToken cancellationToken = TestContext.Current.CancellationToken;
        IntegrationFixture fixture = await IntegrationFixture.GetSharedAsync().ConfigureAwait(true);
        HostApplicationBuilder builder = WorkerHostFactory.CreateBuilder(fixture, [new("Bootstrap:InstallerEmail", InstallerEmail), new("Bootstrap:InstallerLanguage", "pt-BR")]);

        int exitCode = await BootstrapCommand.RunAsync(builder, cancellationToken).ConfigureAwait(true);

        Assert.Equal(0, exitCode);

        PlatformDbContext platform = PlatformData.Open(fixture);
        await using (platform.ConfigureAwait(true))
        {
            Invitation invitation = await platform.Invitations.SingleAsync(cancellationToken).ConfigureAwait(true);

            Assert.Equal("pt-BR", invitation.Language);
            Assert.Equal(InvitationState.Pending, invitation.State);
        }

        _ = await fixture.GetWorkerAsync().ConfigureAwait(true);

        await Eventually.HoldsAsync(() => fixture.Emails.Delivered.Count == 1, "the long-running worker delivers the e-mail queued by bootstrap").ConfigureAwait(true);

        Assert.Contains("/pt-BR/invitation#token=", fixture.Emails.Delivered[0].TextBody, StringComparison.Ordinal);
        Assert.DoesNotContain(fixture.Logs.Messages, message => message.Contains(InstallerEmail, StringComparison.OrdinalIgnoreCase));
    }
}