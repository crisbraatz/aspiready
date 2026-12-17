using Aspiready.Api.Features.Accounts.Recovery;
using Aspiready.Core.Features.Accounts.Recovery;
using Aspiready.Core.Infrastructure.Hosting;

using Microsoft.Extensions.Options;

using StackExchange.Redis;

namespace Aspiready.Api.Infrastructure.RateLimiting;

internal static class RateLimitingHostingExtensions
{
    public const string ValkeyConnectionName = "valkey";

    private const int ConnectTimeoutMilliseconds = 1000;

    public static WebApplicationBuilder AddValkeyRateLimiting(this WebApplicationBuilder builder)
    {
        ArgumentNullException.ThrowIfNull(builder);

        string connectionString = builder.Configuration.GetConnectionString(ValkeyConnectionName)
            ?? throw new InvalidOperationException($"The connection string '{ValkeyConnectionName}' is not configured.");

        _ = builder.Services.AddOptions<RateLimitingOptions>()
            .Bind(builder.Configuration.GetSection(RateLimitingOptions.SectionName))
            .Validate(options => options.CommandTimeout > TimeSpan.Zero, "RateLimiting__CommandTimeout must be greater than zero.")
            .Validate(IsPolicyValid, "Every RateLimiting policy (TokenExchange, Invitations, SignIn, SignInOptions, TotpVerification, Grants, RecoveryRequests, RecoveryEmail, RecoveryVerification, RecoverySession, OrganizationCreation, OrganizationInvitations, LogoUploads, OrganizationChanges, MembershipChanges, PlatformChanges, OrganizationInvitationSending, ProfileChanges, PhotoUploads, EmailChangeRequests, EmailChangeEmail, EmailChangeVerification, AccountDeletion, NoteChanges) must have a positive PermitLimit and a Window of at least one second.")
            .Validate(options => options.General.IsValid(), "Every RateLimiting:General limit (AnonymousPerClientAddress, ClientAddressCeiling, Account, Organization) must be positive, ClientAddressCeiling must not be below AnonymousPerClientAddress and Window must be at least one second.")
            .ValidateOnStart();

        _ = builder.Services.AddSingleton<IConnectionMultiplexer>(serviceProvider =>
        {
            ConfigurationOptions configuration = ConfigurationOptions.Parse(connectionString);
            configuration.AbortOnConnectFail = false;
            configuration.ConnectTimeout = ConnectTimeoutMilliseconds;
            configuration.AsyncTimeout = (int)serviceProvider.GetRequiredService<IOptions<RateLimitingOptions>>().Value.CommandTimeout.TotalMilliseconds;

            return ConnectionMultiplexer.Connect(configuration);
        });
        _ = builder.Services.AddSingleton<ValkeyRateLimiter>();
        _ = builder.Services.AddSingleton<IRecoveryDeliveryLimiter, RecoveryDeliveryLimit>();
        _ = builder.Services.AddSingleton<LocalGeneralRateLimiter>();
        _ = builder.Services.AddSingleton<SessionRateLimitAccountSource>();
        _ = builder.Services.AddSingleton<IRateLimitAccountSource>(serviceProvider => serviceProvider.GetRequiredService<SessionRateLimitAccountSource>());
        _ = builder.Services.AddSingleton<IRateLimitOrganizationSource, AdministratedOrganizationRateLimitSource>();

        _ = builder.Services.AddHealthChecks()
            .AddCheck<ValkeyReadinessCheck>("valkey", tags: [ReadinessHostingExtensions.ReadyTag]);

        return builder;
    }

    private static bool IsPolicyValid(RateLimitingOptions options)
    {
        return IsValid(options.TokenExchange)
            && IsValid(options.Invitations)
            && IsValid(options.SignIn)
            && IsValid(options.SignInOptions)
            && IsValid(options.TotpVerification)
            && IsValid(options.Grants)
            && IsValid(options.RecoveryRequests)
            && IsValid(options.RecoveryEmail)
            && IsValid(options.RecoveryVerification)
            && IsValid(options.RecoverySession)
            && IsValid(options.OrganizationCreation)
            && IsValid(options.OrganizationInvitations)
            && IsValid(options.LogoUploads)
            && IsValid(options.OrganizationChanges)
            && IsValid(options.MembershipChanges)
            && IsValid(options.PlatformChanges)
            && IsValid(options.OrganizationInvitationSending)
            && IsValid(options.ProfileChanges)
            && IsValid(options.PhotoUploads)
            && IsValid(options.EmailChangeRequests)
            && IsValid(options.EmailChangeEmail)
            && IsValid(options.EmailChangeVerification)
            && IsValid(options.AccountDeletion)
            && IsValid(options.NoteChanges);
    }

    private static bool IsValid(RateLimitPolicyOptions policy)
    {
        return policy.PermitLimit > 0 && policy.Window >= TimeSpan.FromSeconds(1);
    }
}