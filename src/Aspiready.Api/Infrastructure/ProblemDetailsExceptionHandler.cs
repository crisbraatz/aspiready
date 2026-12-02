using FluentValidation;
using FluentValidation.Results;

using Microsoft.AspNetCore.Diagnostics;
using Microsoft.AspNetCore.Http.HttpResults;
using Microsoft.EntityFrameworkCore;

using Npgsql;

namespace Aspiready.Api.Infrastructure;

internal sealed class ProblemDetailsExceptionHandler : IExceptionHandler
{
    private const string InvitationsPath = "/api/invitations";

    public async ValueTask<bool> TryHandleAsync(HttpContext httpContext, Exception exception, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(httpContext);
        ArgumentNullException.ThrowIfNull(exception);

        ProblemHttpResult? problem = exception switch
        {
            ValidationException validation => ApiProblems.Validation(ToErrors(validation.Errors)),
            DbUpdateConcurrencyException when IsInvitationRequest(httpContext) => ApiProblems.InvitationInvalid(),
            DbUpdateException { InnerException: PostgresException { SqlState: PostgresErrorCodes.UniqueViolation } } when IsInvitationRequest(httpContext) => ApiProblems.InvitationInvalid(),
            _ => null,
        };

        if (problem is null)
        {
            return false;
        }

        await problem.ExecuteAsync(httpContext).ConfigureAwait(false);

        return true;
    }

    public static Dictionary<string, string[]> ToErrors(IEnumerable<ValidationFailure> failures)
    {
        ArgumentNullException.ThrowIfNull(failures);

        return failures
            .GroupBy(failure => ToFieldName(failure.PropertyName), StringComparer.Ordinal)
            .ToDictionary(
                group => group.Key,
                group => group.Select(failure => failure.ErrorCode).Distinct(StringComparer.Ordinal).ToArray(),
                StringComparer.Ordinal);
    }

    private static bool IsInvitationRequest(HttpContext httpContext)
    {
        return httpContext.Request.Path.StartsWithSegments(InvitationsPath, StringComparison.OrdinalIgnoreCase);
    }

    private static string ToFieldName(string propertyName)
    {
        return string.IsNullOrEmpty(propertyName) ? string.Empty : char.ToLowerInvariant(propertyName[0]) + propertyName[1..];
    }
}