namespace Aspiready.Api.Features.Invitations.Acceptance.ExchangeInvitationToken;

/// <summary>
/// The invitation token taken from the link fragment.
/// </summary>
/// <param name="Token">The token exactly as it appears after <c>#token=</c> in the invitation link.</param>
internal sealed record ExchangeInvitationTokenRequest(string Token);