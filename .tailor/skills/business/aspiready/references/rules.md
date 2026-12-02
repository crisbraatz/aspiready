# Business rules

## Bootstrap and organizations

1. Bootstrap creates and migrates the platform database and the initial organization database; local
   startup and production deployment wait for it to succeed.
2. The initial organization starts in `NeedsConfiguration`. The installer e-mail receives an invitation
   granting platform administrator and initial organization administrator.
3. The invited person accepts, creates an account if needed, and configures the organization name and
   optional logo. Only then can the organization invite ordinary members.
4. Platform administrators create more organizations by naming a responsible e-mail; the same provisioning
   and configuration flow applies.
5. Existing accounts accept invitations while signed in as the matching recipient.
6. `Organizations:AllowMultiple` controls capacity and entry. Switching to single-organization mode
   requires exactly one organization, counting suspended ones; otherwise startup is rejected with a
   diagnostic explaining the count and the developer action needed.
7. Invitation preparation and delivery are durable, restartable and concurrency-safe.
7a. At most one installer invitation is pending at a time. It is valid for 24 hours and works once. While it
    is pending and valid, running bootstrap again changes nothing; when it expired, bootstrap marks it
    expired and prepares and sends a new one to the configured e-mail (automatic re-invite). Once a platform
    administrator exists, bootstrap never invites again.
7b. The invitation link carries a random token in the URL fragment. Only the token's SHA-256 hash is stored
    and it is created when the e-mail is sent, so the raw token exists only in the e-mail and in the browser
    until the page removes it from the address. An invalid, used or unknown link shows the same generic
    localized screen.
7c. Accepting the installer invitation creates, in one transaction, the account (name, confirmed e-mail,
    passkey with user verification), the platform administrator grant, the organization administrator
    membership in the initial organization, the recovery key hash, the invitation state change and the audit
    entry. If any part fails nothing is saved. The person is signed in afterwards.
7d. The recovery key is shown once, right after acceptance, and the person confirms that they saved it; the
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
    reactivation.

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
17. Recovery requires a confirmed e-mail code and the saved recovery key. The restricted recovery session
    allows registering a new passkey and reconfiguring enabled TOTP. Completion rotates the key, shows the
    new one once, revokes previous sessions and replaced credentials, and sends a notification.
18. Regenerating the recovery key requires recent full authentication. Insufficient recovery proof shows
    the configured, localized support contacts.
19. E-mail changes keep the previous address until the new one is confirmed, then notify the previous one.
20. Session management ends other sessions; sign-out ends the current one; recovery invalidates previous
    sessions.
20a. Device sessions live on the server and are checked on every request: 8 hours idle and 24 hours at most
     by default, configurable per environment. Every sign-in starts a new session and ends the one the
     browser carried. The list shows browser and system, sign-in time, last use and "This device", never an IP
     address or location; another account's session cannot be seen or ended.
21. Public recovery and confirmation-resend responses use generic localized wording regardless of account
    eligibility.

## Localization and appearance

22. All user-facing surfaces, administration and e-mails exist in en, pt-BR and es.
23. In multi mode the language is detected from the browser among supported ones, falls back to en, and an
    explicit choice is persisted. In single mode the configured language is forced with no detection.
24. Appearance offers System, Light and Dark; System follows the operating system live; an explicit choice
    is persisted.

## Request protection and resilience

25. General API rate limits plus stricter policies for authentication, recovery, verification, invitation
    and e-mail requests, partitioned by trusted IP, account and organization as each operation needs.
26. If the shared counter store is down, stricter security operations return 503; ordinary authenticated
    use continues with local per-instance limits. Exhausted quotas return 429 with stable codes and
    `Retry-After` when computable; the UI shows localized feedback and resend countdowns.
27. An organization database outage affects only that organization. A messaging outage still accepts
    operations that atomically persist business data and outbox work, shows pending external work, and
    resumes automatically. An object storage outage keeps database-backed use working with initials
    placeholders and localized file-operation failures. A cache outage uses bounded authorized database
    reads and reconciles afterwards.
28. Editable resources use ETags with `If-Match` (412 on stale versions); lists use bounded server paging,
    allowed filters and deterministic ordering.
