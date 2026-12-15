namespace Aspiready.Api.Features.Accounts.Email;

/// <summary>
/// The timing of an e-mail change request.
/// </summary>
/// <param name="ResendAvailableAt">When a new code can be requested.</param>
/// <param name="ExpiresAt">When the request expires if the code is not used.</param>
internal sealed record EmailChangeRequestResponse(DateTimeOffset ResendAvailableAt, DateTimeOffset ExpiresAt);