extern alias ApiAssembly;

using System.Net;
using System.Text.Json;

using ApiAssembly::Aspiready.Api.Infrastructure;

using Aspiready.Tests.Infrastructure;
using Aspiready.Tests.Support;

using FluentValidation;
using FluentValidation.Results;

using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Http.HttpResults;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

using Npgsql;

namespace Aspiready.Tests.Api.Infrastructure;

public sealed class ProblemDetailsMappingTests
{
    [Fact]
    [Trait("Category", "Unit")]
    public void FieldErrorsAreGroupedByCamelCasedFieldWithTheirCodes()
    {
        ValidationFailure[] failures =
        [
            new("Name", "required") { ErrorCode = "account.name.required" },
            new("Name", "duplicate") { ErrorCode = "account.name.required" },
            new("Language", "invalid") { ErrorCode = "account.language.invalid" },
        ];

        Dictionary<string, string[]> errors = ProblemDetailsExceptionHandler.ToErrors(failures);

        Assert.Equal(["account.name.required"], errors["name"]);
        Assert.Equal(["account.language.invalid"], errors["language"]);
    }

    [Theory]
    [Trait("Category", "Unit")]
    [InlineData("InvitationInvalid", 400, "invitation.invalid")]
    [InlineData("InvitationExpired", 410, "invitation.expired")]
    [InlineData("PasskeyFailed", 400, "invitation.passkeyFailed")]
    [InlineData("AntiforgeryInvalid", 400, "antiforgery.invalid")]
    [InlineData("RateLimitExceeded", 429, "rateLimit.exceeded")]
    [InlineData("RateLimitUnavailable", 503, "rateLimit.unavailable")]
    [InlineData("AuthenticationRequired", 401, "authentication.required")]
    [InlineData("RecoveryInvalid", 400, "recovery.invalid")]
    [InlineData("RecoveryEmailFormat", 400, "recovery.email.format")]
    [InlineData("RecoveryResendTooSoon", 429, "recovery.resendTooSoon")]
    [InlineData("RecoveryAttemptsExhausted", 400, "recovery.attemptsExhausted")]
    [InlineData("RecoveryCodeFormat", 400, "recovery.code.format")]
    [InlineData("RecoveryKeyFormat", 400, "recovery.key.format")]
    [InlineData("RecoveryPasskeyFailed", 400, "recovery.passkeyFailed")]
    [InlineData("RecoveryTotpNotRequired", 409, "recovery.totpNotRequired")]
    [InlineData("RecoveryIncomplete", 409, "recovery.incomplete")]
    [InlineData("MembershipNotFound", 404, "membership.notFound")]
    [InlineData("MembershipAlreadyMember", 409, "membership.alreadyMember")]
    [InlineData("MembershipSelf", 409, "membership.self")]
    [InlineData("MembershipLastAdministrator", 409, "membership.lastAdministrator")]
    [InlineData("MembershipVersionMismatch", 412, "membership.versionMismatch")]
    [InlineData("InvitationAlreadyPending", 409, "invitation.alreadyPending")]
    [InlineData("InvitationNotFound", 404, "invitation.notFound")]
    [InlineData("InvitationRoleInvalid", 400, "invitation.role.invalid")]
    [InlineData("InvitationNotPending", 409, "invitation.notPending")]
    [InlineData("InvitationChanged", 409, "invitation.changed")]
    [InlineData("InvitationWrongAccount", 403, "invitation.wrongAccount")]
    [InlineData("AccountNotFound", 404, "account.notFound")]
    [InlineData("AccountSelf", 409, "account.self")]
    [InlineData("AccountLastPlatformAdministrator", 409, "account.lastPlatformAdministrator")]
    [InlineData("AccountVersionMismatch", 412, "account.versionMismatch")]
    [InlineData("PlatformSearchTooLong", 400, "platform.search.tooLong")]
    [InlineData("OrganizationNotActive", 409, "organization.notActive")]
    [InlineData("OrganizationNotSuspended", 409, "organization.notSuspended")]
    [InlineData("NoteNotFound", 404, "note.notFound")]
    [InlineData("NoteVersionMismatch", 412, "note.versionMismatch")]
    [InlineData("OrganizationUnavailable", 503, "organization.unavailable")]
    public async Task EveryProblemCarriesItsStatusAndStableCode(string factory, int status, string code)
    {
        ProblemHttpResult problem = (ProblemHttpResult)typeof(ApiProblems).GetMethod(factory)!.Invoke(obj: null, parameters: null)!;
        DefaultHttpContext context = new();
        using MemoryStream stream = new();
        context.Response.Body = stream;
        context.RequestServices = new ServiceCollection().AddLogging().BuildServiceProvider();

        await problem.ExecuteAsync(context).ConfigureAwait(true);
        stream.Position = 0;
        using JsonDocument body = await JsonDocument.ParseAsync(stream, cancellationToken: TestContext.Current.CancellationToken).ConfigureAwait(true);

        Assert.Equal(status, context.Response.StatusCode);
        Assert.Equal(code, body.RootElement.GetProperty("code").GetString());
    }

    [Theory]
    [Trait("Category", "Unit")]
    [InlineData("RecoveryEmailFormat", "email", "recovery.email.format")]
    [InlineData("RecoveryCodeFormat", "code", "recovery.code.format")]
    [InlineData("RecoveryKeyFormat", "recoveryKey", "recovery.key.format")]
    public async Task RecoveryFormatProblemsNameTheirField(string factory, string field, string code)
    {
        ProblemHttpResult problem = (ProblemHttpResult)typeof(ApiProblems).GetMethod(factory)!.Invoke(obj: null, parameters: null)!;
        DefaultHttpContext context = new();
        using MemoryStream stream = new();
        context.Response.Body = stream;
        context.RequestServices = new ServiceCollection().AddLogging().BuildServiceProvider();

        await problem.ExecuteAsync(context).ConfigureAwait(true);
        stream.Position = 0;
        using JsonDocument body = await JsonDocument.ParseAsync(stream, cancellationToken: TestContext.Current.CancellationToken).ConfigureAwait(true);

        Assert.Equal([code], body.RootElement.GetProperty("errors").GetProperty(field).EnumerateArray().Select(item => item.GetString()).ToArray());
    }

    [Fact]
    [Trait("Category", "Unit")]
    public async Task RecoveryProofInvalidCarriesTheAttemptsRemaining()
    {
        ProblemHttpResult problem = ApiProblems.RecoveryProofInvalid(2);
        DefaultHttpContext context = new();
        using MemoryStream stream = new();
        context.Response.Body = stream;
        context.RequestServices = new ServiceCollection().AddLogging().BuildServiceProvider();

        await problem.ExecuteAsync(context).ConfigureAwait(true);
        stream.Position = 0;
        using JsonDocument body = await JsonDocument.ParseAsync(stream, cancellationToken: TestContext.Current.CancellationToken).ConfigureAwait(true);

        Assert.Equal(StatusCodes.Status400BadRequest, context.Response.StatusCode);
        Assert.Equal("recovery.proofInvalid", body.RootElement.GetProperty("code").GetString());
        Assert.Equal(2, body.RootElement.GetProperty("attemptsRemaining").GetInt32());
    }

    [Theory]
    [Trait("Category", "Unit")]
    [InlineData("concurrency", "/api/invitations/current/acceptance", 400, "invitation.invalid")]
    [InlineData("uniqueViolation", "/api/invitations/current/acceptance", 400, "invitation.invalid")]
    [InlineData("validation", "/api/invitations/current/passkey-creation-options", 400, "account.name.required")]
    [InlineData("validation", "/api/account/recovery-key/acknowledgment", 400, "account.name.required")]
    public async Task InvitationConflictsAndValidationFailuresAreMappedToProblemDetails(string kind, string path, int status, string code)
    {
        DefaultHttpContext context = ContextFor(path, out MemoryStream stream);
        await using (stream.ConfigureAwait(true))
        {
            bool handled = await new ProblemDetailsExceptionHandler().TryHandleAsync(context, ExceptionOf(kind), TestContext.Current.CancellationToken).ConfigureAwait(true);
            stream.Position = 0;
            using JsonDocument body = await JsonDocument.ParseAsync(stream, cancellationToken: TestContext.Current.CancellationToken).ConfigureAwait(true);

            Assert.True(handled);
            Assert.Equal(status, context.Response.StatusCode);
            Assert.Equal(code, body.RootElement.GetProperty("code").GetString());
        }
    }

    [Theory]
    [Trait("Category", "Unit")]
    [InlineData("POST", "/api/organizations/0198c1a0-0000-7000-8000-000000000001/configuration", 409, "organization.alreadyConfigured")]
    [InlineData("PUT", "/api/organizations/0198c1a0-0000-7000-8000-000000000001/name", 412, "organization.versionMismatch")]
    [InlineData("PUT", "/api/organizations/0198c1a0-0000-7000-8000-000000000001/logo", 412, "organization.versionMismatch")]
    [InlineData("DELETE", "/api/platform/organizations/0198c1a0-0000-7000-8000-000000000001/invitation", 409, "invitation.changed")]
    [InlineData("PUT", "/api/platform/organizations/0198c1a0-0000-7000-8000-000000000001/invitation", 409, "invitation.changed")]
    [InlineData("POST", "/api/platform/organizations/0198c1a0-0000-7000-8000-000000000001/invitation/resend", 409, "invitation.changed")]
    [InlineData("PUT", "/api/organizations/0198c1a0-0000-7000-8000-000000000001/members/0198c1a0-0000-7000-8000-000000000002/role", 412, "membership.versionMismatch")]
    [InlineData("POST", "/api/organizations/0198c1a0-0000-7000-8000-000000000001/members/0198c1a0-0000-7000-8000-000000000002/block", 412, "membership.versionMismatch")]
    [InlineData("DELETE", "/api/organizations/0198c1a0-0000-7000-8000-000000000001/members/0198c1a0-0000-7000-8000-000000000002/block", 412, "membership.versionMismatch")]
    [InlineData("DELETE", "/api/organizations/0198c1a0-0000-7000-8000-000000000001/members/0198c1a0-0000-7000-8000-000000000002", 412, "membership.versionMismatch")]
    [InlineData("POST", "/api/organizations/0198c1a0-0000-7000-8000-000000000001/invitations", 409, "invitation.changed")]
    [InlineData("POST", "/api/organizations/0198c1a0-0000-7000-8000-000000000001/invitations/0198c1a0-0000-7000-8000-000000000003/resend", 409, "invitation.changed")]
    [InlineData("PUT", "/api/organizations/0198c1a0-0000-7000-8000-000000000001/invitations/0198c1a0-0000-7000-8000-000000000003", 409, "invitation.changed")]
    [InlineData("DELETE", "/api/organizations/0198c1a0-0000-7000-8000-000000000001/invitations/0198c1a0-0000-7000-8000-000000000003", 409, "invitation.changed")]
    [InlineData("PUT", "/api/organizations/0198c1a0-0000-7000-8000-000000000001/notes/0198c1a0-0000-7000-8000-000000000004", 412, "note.versionMismatch")]
    [InlineData("DELETE", "/api/organizations/0198c1a0-0000-7000-8000-000000000001/notes/0198c1a0-0000-7000-8000-000000000004", 412, "note.versionMismatch")]
    public async Task OrganizationConcurrencyConflictsAreMappedToTheirOwnProblem(string method, string path, int status, string code)
    {
        DefaultHttpContext context = ContextFor(path, out MemoryStream stream, method);
        await using (stream.ConfigureAwait(true))
        {
            bool handled = await new ProblemDetailsExceptionHandler().TryHandleAsync(context, ExceptionOf("concurrency"), TestContext.Current.CancellationToken).ConfigureAwait(true);
            stream.Position = 0;
            using JsonDocument body = await JsonDocument.ParseAsync(stream, cancellationToken: TestContext.Current.CancellationToken).ConfigureAwait(true);

            Assert.True(handled);
            Assert.Equal(status, context.Response.StatusCode);
            Assert.Equal(code, body.RootElement.GetProperty("code").GetString());
        }
    }

    [Theory]
    [Trait("Category", "Unit")]
    [InlineData("concurrency", "/api/account/recovery-key/acknowledgment")]
    [InlineData("uniqueViolation", "/api/account/recovery-key/acknowledgment")]
    [InlineData("update", "/api/invitations/current/acceptance")]
    [InlineData("foreignKeyViolation", "/api/invitations/current/acceptance")]
    [InlineData("uniqueViolation", "/api/localization")]
    public async Task OtherDatabaseFailuresAreLeftToTheDefaultHandler(string kind, string path)
    {
        DefaultHttpContext context = ContextFor(path, out MemoryStream stream);
        await using (stream.ConfigureAwait(true))
        {
            bool handled = await new ProblemDetailsExceptionHandler().TryHandleAsync(context, ExceptionOf(kind), TestContext.Current.CancellationToken).ConfigureAwait(true);

            Assert.False(handled);
            Assert.Equal(StatusCodes.Status200OK, context.Response.StatusCode);
        }
    }

    [Fact]
    [Trait("Category", "Unit")]
    public async Task UnknownExceptionsAreLeftToTheDefaultHandler()
    {
        DefaultHttpContext context = new();

        bool handled = await new ProblemDetailsExceptionHandler().TryHandleAsync(context, new InvalidOperationException("boom"), TestContext.Current.CancellationToken).ConfigureAwait(true);

        Assert.False(handled);
    }

    [Fact]
    [Trait("Category", "Integration")]
    public async Task ValidationFailureReachesTheClientAsFieldErrorsWithTheFirstCode()
    {
        IntegrationFixture fixture = await IntegrationFixture.GetSharedAsync().ConfigureAwait(true);
        await fixture.ResetAsync().ConfigureAwait(true);
        SeededInvitation seeded = await InvitationSeed.InstallerAsync(fixture).ConfigureAwait(true);
        ApiFactory api = await fixture.GetApiAsync().ConfigureAwait(true);
        using ApiSession session = new(api);
        using HttpResponseMessage exchange = await InvitationFlow.ExchangeAsync(session, seeded.Token).ConfigureAwait(true);

        using HttpResponseMessage response = await session.PostAsync("/api/invitations/current/passkey-creation-options", new { name = "   " }).ConfigureAwait(true);

        using JsonDocument body = await ProblemAssert.HoldsAsync(response, HttpStatusCode.BadRequest, "account.name.required").ConfigureAwait(true);
        Assert.Equal(["account.name.required"], body.RootElement.GetProperty("errors").GetProperty("name").EnumerateArray().Select(item => item.GetString()).ToArray());
    }

    private static DefaultHttpContext ContextFor(string path, out MemoryStream stream, string method = "GET")
    {
        stream = new MemoryStream();
        DefaultHttpContext context = new();
        context.Request.Method = method;
        context.Request.Path = path;
        context.Response.Body = stream;
        context.RequestServices = new ServiceCollection().AddLogging().BuildServiceProvider();

        return context;
    }

    private static Exception ExceptionOf(string kind)
    {
        return kind switch
        {
            "concurrency" => new DbUpdateConcurrencyException("conflict", new InvalidOperationException("inner")),
            "uniqueViolation" => new DbUpdateException("conflict", new PostgresException("duplicate", "ERROR", "ERROR", PostgresErrorCodes.UniqueViolation)),
            "foreignKeyViolation" => new DbUpdateException("conflict", new PostgresException("missing", "ERROR", "ERROR", PostgresErrorCodes.ForeignKeyViolation)),
            "update" => new DbUpdateException("conflict", new InvalidOperationException("inner")),
            _ => new ValidationException([new ValidationFailure("Name", "required") { ErrorCode = "account.name.required" }]),
        };
    }
}