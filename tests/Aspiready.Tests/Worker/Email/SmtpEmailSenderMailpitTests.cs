using System.Text.Json;

using Aspiready.Core.Common.Email;
using Aspiready.Worker.Email;

using DotNet.Testcontainers.Builders;
using DotNet.Testcontainers.Containers;

using MailKit.Security;

using Microsoft.Extensions.Options;

namespace Aspiready.Tests.Worker.Email;

[Trait("Category", "Integration")]
public sealed class SmtpEmailSenderMailpitTests : IAsyncLifetime
{
    private const int SmtpPort = 1025;

    private const int HttpPort = 8025;

    private readonly IContainer _mailpit = new ContainerBuilder("docker.io/axllent/mailpit:v1.34.1")
        .WithPortBinding(SmtpPort, assignRandomHostPort: true)
        .WithPortBinding(HttpPort, assignRandomHostPort: true)
        .WithWaitStrategy(Wait.ForUnixContainer().UntilHttpRequestIsSucceeded(request => request.ForPort(HttpPort).ForPath("/livez")))
        .Build();

    public async ValueTask InitializeAsync()
    {
        await _mailpit.StartAsync(TestContext.Current.CancellationToken).ConfigureAwait(false);
    }

    public async ValueTask DisposeAsync()
    {
        await _mailpit.DisposeAsync().ConfigureAwait(false);
    }

    [Fact]
    public async Task DeliversTheMessageWithBothBodiesToTheSmtpServer()
    {
        CancellationToken cancellationToken = TestContext.Current.CancellationToken;
        SmtpEmailSender sender = new(Options.Create(new SmtpOptions
        {
            Host = _mailpit.Hostname,
            Port = _mailpit.GetMappedPublicPort(SmtpPort),
            SecureSocketOptions = SecureSocketOptions.None,
            FromAddress = "no-reply@aspiready.test",
            FromName = "aspiready",
        }));

        await sender.SendAsync(new EmailContent("person@example.test", "Subject é ü", "Plain body", "<p>Html body</p>"), cancellationToken).ConfigureAwait(true);

        using HttpClient client = new() { BaseAddress = new Uri($"http://{_mailpit.Hostname}:{_mailpit.GetMappedPublicPort(HttpPort)}") };
        string json = await client.GetStringAsync(new Uri("/api/v1/messages", UriKind.Relative), cancellationToken).ConfigureAwait(true);
        using JsonDocument document = JsonDocument.Parse(json);
        JsonElement message = document.RootElement.GetProperty("messages")[0];

        Assert.Equal(1, document.RootElement.GetProperty("total").GetInt32());
        Assert.Equal("Subject é ü", message.GetProperty("Subject").GetString());
        Assert.Equal("person@example.test", message.GetProperty("To")[0].GetProperty("Address").GetString());
        Assert.Equal("no-reply@aspiready.test", message.GetProperty("From").GetProperty("Address").GetString());

        string id = message.GetProperty("ID").GetString()!;
        string detail = await client.GetStringAsync(new Uri($"/api/v1/message/{id}", UriKind.Relative), cancellationToken).ConfigureAwait(true);
        using JsonDocument full = JsonDocument.Parse(detail);

        Assert.Contains("Plain body", full.RootElement.GetProperty("Text").GetString(), StringComparison.Ordinal);
        Assert.Contains("Html body", full.RootElement.GetProperty("HTML").GetString(), StringComparison.Ordinal);
    }

    [Fact]
    public async Task UnreachableServerIsReportedAsTransient()
    {
        SmtpEmailSender sender = new(Options.Create(new SmtpOptions
        {
            Host = "127.0.0.1",
            Port = 1,
            SecureSocketOptions = SecureSocketOptions.None,
            FromAddress = "no-reply@aspiready.test",
            Timeout = TimeSpan.FromSeconds(5),
        }));

        TransientEmailDeliveryException exception = await Assert.ThrowsAsync<TransientEmailDeliveryException>(
            () => sender.SendAsync(new EmailContent("person@example.test", "Subject", "Text", "<p>Html</p>"), TestContext.Current.CancellationToken)).ConfigureAwait(true);

        Assert.DoesNotContain("example.test", exception.Message, StringComparison.Ordinal);
    }
}