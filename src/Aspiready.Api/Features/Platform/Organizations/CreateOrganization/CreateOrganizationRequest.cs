namespace Aspiready.Api.Features.Platform.Organizations.CreateOrganization;

/// <summary>
/// The organization to create and the person who will configure it.
/// </summary>
/// <param name="Name">The organization name; whitespace is trimmed and collapsed, 1 to 100 characters, unique ignoring case.</param>
/// <param name="ResponsibleEmail">A single e-mail address of at most 256 characters, with no display name.</param>
/// <param name="Language">The language of the invitation e-mail: <c>en</c>, <c>pt-BR</c> or <c>es</c>. Ignored in single-language installations.</param>
internal sealed record CreateOrganizationRequest(string? Name, string? ResponsibleEmail, string? Language);