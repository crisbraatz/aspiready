# Main entities

## Platform database

| Entity | Notes |
|---|---|
| Account | Profile (name, optional photo), e-mail (confirmed), status (active, blocked), language and appearance preferences. No password. |
| Passkey credential | Many per account; user verification required. |
| TOTP authenticator | Optional, one per account. |
| Recovery key | Exactly one active per account, hash only. |
| Device session | Persistent per environment configuration; current one labeled "this device". |
| Organization | Name, optional logo, status (`NeedsConfiguration`, active, suspended). Suspension preserves data. |
| Membership | Account + organization + roles + access status. Historical attribution survives removal. |
| Role and permission | Built-in Administrator and Member, plus custom roles with additive permissions per organization. |
| Invitation | Target e-mail, organization, roles, state, expiry; durable delivery. |
| Database location | Connection target for each organization database. |
| Audit entry | Who did what, when, in which organization context (including platform administrators entering an organization). |
| Idempotency receipt | Binds a logical creation or sensitive request to actor, organization, operation and content; never stores raw recovery keys. |

## Organization database (one per organization, common model)

Business data of the organization's features. The foundation ships the common model and migration lineage;
adopters add their features here.

## Object storage

Account photos and organization logos, keyed per organization; placeholders with initials when absent or
unavailable.
