# Glossary

| Term | Meaning |
|---|---|
| Platform | The whole aspiready installation: accounts, organizations and platform administration. |
| Platform administrator | Account with full authority over the platform. There are one or more, all equal. |
| Blocked account | An account a platform administrator blocked: no sessions, no sign-in and no recovery (both answer like an unknown account); memberships stay and return with Unblock. |
| Suspended organization | An organization a platform administrator suspended: invisible and unreachable for every member, administrators included, with data, memberships and invitations kept until Reactivate. |
| Last access | The last time an account signed in or used a session, shown on Platform → Accounts ("Never" when none). |
| Organization | A tenant. Owns its own business database and its members. |
| Initial organization | The organization created by bootstrap, starting in `NeedsConfiguration`. |
| Responsible person | The e-mail a platform administrator names when creating an organization (or the installer for the initial one). Accepting the organization invitation makes them its administrator; they configure the organization (name, optional logo) once. |
| Platform organizations | The platform-administrator page (Account → Security → Platform → Organizations) that lists every organization with status, responsible e-mail while pending, creation date and database name, and creates organizations and manages their pending invitation. |
| Organization status | `Preparing` (database not ready, derived), `NeedsConfiguration`, `Active` or `Suspended`. |
| Image funnel | The browser-side step that turns any image the browser can open into PNG, JPEG or WebP within 1 MiB and 4096 px before upload (SVG, GIF and BMP become PNG; HEIC, AVIF and others become JPEG), always redrawn without metadata; the backend only accepts those three formats. |
| Organization database name | `org_` plus the organization id as 32 lowercase hex digits; shown with a Copy button on Platform organizations. |
| Organization invitation | The invitation a platform administrator sends to the responsible person: Administrator of one organization, valid 24 hours, usable once, replaced by a resend or a change of e-mail. |
| Organization administrator | Member with full authority inside one organization. There are one or more, all equal. |
| Member | Account with an Active membership in an organization and the Member role (or Administrator). Every member sees the other active members' name, e-mail, role and joined date; only administrators manage. |
| Administrator | Short for organization administrator: a member with the Administrator role. Invites, changes roles, blocks, unblocks and removes members, and sees pending invitations and the Blocked section. |
| Member invitation | The invitation an organization administrator sends to an e-mail with the role Administrator or Member; valid 24 hours, usable once, replaced by a resend or a change of e-mail. Separate from the organization invitation sent to the responsible person. |
| Pending invitation | A member invitation not yet accepted, cancelled or replaced; listed to administrators 20 per page, newest first. |
| Expired | The chip on a pending invitation whose 24 hours passed unused; it stays listed and can be resent, changed or cancelled. |
| Blocked | A membership status: the person stays in the organization but has no access, listed only to administrators in the Blocked section, and returns with Unblock. |
| Removed | A membership status: the person left the organization's lists and access but keeps account and history; a new accepted invitation restores them. |
| Members page | `/organizations/{organizationId}/members`, where members are listed, details open, and where accepting a member invitation lands. |
| Custom role | Organization-defined role whose permissions add to the Member baseline. |
| Membership | The association between an account and an organization, with roles and an access status. |
| Account | A person's identity, valid across every organization they belong to. |
| Passkey | WebAuthn credential with user verification; the only primary sign-in factor. An account may have many. |
| TOTP | Optional time-based one-time password, required after the passkey when enabled. |
| Recovery key | The single active secret per account, stored as a hash and shown only on creation or regeneration. |
| Partial sign-in | The short state after a valid passkey when TOTP is enabled; it only allows entering the code. |
| Device session | One signed-in browser, kept on the server and listed in Account → Security. |
| Recovery | The flow that restores access after losing every passkey: e-mail code plus recovery key, then a new passkey (and TOTP when enabled). |
| Recovery code | The 6-digit code e-mailed to start a recovery; valid 15 minutes, single use, replaced by a resend. |
| Recovery proof | The e-mail code and the recovery key submitted together; both are required. |
| Recovery session | The 15-minute restricted session opened by a correct proof; it only allows registering a new passkey and reconfiguring enabled TOTP, and ends on completion, cancel or expiry. |
| Support contacts | The optional e-mail, URL and per-language message from configuration shown when recovery proof fails. |
| Sensitive operation | An action that requires a recent single-use grant bound to actor, organization (when applicable), action and resource. |
| Grant | The single-use authorization produced by a fresh passkey (plus TOTP when enabled) ceremony for a sensitive operation. |
| Invitation | A durable, restartable offer to join an organization (or to administer the platform and the initial organization). |
| Installer | The configured e-mail that receives the bootstrap invitation. |
| Installer invitation | The single invitation prepared by bootstrap for the installer e-mail; valid 24 hours, usable once, replaced by a new one when it expires before use. |
| Re-invite | The automatic preparation of a new installer invitation by a later bootstrap run when the previous one expired unused. |
| Invitation link | The address in the invitation e-mail; the token is in the fragment (after `#`) so it never reaches a server log or a referrer. |
| Installation secret | The random key created once by bootstrap that makes client address hashes in audit entries; never logged or shown. |
| Audit entry | An append-only record of who did what and when, with no personal data beyond the account and a hashed client address. |
| Recovery key acknowledgment | The person's confirmation, stored with its time, that they saved the recovery key shown once after account creation. |
| Organization context | The organization selected in a browser tab; each tab keeps its own, authorized by the server on every request. |
| Database location | The platform record that tells where an organization's database lives. |
| Localization mode | `multi` (browser detection among en, pt-BR, es, fallback en, persisted preference) or `single` (one forced language, no detection). Default: `multi`. |
| Appearance | System, Light or Dark theme preference, kept on the account. |
| Deleted account | The anonymous tombstone left by account deletion; shown as "Deleted account" wherever history refers to it. |
| E-mail change | Moving an account to a new address, proven by a code sent to it after a sensitive grant. |
| Single-organization mode | `Organizations:AllowMultiple = false` (the default): platform administrators cannot create more organizations. |
| Multi-organization mode | `Organizations:AllowMultiple = true`: platform administrators can create more organizations (local development and e2e run in this mode). |
