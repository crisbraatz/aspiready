using Aspiready.Api.Infrastructure;
using Aspiready.Core.Features.Accounts;
using Aspiready.Core.Features.Invitations.Acceptance;

using FluentValidation;
using FluentValidation.Results;

using Microsoft.AspNetCore.Http.HttpResults;
using Microsoft.AspNetCore.Identity;

using Wolverine;

namespace Aspiready.Api.Features.Invitations.Acceptance.CreatePasskeyOptions;

internal static class CreatePasskeyOptionsEndpoint
{
    public static RouteGroupBuilder MapCreatePasskeyOptions(this RouteGroupBuilder group)
    {
        ArgumentNullException.ThrowIfNull(group);

        _ = group.MapPost("/current/passkey-creation-options", Handle)
            .WithName("CreatePasskeyOptions")
            .Produces<object>(StatusCodes.Status200OK, "application/json")
            .ProducesProblem(StatusCodes.Status400BadRequest)
            .ProducesProblem(StatusCodes.Status410Gone)
            .ProducesProblem(StatusCodes.Status429TooManyRequests)
            .ProducesProblem(StatusCodes.Status503ServiceUnavailable);

        return group;
    }

    /// <summary>
    /// Creates the WebAuthn options for the passkey of the new account.
    /// </summary>
    /// <remarks>
    /// The options require user verification and a discoverable credential. The user handle is the account id the server prepared for this invitation.
    /// The browser passes the returned JSON to <c>PublicKeyCredential.parseCreationOptionsFromJSON</c> and then to <c>navigator.credentials.create</c>.
    /// The ceremony state is kept in a protected cookie and can be used once.
    /// </remarks>
    /// <param name="request">The account name.</param>
    /// <param name="nameValidator">Validates the account name.</param>
    /// <param name="bus">The message bus.</param>
    /// <param name="acceptanceCookie">The acceptance cookie reader.</param>
    /// <param name="signInManager">Creates the passkey options.</param>
    /// <param name="httpContext">The current request.</param>
    /// <param name="cancellationToken">Cancels the request.</param>
    /// <response code="200">The WebAuthn creation options as JSON.</response>
    /// <response code="400">The name is invalid (codes <c>account.name.required</c> and <c>account.name.tooLong</c>), the invitation is not valid (code <c>invitation.invalid</c>) or the antiforgery token is missing (code <c>antiforgery.invalid</c>).</response>
    /// <response code="410">The invitation has expired (code <c>invitation.expired</c>).</response>
    /// <response code="429">Too many attempts (code <c>rateLimit.exceeded</c>). The <c>Retry-After</c> header holds the seconds to wait.</response>
    /// <response code="503">The request limiter is unavailable (code <c>rateLimit.unavailable</c>).</response>
    internal static async Task<Results<ContentHttpResult, ProblemHttpResult>> Handle(
        CreatePasskeyOptionsRequest request,
        IValidator<AccountNameInput> nameValidator,
        IMessageBus bus,
        InvitationAcceptanceCookie acceptanceCookie,
        SignInManager<Account> signInManager,
        HttpContext httpContext,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(request);
        ArgumentNullException.ThrowIfNull(nameValidator);
        ArgumentNullException.ThrowIfNull(bus);
        ArgumentNullException.ThrowIfNull(acceptanceCookie);
        ArgumentNullException.ThrowIfNull(signInManager);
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

        string optionsJson = await signInManager.MakePasskeyCreationOptionsAsync(new PasskeyUserEntity
        {
            Id = state.AccountId.ToString(),
            Name = access.Summary!.Email,
            DisplayName = request.Name.Trim(),
        }).ConfigureAwait(false);

        return TypedResults.Content(optionsJson, "application/json");
    }
}