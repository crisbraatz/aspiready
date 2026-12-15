# Main entities

## Platform database

| Entity | Notes |
|---|---|
| Account | Profile (name, optional photo), e-mail (confirmed), status (active, blocked), language and appearance preferences. No password. `LastAccessAt` is the last sign-in or authenticated use (written with the 5-minute session write; survives sign-out and expiry; null shows "Never"). `AdministrationVersion` (integer, starts at 1) is the `If-Match` version of the platform view, incremented by block, unblock, grant and revoke and checked explicitly under the account row lock; it is not a concurrency token. Blocked means no sign-in, no recovery and no session (a block deletes sessions, challenges, recoveries and grants); memberships stay unchanged. Profile and account adds `Appearance` (System, Light, Dark), `PhotoObjectId` and `PhotoContentType`, `ProfileVersion` (the `If-Match` version of the profile, separate from session writes) and the `Deleted` status with `DeletedAt`: an anonymous tombstone with name, e-mail, normalized fields, language and last access cleared, no credentials and a rotated security stamp; it keeps the id so audit and history resolve, never appears in platform views and its address is free for a new account. |
| Platform administrator | A `PlatformAdministrators` row for an account: its presence means granted (`GrantedAt` reset on every grant), revoking deletes it, history lives in the audit. An active platform administrator is a row and an Active account. |
| Passkey credential | Many per account; user verification required. |
| TOTP authenticator | Optional, one per account; the secret is stored encrypted. |
| Recovery key | Exactly one active per account, hash only; the account also keeps when it was created and when the person confirmed saving it (acknowledgment). |
| Account recovery | One row per recovery attempt: HMAC of the normalized e-mail, the account when eligible, stage (`ProofPending`, then `SessionOpen`), state version, code hash and request/issue times, failed attempts (max 5), pending passkey, pending TOTP secret (encrypted) with its own attempts and confirmation, 15-minute expiry. Deleted on completion, cancel, exhaustion, regeneration or purge; abandoned rows never touch the account. |
| Device session | Server-side row: hash of the cookie value, browser and system description, sign-in, last use (written at most every 5 minutes), idle and absolute expiry; current one labeled "this device". |
| Sign-in challenge | The 5-minute partial sign-in between the passkey and the TOTP code, with its remaining attempts. |
| Account e-mail change | One pending or confirmed change per account: new address, old address (for the notice), code hash, failed attempts (max 5), 15-minute expiry, state; confirmed rows are kept two hours so the old-address notice can be retried, then purged. Deleted on cancel, exhaustion, replacement or account deletion. |
| Passkey challenge | Hash of an issued sign-in or grant assertion challenge; consumed once. |
| Sensitive-operation grant | Single-use authorization for one action on one resource of one account (organization when applicable), with state, attempts and a 5-minute expiry. |
| TOTP code use | Record that a code was accepted for an account, so it cannot be replayed inside its window. |
| Organization | Name (null until configured), `NormalizedName` (case-insensitive unique key, filtered unique index), optional logo (`LogoObjectId`, `LogoContentType`; the bytes live in object storage), `ConfiguredAt` (set when the responsible person completes configuration), status (`NeedsConfiguration`, `Active`, `Suspended`) and a row version for `If-Match`. Suspended is set and cleared only by platform administrators (no `SuspendedAt`; the audit holds when and who); it preserves data, hides the organization from every member and keeps memberships and invitations for reactivation. The "preparing" state shown to platform administrators is derived from its database location, not stored. |
| Membership | Account + organization + role (Administrator or Member) + status (`Active`, `Blocked`, `Removed`). `CreatedAt` is the first time it existed and survives removal (historical attribution); `JoinedAt` is the latest acceptance; `BlockedAt` and `RemovedAt` are set by block and removal and cleared by unblock and restoration; `Version` is the `xmin` row version used for `If-Match`. A removed person keeps the row and is restored by a new accepted invitation. |
| Role and permission | Built-in Administrator and Member (the only roles today); custom roles with additive permissions per organization come later. |
| Invitation | Kind (installer, organization or member), target e-mail, organization (organization scope: an organization invitation always names the organization it administers and never grants platform administrator), roles, state (pending, accepted, revoked, expired), language, expiry (24 hours for both kinds, counted from sending and re-stamped when provisioning finishes), sent and accepted times, hash of the token (never the token); durable delivery. At most one pending installer invitation, at most one pending organization invitation per organization and, for the member kind, at most one pending invitation per organization and e-mail. A member invitation carries the Administrator or Member role (never platform administrator) and is valid 24 hours by default (`Invitations:MemberValidity`); an unused expired one stays listed as Expired. Resend and change of e-mail revoke the row and create a new one. |
| Database location | Connection target for each organization database. The database name is `org_` plus the organization id as 32 lowercase hex digits; it carries the schema version and `LastMigratedAt` (null while the database is still being prepared) and the last provisioning failure. |
| Audit entry | Who did what, when, in which organization context (including platform administrators entering an organization); a client address only as a keyed hash. |
| Installation secret | Single row with the random key that hashes client addresses for audit entries; created once by bootstrap, never exposed. |
| Data Protection key | Key ring for cookies, kept in the platform database (ADR 0022). |
| Idempotency receipt | Binds a logical creation or sensitive request to actor, organization, operation and content; never stores raw recovery keys. |

## Organization database (one per organization, common model)

Business data of the organization's features. The foundation ships the common model and migration lineage;
adopters add their features here.

## Object storage

Account photos and organization logos in one private bucket (default `aspiready`), keyed per account
(`accounts/{accountId}/photo/{objectId}`) and per organization (`orgs/{organizationId}/logo/{objectId}`); logos are PNG, JPEG or WebP up to 1 MiB, never served through presigned
URLs, and replaced objects are deleted by the Worker after the change commits. Placeholders with initials when
absent or unavailable.
