using Aspiready.Tests.Support;

namespace Aspiready.Tests.Features.Platform.Accounts;

internal delegate Task<HttpResponseMessage> PlatformAccountChangeCall(ApiSession session, Guid target, string? ifMatch, bool withAntiforgery);