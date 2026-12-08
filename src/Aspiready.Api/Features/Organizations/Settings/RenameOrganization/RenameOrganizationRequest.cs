namespace Aspiready.Api.Features.Organizations.Settings.RenameOrganization;

/// <summary>
/// The new name of an organization.
/// </summary>
/// <param name="Name">The organization name; whitespace is trimmed and collapsed, 1 to 100 characters, unique ignoring case.</param>
internal sealed record RenameOrganizationRequest(string? Name);