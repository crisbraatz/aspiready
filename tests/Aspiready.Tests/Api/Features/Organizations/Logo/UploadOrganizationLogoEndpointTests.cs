extern alias ApiAssembly;

using ApiAssembly::Aspiready.Api.Features.Organizations.Logo.UploadOrganizationLogo;
using ApiAssembly::Aspiready.Api.Infrastructure;
using ApiAssembly::Aspiready.Api.Infrastructure.Sessions;

using Aspiready.Core.Common.Images;
using Aspiready.Core.Features.Accounts.Sessions;
using Aspiready.Core.Features.Organizations.Logo.UploadOrganizationLogo;

using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Http.HttpResults;

using Wolverine;

namespace Aspiready.Tests.Api.Features.Organizations.Logo;

[Trait("Category", "Unit")]
public sealed class UploadOrganizationLogoEndpointTests
{
    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("not-a-number")]
    public async Task MissingOrMalformedIfMatchAnswers412WithoutReadingBodyOrInvokingBus(string? ifMatch)
    {
        byte[] payload = [0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A];
        using MemoryStream body = new(payload);
        DefaultHttpContext httpContext = CreateSignedInContext(body);
        bool busInvoked = false;
        RecordingMessageBus bus = new(_ =>
        {
            busInvoked = true;

            return Task.FromResult(UploadOrganizationLogoResult.Of(UploadOrganizationLogoOutcome.NotFound));
        });

        Results<Ok<UploadOrganizationLogoResponse>, ProblemHttpResult> result = await UploadOrganizationLogoEndpoint.Handle(
            Guid.CreateVersion7(),
            ifMatch,
            bus,
            httpContext,
            TestContext.Current.CancellationToken).ConfigureAwait(true);

        ProblemHttpResult problem = Assert.IsType<ProblemHttpResult>(result.Result);
        Assert.Equal(StatusCodes.Status412PreconditionFailed, problem.StatusCode);
        Assert.Equal(ProblemCodes.OrganizationVersionMismatch, problem.ProblemDetails.Extensions["code"]);
        Assert.Equal(0, body.Position);
        Assert.False(busInvoked);
    }

    [Fact]
    public async Task ValidIfMatchBuffersBoundedBodyBeforeInvokingBus()
    {
        byte[] payload = [0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A];
        using MemoryStream body = new(payload);
        DefaultHttpContext httpContext = CreateSignedInContext(body);
        Guid organizationId = Guid.CreateVersion7();
        Guid logoVersion = Guid.CreateVersion7();
        long bodyPositionWhenBusInvoked = -1;
        UploadOrganizationLogoCommand? capturedCommand = null;

        RecordingMessageBus bus = new(message =>
        {
            bodyPositionWhenBusInvoked = body.Position;
            capturedCommand = Assert.IsType<UploadOrganizationLogoCommand>(message);

            return Task.FromResult(new UploadOrganizationLogoResult(UploadOrganizationLogoOutcome.Uploaded, logoVersion));
        });

        Results<Ok<UploadOrganizationLogoResponse>, ProblemHttpResult> result = await UploadOrganizationLogoEndpoint.Handle(
            organizationId,
            "\"7\"",
            bus,
            httpContext,
            TestContext.Current.CancellationToken).ConfigureAwait(true);

        Ok<UploadOrganizationLogoResponse> ok = Assert.IsType<Ok<UploadOrganizationLogoResponse>>(result.Result);
        Assert.Equal(logoVersion, ok.Value!.LogoVersion);
        Assert.Equal(payload.Length, bodyPositionWhenBusInvoked);
        Assert.NotNull(capturedCommand);
        Assert.Equal(organizationId, capturedCommand.OrganizationId);
        Assert.Equal(7u, capturedCommand.ExpectedVersion);
        Assert.Equal(payload, capturedCommand.Content.ToArray());
    }

    [Fact]
    public async Task OversizedBodyStopsReadingJustPastTheLimitBeforeInvokingBus()
    {
        using MemoryStream body = new(new byte[ImageFormat.MaxBytes * 3]);
        DefaultHttpContext httpContext = CreateSignedInContext(body);
        long bodyPositionWhenBusInvoked = -1;
        int bufferedLength = 0;

        RecordingMessageBus bus = new(message =>
        {
            bodyPositionWhenBusInvoked = body.Position;
            UploadOrganizationLogoCommand command = Assert.IsType<UploadOrganizationLogoCommand>(message);
            bufferedLength = command.Content.Length;

            return Task.FromResult(UploadOrganizationLogoResult.Of(UploadOrganizationLogoOutcome.TooLarge));
        });

        Results<Ok<UploadOrganizationLogoResponse>, ProblemHttpResult> result = await UploadOrganizationLogoEndpoint.Handle(
            Guid.CreateVersion7(),
            "1",
            bus,
            httpContext,
            TestContext.Current.CancellationToken).ConfigureAwait(true);

        ProblemHttpResult problem = Assert.IsType<ProblemHttpResult>(result.Result);
        Assert.Equal(StatusCodes.Status400BadRequest, problem.StatusCode);
        Assert.Equal(ProblemCodes.OrganizationLogoTooLarge, problem.ProblemDetails.Extensions["code"]);
        Assert.True(bufferedLength > ImageFormat.MaxBytes);
        Assert.True(bodyPositionWhenBusInvoked < body.Length);
    }

    private static DefaultHttpContext CreateSignedInContext(Stream body)
    {
        return new DefaultHttpContext
        {
            User = SessionClaims.CreatePrincipal(new AuthenticatedSession(Guid.CreateVersion7(), Guid.CreateVersion7())),
            Request = { Body = body },
        };
    }

    private sealed class RecordingMessageBus(Func<object, Task<UploadOrganizationLogoResult>> onInvoke) : IMessageBus
    {
        public string? TenantId { get; set; }

        public Task<T> InvokeAsync<T>(object message, CancellationToken cancellation = default, TimeSpan? timeout = null)
        {
            return typeof(T) == typeof(UploadOrganizationLogoResult)
                ? (Task<T>)(object)onInvoke(message)
                : throw new NotSupportedException();
        }

        public Task<T> InvokeAsync<T>(object message, DeliveryOptions options, CancellationToken cancellation = default, TimeSpan? timeout = null)
        {
            throw new NotSupportedException();
        }

        public Task InvokeAsync(object message, CancellationToken cancellation = default, TimeSpan? timeout = null)
        {
            throw new NotSupportedException();
        }

        public Task InvokeAsync(object message, DeliveryOptions options, CancellationToken cancellation = default, TimeSpan? timeout = null)
        {
            throw new NotSupportedException();
        }

        public IAsyncEnumerable<T> StreamAsync<T>(object message, CancellationToken cancellation = default)
        {
            throw new NotSupportedException();
        }

        public IAsyncEnumerable<T> StreamAsync<T>(object message, DeliveryOptions options, CancellationToken cancellation = default)
        {
            throw new NotSupportedException();
        }

        public Task<TResponse> StreamAsync<TItem, TResponse>(IAsyncEnumerable<TItem> stream, CancellationToken cancellation = default, TimeSpan? timeout = null)
        {
            throw new NotSupportedException();
        }

        public Task<TResponse> StreamAsync<TItem, TResponse>(IAsyncEnumerable<TItem> stream, DeliveryOptions options, CancellationToken cancellation = default, TimeSpan? timeout = null)
        {
            throw new NotSupportedException();
        }

        public Task InvokeForTenantAsync(string tenantId, object message, CancellationToken cancellation = default, TimeSpan? timeout = null)
        {
            throw new NotSupportedException();
        }

        public Task<T> InvokeForTenantAsync<T>(string tenantId, object message, CancellationToken cancellation = default, TimeSpan? timeout = null)
        {
            throw new NotSupportedException();
        }

        public IDestinationEndpoint EndpointFor(string endpointName)
        {
            throw new NotSupportedException();
        }

        public IDestinationEndpoint EndpointFor(Uri uri)
        {
            throw new NotSupportedException();
        }

        public IReadOnlyList<Envelope> PreviewSubscriptions(object message)
        {
            throw new NotSupportedException();
        }

        public IReadOnlyList<Envelope> PreviewSubscriptions(object message, DeliveryOptions options)
        {
            throw new NotSupportedException();
        }

        public ValueTask SendAsync<T>(T message, DeliveryOptions? options = null)
        {
            throw new NotSupportedException();
        }

        public ValueTask PublishAsync<T>(T message, DeliveryOptions? options = null)
        {
            throw new NotSupportedException();
        }

        public ValueTask BroadcastToTopicAsync(string topicName, object message, DeliveryOptions? options = null)
        {
            throw new NotSupportedException();
        }
    }
}