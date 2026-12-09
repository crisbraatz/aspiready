namespace Aspiready.Tests.Features.Platform.Organizations;

internal sealed record OrganizationRoute(string Method, string Path, object? Body, bool MemberCanUse);