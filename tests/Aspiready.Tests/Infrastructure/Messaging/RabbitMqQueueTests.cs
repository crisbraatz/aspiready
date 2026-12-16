using Aspiready.Core.Infrastructure.Messaging;

using Microsoft.Extensions.Hosting;

namespace Aspiready.Tests.Infrastructure.Messaging;

[Trait("Category", "Integration")]
public sealed class RabbitMqQueueTests : IAsyncLifetime
{
    public async ValueTask InitializeAsync()
    {
        await IntegrationFixture.ResetSharedAsync().ConfigureAwait(false);
    }

    public ValueTask DisposeAsync()
    {
        return ValueTask.CompletedTask;
    }

    [Fact]
    public async Task InvitationEmailQueueIsAQuorumQueue()
    {
        IntegrationFixture fixture = await IntegrationFixture.GetSharedAsync().ConfigureAwait(true);
        IHost worker = await fixture.GetWorkerAsync().ConfigureAwait(true);

        Assert.NotNull(worker);

        string queues = await fixture.ListRabbitMqQueuesAsync().ConfigureAwait(true);

        Assert.Matches($@"{MessagingHostingExtensions.InvitationEmailQueue}\s+quorum", queues);
    }

    [Fact]
    public async Task SecurityNotificationEmailQueueIsAQuorumQueue()
    {
        IntegrationFixture fixture = await IntegrationFixture.GetSharedAsync().ConfigureAwait(true);
        IHost worker = await fixture.GetWorkerAsync().ConfigureAwait(true);

        Assert.NotNull(worker);

        string queues = await fixture.ListRabbitMqQueuesAsync().ConfigureAwait(true);

        Assert.Matches($@"{MessagingHostingExtensions.SecurityNotificationEmailQueue}\s+quorum", queues);
    }

    [Fact]
    public async Task RecoveryCodeEmailQueueIsAQuorumQueue()
    {
        IntegrationFixture fixture = await IntegrationFixture.GetSharedAsync().ConfigureAwait(true);
        IHost worker = await fixture.GetWorkerAsync().ConfigureAwait(true);

        Assert.NotNull(worker);

        string queues = await fixture.ListRabbitMqQueuesAsync().ConfigureAwait(true);

        Assert.Matches($@"{MessagingHostingExtensions.RecoveryCodeEmailQueue}\s+quorum", queues);
    }

    [Fact]
    public async Task EmailChangeEmailQueueIsAQuorumQueue()
    {
        IntegrationFixture fixture = await IntegrationFixture.GetSharedAsync().ConfigureAwait(true);
        IHost worker = await fixture.GetWorkerAsync().ConfigureAwait(true);

        Assert.NotNull(worker);

        string queues = await fixture.ListRabbitMqQueuesAsync().ConfigureAwait(true);

        Assert.Matches($@"{MessagingHostingExtensions.EmailChangeEmailQueue}\s+quorum", queues);
    }

    [Fact]
    public async Task AccountDeletionEmailQueueIsAQuorumQueue()
    {
        IntegrationFixture fixture = await IntegrationFixture.GetSharedAsync().ConfigureAwait(true);
        IHost worker = await fixture.GetWorkerAsync().ConfigureAwait(true);

        Assert.NotNull(worker);

        string queues = await fixture.ListRabbitMqQueuesAsync().ConfigureAwait(true);

        Assert.Matches($@"{MessagingHostingExtensions.AccountDeletionEmailQueue}\s+quorum", queues);
    }

    [Fact]
    public async Task NoteNotificationEmailQueueIsAQuorumQueue()
    {
        IntegrationFixture fixture = await IntegrationFixture.GetSharedAsync().ConfigureAwait(true);
        IHost worker = await fixture.GetWorkerAsync().ConfigureAwait(true);

        Assert.NotNull(worker);

        string queues = await fixture.ListRabbitMqQueuesAsync().ConfigureAwait(true);

        Assert.Matches($@"{MessagingHostingExtensions.NoteNotificationEmailQueue}\s+quorum", queues);
    }
}