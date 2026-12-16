using Aspiready.Core.Common.Email;
using Aspiready.Core.Features.Accounts;
using Aspiready.Core.Features.Accounts.Deletion.SendAccountDeletedEmail;
using Aspiready.Core.Features.Accounts.Email.SendEmailChangeCode;
using Aspiready.Core.Features.Accounts.Email.SendEmailChangedNotice;
using Aspiready.Core.Features.Accounts.Notifications.SendSecurityNotificationEmail;
using Aspiready.Core.Features.Accounts.Profile.Photo.DeletePhotoObject;
using Aspiready.Core.Features.Accounts.Recovery.SendRecoveryCodeEmail;
using Aspiready.Core.Features.Invitations.Delivery.SendInvitationEmail;
using Aspiready.Core.Features.Notes.Notifications.SendNoteDeletedEmail;
using Aspiready.Core.Features.Organizations.Logo.DeleteLogoObject;
using Aspiready.Core.Features.Organizations.Members.Notifications.SendMembershipNotificationEmail;
using Aspiready.Core.Features.Platform.Accounts.Notifications.SendAccountAdministrationNotificationEmail;
using Aspiready.Core.Features.Platform.Organizations.Notifications.SendOrganizationStatusNotificationEmail;
using Aspiready.Core.Features.Platform.Organizations.ProvisionOrganizationDatabase;
using Aspiready.Core.Infrastructure.Persistence;
using Aspiready.Core.Infrastructure.Tenancy;

using JasperFx;
using JasperFx.CodeGeneration;
using JasperFx.Core;

using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Hosting;

using Npgsql;

using Wolverine;
using Wolverine.EntityFrameworkCore;
using Wolverine.ErrorHandling;
using Wolverine.FluentValidation;
using Wolverine.Persistence;
using Wolverine.Postgresql;
using Wolverine.RabbitMQ;

namespace Aspiready.Core.Infrastructure.Messaging;

public static class MessagingHostingExtensions
{
    public const string RabbitMqConnectionName = "rabbitmq";

    public const string PostgresServerConnectionName = "postgres";

    public const string MessageStoreSchema = "wolverine";

    public const string InvitationEmailQueue = "invitation-email";

    public const string SecurityNotificationEmailQueue = "security-notification-email";

    public const string MembershipNotificationEmailQueue = "membership-notification-email";

    public const string NoteNotificationEmailQueue = "note-notification-email";

    public const string AccountAdministrationNotificationEmailQueue = "account-administration-notification-email";

    public const string OrganizationStatusNotificationEmailQueue = "organization-status-notification-email";

    public const string RecoveryCodeEmailQueue = "recovery-code-email";

    public const string EmailChangeEmailQueue = "email-change-email";

    public const string AccountDeletionEmailQueue = "account-deletion-email";

    public const string OrganizationProvisioningQueue = "organization-provisioning";

    public const string ObjectStorageCleanupQueue = "object-storage-cleanup";

    private const int RegistryMaxPoolSize = 2;

    public static TBuilder AddMessaging<TBuilder>(this TBuilder builder)
        where TBuilder : IHostApplicationBuilder
    {
        ArgumentNullException.ThrowIfNull(builder);

        string rabbitMqConnectionString = RequireConnectionString(builder, RabbitMqConnectionName);

        builder.Services.TryAddSingleton(TimeProvider.System);

        _ = builder.AddOrganizationTenancy();

        _ = builder.Services.AddDbContextWithWolverineIntegration<PlatformDbContext>(
            (serviceProvider, options) => options.UseNpgsql(
                serviceProvider.GetRequiredService<NpgsqlDataSource>(),
                npgsql => npgsql.UsePostgresDefaults()),
            MessageStoreSchema);

        _ = builder.Services.AddDbContextWithWolverineManagedMultiTenancyByDbDataSource<OrganizationDbContext>(
            (options, dataSource, _) => options.UseNpgsql(dataSource, npgsql => npgsql.UsePostgresDefaults()),
            AutoCreate.None);

        _ = builder.Services.AddWolverineExtension<MessageStoreExtension>();

        _ = builder.UseWolverine(options =>
        {
            options.CodeGeneration.TypeLoadMode = TypeLoadMode.Dynamic;
            _ = options.CodeGeneration.AlwaysUseServiceLocationFor<UserManager<Account>>();
            _ = options.CodeGeneration.AlwaysUseServiceLocationFor<IUserEmailStore<Account>>();
            _ = options.CodeGeneration.AlwaysUseServiceLocationFor<IUserPasskeyStore<Account>>();
            _ = options.CodeGeneration.AlwaysUseServiceLocationFor<IUserAuthenticationTokenStore<Account>>();
            _ = options.CodeGeneration.AlwaysUseServiceLocationFor<IUserAuthenticatorKeyStore<Account>>();
            _ = options.Discovery.IncludeAssembly(typeof(MessagingHostingExtensions).Assembly);

            IPostgresqlBackedPersistence persistence = options.PersistMessagesWithPostgresqlUsingDataSourceFromContainer(
                serviceProvider => serviceProvider.GetRequiredService<NpgsqlDataSource>(),
                MessageStoreSchema);

            _ = options.Services.AddSingleton(new MessageStoreHandle(persistence));

            _ = options.UseEntityFrameworkCoreTransactions(TransactionMiddlewareMode.Eager);

            options.Policies.AutoApplyTransactions();
            options.Policies.UseDurableLocalQueues();
            options.Policies.UseDurableOutboxOnAllSendingEndpoints();
            options.Policies.UseDurableInboxOnAllListeners();

            _ = options.UseFluentValidation();

            _ = options.UseRabbitMq(new Uri(rabbitMqConnectionString))
                .UseQuorumQueues()
                .AutoProvision();

            ConfigureRouting(options);
        });

        return builder;
    }

    public static TBuilder AddMessageListeners<TBuilder>(this TBuilder builder)
        where TBuilder : IHostApplicationBuilder
    {
        ArgumentNullException.ThrowIfNull(builder);

        _ = builder.Services.ConfigureWolverine(options =>
        {
            _ = options.ListenToRabbitQueue(InvitationEmailQueue).UseDurableInbox();
            _ = options.ListenToRabbitQueue(SecurityNotificationEmailQueue).UseDurableInbox();
            _ = options.ListenToRabbitQueue(MembershipNotificationEmailQueue).UseDurableInbox();
            _ = options.ListenToRabbitQueue(NoteNotificationEmailQueue).UseDurableInbox();
            _ = options.ListenToRabbitQueue(AccountAdministrationNotificationEmailQueue).UseDurableInbox();
            _ = options.ListenToRabbitQueue(OrganizationStatusNotificationEmailQueue).UseDurableInbox();
            _ = options.ListenToRabbitQueue(RecoveryCodeEmailQueue).UseDurableInbox();
            _ = options.ListenToRabbitQueue(EmailChangeEmailQueue).UseDurableInbox();
            _ = options.ListenToRabbitQueue(AccountDeletionEmailQueue).UseDurableInbox();
            _ = options.ListenToRabbitQueue(OrganizationProvisioningQueue).UseDurableInbox();
            _ = options.ListenToRabbitQueue(ObjectStorageCleanupQueue).UseDurableInbox();
        });

        return builder;
    }

    private static void ConfigureRouting(WolverineOptions options)
    {
        _ = options.PublishMessage<SendInvitationEmailCommand>().ToRabbitQueue(InvitationEmailQueue).UseDurableOutbox();
        _ = options.PublishMessage<SendSecurityNotificationEmailCommand>().ToRabbitQueue(SecurityNotificationEmailQueue).UseDurableOutbox();
        _ = options.PublishMessage<SendMembershipNotificationEmailCommand>().ToRabbitQueue(MembershipNotificationEmailQueue).UseDurableOutbox();
        _ = options.PublishMessage<SendNoteDeletedEmailCommand>().ToRabbitQueue(NoteNotificationEmailQueue).UseDurableOutbox();
        _ = options.PublishMessage<SendAccountAdministrationNotificationEmailCommand>().ToRabbitQueue(AccountAdministrationNotificationEmailQueue).UseDurableOutbox();
        _ = options.PublishMessage<SendOrganizationStatusNotificationEmailCommand>().ToRabbitQueue(OrganizationStatusNotificationEmailQueue).UseDurableOutbox();
        _ = options.PublishMessage<SendRecoveryCodeEmailCommand>().ToRabbitQueue(RecoveryCodeEmailQueue).UseDurableOutbox();
        _ = options.PublishMessage<SendEmailChangeCodeCommand>().ToRabbitQueue(EmailChangeEmailQueue).UseDurableOutbox();
        _ = options.PublishMessage<SendEmailChangedNoticeCommand>().ToRabbitQueue(EmailChangeEmailQueue).UseDurableOutbox();
        _ = options.PublishMessage<SendAccountDeletedEmailCommand>().ToRabbitQueue(AccountDeletionEmailQueue).UseDurableOutbox();
        _ = options.PublishMessage<ProvisionOrganizationDatabaseCommand>().ToRabbitQueue(OrganizationProvisioningQueue).UseDurableOutbox();
        _ = options.PublishMessage<DeletePhotoObjectCommand>().ToRabbitQueue(ObjectStorageCleanupQueue).UseDurableOutbox();
        _ = options.PublishMessage<DeleteLogoObjectCommand>().ToRabbitQueue(ObjectStorageCleanupQueue).UseDurableOutbox();

        _ = options.OnException<PermanentEmailDeliveryException>().MoveToErrorQueue();
        _ = options.OnException<TransientEmailDeliveryException>()
            .RetryWithCooldown(50.Milliseconds(), 100.Milliseconds(), 250.Milliseconds())
            .Then.ScheduleRetry(1.Minutes(), 5.Minutes(), 15.Minutes(), 1.Hours());
    }

    private static TBuilder AddOrganizationTenancy<TBuilder>(this TBuilder builder)
        where TBuilder : IHostApplicationBuilder
    {
        string serverConnectionString = RequireConnectionString(builder, PostgresServerConnectionName);
        string platformConnectionString = RequireConnectionString(builder, PersistenceHostingExtensions.PlatformConnectionName);

        NpgsqlConnectionStringBuilder registryConnection = new(platformConnectionString)
        {
            ApplicationName = builder.Environment.ApplicationName,
            MaxPoolSize = RegistryMaxPoolSize,
            MinPoolSize = 0,
            ConnectionIdleLifetime = 60,
        };

        _ = builder.Services.AddSingleton(_ => new OrganizationConnectionFactory(serverConnectionString, builder.Environment.ApplicationName));
        _ = builder.Services.AddSingleton(serviceProvider => new OrganizationTenantSource(
            serviceProvider.GetRequiredService<OrganizationConnectionFactory>(),
            NpgsqlDataSource.Create(registryConnection.ConnectionString)));
        _ = builder.Services.AddSingleton<OrganizationDatabaseProvisioner>();

        return builder;
    }

    private static string RequireConnectionString(IHostApplicationBuilder builder, string name)
    {
        return builder.Configuration.GetConnectionString(name)
            ?? throw new InvalidOperationException($"The connection string '{name}' is not configured.");
    }
}