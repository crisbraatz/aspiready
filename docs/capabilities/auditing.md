# Auditing

Aspiready separates operator-facing security auditing from member-facing business history across two distinct tables and database boundaries (ADR 0027). Neither store duplicates the other, and organization databases never store personal data such as names, emails, or IP addresses.

## Platform security audit vs organization business activity

| Aspect | Platform security audit (`AuditEntries`) | Organization business activity (`OrganizationActivities`) |
| --- | --- | --- |
| Database | `platform` (`PlatformDbContext`) | Each organization's `org_<32-hex>` (`OrganizationDbContext`, `[OrganizationDatabase]`) |
| Audience | Operators / security investigators (write-only from app code; queried directly in PostgreSQL) | Organization members (returned in organization feature endpoints) |
| Columns | `Id` (UUIDv7), `OccurredAt`, `ActorAccountId?`, `Action` (max 64), `OrganizationId?`, `SubjectId?`, `ClientAddressHash?` | `Id` (UUIDv7), `OccurredAt`, `ActorAccountId`, `Action` (max 64), `SubjectId` |
| Indexes | `IX_AuditEntries_OccurredAt` | `IX_OrganizationActivities_SubjectId_OccurredAt` |
| Privacy design | Keyed HMAC-SHA256 `ClientAddressHash` (never raw IP, email, name, or secrets) | IDs only — zero names, emails, IP addresses, or entity content |

Both tables are appended inside the same EF Core / Wolverine transaction as the state change they describe, so an audit or activity record is never committed without its underlying mutation.

## What events are recorded

- **Platform security audit (`AuditActions`, 47 actions)**:
  - *Bootstrap and provisioning*: `BootstrapCompleted`, `OrganizationDatabaseProvisioned`.
  - *Invitations*: `InvitationPrepared`, `InvitationSent`, `InvitationAccepted`, `InvitationResent`, `InvitationRevoked`, `InvitationRecipientChanged`, `MemberInvited`.
  - *Authentication, sessions, TOTP, and grants*: `SignedIn`, `SignedOut`, `SessionEnded`, `OtherSessionsEnded`, `SensitiveOperationGranted`, `TotpEnabled`, `TotpDisabled`.
  - *Recovery and recovery keys*: `RecoveryKeyAcknowledged`, `RecoveryKeyRegenerated`, `RecoveryCodeSent`, `RecoveryProofAccepted`, `AccountRecovered`.
  - *Account profile, email, and deletion*: `AccountRenamed`, `AccountPhotoChanged`, `AccountPhotoRemoved`, `AccountLanguageChanged`, `AccountAppearanceChanged`, `EmailChangeRequested`, `EmailChangeCodeSent`, `AccountEmailChanged`, `AccountDeleted`.
  - *Organizations and memberships*: `OrganizationCreated`, `OrganizationConfigured`, `OrganizationRenamed`, `OrganizationLogoChanged`, `OrganizationLogoRemoved`, `OrganizationSuspended`, `OrganizationReactivated`, `MembershipGranted`, `MembershipRoleChanged`, `MembershipBlocked`, `MembershipUnblocked`, `MembershipRemoved`, `MembershipRestored`.
  - *Platform administration*: `AccountBlocked`, `AccountUnblocked`, `PlatformAdministratorGranted`, `PlatformAdministratorRevoked`.
- **Organization business activity**: Domain handlers inside `OrganizationWorkspace` append `OrganizationActivity` rows to `OrganizationDbContext` (for example, `NoteCreated`, `NoteEdited`, and `NoteDeleted` in `NoteActivityActions`, skipping no-op edits). Activity rows remain in the organization database even after the subject entity is deleted and travel with that organization's backups.

Handlers write platform entries with `AuditEntries.ByPlatform(...)` (platform/account events) or `AuditEntries.ByAccount(...)` (organization-scoped platform events), or directly for background system events where there is no HTTP client IP.

## Account deletion tombstones and read-time person resolution

Because `OrganizationActivities` stores only `ActorAccountId` GUIDs, deleting an account never needs to touch any organization database:

1. **Anonymized tombstone (`AccountErasure`)**: `DeleteAccountHandler` keeps the `AspNetUsers` (`Account`) row with its original `Id`, sets `Status = AccountStatus.Deleted` and `DeletedAt = now`, clears all personal fields (`Name`, `Email`, `NormalizedEmail`, `UserName`, `PhoneNumber`, `PhotoObjectId`, `PhotoContentType`, `RecoveryKeyHash`, `Language`), rotates security/concurrency stamps, and deletes all passkeys, tokens, sessions, challenges, grants, TOTP code uses, recoveries, email changes, and platform administrator records (and blanks email fields on accepted invitations).
2. **Read-time resolution (`OrganizationPeople.ResolveAsync`)**: When an organization endpoint reads activity history (such as `NoteDetails.LoadAsync`, returning the latest 20 entries plus total count), it resolves distinct actor IDs in one bounded query against `PlatformDbContext` into three states (`OrganizationPersonState`):
   - **`active`**: active account with an active membership in that organization (returns `accountId`, `name`, `photoVersion`).
   - **`deleted`**: account with `AccountStatus.Deleted` (`accountId`, `name`, and `photoVersion` are `null`).
   - **`former`**: removed, blocked, or unknown member (`accountId`, `name`, and `photoVersion` are `null`).
3. **UI rendering**: The shared Angular `OrganizationPerson` component (`app-organization-person`) renders an avatar and name for `active` members, a placeholder icon with localized **"Deleted account"** for `deleted`, and **"Former member"** for `former`.

## Key files

| File | Role |
| --- | --- |
| `src/Aspiready.Core/Features/Audit/AuditEntry.cs` | `AuditEntries` platform security audit entity |
| `src/Aspiready.Core/Features/Audit/AuditActions.cs` | All 47 platform security audit action constants |
| `src/Aspiready.Core/Features/Audit/AuditEntries.cs` | `ByPlatform` and `ByAccount` factory helpers |
| `src/Aspiready.Core/Features/Organizations/Activity/OrganizationActivity.cs` | IDs-only `OrganizationActivities` entity |
| `src/Aspiready.Core/Features/Organizations/Activity/OrganizationActivityConfiguration.cs` | `[OrganizationDatabase]` mapping and `(SubjectId, OccurredAt)` index |
| `src/Aspiready.Core/Features/Organizations/People/OrganizationPeople.cs` | Single bounded platform query resolving `Active` / `Former` / `Deleted` |
| `src/Aspiready.Core/Features/Accounts/Deletion/DeleteAccount/AccountErasure.cs` | Anonymizes `Account` tombstone and purges credentials/sessions |
| `src/Aspiready.Api/Features/Organizations/People/OrganizationPersonResponses.cs` | Maps resolved person state to `"active"`, `"former"`, or `"deleted"` |
| `src/web/src/app/shared/organization-person/organization-person.ts` | Renders member avatar/name or `"Deleted account"` / `"Former member"` |
