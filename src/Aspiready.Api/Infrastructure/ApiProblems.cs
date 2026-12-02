using Microsoft.AspNetCore.Http.HttpResults;
using Microsoft.AspNetCore.Mvc;

namespace Aspiready.Api.Infrastructure;

internal static class ApiProblems
{
    public const string CodeExtension = "code";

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

    private static ProblemHttpResult Create(string code, int status, string title, IReadOnlyDictionary<string, string[]>? errors = null)
    {
        ProblemDetails details = errors is null
            ? new ProblemDetails()
            : new HttpValidationProblemDetails(new Dictionary<string, string[]>(errors, StringComparer.Ordinal));

        details.Status = status;
        details.Title = title;
        details.Extensions[CodeExtension] = code;

        return TypedResults.Problem(details);
    }
}