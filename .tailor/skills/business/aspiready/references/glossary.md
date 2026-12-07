# Glossary

| Term | Meaning |
|---|---|
| Platform | The whole aspiready installation: accounts, organizations and platform administration. |
| Platform administrator | Account with full authority over the platform. There are one or more, all equal. |
| Organization | A tenant. Owns its own business database and its members. |
| Initial organization | The organization created by bootstrap, starting in `NeedsConfiguration`. |
| Organization administrator | Member with full authority inside one organization. There are one or more, all equal. |
| Member | Account associated with an organization with the minimum access role. |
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
| Appearance | System, Light or Dark theme preference. |
| Single-organization mode | `Organizations:AllowMultiple = false`: public sign-up joins the configured organization as Member. |
| Multi-organization mode | `Organizations:AllowMultiple = true`: members join by invitation. |
