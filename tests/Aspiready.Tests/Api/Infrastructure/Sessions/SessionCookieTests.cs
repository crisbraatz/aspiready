extern alias ApiAssembly;

using ApiAssembly::Aspiready.Api.Infrastructure.Sessions;

using Aspiready.Core.Features.Accounts.Sessions;

using Microsoft.AspNetCore.Http;

namespace Aspiready.Tests.Api.Infrastructure.Sessions;

[Trait("Category", "Unit")]
public sealed class SessionCookieTests
{
    [Fact]
    public void TheCookieIsHostPrefixedHttpOnlySecureStrictAndLastsTheAbsoluteLifetime()
    {
        DefaultHttpContext httpContext = new();

        SessionCookie.Write(httpContext.Response, SessionToken.Generate(), TimeSpan.FromHours(24));

        string cookie = httpContext.Response.Headers.SetCookie.ToString();

        Assert.StartsWith("__Host-aspiready-session=", cookie, StringComparison.Ordinal);
        Assert.Contains("httponly", cookie, StringComparison.OrdinalIgnoreCase);
        Assert.Contains("secure", cookie, StringComparison.OrdinalIgnoreCase);
        Assert.Contains("samesite=strict", cookie, StringComparison.OrdinalIgnoreCase);
        Assert.Contains("path=/", cookie, StringComparison.OrdinalIgnoreCase);
        Assert.Contains("max-age=86400", cookie, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain("domain=", cookie, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public void TheCookieValueIsTheTokenItselfAndReadsBack()
    {
        string token = SessionToken.Generate();
        DefaultHttpContext writer = new();
        SessionCookie.Write(writer.Response, token, TimeSpan.FromHours(1));
        DefaultHttpContext reader = new();
        reader.Request.Headers.Cookie = $"{SessionCookie.Name}={token}";

        Assert.Contains($"{SessionCookie.Name}={token}", writer.Response.Headers.SetCookie.ToString(), StringComparison.Ordinal);
        Assert.Equal(token, SessionCookie.Read(reader.Request), StringComparer.Ordinal);
    }

    [Fact]
    public void AMissingCookieReadsAsNull()
    {
        Assert.Null(SessionCookie.Read(new DefaultHttpContext().Request));
    }

    [Fact]
    public void DeletingExpiresTheCookieWithTheSameScope()
    {
        DefaultHttpContext httpContext = new();

        SessionCookie.Delete(httpContext.Response);

        string cookie = httpContext.Response.Headers.SetCookie.ToString();

        Assert.StartsWith("__Host-aspiready-session=;", cookie, StringComparison.Ordinal);
        Assert.Contains("expires=Thu, 01 Jan 1970", cookie, StringComparison.OrdinalIgnoreCase);
        Assert.Contains("path=/", cookie, StringComparison.OrdinalIgnoreCase);
        Assert.Contains("secure", cookie, StringComparison.OrdinalIgnoreCase);
    }
}