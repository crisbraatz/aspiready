using System.Net;
using System.Text.Json;

using Aspiready.Core.Features.Accounts;
using Aspiready.Tests.Infrastructure;
using Aspiready.Tests.Support;

namespace Aspiready.Tests.Features.Platform.Accounts;

internal static class PlatformAccountChangeContract
{
    public static async ValueTask InitializeAsync()
    {
        IntegrationFixture fixture = await IntegrationFixture.GetSharedAsync().ConfigureAwait(false);
        _ = await fixture.GetWorkerAsync().ConfigureAwait(false);

        await fixture.ResetAsync().ConfigureAwait(false);
    }

    public static async Task ForbiddenForANonAdministratorAsync(PlatformAccountChangeCall send, AccountStatus targetStatus, bool targetIsAdministrator)
    {
        IntegrationFixture fixture = await IntegrationFixture.GetSharedAsync().ConfigureAwait(true);
        ApiFactory api = await fixture.GetApiAsync().ConfigureAwait(true);
        using SeededAccount plain = await PlatformAdministratorSeed.SignedInAsync(fixture, api, "plain@example.test", platformAdministrator: false).ConfigureAwait(true);
        Guid target = await PlatformAccountSeed.AddAsync(fixture, api, "target@example.test", "Tiago Target", targetStatus, platformAdministrator: targetIsAdministrator).ConfigureAwait(true);
        Account before = await PlatformAccountChangeSupport.ReadAsync(fixture, target).ConfigureAwait(true);

        using HttpResponseMessage response = await send(plain.Session, target, PlatformAccountChangeSupport.IfMatch(before), withAntiforgery: true).ConfigureAwait(true);

        using JsonDocument problem = await ProblemAssert.HoldsAsync(response, HttpStatusCode.Forbidden, "authorization.forbidden").ConfigureAwait(true);
        await AssertUnchangedAsync(fixture, target, before, targetIsAdministrator).ConfigureAwait(true);
    }

    public static async Task UnauthenticatedWhenTheAdministratorIsBlockedAsync(PlatformAccountChangeCall send, AccountStatus targetStatus, bool targetIsAdministrator)
    {
        IntegrationFixture fixture = await IntegrationFixture.GetSharedAsync().ConfigureAwait(true);
        ApiFactory api = await fixture.GetApiAsync().ConfigureAwait(true);
        using SeededAccount administrator = await PlatformAccountChangeSupport.SignInAdministratorAsync(fixture, api).ConfigureAwait(true);
        Guid target = await PlatformAccountSeed.AddAsync(fixture, api, "target@example.test", "Tiago Target", targetStatus, platformAdministrator: targetIsAdministrator).ConfigureAwait(true);
        Account before = await PlatformAccountChangeSupport.ReadAsync(fixture, target).ConfigureAwait(true);
        await PlatformAccountSeed.SetStatusAsync(fixture, administrator.AccountId, AccountStatus.Blocked).ConfigureAwait(true);

        using HttpResponseMessage response = await send(administrator.Session, target, PlatformAccountChangeSupport.IfMatch(before), withAntiforgery: true).ConfigureAwait(true);

        using JsonDocument problem = await ProblemAssert.HoldsAsync(response, HttpStatusCode.Unauthorized, "authentication.required").ConfigureAwait(true);
        await AssertUnchangedAsync(fixture, target, before, targetIsAdministrator).ConfigureAwait(true);
    }

    public static async Task NotFoundForAnUnknownAccountAsync(PlatformAccountChangeCall send)
    {
        IntegrationFixture fixture = await IntegrationFixture.GetSharedAsync().ConfigureAwait(true);
        ApiFactory api = await fixture.GetApiAsync().ConfigureAwait(true);
        using SeededAccount administrator = await PlatformAccountChangeSupport.SignInAdministratorAsync(fixture, api).ConfigureAwait(true);

        using HttpResponseMessage response = await send(administrator.Session, Guid.CreateVersion7(), "1", withAntiforgery: true).ConfigureAwait(true);

        using JsonDocument problem = await ProblemAssert.HoldsAsync(response, HttpStatusCode.NotFound, "account.notFound").ConfigureAwait(true);
    }

    public static async Task VersionMismatchAsync(PlatformAccountChangeCall send, AccountStatus targetStatus, bool targetIsAdministrator, string? ifMatch)
    {
        IntegrationFixture fixture = await IntegrationFixture.GetSharedAsync().ConfigureAwait(true);
        ApiFactory api = await fixture.GetApiAsync().ConfigureAwait(true);
        using SeededAccount administrator = await PlatformAccountChangeSupport.SignInAdministratorAsync(fixture, api).ConfigureAwait(true);
        Guid target = await PlatformAccountSeed.AddAsync(fixture, api, "target@example.test", "Tiago Target", targetStatus, platformAdministrator: targetIsAdministrator).ConfigureAwait(true);
        Account before = await PlatformAccountChangeSupport.ReadAsync(fixture, target).ConfigureAwait(true);

        using HttpResponseMessage response = await send(administrator.Session, target, ifMatch, withAntiforgery: true).ConfigureAwait(true);

        using JsonDocument problem = await ProblemAssert.HoldsAsync(response, HttpStatusCode.PreconditionFailed, "account.versionMismatch").ConfigureAwait(true);
        await AssertUnchangedAsync(fixture, target, before, targetIsAdministrator).ConfigureAwait(true);
    }

    public static async Task StatusThatNoLongerFitsAnswers412Async(PlatformAccountChangeCall send, AccountStatus unfitStatus, bool targetIsAdministrator)
    {
        IntegrationFixture fixture = await IntegrationFixture.GetSharedAsync().ConfigureAwait(true);
        ApiFactory api = await fixture.GetApiAsync().ConfigureAwait(true);
        using SeededAccount administrator = await PlatformAccountChangeSupport.SignInAdministratorAsync(fixture, api).ConfigureAwait(true);
        Guid target = await PlatformAccountSeed.AddAsync(fixture, api, "target@example.test", "Tiago Target", unfitStatus, platformAdministrator: targetIsAdministrator).ConfigureAwait(true);
        Account before = await PlatformAccountChangeSupport.ReadAsync(fixture, target).ConfigureAwait(true);

        using HttpResponseMessage response = await send(administrator.Session, target, PlatformAccountChangeSupport.IfMatch(before), withAntiforgery: true).ConfigureAwait(true);

        using JsonDocument problem = await ProblemAssert.HoldsAsync(response, HttpStatusCode.PreconditionFailed, "account.versionMismatch").ConfigureAwait(true);
        await AssertUnchangedAsync(fixture, target, before, targetIsAdministrator).ConfigureAwait(true);
    }

    public static async Task SelfAsync(PlatformAccountChangeCall send)
    {
        IntegrationFixture fixture = await IntegrationFixture.GetSharedAsync().ConfigureAwait(true);
        ApiFactory api = await fixture.GetApiAsync().ConfigureAwait(true);
        using SeededAccount administrator = await PlatformAccountChangeSupport.SignInAdministratorAsync(fixture, api).ConfigureAwait(true);
        Account before = await PlatformAccountChangeSupport.ReadAsync(fixture, administrator.AccountId).ConfigureAwait(true);

        using HttpResponseMessage response = await send(administrator.Session, administrator.AccountId, PlatformAccountChangeSupport.IfMatch(before), withAntiforgery: true).ConfigureAwait(true);

        using JsonDocument problem = await ProblemAssert.HoldsAsync(response, HttpStatusCode.Conflict, "account.self").ConfigureAwait(true);
        await AssertUnchangedAsync(fixture, administrator.AccountId, before, targetIsAdministrator: true).ConfigureAwait(true);
    }

    public static async Task AntiforgeryIsRequiredAsync(PlatformAccountChangeCall send, AccountStatus targetStatus, bool targetIsAdministrator)
    {
        IntegrationFixture fixture = await IntegrationFixture.GetSharedAsync().ConfigureAwait(true);
        ApiFactory api = await fixture.GetApiAsync().ConfigureAwait(true);
        using SeededAccount administrator = await PlatformAccountChangeSupport.SignInAdministratorAsync(fixture, api).ConfigureAwait(true);
        Guid target = await PlatformAccountSeed.AddAsync(fixture, api, "target@example.test", "Tiago Target", targetStatus, platformAdministrator: targetIsAdministrator).ConfigureAwait(true);
        Account before = await PlatformAccountChangeSupport.ReadAsync(fixture, target).ConfigureAwait(true);

        using HttpResponseMessage response = await send(administrator.Session, target, PlatformAccountChangeSupport.IfMatch(before), withAntiforgery: false).ConfigureAwait(true);

        using JsonDocument problem = await ProblemAssert.HoldsAsync(response, HttpStatusCode.BadRequest, "antiforgery.invalid").ConfigureAwait(true);
        await AssertUnchangedAsync(fixture, target, before, targetIsAdministrator).ConfigureAwait(true);
    }

    public static async Task AssertUnchangedAsync(IntegrationFixture fixture, Guid target, Account before, bool targetIsAdministrator)
    {
        ArgumentNullException.ThrowIfNull(fixture);
        ArgumentNullException.ThrowIfNull(before);

        Account after = await PlatformAccountChangeSupport.ReadAsync(fixture, target).ConfigureAwait(false);

        Assert.Equal(before.Status, after.Status);
        Assert.Equal(before.AdministrationVersion, after.AdministrationVersion);
        Assert.Equal(targetIsAdministrator, await PlatformAccountChangeSupport.IsAdministratorAsync(fixture, target).ConfigureAwait(false));
        Assert.Empty(fixture.Emails.Delivered);
    }
}