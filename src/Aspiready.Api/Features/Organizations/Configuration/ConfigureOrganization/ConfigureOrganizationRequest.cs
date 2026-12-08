namespace Aspiready.Api.Features.Organizations.Configuration.ConfigureOrganization;

/// <summary>
/// The configuration of an organization.
/// </summary>
/// <param name="Name">The organization name; whitespace is trimmed and collapsed, 1 to 100 characters, unique ignoring case.</param>
internal sealed record ConfigureOrganizationRequest(string? Name);