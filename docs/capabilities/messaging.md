# Messaging

Aspiready uses Wolverine `7.2.0` over RabbitMQ `4.4.2` quorum queues with PostgreSQL-backed durable inbox and outbox persistence in both the platform database and every organization database (ADR 0007). Domain state changes and outgoing commands commit atomically so messages are neither lost on crashes nor published for rolled-back transactions.

## Wolverine, RabbitMQ quorum queues, and dynamic codegen

`MessagingHostingExtensions.AddMessaging` configures Wolverine for both `Aspiready.Api` and `Aspiready.Worker`. Only the long-running worker calls `AddMessageListeners` (`listenForMessages: true`); the API and `bootstrap` command only publish.

- **Dynamic runtime compilation (ADR 0023)**: `options.CodeGeneration.TypeLoadMode = TypeLoadMode.Dynamic` compiles handler pipelines at startup via Roslyn (`WolverineFx.RuntimeCompilation`), avoiding committed generated files. ASP.NET Core Identity stores use `AlwaysUseServiceLocationFor<T>()`.
- **Quorum queues and durability**: `UseRabbitMq(...).UseQuorumQueues().AutoProvision()` creates 11 durable RabbitMQ quorum queues, with `UseEntityFrameworkCoreTransactions(TransactionMiddlewareMode.Eager)`, `AutoApplyTransactions()`, `UseDurableLocalQueues()`, `UseDurableOutboxOnAllSendingEndpoints()`, `UseDurableInboxOnAllListeners()`, and `UseFluentValidation()`.

| Queue | Command(s) |
| --- | --- |
| `invitation-email` | `SendInvitationEmailCommand` |
| `security-notification-email` | `SendSecurityNotificationEmailCommand` |
| `membership-notification-email` | `SendMembershipNotificationEmailCommand` |
| `note-notification-email` | `SendNoteDeletedEmailCommand` |
| `account-administration-notification-email` | `SendAccountAdministrationNotificationEmailCommand` |
| `organization-status-notification-email` | `SendOrganizationStatusNotificationEmailCommand` |
| `recovery-code-email` | `SendRecoveryCodeEmailCommand` |
| `email-change-email` | `SendEmailChangeCodeCommand`, `SendEmailChangedNoticeCommand` |
| `account-deletion-email` | `SendAccountDeletedEmailCommand` |
| `organization-provisioning` | `ProvisionOrganizationDatabaseCommand` |
| `object-storage-cleanup` | `DeletePhotoObjectCommand`, `DeleteLogoObjectCommand` |

## Durable inbox and outbox across Platform and Organization databases

Both the `platform` database and every `org_<32-hex>` database store Wolverine envelopes in the `wolverine` schema (`wolverine_outgoing_envelopes` and `wolverine_incoming_envelopes`).

- **Platform database**: Registered via `AddDbContextWithWolverineIntegration<PlatformDbContext>(..., "wolverine")` and `PersistMessagesWithPostgresqlUsingDataSourceFromContainer(..., "wolverine")`, sharing the platform `NpgsqlDataSource` pool (`PlatformMaxPoolSize = 20`).
- **Organization databases**: Registered via `AddDbContextWithWolverineManagedMultiTenancyByDbDataSource<OrganizationDbContext>(..., AutoCreate.None)`. `MessageStoreExtension` connects Wolverine's message store to `OrganizationTenantSource` (`ITenantedSource<NpgsqlDataSource>`, `DatabaseCardinality.DynamicMultiple`), which reads active migrated `DatabaseLocations` over a dedicated registry pool (`RegistryMaxPoolSize = 2`), refreshes on tenant cache misses, and routes tenant ID `organizationId.ToString("N")` to `OrganizationConnectionFactory`.
- When `OrganizationWorkspace.InvokeAsync` invokes a handler via `IMessageBus.InvokeForTenantAsync`, Wolverine commits organization entity updates, `OrganizationActivities`, and organization outbox rows in one transaction.

## `[NonTransactional]` handlers

Handlers that run inside the worker for an organization-cascaded message but only need `PlatformDbContext` (for example, `SendNoteDeletedEmailHandler`) are annotated with `[NonTransactional]` (ADR 0027). Because the incoming envelope carries the organization tenant ID, its inbox record lives in that organization database; without `[NonTransactional]`, eager EF transaction middleware would expect an organization `DbContext` transaction and leave the inbox row unsettled.

## Retries, `TimeProvider`, and dead-letter queue

`AddMessaging` registers `TimeProvider.System` (`TryAddSingleton`), which Wolverine uses for durable scheduled retries (enabling deterministic `FakeTimeProvider` tests against `status = 'Scheduled'` rows in `wolverine_incoming_envelopes`).

- **Permanent email failures** (`PermanentEmailDeliveryException` — SMTP `>= 500`, auth or TLS handshake errors): `.MoveToErrorQueue()` moves the envelope straight to `wolverine-dead-letter-queue` with zero retries.
- **Transient email failures** (`TransientEmailDeliveryException` — SMTP `< 500`, protocol/IO/socket/timeout errors): `.RetryWithCooldown(50ms, 100ms, 250ms).Then.ScheduleRetry(1m, 5m, 15m, 1h)` (8 total attempts before dead-lettering).
- **Organization provisioning** (`ProvisionOrganizationDatabaseHandler`): applies the same cooldown + scheduled retry ladder to `NpgsqlException` and `TimeoutException`.
- **Invitation concurrency** (`SendInvitationEmailHandler`): retries `DbUpdateConcurrencyException` via `.ScheduleRetry(1s)`.

## Per-invitation PostgreSQL advisory locking

`AdvisoryLock` provides transaction-scoped (`pg_advisory_xact_lock`) and session-scoped (`pg_advisory_lock`) PostgreSQL locks keyed from scoped 64-bit hashes of entity GUIDs:

- `SendInvitationEmailHandler.LoadAsync` calls `AdvisoryLock.AcquireForTransactionAsync` with `AdvisoryLock.KeyFor(DeliveryLockScope, command.InvitationId)` inside its eager transaction. Duplicate or overlapping delivery commands for the **same** invitation serialize cleanly so the second execution sees `SentAt != null` and stops (preventing duplicate emails or token-hash overwrites), while deliveries for different invitations run concurrently.
- Session-scoped locks serialize platform database initialization (`PlatformDatabaseInitializer`), `BootstrapRunner`, and per-organization provisioning (`OrganizationDatabaseProvisioner`).

## Key files

| File | Role |
| --- | --- |
| `src/Aspiready.Core/Infrastructure/Messaging/MessagingHostingExtensions.cs` | Wolverine 7.2.0 setup, 11 quorum queues, routing, retry and DLQ policies |
| `src/Aspiready.Core/Infrastructure/Messaging/MessageStoreExtension.cs` | Registers `OrganizationTenantSource` with Wolverine's PostgreSQL store |
| `src/Aspiready.Core/Infrastructure/Tenancy/OrganizationTenantSource.cs` | Dynamic multi-tenant `NpgsqlDataSource` lookup from `DatabaseLocations` |
| `src/Aspiready.Core/Infrastructure/Tenancy/AdvisoryLock.cs` | `pg_advisory_xact_lock` and `pg_advisory_lock` helpers |
| `src/Aspiready.Core/Features/Organizations/Workspace/OrganizationWorkspace.cs` | Invokes tenant-scoped handlers via `IMessageBus.InvokeForTenantAsync` |
| `src/Aspiready.Core/Features/Notes/Notifications/SendNoteDeletedEmail/SendNoteDeletedEmailHandler.cs` | `[NonTransactional]` handler for organization-cascaded email |
| `src/Aspiready.Core/Features/Invitations/Delivery/SendInvitationEmail/SendInvitationEmailHandler.cs` | Per-invitation `pg_advisory_xact_lock` and concurrency retry policy |
| `src/Aspiready.Core/Features/Platform/Organizations/ProvisionOrganizationDatabase/ProvisionOrganizationDatabaseHandler.cs` | Cooldown + scheduled retry policy for transient DB provisioning failures |
| `src/Aspiready.Worker/Hosting/WorkerHostingExtensions.cs` | Enables `AddMessageListeners()` for Worker (disabled during `bootstrap`) |
