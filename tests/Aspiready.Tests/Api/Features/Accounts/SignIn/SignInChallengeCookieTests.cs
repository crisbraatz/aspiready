extern alias ApiAssembly;

using ApiAssembly::Aspiready.Api.Features.Accounts.SignIn;

using Microsoft.AspNetCore.DataProtection;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.Time.Testing;

namespace Aspiready.Tests.Api.Features.Accounts.SignIn;

[Trait("Category", "Unit")]
public sealed class SignInChallengeCookieTests
{
    private static readonly DateTimeOffset Start = new(2026, 12, 2, 12, 0, 0, TimeSpan.Zero);

    private readonly FakeTimeProvider _time = new(Start);

    private readonly EphemeralDataProtectionProvider _dataProtection = new();

    [Fact]
    public void TheCookieIsHostPrefixedHttpOnlySecureStrictAndLastsFiveMinutes()
    {
        DefaultHttpContext httpContext = new();

        CreateCookie().Write(httpContext.Response, Guid.NewGuid(), Guid.NewGuid(), Start + TimeSpan.FromMinutes(5));

        string cookie = httpContext.Response.Headers.SetCookie.ToString();

        Assert.StartsWith("__Host-aspiready-sign-in=", cookie, StringComparison.Ordinal);
        Assert.Contains("httponly", cookie, StringComparison.OrdinalIgnoreCase);
        Assert.Contains("secure", cookie, StringComparison.OrdinalIgnoreCase);
        Assert.Contains("samesite=strict", cookie, StringComparison.OrdinalIgnoreCase);
        Assert.Contains("path=/", cookie, StringComparison.OrdinalIgnoreCase);
        Assert.Contains("max-age=300", cookie, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain("domain=", cookie, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public void TheStateIsProtectedAndReadsBackBeforeItExpires()
    {
        Guid challengeId = Guid.NewGuid();
        Guid accountId = Guid.NewGuid();
        SignInChallengeCookie cookie = CreateCookie();
        DefaultHttpContext writer = new();

        cookie.Write(writer.Response, challengeId, accountId, Start + TimeSpan.FromMinutes(5));
        string value = ValueOf(writer);
        SignInChallengeState? state = cookie.Read(RequestWith(value));

        Assert.DoesNotContain(accountId.ToString(), value, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain(challengeId.ToString(), value, StringComparison.OrdinalIgnoreCase);
        Assert.Equal(new SignInChallengeState(challengeId, accountId, Start + TimeSpan.FromMinutes(5)), state);
    }

    [Fact]
    public void AnExpiredStateReadsAsNull()
    {
        SignInChallengeCookie cookie = CreateCookie();
        DefaultHttpContext writer = new();
        cookie.Write(writer.Response, Guid.NewGuid(), Guid.NewGuid(), Start + TimeSpan.FromMinutes(5));

        _time.Advance(TimeSpan.FromMinutes(5));

        Assert.Null(cookie.Read(RequestWith(ValueOf(writer))));
    }

    [Theory]
    [InlineData("")]
    [InlineData("not-protected")]
    [InlineData("CfDJ8AAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAA")]
    public void ATamperedOrMissingValueReadsAsNull(string value)
    {
        Assert.Null(CreateCookie().Read(RequestWith(value)));
    }

    [Fact]
    public void AValueProtectedForAnotherPurposeIsNotAccepted()
    {
        string foreign = _dataProtection.CreateProtector("Invitations.Acceptance").Protect($"{{\"ChallengeId\":\"{Guid.NewGuid()}\",\"AccountId\":\"{Guid.NewGuid()}\",\"ExpiresAt\":\"{Start + TimeSpan.FromMinutes(5):O}\"}}");

        Assert.Null(CreateCookie().Read(RequestWith(foreign)));
    }

    [Fact]
    public void DeletingExpiresTheCookieWithTheSameScope()
    {
        DefaultHttpContext httpContext = new();

        SignInChallengeCookie.Delete(httpContext.Response);

        string cookie = httpContext.Response.Headers.SetCookie.ToString();

        Assert.StartsWith("__Host-aspiready-sign-in=;", cookie, StringComparison.Ordinal);
        Assert.Contains("secure", cookie, StringComparison.OrdinalIgnoreCase);
        Assert.Contains("path=/", cookie, StringComparison.OrdinalIgnoreCase);
    }

    private static HttpRequest RequestWith(string value)
    {
        DefaultHttpContext reader = new();
        reader.Request.Headers.Cookie = $"{SignInChallengeCookie.Name}={value}";

        return reader.Request;
    }

    private static string ValueOf(DefaultHttpContext writer)
    {
        string header = writer.Response.Headers.SetCookie.ToString();

        return header[(SignInChallengeCookie.Name.Length + 1)..header.IndexOf(';', StringComparison.Ordinal)];
    }

    private SignInChallengeCookie CreateCookie()
    {
        return new SignInChallengeCookie(_dataProtection, _time);
    }
}