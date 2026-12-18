# Members and roles

Aspiready uses an invitation-only corporate onboarding model with no public self-signup. Every account joins through an invitation and holds an explicit per-organization membership with a built-in role.

## Invitation-only model and built-in roles

Accounts enter the system through one of three `InvitationKind` values stored in `Invitations`:

1. **`Installer`**: Prepared automatically by `BootstrapRunner` (`PrepareInstallerInvitationHandler`) when no platform administrator exists; grants both `PlatformAdministrator` and `Administrator` on the initial organization.
2. **`Organization`**: Created by a platform administrator alongside a new organization; grants `Administrator` on that organization once its database is provisioned.
3. **`Member`**: Created by an active administrator of an active organization; grants either `Administrator` or `Member`.

Memberships live in `Memberships` (`Membership`, composite primary key `(AccountId, OrganizationId)`, optimistic concurrency row `Version`):

- **Roles (`MembershipRole`)**: `Administrator` (`"administrator"`) and `Member` (`"member"`).
- **Statuses (`MembershipStatus`)**: `Active` (`"active"`), `Blocked` (`"blocked"`), and `Removed` (`"removed"`). Removed rows stay in the table so former members can be re-invited cleanly.

## Member invitations

Active administrators of an active organization manage invitations under `/api/organizations/{organizationId}/invitations`:

- **List pending** (`GET .../invitations?page=`): 20 per page, newest first. Expired unused invitations stay listed (`expired: true`) until resent, changed, or cancelled.
- **Create** (`POST .../invitations`, returns `201 Created`): checks recipient eligibility (`MemberInvitationRules.CheckRecipientAsync`), rejecting active or blocked members (`409 membership.alreadyMember`) and unexpired pending invitations (`409 invitation.alreadyPending`) without disclosing whether the address has an account elsewhere. Expired pending invitations for the same address are marked `Expired` before creating the replacement; `Removed` members can be re-invited.
- **Resend** (`POST .../invitations/{invitationId}/resend`) and **Change recipient** (`PUT .../invitations/{invitationId}`): revoke the previous invitation (`InvitationState.Revoked`) and insert a replacement with the same role and language (returning `204 No Content`). Resending works even after expiry.
- **Cancel** (`DELETE .../invitations/{invitationId}`): marks the pending invitation `Revoked` (`204 No Content`).

Defaults and safeguards:

- **Validity**: `Invitations:InstallerValidity`, `Invitations:OrganizationValidity`, and `Invitations:MemberValidity` (`InvitationOptions`) all default to 24 hours.
- **Concurrency and locking**: Filtered unique indexes (`IX_Invitations_PendingInstaller`, `IX_Invitations_PendingOrganization`, `IX_Invitations_PendingMember`) enforce one pending invitation per scope/email. Mutations lock organization memberships (`MembershipLock`, `FOR UPDATE`) and invitation rows (`InvitationRowLock`). Email delivery (`SendInvitationEmailHandler` on `invitation-email`) acquires a per-invitation PostgreSQL transaction advisory lock (`AdvisoryLock.AcquireForTransactionAsync`) and mints the plaintext token right before SMTP send, storing only `TokenHash` and `SentAt`.
- **Rate limits**: Invite, resend, and change-recipient stack two policies — `organization-invitations` (10 / 15 min per account) and `organization-invitation-sending` (50 / 1 hour per organization).

## Accepting an invitation

1. **Token exchange** (`POST /api/invitations/exchange`, rate limit `token-exchange` 10 / 15 min): the web client extracts the token from the URL fragment, posts it once, and clears the URL bar. Valid tokens set the Data-Protected `__Host-aspiready-invitation` cookie (`HttpOnly`, `Secure`, `SameSite=Strict`, 30-minute TTL) and return `InvitationSummaryResponse` (including `accountExists` and `organizationRole`). Expired tokens return `410 invitation.expired`; invalid, revoked, accepted, or suspended-organization invitations return `400 invitation.invalid`. `GET /api/invitations/current` re-reads state across page reloads or locale switches.
2. **New account (`accountExists == false`)**:
   - `POST /api/invitations/current/passkey-creation-options` validates the display name and returns WebAuthn creation options requiring user verification and a discoverable credential.
   - `POST /api/invitations/current/acceptance` verifies passkey attestation, creates the `Account` (`EmailConfirmed = true`, `Status = Active`, email and role sourced strictly from the invitation), generates the initial 160-bit recovery key, stores the passkey, grants `PlatformAdministrator` if applicable, inserts the `Active` `Membership`, marks the invitation `Accepted`, starts a `DeviceSession`, clears `__Host-aspiready-invitation`, reissues antiforgery, and returns `201 Created` with the one-time `recoveryKey`.
3. **Existing account (`accountExists == true`)**:
   - The invited user signs in with their existing account and calls `POST /api/invitations/current/membership`.
   - Requires an authenticated session matching the invited email (`403 invitation.wrongAccount` on mismatch without disclosing the invited address), rejects `Installer` invitations and existing `Active`/`Blocked` memberships, inserts an `Active` membership (or restores a `Removed` one), never modifies `PlatformAdministrators`, marks the invitation `Accepted`, clears the invitation cookie, and returns `200 OK`.

## Managing members and last-administrator protection

- **Read access**: Any active member can list active members (`GET .../members?page=`) and inspect active peers (`GET .../members/{accountId}`). Active administrators also list blocked members (`GET .../blocked-members?page=`) and inspect blocked member details. Removed members are never returned (`404 membership.notFound`).
- **Mutations** (active org admins only, rate limit `membership-changes` 30 / 15 min per account, `If-Match` carrying `Version` -> `412 membership.versionMismatch`, serialized under `MembershipLock`):
  - `PUT .../members/{accountId}/role` changes `Administrator` <-> `Member` (unchanged role is a no-op).
  - `POST` / `DELETE .../members/{accountId}/block` blocks or unblocks a member; blocked members lose organization access on their next request.
  - `DELETE .../members/{accountId}` marks an active or blocked member `Removed` (`204 No Content`).
- **Self and last-administrator rules**: Administrators cannot change, block, unblock, or remove themselves (`409 membership.self`). Demoting, blocking, or removing an active `Administrator` is rejected with `409 membership.lastAdministrator` unless another active `Administrator` in the same organization also has `Account.Status == Active` (platform-blocked accounts do not count). Self-service account deletion (`AccountDeletionBlockers`) enforces the same last-administrator check across every organization the account administers (`409 account.deletion.blocked`).
- **Audit and notifications**: Each mutation writes a platform `AuditEntry` (`MembershipRoleChanged`, `MembershipBlocked`, `MembershipUnblocked`, `MembershipRemoved`) and queues a localized `SendMembershipNotificationEmailCommand` on `membership-notification-email`. Deleting an account notifies remaining active administrators (`MemberAccountDeleted`).

## Key files

| File | Role |
| --- | --- |
| `src/Aspiready.Core/Features/Organizations/Membership.cs` | `Memberships` entity (`MembershipRole`, `MembershipStatus`, row `Version`) |
| `src/Aspiready.Core/Features/Organizations/MembershipLock.cs` | Per-organization `FOR UPDATE` membership lock |
| `src/Aspiready.Core/Features/Invitations/Invitation.cs` | `Invitations` entity (`Installer`, `Organization`, `Member`) |
| `src/Aspiready.Core/Features/Invitations/InvitationOptions.cs` | 24-hour validity defaults for all invitation kinds |
| `src/Aspiready.Core/Features/Invitations/MemberInvitations/MemberInvitationRules.cs` | Recipient eligibility and expired-invitation replacement rules |
| `src/Aspiready.Core/Features/Invitations/Delivery/SendInvitationEmail/SendInvitationEmailHandler.cs` | Advisory-locked token generation and invitation email dispatch |
| `src/Aspiready.Api/Features/Invitations/Acceptance/InvitationAcceptanceCookie.cs` | `__Host-aspiready-invitation` Data-Protected acceptance cookie |
| `src/Aspiready.Core/Features/Invitations/Acceptance/AcceptInvitation/AcceptInvitationHandler.cs` | New-account creation, recovery key generation, and session start |
| `src/Aspiready.Core/Features/Invitations/Acceptance/JoinOrganization/JoinOrganizationHandler.cs` | Existing-account organization join and removed-membership restoration |
| `src/Aspiready.Core/Features/Organizations/Members/MembershipChangeRules.cs` | Self-change refusal and last-administrator protection |
| `src/Aspiready.Core/Features/Accounts/Deletion/AccountDeletionBlockers.cs` | Last-administrator checks preventing unsafe account deletion |
