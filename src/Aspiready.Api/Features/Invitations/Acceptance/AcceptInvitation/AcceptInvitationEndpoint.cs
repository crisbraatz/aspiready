using Aspiready.Api.Infrastructure;
using Aspiready.Api.Infrastructure.Sessions;
using Aspiready.Core.Features.Accounts;
using Aspiready.Core.Features.Invitations.Acceptance;
using Aspiready.Core.Features.Invitations.Acceptance.AcceptInvitation;

using FluentValidation;
using FluentValidation.Results;

using Microsoft.AspNetCore.Antiforgery;
using Microsoft.AspNetCore.Http.HttpResults;
using Microsoft.AspNetCore.Identity;
using Microsoft.Extensions.Options;

using Wolverine;

using SessionOptions = Aspiready.Core.Features.Accounts.Sessions.SessionOptions;

namespace Aspiready.Api.Features.Invitations.Acceptance.AcceptInvitation;

internal static partial class AcceptInvitationEndpoint
{
    public static RouteGroupBuilder MapAcceptInvitation(this RouteGroupBuilder group)
    {
        ArgumentNullException.ThrowIfNull(group);

        _ = group.MapPost("/current/acceptance", Handle)
            .WithName("AcceptInvitation")
            .ProducesProblem(StatusCodes.Status400BadRequest)
            .ProducesProblem(StatusCodes.Status410Gone)
            .ProducesProblem(StatusCodes.Status429TooManyRequests)
            .ProducesProblem(StatusCodes.Status503ServiceUnavailable);

        return group;
    }

    /// <summary>
    /// Accepts an invitation for a person who has no account yet and creates the account.
    /// </summary>
    /// <remarks>
    /// Verifies the passkey (user verification required, the user handle must be the account id the server prepared) and then creates the account
    /// in one transaction: account, passkey, the grants of the invitation (platform administrator for the installer invitation, the administrator membership of its organization for both kinds) and the audit entries.
    /// The e-mail address and the roles come only from the invitation; any value of that kind in the request body is ignored.
    /// An invitation whose e-mail address already has an account cannot be accepted this way (code <c>invitation.invalid</c>); that person joins with <c>POST /api/invitations/current/membership</c> instead.
    /// On success the server signs the new account in, issues a fresh antiforgery token and returns the recovery key once.
    /// If two requests race, exactly one succeeds and the other gets <c>invitation.invalid</c>.
    /// </remarks>
    /// <param name="request">The name, the passkey and the page locale.</param>
    /// <param name="nameValidator">Validates the account name.</param>
    /// <param name="bus">The message bus.</param>
    /// <param name="acceptanceCookie">The acceptance cookie.</param>
    /// <param name="signInManager">Verifies the passkey and signs the account in.</param>
    /// <param name="antiforgery">Issues the antiforgery token for the new session.</param>
    /// <param name="sessionOptions">The session lifetimes.</param>
    /// <param name="logger">Records why a passkey was refused, without personal data.</param>
    /// <param name="httpContext">The current request.</param>
    /// <param name="cancellationToken">Cancels the request.</param>
    /// <response code="201">The account was created. The body holds the recovery key and the organization the person administers.</response>
    /// <response code="400">The name is invalid (codes <c>account.name.required</c> and <c>account.name.tooLong</c>), the passkey failed (code <c>invitation.passkeyFailed</c>), the invitation is not valid (code <c>invitation.invalid</c>) or the antiforgery token is missing (code <c>antiforgery.invalid</c>).</response>
    /// <response code="410">The invitation has expired (code <c>invitation.expired</c>).</response>
    /// <response code="429">Too many attempts (code <c>rateLimit.exceeded</c>). The <c>Retry-After</c> header holds the seconds to wait.</response>
    /// <response code="503">The request limiter is unavailable (code <c>rateLimit.unavailable</c>).</response>
    internal static async Task<Results<Created<AcceptInvitationResponse>, ProblemHttpResult>> Handle(
        AcceptInvitationRequest request,
        IValidator<AccountNameInput> nameValidator,
        IMessageBus bus,
        InvitationAcceptanceCookie acceptanceCookie,
        SignInManager<Account> signInManager,
        IAntiforgery antiforgery,
        IOptions<SessionOptions> sessionOptions,
        ILogger<AcceptInvitationRequest> logger,
        HttpContext httpContext,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(request);
        ArgumentNullException.ThrowIfNull(nameValidator);
        ArgumentNullException.ThrowIfNull(bus);
        ArgumentNullException.ThrowIfNull(acceptanceCookie);
        ArgumentNullException.ThrowIfNull(signInManager);
        ArgumentNullException.ThrowIfNull(antiforgery);
        ArgumentNullException.ThrowIfNull(sessionOptions);
        ArgumentNullException.ThrowIfNull(logger);
        ArgumentNullException.ThrowIfNull(httpContext);

        InvitationAcceptanceState? state = acceptanceCookie.Read(httpContext.Request);

        if (state is null)
        {
            return ApiProblems.InvitationInvalid();
        }

        ValidationResult validation = await nameValidator.ValidateAsync(new AccountNameInput(request.Name), cancellationToken).ConfigureAwait(false);

        if (!validation.IsValid)
        {
            return ApiProblems.Validation(ProblemDetailsExceptionHandler.ToErrors(validation.Errors));
        }

        InvitationAccessResult access = await CurrentInvitation.LoadAsync(bus, state, cancellationToken).ConfigureAwait(false);
        ProblemHttpResult? invitationProblem = CurrentInvitation.ToProblem(access);

        if (invitationProblem is not null)
        {
            return invitationProblem;
        }

        UserPasskeyInfo? passkey = await VerifyPasskeyAsync(request, state, signInManager, logger).ConfigureAwait(false);

        if (passkey is null)
        {
            return ApiProblems.PasskeyFailed();
        }

        AcceptInvitationResult result = await AcceptAsync(request, state, passkey, bus, httpContext, cancellationToken).ConfigureAwait(false);

        if (result.Outcome == AcceptInvitationOutcome.Expired)
        {
            return ApiProblems.InvitationExpired();
        }

        if (result.Outcome != AcceptInvitationOutcome.Created)
        {
            return ApiProblems.InvitationInvalid();
        }

        SessionSignIn.Complete(httpContext, antiforgery, sessionOptions.Value, result.SessionToken!, result.SessionId!.Value, result.AccountId!.Value);
        InvitationAcceptanceCookie.Delete(httpContext.Response);

        return TypedResults.Created(uri: (string?)null, new AcceptInvitationResponse(result.RecoveryKey!, result.OrganizationId!.Value));
    }

    private static async Task<AcceptInvitationResult> AcceptAsync(
        AcceptInvitationRequest request,
        InvitationAcceptanceState state,
        UserPasskeyInfo passkey,
        IMessageBus bus,
        HttpContext httpContext,
        CancellationToken cancellationToken)
    {
        AcceptInvitationCommand command = new(
            state.InvitationId,
            state.TokenHash,
            state.AccountId,
            request.Name,
            PageLanguage.Resolve(request.Language, httpContext.Request),
            passkey,
            httpContext.Connection.RemoteIpAddress?.ToString(),
            httpContext.Request.Headers.UserAgent.ToString(),
            SessionCookie.ReadHash(httpContext.Request));

        return await bus.InvokeAsync<AcceptInvitationResult>(command, cancellationToken).ConfigureAwait(false);
    }

    private static async Task<UserPasskeyInfo?> VerifyPasskeyAsync(AcceptInvitationRequest request, InvitationAcceptanceState state, SignInManager<Account> signInManager, ILogger logger)
    {
        if (!PasskeyAssertion.IsUsable(request.Credential))
        {
            return null;
        }

        PasskeyAttestationResult attestation;

        try
        {
            attestation = await signInManager.PerformPasskeyAttestationAsync(request.Credential).ConfigureAwait(false);
        }
        catch (InvalidOperationException)
        {
            LogPasskeyRefused(logger, "no_ceremony");

            return null;
        }

        if (!attestation.Succeeded)
        {
            LogPasskeyRefused(logger, "attestation_rejected");
        }

        bool isOwnedByPendingAccount = attestation.Succeeded && string.Equals(attestation.UserEntity?.Id, state.AccountId.ToString(), StringComparison.Ordinal);

        return isOwnedByPendingAccount && attestation.Passkey?.IsUserVerified == true ? attestation.Passkey : null;
    }

    [LoggerMessage(EventId = 1, Level = LogLevel.Information, Message = "Passkey attestation refused: {Reason}")]
    private static partial void LogPasskeyRefused(ILogger logger, string reason);
}