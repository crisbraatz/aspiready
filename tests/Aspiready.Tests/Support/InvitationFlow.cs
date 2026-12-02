using System.Net;
using System.Text.Json;

using Aspiready.Core.Features.Invitations;
using Aspiready.Core.Infrastructure.Persistence;
using Aspiready.Tests.Infrastructure;

using Microsoft.EntityFrameworkCore;

namespace Aspiready.Tests.Support;

internal static class InvitationFlow
{
    public static async Task<HttpResponseMessage> ExchangeAsync(ApiSession session, string token)
    {
        ArgumentNullException.ThrowIfNull(session);

        await session.RefreshAntiforgeryAsync().ConfigureAwait(false);

        return await session.PostAsync("/api/invitations/exchange", new { token }).ConfigureAwait(false);
    }

    public static async Task<string> CreateOptionsAsync(ApiSession session, string name)
    {
        ArgumentNullException.ThrowIfNull(session);

        using HttpResponseMessage response = await session.PostAsync("/api/invitations/current/passkey-creation-options", new { name }).ConfigureAwait(false);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);

        return await response.Content.ReadAsStringAsync(TestContext.Current.CancellationToken).ConfigureAwait(false);
    }

    public static async Task<HttpResponseMessage> AcceptAsync(ApiSession session, string name, string credential, string? language = null, IReadOnlyDictionary<string, object?>? extraFields = null)
    {
        ArgumentNullException.ThrowIfNull(session);

        Dictionary<string, object?> body = new(StringComparer.Ordinal) { ["name"] = name, ["credential"] = credential };

        if (language is not null)
        {
            body["language"] = language;
        }

        foreach (KeyValuePair<string, object?> field in extraFields ?? new Dictionary<string, object?>(StringComparer.Ordinal))
        {
            body[field.Key] = field.Value;
        }

        return await session.PostAsync("/api/invitations/current/acceptance", body).ConfigureAwait(false);
    }

    public static async Task<string> CompleteAsync(IntegrationFixture fixture, ApiSession session, SeededInvitation seeded, string name = "Ana Installer", string? language = null)
    {
        ArgumentNullException.ThrowIfNull(fixture);
        ArgumentNullException.ThrowIfNull(session);
        ArgumentNullException.ThrowIfNull(seeded);

        using HttpResponseMessage exchange = await ExchangeAsync(session, seeded.Token).ConfigureAwait(false);
        Assert.Equal(HttpStatusCode.OK, exchange.StatusCode);

        string options = await CreateOptionsAsync(session, name).ConfigureAwait(false);
        using SoftwareAuthenticator authenticator = new();
        using HttpResponseMessage accepted = await AcceptAsync(session, name, authenticator.Create(options), language).ConfigureAwait(false);
        Assert.Equal(HttpStatusCode.Created, accepted.StatusCode);

        using JsonDocument body = JsonDocument.Parse(await accepted.Content.ReadAsStringAsync(TestContext.Current.CancellationToken).ConfigureAwait(false));

        return body.RootElement.GetProperty("recoveryKey").GetString()!;
    }

    public static async Task MarkAsync(IntegrationFixture fixture, Guid invitationId, InvitationState state)
    {
        ArgumentNullException.ThrowIfNull(fixture);

        PlatformDbContext platform = PlatformData.Open(fixture);
        await using (platform.ConfigureAwait(false))
        {
            _ = await platform.Invitations
                .Where(invitation => invitation.Id == invitationId)
                .ExecuteUpdateAsync(setters => setters.SetProperty(invitation => invitation.State, state), TestContext.Current.CancellationToken)
                .ConfigureAwait(false);
        }
    }
}