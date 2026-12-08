using Aspiready.Tests.Infrastructure;

namespace Aspiready.Tests.Support;

internal sealed class SeededAccount : IDisposable
{
    public SeededAccount(ApiFactory api, Guid accountId, string sessionToken)
    {
        ArgumentNullException.ThrowIfNull(api);

        AccountId = accountId;
        Session = new ApiSession(api, clientAddress: "198.51.100.23");
        Session.AddCookie(SignInFlow.SessionCookie, sessionToken);
    }

    public Guid AccountId { get; }

    public ApiSession Session { get; }

    public void Dispose()
    {
        Session.Dispose();
    }
}