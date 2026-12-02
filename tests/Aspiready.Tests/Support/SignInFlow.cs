using System.Net;

using Aspiready.Tests.Infrastructure;

namespace Aspiready.Tests.Support;

internal static class SignInFlow
{
    public const string OptionsPath = "/api/auth/sign-in/passkey-options";

    public const string SignInPath = "/api/auth/sign-in";

    public const string ChallengePath = "/api/auth/sign-in/challenge";

    public const string CodePath = "/api/auth/sign-in/challenge/code";

    public const string PasskeyStateCookie = "__Host-aspiready-passkey-state";

    public const string SessionCookie = "__Host-aspiready-session";

    public const string ChallengeCookie = "__Host-aspiready-sign-in";

    public static async Task<string> CreateOptionsAsync(ApiSession session)
    {
        ArgumentNullException.ThrowIfNull(session);

        await session.RefreshAntiforgeryAsync().ConfigureAwait(false);

        using HttpResponseMessage response = await session.PostAsync(OptionsPath, body: null).ConfigureAwait(false);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);

        return await response.Content.ReadAsStringAsync(TestContext.Current.CancellationToken).ConfigureAwait(false);
    }

    public static async Task<HttpResponseMessage> SignInAsync(ApiSession session, string credential)
    {
        ArgumentNullException.ThrowIfNull(session);

        return await session.PostAsync(SignInPath, new { credential }).ConfigureAwait(false);
    }

    public static async Task<ApiSession> StartChallengeAsync(ApiFactory api, SignInAccount account, uint signCount = 1, string? clientAddress = null)
    {
        ArgumentNullException.ThrowIfNull(api);
        ArgumentNullException.ThrowIfNull(account);

        ApiSession session = new(api, clientAddress);
        using HttpResponseMessage response = await SignInWithAsync(session, account, signCount).ConfigureAwait(false);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.NotNull(session.CookieValue(ChallengeCookie));

        return session;
    }

    public static async Task<HttpResponseMessage> PostCodeAsync(ApiSession session, string? code)
    {
        ArgumentNullException.ThrowIfNull(session);

        return await session.PostAsync(CodePath, new { code }).ConfigureAwait(false);
    }

    public static async Task<HttpResponseMessage> SignInWithAsync(ApiSession session, SignInAccount account, uint signCount = 1)
    {
        ArgumentNullException.ThrowIfNull(session);
        ArgumentNullException.ThrowIfNull(account);

        string options = await CreateOptionsAsync(session).ConfigureAwait(false);

        return await SignInAsync(session, account.Authenticator.Get(options, account.AccountId.ToString(), signCount)).ConfigureAwait(false);
    }
}