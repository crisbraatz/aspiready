using Microsoft.AspNetCore.Http.HttpResults;
using Microsoft.AspNetCore.Mvc;

namespace Aspiready.Api.Infrastructure;

internal static class ApiProblems
{
    public const string CodeExtension = "code";

    public const string AttemptsRemainingExtension = "attemptsRemaining";

    public const string BlockersExtension = "blockers";

    public static ProblemHttpResult InvitationInvalid()
    {
        return Create(ProblemCodes.InvitationInvalid, StatusCodes.Status400BadRequest, "The invitation is not valid.");
    }

    public static ProblemHttpResult InvitationExpired()
    {
        return Create(ProblemCodes.InvitationExpired, StatusCodes.Status410Gone, "The invitation has expired.");
    }

    public static ProblemHttpResult InvitationWrongAccount()
    {
        return Create(ProblemCodes.InvitationWrongAccount, StatusCodes.Status403Forbidden, "The invitation is for a different account.");
    }

    public static ProblemHttpResult PasskeyFailed()
    {
        return Create(ProblemCodes.InvitationPasskeyFailed, StatusCodes.Status400BadRequest, "The passkey could not be verified.");
    }

    public static ProblemHttpResult SignInFailed()
    {
        return Create(ProblemCodes.SignInFailed, StatusCodes.Status400BadRequest, "The sign-in could not be completed.");
    }

    public static ProblemHttpResult SignInChallengeInvalid()
    {
        return Create(ProblemCodes.SignInChallengeInvalid, StatusCodes.Status400BadRequest, "The sign-in step is no longer valid.");
    }

    public static ProblemHttpResult TotpCodeInvalid(int attemptsRemaining)
    {
        return Create(ProblemCodes.TotpCodeInvalid, StatusCodes.Status400BadRequest, "The code is not valid.", attemptsRemaining: attemptsRemaining);
    }

    public static ProblemHttpResult TotpCodeInvalid()
    {
        return Create(ProblemCodes.TotpCodeInvalid, StatusCodes.Status400BadRequest, "The code is not valid.");
    }

    public static ProblemHttpResult TotpCodeFormat()
    {
        Dictionary<string, string[]> errors = new(StringComparer.Ordinal) { ["code"] = [ProblemCodes.TotpCodeFormat] };

        return Validation(errors);
    }

    public static ProblemHttpResult TotpAlreadyEnabled()
    {
        return Create(ProblemCodes.TotpAlreadyEnabled, StatusCodes.Status409Conflict, "TOTP is already enabled.");
    }

    public static ProblemHttpResult TotpNotEnabled()
    {
        return Create(ProblemCodes.TotpNotEnabled, StatusCodes.Status409Conflict, "TOTP is not enabled.");
    }

    public static ProblemHttpResult GrantRequired()
    {
        return Create(ProblemCodes.GrantRequired, StatusCodes.Status403Forbidden, "A grant is required.");
    }

    public static ProblemHttpResult GrantInvalid()
    {
        return Create(ProblemCodes.GrantInvalid, StatusCodes.Status403Forbidden, "The grant is not valid.");
    }

    public static ProblemHttpResult GrantCeremonyFailed()
    {
        return Create(ProblemCodes.GrantCeremonyFailed, StatusCodes.Status400BadRequest, "The passkey ceremony failed.");
    }

    public static ProblemHttpResult SessionNotFound()
    {
        return Create(ProblemCodes.SessionNotFound, StatusCodes.Status404NotFound, "The session was not found.");
    }

    public static ProblemHttpResult AntiforgeryInvalid()
    {
        return Create(ProblemCodes.AntiforgeryInvalid, StatusCodes.Status400BadRequest, "The antiforgery token is missing or invalid.");
    }

    public static ProblemHttpResult RecoveryInvalid()
    {
        return Create(ProblemCodes.RecoveryInvalid, StatusCodes.Status400BadRequest, "The recovery is not valid.");
    }

    public static ProblemHttpResult RecoveryEmailFormat()
    {
        Dictionary<string, string[]> errors = new(StringComparer.Ordinal) { ["email"] = [ProblemCodes.RecoveryEmailFormat] };

        return Validation(errors);
    }

    public static ProblemHttpResult RecoveryResendTooSoon()
    {
        return Create(ProblemCodes.RecoveryResendTooSoon, StatusCodes.Status429TooManyRequests, "A new code was requested too soon.");
    }

    public static ProblemHttpResult RecoveryProofInvalid(int attemptsRemaining)
    {
        return Create(ProblemCodes.RecoveryProofInvalid, StatusCodes.Status400BadRequest, "The proof is not valid.", attemptsRemaining: attemptsRemaining);
    }

    public static ProblemHttpResult RecoveryAttemptsExhausted()
    {
        return Create(ProblemCodes.RecoveryAttemptsExhausted, StatusCodes.Status400BadRequest, "No attempts remain for this recovery.");
    }

    public static ProblemHttpResult RecoveryCodeFormat()
    {
        Dictionary<string, string[]> errors = new(StringComparer.Ordinal) { ["code"] = [ProblemCodes.RecoveryCodeFormat] };

        return Validation(errors);
    }

    public static ProblemHttpResult RecoveryKeyFormat()
    {
        Dictionary<string, string[]> errors = new(StringComparer.Ordinal) { ["recoveryKey"] = [ProblemCodes.RecoveryKeyFormat] };

        return Validation(errors);
    }

    public static ProblemHttpResult RecoveryPasskeyFailed()
    {
        return Create(ProblemCodes.RecoveryPasskeyFailed, StatusCodes.Status400BadRequest, "The passkey could not be verified.");
    }

    public static ProblemHttpResult RecoveryTotpNotRequired()
    {
        return Create(ProblemCodes.RecoveryTotpNotRequired, StatusCodes.Status409Conflict, "TOTP is not required for this recovery.");
    }

    public static ProblemHttpResult RecoveryIncomplete()
    {
        return Create(ProblemCodes.RecoveryIncomplete, StatusCodes.Status409Conflict, "The recovery is not ready to complete.");
    }

    public static ProblemHttpResult OrganizationNameTaken()
    {
        Dictionary<string, string[]> errors = new(StringComparer.Ordinal) { ["name"] = [ProblemCodes.OrganizationNameTaken] };

        return Create(ProblemCodes.OrganizationNameTaken, StatusCodes.Status409Conflict, "The organization name is already in use.", errors);
    }

    public static ProblemHttpResult OrganizationNotFound()
    {
        return Create(ProblemCodes.OrganizationNotFound, StatusCodes.Status404NotFound, "The organization was not found.");
    }

    public static ProblemHttpResult OrganizationPreparing()
    {
        return Create(ProblemCodes.OrganizationPreparing, StatusCodes.Status409Conflict, "The organization is still preparing its database.");
    }

    public static ProblemHttpResult OrganizationAlreadyConfigured()
    {
        return Create(ProblemCodes.OrganizationAlreadyConfigured, StatusCodes.Status409Conflict, "The organization is already configured.");
    }

    public static ProblemHttpResult OrganizationVersionMismatch()
    {
        return Create(ProblemCodes.OrganizationVersionMismatch, StatusCodes.Status412PreconditionFailed, "The organization changed since it was loaded.");
    }

    public static ProblemHttpResult OrganizationLogoTooLarge()
    {
        return Create(ProblemCodes.OrganizationLogoTooLarge, StatusCodes.Status400BadRequest, "The logo is larger than 1 MB.");
    }

    public static ProblemHttpResult OrganizationLogoUnsupported()
    {
        return Create(ProblemCodes.OrganizationLogoUnsupported, StatusCodes.Status400BadRequest, "The logo must be a PNG, JPEG or WebP image.");
    }

    public static ProblemHttpResult AccountPhotoTooLarge()
    {
        return Create(ProblemCodes.AccountPhotoTooLarge, StatusCodes.Status400BadRequest, "The photo is larger than 1 MB.");
    }

    public static ProblemHttpResult AccountPhotoUnsupported()
    {
        return Create(ProblemCodes.AccountPhotoUnsupported, StatusCodes.Status400BadRequest, "The photo must be a PNG, JPEG or WebP image.");
    }

    public static ProblemHttpResult StorageUnavailable()
    {
        return Create(ProblemCodes.StorageUnavailable, StatusCodes.Status503ServiceUnavailable, "The file storage is unavailable.");
    }

    public static ProblemHttpResult InvitationNotPending()
    {
        return Create(ProblemCodes.InvitationNotPending, StatusCodes.Status409Conflict, "The organization has no pending invitation to manage.");
    }

    public static ProblemHttpResult InvitationChanged()
    {
        return Create(ProblemCodes.InvitationChanged, StatusCodes.Status409Conflict, "The invitation changed while the request ran. Try again.");
    }

    public static ProblemHttpResult OrganizationMultipleNotAllowed()
    {
        return Create(ProblemCodes.OrganizationMultipleNotAllowed, StatusCodes.Status409Conflict, "This installation allows a single organization.");
    }

    public static ProblemHttpResult MembershipNotFound()
    {
        return Create(ProblemCodes.MembershipNotFound, StatusCodes.Status404NotFound, "The member was not found.");
    }

    public static ProblemHttpResult MembershipAlreadyMember()
    {
        return Create(ProblemCodes.MembershipAlreadyMember, StatusCodes.Status409Conflict, "The person is already a member of the organization.");
    }

    public static ProblemHttpResult MembershipSelf()
    {
        return Create(ProblemCodes.MembershipSelf, StatusCodes.Status409Conflict, "You cannot change your own membership.");
    }

    public static ProblemHttpResult MembershipLastAdministrator()
    {
        return Create(ProblemCodes.MembershipLastAdministrator, StatusCodes.Status409Conflict, "The organization needs at least one active administrator.");
    }

    public static ProblemHttpResult MembershipVersionMismatch()
    {
        return Create(ProblemCodes.MembershipVersionMismatch, StatusCodes.Status412PreconditionFailed, "The member changed since it was loaded.");
    }

    public static ProblemHttpResult InvitationAlreadyPending()
    {
        return Create(ProblemCodes.InvitationAlreadyPending, StatusCodes.Status409Conflict, "The e-mail address already has a pending invitation to the organization.");
    }

    public static ProblemHttpResult InvitationNotFound()
    {
        return Create(ProblemCodes.InvitationNotFound, StatusCodes.Status404NotFound, "The invitation was not found.");
    }

    public static ProblemHttpResult InvitationRoleInvalid()
    {
        Dictionary<string, string[]> errors = new(StringComparer.Ordinal) { ["role"] = [ProblemCodes.InvitationRoleInvalid] };

        return Validation(errors);
    }

    public static ProblemHttpResult AccountNotFound()
    {
        return Create(ProblemCodes.AccountNotFound, StatusCodes.Status404NotFound, "The account was not found.");
    }

    public static ProblemHttpResult AccountSelf()
    {
        return Create(ProblemCodes.AccountSelf, StatusCodes.Status409Conflict, "You cannot change your own account.");
    }

    public static ProblemHttpResult AccountLastPlatformAdministrator()
    {
        return Create(ProblemCodes.AccountLastPlatformAdministrator, StatusCodes.Status409Conflict, "The platform needs at least one active administrator.");
    }

    public static ProblemHttpResult AccountVersionMismatch()
    {
        return Create(ProblemCodes.AccountVersionMismatch, StatusCodes.Status412PreconditionFailed, "The account changed since it was loaded.");
    }

    public static ProblemHttpResult EmailChangeSameAddress()
    {
        Dictionary<string, string[]> errors = new(StringComparer.Ordinal) { ["email"] = [ProblemCodes.EmailChangeSameAddress] };

        return Validation(errors);
    }

    public static ProblemHttpResult AccountDeletionBlocked(IReadOnlyList<object> blockers)
    {
        ArgumentNullException.ThrowIfNull(blockers);

        return Create(ProblemCodes.AccountDeletionBlocked, StatusCodes.Status409Conflict, "The account cannot be deleted yet.", blockers: blockers);
    }

    public static ProblemHttpResult AccountDeletionEmailMismatch()
    {
        Dictionary<string, string[]> errors = new(StringComparer.Ordinal) { ["email"] = [ProblemCodes.AccountDeletionEmailMismatch] };

        return Validation(errors);
    }

    public static ProblemHttpResult EmailChangeNotPending()
    {
        return Create(ProblemCodes.EmailChangeNotPending, StatusCodes.Status400BadRequest, "There is no e-mail change waiting for a code.");
    }

    public static ProblemHttpResult EmailChangeCodeInvalid()
    {
        return Create(ProblemCodes.EmailChangeCodeInvalid, StatusCodes.Status400BadRequest, "The code is not valid.");
    }

    public static ProblemHttpResult EmailChangeUnavailable()
    {
        return Create(ProblemCodes.EmailChangeUnavailable, StatusCodes.Status409Conflict, "The address is no longer available.");
    }

    public static ProblemHttpResult PlatformSearchTooLong()
    {
        Dictionary<string, string[]> errors = new(StringComparer.Ordinal) { ["search"] = [ProblemCodes.PlatformSearchTooLong] };

        return Validation(errors);
    }

    public static ProblemHttpResult OrganizationNotActive()
    {
        return Create(ProblemCodes.OrganizationNotActive, StatusCodes.Status409Conflict, "Only an active organization can be suspended.");
    }

    public static ProblemHttpResult OrganizationNotSuspended()
    {
        return Create(ProblemCodes.OrganizationNotSuspended, StatusCodes.Status409Conflict, "Only a suspended organization can be reactivated.");
    }

    public static ProblemHttpResult OrganizationUnavailable()
    {
        return Create(ProblemCodes.OrganizationUnavailable, StatusCodes.Status503ServiceUnavailable, "The organization data is temporarily unavailable.");
    }

    public static ProblemHttpResult NoteNotFound()
    {
        return Create(ProblemCodes.NoteNotFound, StatusCodes.Status404NotFound, "The note was not found.");
    }

    public static ProblemHttpResult NoteVersionMismatch()
    {
        return Create(ProblemCodes.NoteVersionMismatch, StatusCodes.Status412PreconditionFailed, "The note changed since it was loaded.");
    }

    public static ProblemHttpResult RateLimitExceeded()
    {
        return Create(ProblemCodes.RateLimitExceeded, StatusCodes.Status429TooManyRequests, "Too many requests.");
    }

    public static ProblemHttpResult RateLimitGeneral()
    {
        return Create(ProblemCodes.RateLimitGeneral, StatusCodes.Status429TooManyRequests, "Too many requests.");
    }

    public static ProblemHttpResult RateLimitUnavailable()
    {
        return Create(ProblemCodes.RateLimitUnavailable, StatusCodes.Status503ServiceUnavailable, "The request limiter is unavailable.");
    }

    public static ProblemHttpResult Forbidden()
    {
        return Create(ProblemCodes.Forbidden, StatusCodes.Status403Forbidden, "Access is forbidden.");
    }

    public static ProblemHttpResult AuthenticationRequired()
    {
        return Create(ProblemCodes.AuthenticationRequired, StatusCodes.Status401Unauthorized, "Authentication is required.");
    }

    public static ProblemHttpResult Validation(IReadOnlyDictionary<string, string[]> errors)
    {
        ArgumentNullException.ThrowIfNull(errors);

        string code = errors.Values.SelectMany(codes => codes).FirstOrDefault() ?? ProblemCodes.Validation;

        return Create(code, StatusCodes.Status400BadRequest, "One or more fields are invalid.", errors);
    }

    private static ProblemHttpResult Create(string code, int status, string title, IReadOnlyDictionary<string, string[]>? errors = null, int? attemptsRemaining = null, IReadOnlyList<object>? blockers = null)
    {
        ProblemDetails details = errors is null
            ? new ProblemDetails()
            : new HttpValidationProblemDetails(new Dictionary<string, string[]>(errors, StringComparer.Ordinal));

        details.Status = status;
        details.Title = title;
        details.Extensions[CodeExtension] = code;

        if (attemptsRemaining is not null)
        {
            details.Extensions[AttemptsRemainingExtension] = attemptsRemaining.Value;
        }

        if (blockers is not null)
        {
            details.Extensions[BlockersExtension] = blockers;
        }

        return TypedResults.Problem(details);
    }
}