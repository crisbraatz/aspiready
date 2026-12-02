# Main entities

## Platform database

| Entity | Notes |
|---|---|
| Account | Profile (name, optional photo), e-mail (confirmed), status (active, blocked), language and appearance preferences. No password. |
| Passkey credential | Many per account; user verification required. |
| TOTP authenticator | Optional, one per account. |
| Recovery key | Exactly one active per account, hash only; the account also keeps when it was created and when the person confirmed saving it (acknowledgment). |
| Device session | Persistent per environment configuration; current one labeled "this device". |
| Organization | Name, optional logo, status (`NeedsConfiguration`, active, suspended). Suspension preserves data. |
| Membership | Account + organization + roles + access status. Historical attribution survives removal. |
| Role and permission | Built-in Administrator and Member, plus custom roles with additive permissions per organization. |
| Invitation | Kind (installer or organization), target e-mail, organization, roles, state (pending, accepted, revoked, expired), language, expiry (24 hours for the installer), sent and accepted times, hash of the token (never the token); durable delivery. At most one pending installer invitation. |
| Database location | Connection target for each organization database. |
| Audit entry | Who did what, when, in which organization context (including platform administrators entering an organization); a client address only as a keyed hash. |
| Installation secret | Single row with the random key that hashes client addresses for audit entries; created once by bootstrap, never exposed. |
| Data Protection key | Key ring for cookies, kept in the platform database (ADR 0022). |
| Idempotency receipt | Binds a logical creation or sensitive request to actor, organization, operation and content; never stores raw recovery keys. |

## Organization database (one per organization, common model)

Business data of the organization's features. The foundation ships the common model and migration lineage;
adopters add their features here.

## Object storage

Account photos and organization logos, keyed per organization; placeholders with initials when absent or
unavailable.
