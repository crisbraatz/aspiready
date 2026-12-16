using Aspiready.Core.Features.Invitations;
using Aspiready.Core.Features.Organizations;

using FluentValidation;
using FluentValidation.Results;

using Microsoft.AspNetCore.Diagnostics;
using Microsoft.AspNetCore.Http.HttpResults;
using Microsoft.EntityFrameworkCore;

using Npgsql;

namespace Aspiready.Api.Infrastructure;

internal sealed class ProblemDetailsExceptionHandler : IExceptionHandler
{
    private const string UserNameIndexName = "UserNameIndex";

    private const string AccountPhotoPath = "/api/account/photo";

    private const string EmailChangeConfirmationPath = "/api/account/email-change/confirmation";

    private const string InvitationsPath = "/api/invitations";

    private const string OrganizationsPath = "/api/organizations";

    private const int OrganizationSubresourceSegment = 3;

    private const string PlatformOrganizationsPath = "/api/platform/organizations";

    public async ValueTask<bool> TryHandleAsync(HttpContext httpContext, Exception exception, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(httpContext);
        ArgumentNullException.ThrowIfNull(exception);

        ProblemHttpResult? problem = exception switch
        {
            BadHttpRequestException { StatusCode: StatusCodes.Status413PayloadTooLarge } when IsLogoUpload(httpContext) => ApiProblems.OrganizationLogoTooLarge(),
            BadHttpRequestException { StatusCode: StatusCodes.Status413PayloadTooLarge } when IsAccountPhotoUpload(httpContext) => ApiProblems.AccountPhotoTooLarge(),
            ValidationException validation => ApiProblems.Validation(ToErrors(validation.Errors)),
            DbUpdateException { InnerException: PostgresException { SqlState: PostgresErrorCodes.UniqueViolation, ConstraintName: OrganizationConfiguration.NormalizedNameIndexName } } => ApiProblems.OrganizationNameTaken(),
            DbUpdateException { InnerException: PostgresException { SqlState: PostgresErrorCodes.UniqueViolation, ConstraintName: InvitationConfiguration.PendingMemberIndexName } } when IsOrganizationRequest(httpContext) => ApiProblems.InvitationAlreadyPending(),
            DbUpdateException { InnerException: PostgresException { SqlState: PostgresErrorCodes.UniqueViolation, ConstraintName: UserNameIndexName } } when IsEmailChangeConfirmation(httpContext) => ApiProblems.EmailChangeUnavailable(),
            DbUpdateConcurrencyException when IsNoteRequest(httpContext) => ApiProblems.NoteVersionMismatch(),
            DbUpdateConcurrencyException when IsMemberRequest(httpContext) => ApiProblems.MembershipVersionMismatch(),
            DbUpdateConcurrencyException when IsMemberInvitationRequest(httpContext) => ApiProblems.InvitationChanged(),
            DbUpdateConcurrencyException when IsOrganizationConfiguration(httpContext) => ApiProblems.OrganizationAlreadyConfigured(),
            DbUpdateConcurrencyException when IsOrganizationRequest(httpContext) => ApiProblems.OrganizationVersionMismatch(),
            DbUpdateConcurrencyException when IsInvitationRequest(httpContext) => ApiProblems.InvitationInvalid(),
            DbUpdateConcurrencyException when IsPlatformOrganizationRequest(httpContext) => ApiProblems.InvitationChanged(),
            DbUpdateException { InnerException: PostgresException { SqlState: PostgresErrorCodes.UniqueViolation, ConstraintName: InvitationConfiguration.PendingOrganizationIndexName } } when IsPlatformOrganizationRequest(httpContext) => ApiProblems.InvitationNotPending(),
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

    private static bool IsEmailChangeConfirmation(HttpContext httpContext)
    {
        return httpContext.Request.Path.StartsWithSegments(EmailChangeConfirmationPath, StringComparison.OrdinalIgnoreCase);
    }

    private static bool IsMemberRequest(HttpContext httpContext)
    {
        string[] segments = httpContext.Request.Path.Value!.Split('/', StringSplitOptions.RemoveEmptyEntries);

        return segments.Length >= OrganizationSubresourceSegment + 1
            && segments[OrganizationSubresourceSegment].Equals("members", StringComparison.OrdinalIgnoreCase)
            && IsOrganizationRequest(httpContext);
    }

    private static bool IsNoteRequest(HttpContext httpContext)
    {
        string[] segments = httpContext.Request.Path.Value!.Split('/', StringSplitOptions.RemoveEmptyEntries);

        return segments.Length >= OrganizationSubresourceSegment + 1
            && segments[OrganizationSubresourceSegment].Equals("notes", StringComparison.OrdinalIgnoreCase)
            && IsOrganizationRequest(httpContext);
    }

    private static bool IsMemberInvitationRequest(HttpContext httpContext)
    {
        string[] segments = httpContext.Request.Path.Value!.Split('/', StringSplitOptions.RemoveEmptyEntries);

        return segments.Length >= OrganizationSubresourceSegment + 1
            && segments[OrganizationSubresourceSegment].Equals("invitations", StringComparison.OrdinalIgnoreCase)
            && IsOrganizationRequest(httpContext);
    }

    private static bool IsInvitationRequest(HttpContext httpContext)
    {
        return httpContext.Request.Path.StartsWithSegments(InvitationsPath, StringComparison.OrdinalIgnoreCase);
    }

    private static bool IsLogoUpload(HttpContext httpContext)
    {
        return HttpMethods.IsPut(httpContext.Request.Method)
            && IsOrganizationRequest(httpContext)
            && httpContext.Request.Path.Value!.EndsWith("/logo", StringComparison.OrdinalIgnoreCase);
    }

    private static bool IsAccountPhotoUpload(HttpContext httpContext)
    {
        return HttpMethods.IsPut(httpContext.Request.Method)
            && httpContext.Request.Path.Equals(AccountPhotoPath, StringComparison.OrdinalIgnoreCase);
    }

    private static bool IsOrganizationConfiguration(HttpContext httpContext)
    {
        return HttpMethods.IsPost(httpContext.Request.Method)
            && IsOrganizationRequest(httpContext)
            && httpContext.Request.Path.Value!.EndsWith("/configuration", StringComparison.OrdinalIgnoreCase);
    }

    private static bool IsOrganizationRequest(HttpContext httpContext)
    {
        return httpContext.Request.Path.StartsWithSegments(OrganizationsPath, StringComparison.OrdinalIgnoreCase);
    }

    private static bool IsPlatformOrganizationRequest(HttpContext httpContext)
    {
        return httpContext.Request.Path.StartsWithSegments(PlatformOrganizationsPath, StringComparison.OrdinalIgnoreCase);
    }

    private static string ToFieldName(string propertyName)
    {
        return string.IsNullOrEmpty(propertyName) ? string.Empty : char.ToLowerInvariant(propertyName[0]) + propertyName[1..];
    }
}