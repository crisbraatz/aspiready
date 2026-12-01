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
16. When TOTP is enabled it is required after the passkey on every sign-in, before the normal session is
    issued, and in every sensitive-operation ceremony.
17. Recovery requires a confirmed e-mail code and the saved recovery key. The restricted recovery session
    allows registering a new passkey and reconfiguring enabled TOTP. Completion rotates the key, shows the
    new one once, revokes previous sessions and replaced credentials, and sends a notification.
18. Regenerating the recovery key requires recent full authentication. Insufficient recovery proof shows
    the configured, localized support contacts.
19. E-mail changes keep the previous address until the new one is confirmed, then notify the previous one.
20. Session management ends other sessions; sign-out ends the current one; recovery invalidates previous
    sessions.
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
