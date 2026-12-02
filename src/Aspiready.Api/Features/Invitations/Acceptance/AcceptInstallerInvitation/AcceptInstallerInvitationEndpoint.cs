using Aspiready.Api.Infrastructure;
using Aspiready.Core.Features.Accounts;
using Aspiready.Core.Features.Invitations.Acceptance;
using Aspiready.Core.Features.Invitations.Acceptance.AcceptInstallerInvitation;

using FluentValidation;
using FluentValidation.Results;

using Microsoft.AspNetCore.Antiforgery;
using Microsoft.AspNetCore.Http.HttpResults;
using Microsoft.AspNetCore.Identity;

using Wolverine;

namespace Aspiready.Api.Features.Invitations.Acceptance.AcceptInstallerInvitation;

internal static partial class AcceptInstallerInvitationEndpoint
{
    private const int MaxCredentialLength = 65536;

    public static RouteGroupBuilder MapAcceptInstallerInvitation(this RouteGroupBuilder group)
    {
        ArgumentNullException.ThrowIfNull(group);

        _ = group.MapPost("/current/acceptance", Handle)
            .WithName("AcceptInstallerInvitation")
            .ProducesProblem(StatusCodes.Status400BadRequest)
            .ProducesProblem(StatusCodes.Status410Gone)
            .ProducesProblem(StatusCodes.Status429TooManyRequests)
            .ProducesProblem(StatusCodes.Status503ServiceUnavailable);

        return group;
    }

    /// <summary>
    /// Accepts the installer invitation and creates the first account.
    /// </summary>
    /// <remarks>
    /// Verifies the passkey (user verification required, the user handle must be the account id the server prepared) and then creates the account
    /// in one transaction: account, passkey, platform administrator grant, administrator membership of the initial organization and the audit entry.
    /// The e-mail address and the roles come only from the invitation; any value of that kind in the request body is ignored.
    /// On success the server signs the new account in, issues a fresh antiforgery token and returns the recovery key once.
    /// If two requests race, exactly one succeeds and the other gets <c>invitation.invalid</c>.
    /// </remarks>
    /// <param name="request">The name, the passkey and the page locale.</param>
    /// <param name="nameValidator">Validates the account name.</param>
    /// <param name="bus">The message bus.</param>
    /// <param name="acceptanceCookie">The acceptance cookie.</param>
    /// <param name="signInManager">Verifies the passkey and signs the account in.</param>
    /// <param name="antiforgery">Issues the antiforgery token for the new session.</param>
    /// <param name="logger">Records why a passkey was refused, without personal data.</param>
    /// <param name="httpContext">The current request.</param>
    /// <param name="cancellationToken">Cancels the request.</param>
    /// <response code="201">The account was created. The body holds the recovery key.</response>
    /// <response code="400">The name is invalid (codes <c>account.name.required</c> and <c>account.name.tooLong</c>), the passkey failed (code <c>invitation.passkeyFailed</c>), the invitation is not valid (code <c>invitation.invalid</c>) or the antiforgery token is missing (code <c>antiforgery.invalid</c>).</response>
    /// <response code="410">The invitation has expired (code <c>invitation.expired</c>).</response>
    /// <response code="429">Too many attempts (code <c>rateLimit.exceeded</c>). The <c>Retry-After</c> header holds the seconds to wait.</response>
    /// <response code="503">The request limiter is unavailable (code <c>rateLimit.unavailable</c>).</response>
    internal static async Task<Results<Created<AcceptInstallerInvitationResponse>, ProblemHttpResult>> Handle(
        AcceptInstallerInvitationRequest request,
        IValidator<AccountNameInput> nameValidator,
        IMessageBus bus,
        InvitationAcceptanceCookie acceptanceCookie,
        SignInManager<Account> signInManager,
        IAntiforgery antiforgery,
        ILogger<AcceptInstallerInvitationRequest> logger,
        HttpContext httpContext,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(request);
        ArgumentNullException.ThrowIfNull(nameValidator);
        ArgumentNullException.ThrowIfNull(bus);
        ArgumentNullException.ThrowIfNull(acceptanceCookie);
        ArgumentNullException.ThrowIfNull(signInManager);
        ArgumentNullException.ThrowIfNull(antiforgery);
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

        AcceptInstallerInvitationResult result = await AcceptAsync(request, state, passkey, bus, httpContext, cancellationToken).ConfigureAwait(false);

        if (result.Outcome == AcceptInstallerInvitationOutcome.Expired)
        {
            return ApiProblems.InvitationExpired();
        }

        if (result.Outcome != AcceptInstallerInvitationOutcome.Created)
        {
            return ApiProblems.InvitationInvalid();
        }

        await SignInAsync(result.AccountId!.Value, signInManager, httpContext).ConfigureAwait(false);

        AntiforgeryTokens.Issue(antiforgery, httpContext);
        InvitationAcceptanceCookie.Delete(httpContext.Response);

        return TypedResults.Created(uri: (string?)null, new AcceptInstallerInvitationResponse(result.RecoveryKey!));
    }

    private static async Task<AcceptInstallerInvitationResult> AcceptAsync(
        AcceptInstallerInvitationRequest request,
        InvitationAcceptanceState state,
        UserPasskeyInfo passkey,
        IMessageBus bus,
        HttpContext httpContext,
        CancellationToken cancellationToken)
    {
        AcceptInstallerInvitationCommand command = new(
            state.InvitationId,
            state.TokenHash,
            state.AccountId,
            request.Name,
            PageLanguage.Resolve(request.Language, httpContext.Request),
            passkey,
            httpContext.Connection.RemoteIpAddress?.ToString());

        return await bus.InvokeAsync<AcceptInstallerInvitationResult>(command, cancellationToken).ConfigureAwait(false);
    }

    private static async Task<UserPasskeyInfo?> VerifyPasskeyAsync(AcceptInstallerInvitationRequest request, InvitationAcceptanceState state, SignInManager<Account> signInManager, ILogger logger)
    {
        if (string.IsNullOrWhiteSpace(request.Credential) || request.Credential.Length > MaxCredentialLength)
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
            LogPasskeyRefused(logger, "no passkey ceremony is underway");

            return null;
        }

        if (!attestation.Succeeded)
        {
            LogPasskeyRefused(logger, attestation.Failure?.Message ?? "no reason given");
        }

        bool isOwnedByPendingAccount = attestation.Succeeded && string.Equals(attestation.UserEntity?.Id, state.AccountId.ToString(), StringComparison.Ordinal);

        return isOwnedByPendingAccount && attestation.Passkey?.IsUserVerified == true ? attestation.Passkey : null;
    }

    private static async Task SignInAsync(Guid accountId, SignInManager<Account> signInManager, HttpContext httpContext)
    {
        Account account = await signInManager.UserManager.FindByIdAsync(accountId.ToString()).ConfigureAwait(false)
            ?? throw new InvalidOperationException("The account created by the acceptance was not found.");

        await signInManager.SignInAsync(account, isPersistent: false).ConfigureAwait(false);

        httpContext.User = await signInManager.CreateUserPrincipalAsync(account).ConfigureAwait(false);
    }

    [LoggerMessage(EventId = 1, Level = LogLevel.Information, Message = "Passkey attestation refused: {Reason}")]
    private static partial void LogPasskeyRefused(ILogger logger, string reason);
}