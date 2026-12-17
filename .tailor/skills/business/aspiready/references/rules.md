# Business rules

## Bootstrap and organizations

1. Bootstrap creates and migrates the platform database and the initial organization database; local
   startup and production deployment wait for it to succeed.
2. The initial organization starts in `NeedsConfiguration`. The installer e-mail receives an invitation
   granting platform administrator and initial organization administrator.
3. The invited person accepts, creates an account if needed, and is taken straight to the organization
   configuration (name and optional logo). Only the responsible person (an administrator of that
   organization) configures it, once, after the organization exists; configuring again answers
   `organization.alreadyConfigured` and a concurrent attempt has one winner. Only then is the organization
   `Active` and can it invite ordinary members. Any signed-in administrator of an organization that needs
   configuration is sent to it on every signed-in page until it is done.
4. Platform administrators create more organizations by naming the organization and a responsible e-mail
   (Platform organizations). Creation stores the organization, its database location and the invitation in one
   transaction; the Worker prepares the database (create and migrate, idempotent) before the invitation
   e-mail is sent, and the list shows "preparing" meanwhile. While the invitation is pending and the
   organization needs configuration the platform administrator can resend, cancel or change the e-mail; each
   invalidates the previous link, is audited and invites again after a cancel or an expiry. The responsible
   person may be a platform administrator, who becomes administrator of that organization only.
5. Existing accounts accept invitations while signed in as the matching recipient; a different account is
   refused without revealing the target e-mail.
6. `Organizations:AllowMultiple` (default `false`; `true` locally and in e2e) controls whether platform
   administrators can create more organizations (`organization.multipleNotAllowed` otherwise). Bootstrap
   rejects single-organization mode when more than one organization exists, counting suspended ones, with a
   diagnostic explaining the count and the developer action needed.
6a. An organization name is trimmed, has internal whitespace collapsed, is 1 to 100 characters, rejects control
    characters (checked before whitespace collapsing) and Unicode bidirectional characters
    (`organization.name.invalid`), and is unique case-insensitively across the platform (normalized name, unique
    index; a race has one winner). A platform administrator names the organization at creation; the responsible
    person can adjust it at configuration; afterwards only organization administrators rename it in Settings.
    Revealing a taken name is accepted because only platform and organization administrators see names being
    chosen.
6b. Organization status is `NeedsConfiguration`, `Active` or `Suspended`; platform administrators also see
    "preparing" while the database is not ready. A `Suspended` organization keeps its data, cannot be
    configured, renamed or have its logo changed, and is invisible to its members (rule 14o).
6c. The logo is optional. The browser converts any image it can open to PNG, JPEG or WebP (SVG, GIF, BMP to
    PNG; HEIC, AVIF and others to JPEG; WebP becomes PNG where the browser cannot encode WebP), redraws it
    without metadata, keeps its proportions and shrinks it only as needed to fit 1 MiB with a long side of at
    most 4096 px. The backend accepts only PNG, JPEG and WebP up to 1 MiB, decided by the leading bytes
    (`organization.logo.unsupported`, `organization.logo.tooLarge` as `400`). The logo is stored privately,
    served only to members and platform administrators with the verified type, and changes URL on each
    change; without it, or when storage is down, initials are shown and the rest keeps working.
6d. An organization database is named `org_` plus the organization id as 32 hex digits, built only from the
    server-generated id. Organization administrators are those with an active Administrator membership and an
    Active account; non-members cannot tell an organization from an unknown id.
6e. Configuration, rename and logo changes are audited (`OrganizationConfigured`, `OrganizationRenamed`,
    `OrganizationLogoChanged`, `OrganizationLogoRemoved`) and, like creation and invitation management,
    rate-limited per account.
7. Invitation preparation and delivery are durable, restartable and concurrency-safe.
7a. At most one installer invitation is pending at a time and it is valid for 24 hours and works
    once (an organization invitation follows the same validity and use, at most one pending per organization). While it
    is pending and valid, running bootstrap again changes nothing; when it expired, bootstrap marks it
    expired and prepares and sends a new one to the configured e-mail (automatic re-invite). Once a platform
    administrator exists, bootstrap never invites again.
7b. The invitation link carries a random token in the URL fragment. Only the token's SHA-256 hash is stored
    and it is created when the e-mail is sent, so the raw token exists only in the e-mail and in the browser
    until the page removes it from the address. An invalid, used or unknown link shows the same generic
    localized screen.
7c. Accepting the installer invitation creates, in one transaction, the account (name, confirmed e-mail,
    passkey with user verification), the platform administrator grant, the organization administrator
    membership in the initial organization (an organization invitation grants only the Administrator
    membership of its organization), the recovery key hash, the invitation state change and the audit
    entry. If any part fails nothing is saved. The person is signed in afterwards.
7d. The recovery key is shown once, right after acceptance, and the person confirms that they saved it, which
    leads to the organization configuration; the
    confirmation is stored as a timestamp on the account and is recorded in the audit. Reloading the page
    never shows the key again.
7e. Audit entries record bootstrap completion, invitation preparation, sending and acceptance, and recovery
    key acknowledgment, with the actor, the time and the subject. A client address appears only as an HMAC
    hash made with the installation secret; tokens, e-mail addresses and recovery keys never appear in audit
    entries, logs or traces.
7f. The installation secret is a random key created once by the first bootstrap and stored only in the
    platform database. It is never logged and never changes while the installation exists.

## Memberships and authority

8. Removing a person's last membership keeps their account, credentials, historical attribution and access
   to their personal profile and settings.
9. Membership, role, block and suspension changes take effect on the next request.
10. Accepting a new valid invitation restores membership, subject to current account and organization
    status.
11. The last active administrator (platform or organization) cannot be removed, demoted or blocked.
12. Administrators have full authority within their scope; authority over others covers roles and access
    status, never their personal credentials or profile.
13. Platform administrators enter organizations explicitly, with visible context and audit.
14. Platform administrators can block accounts globally. Organization suspension preserves data and allows
    reactivation (rules 14j to 14q).
14a. Members. Every active member of an `Active` organization lists the other active members (name, e-mail,
     avatar) and opens a detail (role, status, joined date) with no actions. Only organization administrators
     invite, see pending invitations and the Blocked section, change roles, block, unblock and remove. Anyone who
     is not an active member (outsider, removed, blocked, platform administrator without a membership) and any
     foreign member or invitation id gets the same `404`; a member calling an administrator route gets `403`. A
     suspended or not-yet-configured organization answers `404` on every members route.
14b. No self-actions. Nobody leaves an organization on their own, and an administrator cannot change their own
     role, block or remove themselves (`membership.self`); another administrator does it. The UI disables the
     actions on the own row with a visible reason.
14c. The last active administrator cannot be demoted, blocked or removed (`membership.lastAdministrator`), also
     under concurrent requests: changes lock the organization's memberships in a fixed order, authorization is
     checked again after the lock and the count is taken after it. The role and status are read from the
     database on every request, so a change takes effect on the person's next request and an open screen that
     meets `403` or `404` returns to My organizations.
14d. Block versus remove. Blocked keeps the person in the organization without access, visible only to
     administrators in the Blocked section, and Unblock restores access with no new invitation. Remove takes the
     person out of every list and keeps account, credentials, history and the membership row. Role changes apply
     to Active and Blocked members; blocking applies to Active, unblocking to Blocked; a status that no longer
     fits is a stale view (`412`). Role, block and remove carry `If-Match`.
14e. Member invitations. An administrator invites an e-mail as Administrator or Member; the link is valid 24
     hours, works once and is sent in the inviter's language. An e-mail with a pending invitation answers
     `invitation.alreadyPending`; an active or blocked member answers `membership.alreadyMember`; a removed
     person can be invited again. An unused expired invitation stays in Pending invitations with an Expired chip
     and can be resent, changed or cancelled; inviting its e-mail again replaces it. Resend, change e-mail and
     cancel kill the previous link at once. Inviting never reveals whether the e-mail has an account elsewhere.
14f. Re-invite restores. Accepting a new invitation as a removed person restores the membership with the new
     invitation's role, resets `JoinedAt` and keeps `CreatedAt`. Accepting a member invitation lands on the
     organization's Members page, with no configuration step.
14g. Notification e-mails. A role change, block, unblock or removal e-mails the affected person through the
     outbox, in their language, with the organization name, what changed, the UTC time and a plain app link (no
     action link and no actor data). A notice can arrive after a later change; each states what changed and when.
14h. Member limits. Role, block, unblock and remove count against `MembershipChanges` (30 per 15 minutes per
     account); invite, resend and change e-mail count against `OrganizationInvitations` per account and against
     `OrganizationInvitationSending` (50 per hour per organization), charged only for that organization's
     administrators.
14i. Every paged list (members, blocked members, pending invitations, platform organizations) has 20 items per
     page, by default and at most; a page beyond the last is clamped to the last.

### Platform administration

14j. Platform administrator access. Every platform route (`/api/platform/...`) requires an active account with a
     `PlatformAdministrators` row, read from the database on every request; anyone else gets `403`
     (`authorization.forbidden`) and the web never shows the links. A just-blocked or just-revoked administrator is
     refused on the next request. The row means granted; revoking deletes it and history lives in the audit.
14k. Account block and unblock. Block (platform administrator, confirmation, `If-Match` on the account version) sets
     the account Blocked and, in the same transaction, deletes its sessions, sign-in challenges, recoveries and
     unconsumed grants; it e-mails the person and is audited. A blocked person cannot sign in or recover, and both
     answer exactly like an unknown account. Unblock sets Active, also ends any session left by a sign-in/block race,
     revives nothing, e-mails and audits. Memberships and roles are untouched by both. A status that no longer fits
     is a stale view (`412` `account.versionMismatch`).
14l. No self-block and no self-revoke. A platform administrator cannot block, unblock, grant or revoke their own
     account (`409` `account.self`, checked before the last-administrator rule); another administrator does it. The
     UI disables the actions with a visible reason.
14m. The last platform administrator. Blocking or revoking an administrator is refused with `409`
     `account.lastPlatformAdministrator` when no other active administrator (a row and an Active account) would
     remain. Changes take `PlatformAdministrators` first, then the account or organization row, then re-check the
     actor, so two administrators acting on each other never leave zero. Blocking an organization's only
     administrator is allowed and leaves the organization without one until unblock.
14n. Grant and revoke platform administrator need a fresh passkey grant (plus TOTP when enabled) bound to the actor,
     the action (`platformAdministrator.grant` or `.revoke`) and the target account, single use, consumed last. The
     change takes effect on the next request, increments the account version, e-mails the person and is audited.
14o. Organization suspension. A platform administrator suspends an `Active` organization and reactivates a
     `Suspended` one (confirmation, `If-Match` on the organization version; stale `412`, wrong status `409`
     `organization.notActive` / `organization.notSuspended`; only from the organization detail). Suspension takes
     effect on the next request: every member, administrators included, gets the organization-not-found refusal on
     every organization route (members, settings, logo, invitations), it leaves My organizations and the Security
     link, open screens return to My organizations, and member invitations answer the generic invalid-link result.
     Memberships and invitations are untouched, so reactivation restores roles and unexpired invitations. The
     organization administrators are e-mailed on both; platform administrators keep seeing everything.
14p. Read-only platform view of members. The platform organization detail lists active and blocked members and
     pending invitations (20 per page each) with no management action; a member links to the account detail. The
     organization's own Members page stays members-only.
14q. Platform limits. Block, unblock, grant, revoke, suspend, reactivate and cancel of the responsible invitation
     count against `PlatformChanges` (30 per 15 minutes per account); creation, resend and change e-mail keep their
     own policies. The account search is at most 100 characters (`400` `platform.search.tooLong`). Notification
     e-mails carry only the site link, the encoded name and no actor data; logs, traces and audit hold ids only.

## Authentication and sessions

15. Every account is passwordless and requires a verified passkey with user verification. Multiple passkeys
    are supported.
15a. Sign-in uses one "Sign in with passkey" button with a discoverable credential and no e-mail field. Each
     assertion challenge is stored on the server and works once. An unknown passkey, a blocked account or a
     missing user verification all get the same generic failure.
16. When TOTP is enabled it is required after the passkey on every sign-in, before the normal session is
    issued, and in every sensitive-operation ceremony.
16a. After the passkey, a TOTP account gets a 5-minute partial sign-in that only the code step accepts; five
     wrong codes discard it and the person starts again with the passkey. An accepted code cannot be used
     again within 5 minutes. There is no account lockout and no "remember this device".
16b. Turning TOTP on or off needs a single-use grant (5 minutes, bound to account, action and resource) from a
     fresh passkey ceremony, plus a code when TOTP is on. Both changes are audited and send a localized
     notification e-mail with no secret and no state-changing link. Turning TOTP off keeps every session.
16c. The TOTP secret is stored encrypted and shown only while an enrollment is pending; an abandoned pending
     secret is removed once its grant expires.
17. Recovery needs both proofs on one screen: a 6-digit e-mail code (valid 15 minutes, single use, resend
    after 60 seconds, a new code replaces the previous one at once) and the saved recovery key. Neither
    alone opens anything; five failures discard the recovery and show the support contacts. A correct proof
    opens a 15-minute restricted session that only the recovery endpoints accept, in which the person
    registers a new passkey and, when TOTP is enabled, a new authenticator secret. Both stay pending and
    never replace anything until completion.
17a. Completion is one transaction: it replaces every passkey, the TOTP secret (when enabled) and the
     recovery key (shown once, acknowledgment cleared), ends every session, sign-in challenge, grant and
     other recovery of the account, starts a new session and sends a notification. A blocked account cannot
     complete. Abandoned recoveries are purged and never touch the account.
18. Regenerating the recovery key requires a `recoveryKey.regenerate` grant (fresh passkey, plus TOTP when
    enabled). It invalidates the old key immediately, ends the account's open recoveries, keeps sessions,
    is audited and sends a notification. Account → Security shows when the key was created and whether
    saving it was confirmed, and prompts to generate a new key when it was not.
18a. When the proof is insufficient, or on request, the support screen shows contacts from configuration
     (`Support:Email`, `Support:Url`, a message per language), or tells the person to contact the
     administrator of the installation when none is configured.
19. E-mail changes keep the previous address until the new one is confirmed, then notify the previous one.
20. Session management ends other sessions; sign-out ends the current one; recovery invalidates previous
    sessions.
20a. Device sessions live on the server and are checked on every request: 8 hours idle and 24 hours at most
     by default, configurable per environment. Every sign-in starts a new session and ends the one the
     browser carried. The list shows browser and system, sign-in time, last use and "This device", never an IP
     address or location; another account's session cannot be seen or ended.
21. Public recovery and confirmation-resend responses use generic localized wording regardless of account
    eligibility. Starting a recovery returns the same `202` and cookie for every valid address and does the
    same work; only the Worker decides whether a code is sent. Code e-mails are also limited per address
    (3 per hour) without changing the response.

## Localization and appearance

22. All user-facing surfaces, administration and e-mails exist in en, pt-BR and es.
23. In multi mode the language is detected from the browser among supported ones, falls back to en, and an
    explicit choice is persisted. In single mode the configured language is forced with no detection.
24. Appearance offers System, Light and Dark; System follows the operating system live; an explicit choice
    is persisted.
24a. Signed-in people keep language and appearance on the account (Preferences); the account's values win at
     sign-in on any device. Outside the account the local choice (or the browser and system) applies.

## Profile and account

24b. A person renames themselves (same name rules as at creation) and uploads, replaces or removes their photo
     (PNG, JPEG or WebP up to 1 MiB by leading bytes). A photo is visible to the person, active colleagues of a
     shared Active organization, that organization's administrators for its blocked members and platform
     administrators; everyone else gets the same `404`.
24c. Changing the e-mail needs a fresh sensitive grant and a 6-digit code sent to the new address (15 minutes,
     single use, 5 attempts). The answer never reveals whether the address has an account: a taken address gets
     only an "already has an account" notice. The old address is told afterwards, with the support contacts and
     no link. Sessions, credentials and memberships stay; ongoing recoveries end.
24d. A person deletes their own account with a fresh grant and their typed e-mail, unless they are the only active
     platform administrator or the only active Administrator of any organization (in any status). Deletion is
     immediate and irreversible: credentials, sessions, grants, recoveries, e-mail changes and the photo are
     erased, memberships become Removed, the account becomes an anonymous Deleted tombstone, the person gets a
     confirmation and each affected organization's administrators are notified. A Deleted account can do nothing
     and is never listed; its address can be invited again as a new account.

## Navigation

24e. The public landing offers only Sign in; accounts are created by invitation. The language selector appears only
     on signed-out pages; signed-in people change language in Account → Preferences.
24f. After sign-in (and on `/` when signed in) people go to a safe internal return address; else an administered
     organization needing configuration; else the last organization used in this browser if still active; else
     their only active organization; else My organizations. Platform administrators without an organization go to
     Platform → Organizations. People with no active organization (all removed, blocked or suspended) still sign
     in and see the no-organization state (rule 8).
24g. Menu items are shown by role (Settings to organization Administrators, Platform administration to platform
     administrators) for presentation only; the server authorizes every request.

## Organization data and the notes example

24h. Product data lives in the organization's own database; every organization has the same schema and features.
     A request reaches it only after the server confirms an active membership in an active organization; a failed or
     stale organization database answers `organization.unavailable` for that organization alone.
24i. Business activity (who did what to which record, ids only) is kept in the organization database, separate from
     the platform security audit.
24j. Notes are an example to remove before building the real product: active members read and create; only the
     active author edits (`If-Match`); the author or an Administrator deletes for good after confirmation, and an
     Administrator deleting someone else's note e-mails the author without the content. Authors who are no longer
     active members show as "Former member"; deleted accounts as "Deleted account".

## Request protection and resilience

25. General API rate limits apply to every API request unless explicitly excluded (health, API reference, OpenAPI
    document): per trusted client address without a session (120/min) with an address ceiling (2,400/min), per
    account (600/min) and per organization over its routes, counting only authorized members (6,000/min); all
    configurable. Stricter policies for authentication, recovery, verification, invitation and e-mail requests
    apply on top, partitioned by trusted address, account and organization as each operation needs. Loading the
    sign-in page has its own budget, so only real attempts spend the sign-in budget.
26. If the shared counter store is down, stricter security operations return 503 (readiness reports it, and
    the object storage, as degraded rather than failed); the general limits continue with local per-instance
    counters. Exhausted quotas return 429 with stable codes and `Retry-After` when computable; the UI shows
    localized feedback and countdowns (one global notice for general limits, never retrying on its own).
27. An organization database outage affects only that organization. A messaging outage still accepts
    operations that atomically persist business data and outbox work, shows pending external work, and
    resumes automatically. An object storage outage keeps database-backed use working with initials
    placeholders and localized file-operation failures. A cache outage uses bounded authorized database
    reads and reconciles afterwards.
28. Editable resources use ETags with `If-Match` (412 on stale versions); lists use bounded server paging,
    allowed filters and deterministic ordering.
