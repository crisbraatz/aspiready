# Members and roles: member invitations, roles, block and remove

Delivered 2026-12-09 · `tailor-add-feature`

## Problem

An organization could only ever hold its responsible person. Nobody could invite colleagues, see who belongs to
the organization, give someone the Administrator or Member role, cut off someone's access or let go of a person who
left, and the people affected were never told when their access changed.

## Solution

Every active member opens Members and sees the other active members (avatar, name, e-mail) and each person's
detail (role, status, joined date). Organization administrators also invite people by e-mail with the role
Administrator or Member, manage pending invitations (resend, change e-mail, cancel), change roles, block and
unblock, and remove members. Blocked members live in an administrator-only "Blocked" section. Changes take effect
on the affected person's next request, every change is audited, and the affected person receives a localized
notification e-mail through the outbox. The last active administrator is protected, and nobody can act on their own
membership. The roles are the two built-in ones; the avatar already accepts a photo for when profiles exist.

## Flow

1. Members (`/organizations/{organizationId}/members`): a paged list of active members, 20 per page ordered by name,
   each row with avatar (initials today), name and e-mail. A pager ("Page x of y") appears only when there is more
   than one page. Administrators also see Invite, a Pending invitations section and a Blocked section; a Member
   sees none of them.
2. A row opens the member detail: avatar, name, e-mail, role, status and joined date. Administrators see Change
   role, Block or Unblock and Remove; on their own row the actions are disabled with a visible reason. Members see
   no actions.
3. Invite asks for an e-mail and a role. It creates a member invitation (its own kind) valid 24 hours, single use,
   e-mailed in the inviter's language. An e-mail that already has a pending member invitation answers `409`
   `invitation.alreadyPending`; the e-mail of an active or blocked member answers `409` `membership.alreadyMember`;
   an invitation that expired unused is replaced.
4. Pending invitations (administrators): e-mail, role, sent at and expires at, newest first, 20 per page. An
   unused expired invitation stays with an "Expired" chip. Resend, change e-mail and cancel kill the previous link
   at once; resend and change produce a new 24-hour link.
5. Acceptance reuses the invitation screens. A new person creates the account (name, passkey, recovery key); an
   existing account signs in as the invited e-mail and joins; another account gets the refusal that does not
   reveal the target e-mail. Either way the person lands on the organization's Members page, with no configuration
   step. A previously removed person is restored with the new invitation's role.
6. Change role, block, unblock and remove carry `If-Match`; a stale version answers `412`
   `membership.versionMismatch` and the screen reloads with a message. Remove asks for confirmation. Each change
   notifies the person by e-mail (role changed, blocked, unblocked, removed).
7. Blocked (administrators): blocked members (avatar, name, e-mail), 20 per page, each opening the detail with
   Unblock. A Member requesting it gets `403`.
8. A person who loses access while a screen is open (a `403` or `404` from the organization routes) is sent to My
   organizations. Security and the organization pages link to Members; with a single organization the Security link
   opens its Members page, with several it opens `/organizations`.

## Acceptance criteria

"Admin" is an organization Administrator. Test paths are relative to `tests/Aspiready.Tests/` (backend),
`src/web/src/app/` (component) and `src/web/e2e/` (e2e). Backend and component tests are named where they exist; an
AC marked "e2e only" or "backend only" has no tests on the other side.

| AC | Given / When / Then | Proved by |
|---|---|---|
| AC1 | An active member opens Members and sees a paginated list (20 per page, amended by the user from 50; ordered by name) of active members only, each with avatar (initials), name and e-mail. | `Features/Organizations/Members/ListMembers/ListMembersTests.cs`; `features/organizations/members/members-page/members-page.spec.ts`; `shared/pager/pager.spec.ts`; e2e `members/members-visibility.spec.ts`; `members/manage-members.spec.ts` |
| AC2 | An active member opens a listed person's detail and sees avatar, name, e-mail, role, status and joined date; non-administrators see no actions. | `Features/Organizations/Members/GetMember/GetMemberTests.cs`; `features/organizations/members/member-detail-page/member-detail-page.spec.ts`; e2e `members/members-visibility.spec.ts` |
| AC3 | Someone who is not an active member (outsider, removed or blocked) gets the same `404` on list and detail, and the organization disappears from their My organizations list. | `ListMembersTests.cs`; `GetMemberTests.cs`; `Features/Organizations/Listing/ListMyOrganizations/ListMyOrganizationsTests.cs`; `features/organizations/organizations-page/organizations-page.spec.ts`; e2e `members/members-visibility.spec.ts` |
| AC4 | An admin invites an e-mail as Administrator or Member: a member invitation (its own kind, separate from the responsible-person invitation) with a single-use link valid 24 hours (`Invitations:MemberValidity`), sent in the inviter's language. | `Features/Invitations/MemberInvitations/InviteMember/InviteMemberTests.cs`; `Features/Invitations/Delivery/SendInvitationEmail/MemberInvitationDeliveryTests.cs`; `.../MemberInvitationEmailComposerTests.cs`; `features/organizations/members/member-invitation-dialogs.spec.ts`; e2e `members/invite-and-accept.spec.ts` |
| AC5 | A pending member invitation for the e-mail answers `409` `invitation.alreadyPending`; the e-mail of an active or blocked member answers `409` `membership.alreadyMember`. | `InviteMemberTests.cs`; `ChangeMemberInvitationRecipientTests.cs`; `member-invitation-dialogs.spec.ts`; e2e `members/invite-and-accept.spec.ts` |
| AC6 | An admin sees pending invitations only (e-mail, role, sent at, expires at), paginated, with unused expired ones kept under an Expired chip; a non-administrator gets `403` and does not see the section. | `Features/Invitations/MemberInvitations/ListPendingMemberInvitations/ListPendingMemberInvitationsTests.cs`; `members-page.spec.ts`; e2e `members/invitation-management.spec.ts` |
| AC6a | An admin opens Blocked and sees blocked members (avatar, name, e-mail), paginated, each opening the detail with Unblock; non-administrators get `403` on the endpoint and never see them. | `Features/Organizations/Members/ListBlockedMembers/ListBlockedMembersTests.cs`; `members-page.spec.ts`; `member-detail-page.spec.ts`; e2e `members/manage-members.spec.ts`; `members/members-visibility.spec.ts` |
| AC7 | Resend, change e-mail and cancel stop the old link immediately; resend and change produce a new 24-hour link. | `Features/Invitations/MemberInvitations/ResendMemberInvitation/ResendMemberInvitationTests.cs`; `ChangeMemberInvitationRecipientTests.cs`; `Features/Invitations/MemberInvitations/CancelMemberInvitation/CancelMemberInvitationTests.cs`; `Features/Invitations/MemberInvitations/InFlightSendRaceTests.cs`; e2e `members/invitation-management.spec.ts` |
| AC8 | A valid member invitation accepted with a new account or the matching existing account makes the person a member with the invitation's role and lands on Members (no configuration step); a wrong account gets the refusal that does not reveal the e-mail. | `Features/Invitations/Acceptance/AcceptInvitation/AcceptMemberInvitationTests.cs`; `features/invitations/acceptance/accept-invitation-page/accept-invitation-page.spec.ts`; `join-organization-page/join-organization-page.spec.ts`; `invitation-acceptance.spec.ts`; e2e `members/invite-and-accept.spec.ts` |
| AC9 | A previously removed person who accepts a new invitation is restored with the new invitation's role; `CreatedAt` keeps the historical attribution and `JoinedAt` is reset. | `AcceptMemberInvitationTests.cs`; e2e `members/invite-and-accept.spec.ts` |
| AC10 | An admin changes another member's role; it takes effect on that person's next request. | `Features/Organizations/Members/ChangeMemberRole/ChangeMemberRoleTests.cs`; `features/organizations/members/member-role.spec.ts`; `membership-dialogs.spec.ts`; e2e `members/manage-members.spec.ts` |
| AC11 | An admin blocks another member: status becomes Blocked and the person loses organization access on the next request; unblocking restores access without a new invitation. | `Features/Organizations/Members/BlockMember/BlockMemberTests.cs`; `Features/Organizations/Members/UnblockMember/UnblockMemberTests.cs`; `membership-dialogs.spec.ts`; e2e `members/manage-members.spec.ts` |
| AC12 | An admin removes another member after confirmation: the person leaves the list and loses access on the next request but keeps account, credentials and history. | `Features/Organizations/Members/RemoveMember/RemoveMemberTests.cs`; `membership-dialogs.spec.ts`; e2e `members/manage-members.spec.ts` |
| AC13 | On their own row or detail the admin's change role, block and remove are disabled with a visible reason; the Api refuses self-actions with `409` `membership.self`; members cannot leave on their own. | `ChangeMemberRoleTests.cs`; `BlockMemberTests.cs`; `RemoveMemberTests.cs`; `member-detail-page.spec.ts`; `members-page.spec.ts` |
| AC14 | With one active Administrator left, demoting, blocking or removing them (including two concurrent requests) answers `409` `membership.lastAdministrator`. | `Features/Organizations/Members/MembershipConcurrencyTests.cs`; `ChangeMemberRoleTests.cs`; `BlockMemberTests.cs`; `RemoveMemberTests.cs` (backend only: not reachable through the UI without a race) |
| AC15 | A non-administrator member's management action answers `403`; an outsider gets `404`. | `Features/Organizations/Members/MembershipChangeContract.cs` (run by each change test class); `InviteMemberTests.cs`; `ListPendingMemberInvitationsTests.cs`; `Features/Organizations/OrganizationAccessTests.cs`; e2e `members/members-visibility.spec.ts` |
| AC16 | A stale `If-Match` answers `412` `membership.versionMismatch` and the screen reloads with a message. | `MembershipChangeContract.cs`; `MembershipConcurrencyTests.cs`; `membership-dialogs.spec.ts`; e2e `members/manage-members.spec.ts` |
| AC17 | Inviting or managing members in a suspended or not-yet-configured organization answers the refusal already used for suspended organizations (`404` `organization.notFound`). | `MembershipChangeContract.cs`; `InviteMemberTests.cs`; `ListMembersTests.cs`; `OrganizationAccessTests.cs` (backend only) |
| AC18 | A role change, block, unblock or removal sends the person an e-mail in their language with organization name, what changed, UTC time and a plain app link, no action links, durable through the outbox. | `Features/Organizations/Members/Notifications/SendMembershipNotificationEmail/SendMembershipNotificationEmailHandlerTests.cs`; `.../MembershipNotificationEmailComposerTests.cs`; the change test classes (backend only) |
| AC19 | Every invitation and management action is audited in the same transaction (actor, action, subject, time); logs, traces and audit hold no e-mail or name. | `Features/Organizations/Members/MembersPrivacyTests.cs`; `Features/Accounts/AuthenticationPrivacyTests.cs`; the change and invitation test classes (backend only) |
| AC20 | Invite, resend and change e-mail use `OrganizationInvitations`; role change, block, unblock and remove use `MembershipChanges` (30 / 15 min, per account); `429` with countdown; Valkey down `503`. | `Api/Infrastructure/RateLimiting/MembershipRateLimitTests.cs`; `.../MemberInvitationRateLimitTests.cs`; `.../RateLimitingOptionsTests.cs`; `.../ValkeyRateLimitTests.cs`; `Api/Infrastructure/AntiforgeryTests.cs` (route list); `member-invitation-dialogs.spec.ts` |
| AC21 | "Members" links on the organization page and Security; Members, Pending invitations, Blocked, Detail and dialogs exist in en, pt-BR and es, follow `.tailor/design.md` and pass axe WCAG 2.2 AA in light and dark at 390, 768, 1024 and 1440 px. | `features/accounts/security/security-page/security-page.spec.ts`; `organizations-page.spec.ts`; e2e `visual/members-screens.spec.ts`; `members/members-language.spec.ts` |
| AC22 | Without a photo the avatar shows initials; the component already accepts a photo. | `shared/avatar/avatar.spec.ts`; `shared/initials/initials.spec.ts`; `shared/organization-logo/organization-logo.spec.ts` (component only) |
| AC23 | Every endpoint resolves organization and member server-side from the session; a member or invitation id of another organization answers `404`, like a missing one. | foreign-organization cases in `ChangeMemberRoleTests.cs`, `BlockMemberTests.cs`, `UnblockMemberTests.cs`, `RemoveMemberTests.cs`, `GetMemberTests.cs`, `CancelMemberInvitationTests.cs`, `ResendMemberInvitationTests.cs`, `ChangeMemberInvitationRecipientTests.cs`; `OrganizationAccessTests.cs` |
| AC24 | Only administrators change roles; the invitation role is validated server-side (Administrator or Member, `400` `invitation.role.invalid`); a Member cannot promote anyone through any route. | `InviteMemberTests.cs`; `ChangeMemberRoleTests.cs`; `MembershipChangeContract.cs` (backend only) |
| AC25 | Demote, block and remove lock the organization's memberships in the same transaction so the last-administrator rule holds under concurrency; `If-Match` prevents overwriting someone else's change; authorization is re-checked after the lock. | `MembershipConcurrencyTests.cs`; `Features/Organizations/Members/MembershipAuthorizationRaceTests.cs`; `InFlightSendRaceTests.cs` (backend only) |
| AC26 | Role, block and removal are read from the database on every request (no cache); an open session loses access on the next request; an open screen reacts to `403` and `404` by returning to My organizations. | `OrganizationAccessTests.cs`; `BlockMemberTests.cs`; `RemoveMemberTests.cs`; `features/organizations/members/members.spec.ts`; `members-notice.spec.ts`; e2e `members/manage-members.spec.ts` |
| AC27 | Invitation token: random token in the URL fragment, only the SHA-256 hash stored, constant-time comparison, single use, immediate invalidation on resend, change or cancel; at most one pending member invitation per organization and e-mail (filtered unique index). | `AcceptMemberInvitationTests.cs`; the resend, change and cancel tests; `Infrastructure/Persistence/MembersAndRolesMigrationTests.cs` |
| AC28 | Inviting never reveals whether the e-mail has an account in the installation, only the current membership in this organization; the wrong-account refusal never shows the invited e-mail. | `InviteMemberTests.cs`; `AcceptMemberInvitationTests.cs`; e2e `members/invite-and-accept.spec.ts` |
| AC29 | Notice and invitation e-mails carry the HTML-encoded organization name, no actor data beyond the role, no action links; the recipient is validated (single address, no CR/LF, at most 256 characters). | `MemberInvitationEmailComposerTests.cs`; `MembershipNotificationEmailComposerTests.cs`; `InviteMemberTests.cs`; `ChangeMemberInvitationRecipientTests.cs` |
| AC30 | The AC20 limits are per account, and invitation sending is also limited per organization (`OrganizationInvitationSending`, 50 per hour) so several administrators cannot become a spam source; only that organization's administrators are charged. | `MemberInvitationRateLimitTests.cs`; `RateLimitingOptionsTests.cs` |

## Threats and mitigations

| Threat (STRIDE) | Mitigation |
|---|---|
| Spoofing: someone else accepts a member invitation | Installer token rules (single use, 24 h, revoked on resend, change and cancel); an existing account must be signed in as the invited e-mail; the wrong account gets a non-revealing refusal (AC8, AC27, AC28). |
| Tampering: client picks organization, member, role or e-mail | Everything comes from server rows and the session; route ids are authorized per request; the role is validated server-side (AC23, AC24). |
| Tampering: lost update or lock-out race | `If-Match` row version (`xmin`) with `412`; `MembershipLock` plus a re-check of authorization and the last-administrator count after the lock (AC14, AC16, AC25). |
| Information disclosure: IDOR on members and invitations | The same `404` for outsiders, removed or blocked people and unknown ids; Blocked details and lists for administrators only (AC3, AC6a, AC23). |
| Information disclosure: account enumeration through invite | The answer depends only on this organization's memberships (AC28). |
| Repudiation | Audit entries in the same transaction with the actor and subject; no names or e-mails in audit, logs or traces (AC19). |
| Denial of service: invite or change floods, spam through several administrators | Per-account `OrganizationInvitations` and `MembershipChanges`; per-organization `OrganizationInvitationSending`, charged only for that organization's administrators; `503` when Valkey is down (AC20, AC30). |
| Elevation of privilege: a Member promotes themselves, or the invite grants platform rights | Administrator-only routes answer `403`; the invitation role is Administrator or Member, never platform administrator (AC15, AC24). |

### Residual risks

- A notice e-mail may arrive after a later change (asynchronous); each notice states what changed and when.
- Member e-mails are visible to every active member, by user decision.
- An invitation e-mail with a dead link is still possible when a revoke wins the race against sending.
- No custom roles and no profile photo yet; both are later features.
- The last-administrator refusal cannot be reached through the UI without a race; backend tests cover it.
- One intermittent backend failure (`MembersPrivacyTests`, a resend answering `409`) was seen twice before the
  `InvitationRowLock` fix and not again in three isolated runs and the full suite.
- The pt-BR and es copy has had no native-speaker review.

## Modules

- **Core** `Features/Organizations/Members/{ListMembers, GetMember, ListBlockedMembers, ChangeMemberRole, BlockMember,
  UnblockMember, RemoveMember}`, `MembershipChangeRules`, `MembershipLock`, `MemberPaging`, `Notifications/SendMembershipNotificationEmail`,
  `OrganizationAccess.ResolveForLockedMemberAdministrationAsync`; `Features/Invitations/MemberInvitations/{InviteMember,
  ListPendingMemberInvitations, ResendMemberInvitation, ChangeMemberInvitationRecipient, CancelMemberInvitation}`,
  `MemberInvitationRules`, `MemberInvitationFactory`, `InvitationRowLock`, the member invitation e-mail resources in
  three languages; acceptance, send and organizations listing extended.
- **Api** `Features/Organizations/Members`, `Features/Invitations/MemberInvitations`, problem codes, the
  `MembershipChanges` and `OrganizationInvitationSending` policies with the organization partition source.
- **Worker**: `SendMembershipNotificationEmailHandler` sends the role, block, unblock and remove e-mails from the outbox.
- **Web**: `features/organizations/members` (list, detail, dialogs, `member-row`), `shared/{avatar, initials, pager, chip,
  dialog-feedback}`, Security and organizations pages, invitation acceptance landing.
- **e2e**: `members/*`, `support/member-flow.ts`, `support/member-strings.ts`, `visual/members-screens.spec.ts`.

## Data changes

Platform database, additive. Migration `20261208155126_MembersAndRoles`:

- `Memberships`: `JoinedAt` (timestamptz, not null, backfilled from `CreatedAt`), `BlockedAt` and `RemovedAt`
  (nullable timestamptz) and the `xmin` row version (`Version`, used for `If-Match`).
- `MembershipStatus` gains `Blocked` and `Removed`, and `InvitationKind` gains `Member` (text columns, no schema
  change).
- Index `IX_Memberships_OrganizationId_Status` on (`OrganizationId`, `Status`) for the paged lists; it replaces
  `IX_Memberships_OrganizationId`.
- Filtered unique index `IX_Invitations_PendingMember` on (`OrganizationId`, `NormalizedEmail`) where
  `"Kind" = 'Member' AND "State" = 'Pending'`; `IX_Invitations_PendingOrganization` is unchanged.

Existing installations have only Active memberships and no member invitations, so nothing else is backfilled. A
removed person keeps the membership row, so `CreatedAt` survives for historical attribution.

## API, configuration and i18n

All routes are under `/api/organizations/{organizationId}`, require authorization and antiforgery, and resolve the
organization and member from the session.

| Method and path | Purpose | Rate limit |
|---|---|---|
| `GET …/members?page=` | Active members, 20 per page, by name | none |
| `GET …/members/{accountId}` | Detail with role, status, `joinedAt`, `isSelf`, `version` | none |
| `GET …/blocked-members?page=` | Blocked members (administrators) | none |
| `PUT …/members/{accountId}/role` | Change role, `If-Match` | `MembershipChanges` |
| `POST` / `DELETE …/members/{accountId}/block` | Block / unblock, `If-Match` | `MembershipChanges` |
| `DELETE …/members/{accountId}` | Remove, `If-Match` | `MembershipChanges` |
| `GET …/invitations?page=` | Pending member invitations, newest first (administrators) | none |
| `POST …/invitations` | Invite `{ email, role }` | `OrganizationInvitations` + `OrganizationInvitationSending` |
| `POST …/invitations/{id}/resend` | Resend | same as invite |
| `PUT …/invitations/{id}` | Change e-mail | same as invite |
| `DELETE …/invitations/{id}` | Cancel | none |
| `GET /api/organizations` | Now every active membership, with `role` | none |
| `GET /api/invitations/current` | `kind` may be `member`; adds `organizationRole` | `Invitations` |
| `POST /api/invitations/current/acceptance` / `membership` | Accept a member invitation | `Invitations` |

- **Configuration**: `Invitations__MemberValidity` (24 h, greater than zero), `RateLimiting__MembershipChanges` (30 per
  15 min per account) and `RateLimiting__OrganizationInvitationSending` (50 per hour per organization). Documented
  in `docs/deploy.md`.
- **Problem codes**: `membership.notFound`, `membership.alreadyMember`, `membership.self`,
  `membership.lastAdministrator`, `membership.versionMismatch`, `invitation.alreadyPending`, `invitation.notFound`,
  `invitation.role.invalid`; reused `organization.notFound`, `authorization.forbidden`, `invitation.email.format`,
  `invitation.notPending`, `invitation.changed`, `invitation.wrongAccount`, `rateLimit.exceeded`,
  `rateLimit.unavailable`.
- **Audit actions**: `MemberInvited`, `MembershipRoleChanged`, `MembershipBlocked`, `MembershipUnblocked`,
  `MembershipRemoved`, `MembershipRestored`; invitation management reuses `InvitationResent`, `InvitationRevoked`
  and `InvitationRecipientChanged`.
- **No new dependency.**
- **i18n**: the new screens, dialogs, errors and statuses in `messages.xlf`, `messages.pt-BR.xlf` and
  `messages.es.xlf`, plus the member invitation and membership notification e-mail resources in three languages.

## Decisions during execution and review

- **Built-in roles only**: Administrator and Member; custom roles are a later step.
- **No self-leave and no self-actions**: nobody leaves on their own and an administrator cannot demote, block or
  remove themselves; another administrator does it. The Api answers `409` `membership.self`, checked before the
  last-administrator rule, and the UI disables the actions with a visible reason.
- **The last administrator is protected**: demote, block and remove count active Administrators of active accounts
  after taking the lock and answer `409` `membership.lastAdministrator`. Acting on a blocked administrator is not
  restricted.
- **Expired invitations stay** in Pending invitations with an Expired chip and can be resent, changed or cancelled;
  inviting the same e-mail again marks the old row expired and creates a new one.
- **Acceptance lands on Members**, the only organization page every member can open until the app shell exists.
- **The Blocked section is administrator-only**; a blocked member's detail is visible to administrators only.
- **Photo-ready initials avatar**: `app-avatar` shows the profile photo when one is given and initials otherwise;
  `initials` moved to `shared/initials`.
- **Notification e-mails go through the outbox** as `SendMembershipNotificationEmailCommand`; the Worker reads the
  account language and the current organization name. Removal and block still notify.
- **Rate limits**: `MembershipChanges` (30 per 15 min per account) for role, block, unblock and remove;
  `OrganizationInvitationSending` (50 per hour per organization) on invite, resend and change e-mail, charged only
  for that organization's administrators so outsiders cannot drain the budget.
- **`MembershipLock`**: `SELECT … FOR UPDATE` over the organization's memberships `ORDER BY "AccountId"` for a
  deterministic lock order.
- **Authorization is re-checked after the lock** (`OrganizationAccess.ResolveForLockedMemberAdministrationAsync`),
  so an administrator demoted while waiting for the lock is refused with `403`; the target is read after the lock.
- **`InvitationRowLock`**, scoped by organization and kind (`Member`), is taken by resend, change e-mail and cancel
  before reading the invitation. It fixes a spurious `409` when they overlapped the Worker's in-flight send; the
  send handler stops on invitations that are no longer pending.
- **Page size 20**: every paged list uses 20 per page, default and maximum: members, blocked members, pending
  invitations and the platform organizations list (previously 50 by default, 100 at most). The user amended AC1 from
  50 to 20 after the screens were approved.
- **Page clamp**: `MemberPaging.NormalizePage` clamps a page beyond the last one (`page=2147483647` is safe).
- **Web `lostAccess`**: a `403` or `404` (other than `membership.notFound` and `invitation.notFound`) maps to
  `lostAccess`; dialogs close with `{ kind: 'lostAccess' }` and the pages leave to My organizations.
- **Shared components**: `app-avatar`, `app-initials`, `app-pager` (hidden when there is a single page, "Page x of
  y"), `app-chip` (tones neutral, primary, success and error, replacing repeated chip markup), `app-member-row` (one
  row for both lists, with a chip slot) and `dialog-feedback`.
- **Status that no longer fits is stale**: blocking a blocked member or unblocking an active one answers `412`
  `membership.versionMismatch`, like a stale `If-Match`.
- **Members routes need an `Active` organization**; platform administrators without a membership get `404` (the
  platform view comes with platform administration).
- **Test isolation fix**: `IntegrationFixture.ResetAsync` now drains the Wolverine outbox, the in-flight inbox and
  the RabbitMQ queues before clearing e-mails, which removed the flaky dead-letter and "no e-mail delivered" reads.
- **Review round 1 fixes**:
  - readability: `app-member-row` and `toMemberRow` serve both lists, `LosesAdministrator` as a boolean expression,
    the four mutating endpoints end in a success-first ternary;
  - visual: pending rows stack e-mail, chips and dates, chips sit inline after the name, the pager renders only
    with more than one page, organization row actions use a fixed two-column slot, "Back to members" moved to the
    detail header, dialog title padding aligned;
  - security: authorization re-check after the lock, the page clamp, the web `lostAccess` handling;
  - accessibility: cancelling the invite dialog no longer moves focus or reloads, `role="status"` regions render
    outside the `@switch`, Save role explains itself through `aria-describedby`;
  - `InvitationRowLock` added for resend, change and cancel.
- **Review round 2 fixes**: the organizations list keeps the status and role chips under the name so the name no
  longer breaks mid-word; pt-BR `members.role.unchanged` reads "Escolha outro papel para salvar."; shared
  `app-chip`; `LockWaiters` shared by the race tests; `manageInvitation` shared in the members page;
  `MemberInvitationRules.ToOutcome` is a switch expression; `InvitationRowLock` locks only `Member` rows of the
  organization and `MembershipLock` orders by `AccountId`.
- **Security link**: one active organization opens its Members page, several open `/organizations`, none hides it.
  es `organizations.settingsLabel` was corrected to "Ajustes de".
- **Screens** were approved by the user on the pt-BR light 1440 captures.

## Later changes

- 2026-12-16, [landing and shells](landing-and-shells.md): accepting a member invitation lands on the organization overview instead of Members.
