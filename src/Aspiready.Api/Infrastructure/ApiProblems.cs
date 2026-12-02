using Microsoft.AspNetCore.Http.HttpResults;
using Microsoft.AspNetCore.Mvc;

namespace Aspiready.Api.Infrastructure;

internal static class ApiProblems
{
    public const string CodeExtension = "code";

    public const string AttemptsRemainingExtension = "attemptsRemaining";

    public static ProblemHttpResult InvitationInvalid()
    {
        return Create(ProblemCodes.InvitationInvalid, StatusCodes.Status400BadRequest, "The invitation is not valid.");
    }

    public static ProblemHttpResult InvitationExpired()
    {
        return Create(ProblemCodes.InvitationExpired, StatusCodes.Status410Gone, "The invitation has expired.");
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

    public static ProblemHttpResult RateLimitExceeded()
    {
        return Create(ProblemCodes.RateLimitExceeded, StatusCodes.Status429TooManyRequests, "Too many requests.");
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

    private static ProblemHttpResult Create(string code, int status, string title, IReadOnlyDictionary<string, string[]>? errors = null, int? attemptsRemaining = null)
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

        return TypedResults.Problem(details);
    }
}