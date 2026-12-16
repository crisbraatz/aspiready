using Aspiready.Core.Features.Accounts.Deletion;
using Aspiready.Core.Features.Accounts.Email;
using Aspiready.Core.Features.Accounts.Notifications;
using Aspiready.Core.Features.Accounts.Recovery;
using Aspiready.Core.Features.Accounts.Sessions;
using Aspiready.Core.Features.Invitations.Delivery;
using Aspiready.Core.Features.Notes.Notifications;
using Aspiready.Core.Features.Organizations.Members.Notifications;
using Aspiready.Core.Features.Organizations.People;
using Aspiready.Core.Features.Platform.Accounts.Notifications;
using Aspiready.Core.Features.Platform.Bootstrap;
using Aspiready.Core.Features.Platform.Organizations.Notifications;
using Aspiready.Core.Infrastructure.Hosting;
using Aspiready.Core.Infrastructure.Messaging;
using Aspiready.Core.Infrastructure.Persistence;
using Aspiready.Core.Infrastructure.Storage;
using Aspiready.Worker.Email;
using Aspiready.Worker.Maintenance;

namespace Aspiready.Worker.Hosting;

internal static class WorkerHostingExtensions
{
    public static TBuilder AddWorkerServices<TBuilder>(this TBuilder builder, bool listenForMessages)
        where TBuilder : IHostApplicationBuilder
    {
        ArgumentNullException.ThrowIfNull(builder);

        _ = builder.AddPlatformPersistence();
        _ = builder.AddObjectStorage();
        _ = builder.AddMessaging();
        _ = builder.AddInvitationDelivery();
        _ = builder.AddSessionOptions();
        _ = builder.AddAuthenticationStatePurge();
        _ = builder.AddSecurityNotificationDelivery();
        _ = builder.AddMembershipNotificationDelivery();
        _ = builder.Services.AddSingleton<OrganizationPeople>();
        _ = builder.AddNoteNotificationDelivery();
        _ = builder.AddAccountAdministrationNotificationDelivery();
        _ = builder.AddOrganizationStatusNotificationDelivery();
        _ = builder.AddRecoveryCodeDelivery();
        _ = builder.AddEmailChangeDelivery();
        _ = builder.AddAccountDeletionDelivery();
        _ = builder.AddBootstrap();
        _ = builder.AddSmtpEmail();
        _ = builder.AddPostgresAndRabbitMqReadiness();

        if (listenForMessages)
        {
            _ = builder.AddMessageListeners();
        }

        return builder;
    }
}