extern alias ApiAssembly;

using System.Security.Claims;

using ApiAssembly::Aspiready.Api.Infrastructure.RateLimiting;

using Microsoft.AspNetCore.Http;

namespace Aspiready.Tests.Api.Infrastructure.RateLimiting;

[Trait("Category", "Unit")]
public sealed class SessionRateLimitAccountSourceTests
{
    private readonly SessionRateLimitAccountSource _source = new();

    [Fact]
    public void TheAuthenticatedAccountIdIsFound()
    {
        Guid accountId = Guid.CreateVersion7();
        DefaultHttpContext httpContext = new() { User = Principal(accountId.ToString()) };

        Assert.Equal(accountId, _source.Find(httpContext));
    }

    [Fact]
    public void AnAnonymousRequestHasNoAccount()
    {
        Assert.Null(_source.Find(new DefaultHttpContext()));
    }

    [Theory]
    [InlineData("")]
    [InlineData("not-a-guid")]
    public void AnUnparseableIdentifierHasNoAccount(string value)
    {
        DefaultHttpContext httpContext = new() { User = Principal(value) };

        Assert.Null(_source.Find(httpContext));
    }

    private static ClaimsPrincipal Principal(string identifier)
    {
        return new ClaimsPrincipal(new ClaimsIdentity([new Claim(ClaimTypes.NameIdentifier, identifier)], "test"));
    }
}