using Aspiready.Tests.Support;

namespace Aspiready.Tests.Features.Organizations.Members;

internal delegate Task<HttpResponseMessage> MembershipChangeCall(ApiSession session, MemberScenario scenario, Guid target, string? ifMatch);