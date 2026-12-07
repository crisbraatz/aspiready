namespace Aspiready.Api.Features.Platform.Support.GetSupportContacts;

/// <summary>
/// How to reach the people who run this installation.
/// </summary>
/// <param name="Email">The support e-mail address, or <c>null</c> when none is configured.</param>
/// <param name="Link">The support web address, or <c>null</c> when none is configured.</param>
/// <param name="Message">A message written by the administrator in the requested language, or <c>null</c> when none is configured for it.</param>
internal sealed record SupportContactsResponse(string? Email, Uri? Link, string? Message);