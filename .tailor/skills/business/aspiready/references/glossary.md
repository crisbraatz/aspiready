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
| Recovery session | A restricted session that only allows registering a new passkey and reconfiguring enabled TOTP. |
| Sensitive operation | An action that requires a recent single-use grant bound to actor, organization (when applicable), action and resource. |
| Grant | The single-use authorization produced by a fresh passkey (plus TOTP when enabled) ceremony for a sensitive operation. |
| Invitation | A durable, restartable offer to join an organization (or to administer the platform and the initial organization). |
| Installer | The configured e-mail that receives the bootstrap invitation. |
| Organization context | The organization selected in a browser tab; each tab keeps its own, authorized by the server on every request. |
| Database location | The platform record that tells where an organization's database lives. |
| Localization mode | `multi` (browser detection among en, pt-BR, es, fallback en, persisted preference) or `single` (one forced language, no detection). Default: `multi`. |
| Appearance | System, Light or Dark theme preference. |
| Single-organization mode | `Organizations:AllowMultiple = false`: public sign-up joins the configured organization as Member. |
| Multi-organization mode | `Organizations:AllowMultiple = true`: members join by invitation. |
