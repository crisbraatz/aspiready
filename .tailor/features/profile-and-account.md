# Profile and account: name, photo, preferences, e-mail change and account deletion

Delivered 2026-12-14 · `tailor-add-feature`

## Problem

People could manage their security (passkeys, TOTP, sessions, recovery key) but not themselves. Nobody could fix
their name, add a photo, keep a language or theme across devices, move the account to another e-mail address or
leave the platform. Every one of those needed an administrator or a database edit.

## Solution

The account area becomes three tabs: Profile, Preferences and Security. In Profile, people rename themselves, upload,
replace or remove a photo, change their e-mail address through a sensitive grant and a code sent to the new address,
and delete their own account from a danger zone. Preferences keep the language and the appearance on the account, so
they follow the person to every device. Deletion is immediate and irreversible. It is refused while the person is
the last administrator of the platform or of an organization. It erases every personal datum and leaves an
anonymous `Deleted` tombstone, so ids in the audit and history still resolve.

## Flow

1. `/account` opens Profile. The tabs Profile, Preferences and Security (`mat-tab-nav-bar`) are provisional until the
   account shell exists; the routes stay when the tabs become sidebar items.
2. **Name**: a field with Save, the same rules as at account creation (trimmed, inner whitespace collapsed, 1 to 100
   characters after collapsing), `If-Match` on `ProfileVersion`, audited.
3. **Photo**: chosen through the shared image funnel (any image the browser opens becomes PNG, JPEG or WebP up to
   1 MiB, redrawn on a canvas without metadata). It is shown in a circle with a center crop. The server checks the
   type by leading bytes and stores it at `accounts/{accountId:N}/photo/{objectId:N}`. Replacing or removing it lets
   the Worker delete the previous object after the commit. Initials appear when there is no photo or storage is down.
4. **Who sees a photo**: the person; active colleagues who share an Active organization; that organization's
   administrators for its blocked members; and platform administrators. Everyone else gets the same `404` as an unknown id.
5. **Language** (Preferences, `multi` mode only): saved on the account; the app reloads into that locale build on
   the same page. In `single` mode the card is hidden and only the configured language is accepted.
6. **Appearance**: System (default), Light or Dark, applied live and saved on the account and in `localStorage`;
   `public/appearance.js` applies it before first paint (the CSP forbids inline scripts). System follows the
   operating system live. Language changes inside the account happen only in Preferences.
7. **Sign-in on another device**: sign-in, sign-in code and recovery completion return the account's language and
   appearance, which win over the local ones (recovery completion applies the language on the next load, because the
   recovery key lives only in memory).
8. **E-mail change**: "Change e-mail" asks for a sensitive grant (passkey, plus TOTP when enabled), then the new
   address. The answer is the same `202` for any address. The Worker sends a free address a 6-digit code (15 minutes,
   single use, 5 attempts, resend after 60 s) and a taken address only an "already has an account" notice. A correct
   code changes and confirms the address under the account row lock, ends ongoing recoveries and is audited without
   addresses. The old address then gets a notice with the UTC time and the support contacts, and no link. Sessions,
   passkeys, TOTP, the recovery key and memberships stay. Closing the dialog cancels the pending change.
9. **Account deletion**: the danger zone opens a dialog. Blockers come first: the person is the only active platform
   administrator, or the only active Administrator of an organization in any status. The dialog lists them with
   links to resolve them. Without blockers it shows the consequences, asks for a sensitive grant and asks the person
   to type their own e-mail. Deletion then erases credentials, sessions, challenges, grants, recoveries, e-mail
   changes, the platform administrator row and the photo. Memberships become `Removed` and accepted invitations lose
   their address. The account becomes an anonymous `Deleted` tombstone with its security stamp rotated. Before the
   address is cleared, a confirmation e-mail is queued to it, and each organization's active administrators get a
   "member deleted their account" notice. The person lands on sign-in with a notice. The address is free again: a
   new invitation creates a new account.
10. Deleted accounts never appear in Platform → Accounts (list or detail) and cannot sign in, recover, get grants or
    be changed. "Deleted account" is the label for a tombstone wherever history refers to it; no screen lists
    tombstones today.

## Acceptance criteria

| # | Criterion | Tests |
|---|---|---|
| AC1 | Given a signed-in person, when they open `/account`, then Profile opens with the tabs Profile, Preferences and Security. | `account-area-page.spec.ts`; `account.routes.spec.ts`; e2e `accounts/profile.spec.ts` |
| AC2 | Given Profile, when a valid name is saved, then it is stored with `If-Match` and audited; a stale version answers `412` and the page reloads with a localized notice. | `Features/Accounts/Profile/ChangeName/ChangeNameTests.cs`; `profile-page.spec.ts` |
| AC3 | Given Profile, when a photo is uploaded, replaced or removed through the image funnel, then the backend accepts only PNG, JPEG or WebP up to 1 MiB by leading bytes, the Worker deletes the old object, and initials show without a photo or with storage down. | `Profile/Photo/UploadAccountPhoto/UploadAccountPhotoTests.cs`; `RemoveAccountPhotoTests.cs`; `DeletePhotoObjectTests.cs`; `ImageFormatTests.cs`; `photo-picker.spec.ts`; e2e `accounts/profile-photo.spec.ts` |
| AC4 | Given someone's photo, when a colleague of a shared Active organization or a platform administrator asks for it, then it is served with the verified type, `Content-Length`, `nosniff`, a sandbox CSP and an immutable private cache; anyone else gets `404`. | `Profile/Photo/GetAccountPhoto/GetAccountPhotoTests.cs`; `member-row.spec.ts`; e2e `accounts/profile-photo.spec.ts` |
| AC5 | Given Preferences in `multi` mode, when another language is chosen, then it is saved on the account and the app reloads into that locale on the same page; in `single` mode the card is hidden. | `Preferences/ChangeLanguage/ChangeLanguageTests.cs`; `preferences-page.spec.ts`; e2e `accounts/preferences.spec.ts` |
| AC6 | Given Preferences, when System, Light or Dark is chosen, then the appearance changes at once, is saved on the account and locally, and there is no wrong-theme flash; System follows the OS live. | `Preferences/ChangeAppearance/ChangeAppearanceTests.cs`; `appearance.spec.ts`; `brand-logo.spec.ts`; e2e `accounts/appearance.spec.ts` |
| AC7 | Given a new device, when the person signs in, then the account's language and appearance win over the local ones. | `SignInWithPasskeyTests.cs`; `VerifySignInCodeTests.cs`; `CompleteRecoveryTests.cs`; `signed-in-preferences.spec.ts`; e2e `accounts/appearance.spec.ts` |
| AC8 | Given "Change e-mail", when the grant is completed and an address is entered, then the answer is identical for free and taken addresses; a free address gets the code and a taken one only the "already has an account" notice. | `Email/RequestEmailChange/RequestEmailChangeTests.cs`; `SendEmailChangeCodeHandlerTests.cs`; `change-email-dialog.spec.ts`; e2e `accounts/email-change.spec.ts` |
| AC9 | Given the code, when it is correct within 15 minutes, then the e-mail is changed and confirmed, ongoing recovery ends and the old address gets the notice with support contacts; 5 wrong attempts, expiry or reuse are refused. | `ConfirmEmailChangeTests.cs`; `SendEmailChangedNoticeHandlerTests.cs`; `EmailChangedNoticeComposerTests.cs`; e2e `accounts/email-change.spec.ts` |
| AC10 | Given a completed e-mail change, then sessions, passkeys, TOTP, the recovery key and memberships are unchanged. | `ConfirmEmailChangeTests.cs`; e2e `accounts/email-change.spec.ts` |
| AC11 | Given the person is the only active platform administrator or the only active Administrator of an organization, when they try to delete the account, then it is refused with the list of blockers and links to resolve them. | `Deletion/GetAccountDeletion/GetAccountDeletionTests.cs`; `DeleteAccountTests.cs`; `delete-account-dialog.spec.ts`; e2e `accounts/account-deletion.spec.ts` |
| AC12 | Given no blockers, when the grant is completed and the own e-mail typed, then the account becomes an anonymous `Deleted` tombstone with every credential, session and the photo erased, memberships `Removed`, administrators notified, a confirmation e-mail sent and the person on sign-in with a notice; the address can be invited again. | `DeleteAccountTests.cs`; `SendAccountDeletedEmailHandlerTests.cs`; `MembershipNotificationEmailComposerTests.cs`; `AcceptMemberInvitationTests.cs`; e2e `accounts/account-deletion.spec.ts` |
| AC13 | Given a deleted account, then it cannot sign in, recover, get grants or be changed, it never appears in Platform → Accounts (list or detail `404`), and "Deleted account" is its label wherever history refers to it. | `DeletedAccountLockoutTests.cs`; `ListPlatformAccountsTests.cs`; `GetPlatformAccountTests.cs`; e2e `accounts/account-deletion.spec.ts` |
| AC14 | Given each operation, then per-account Valkey limits apply (`429` with `Retry-After`; `503` with Valkey down), and logs, traces and audit hold no names, e-mails, object keys or codes. | `AccountRateLimitTests.cs`; `RateLimitingOptionsTests.cs`; `AntiforgeryTests.cs`; `ProfilePrivacyTests.cs` |
| AC15 | Given every new screen and e-mail, then it exists in en, pt-BR and es, follows `.tailor/design.md` with existing tokens and passes axe WCAG 2.2 AA in light and dark at 390, 768, 1024 and 1440 px. | e2e `visual/profile-screens.spec.ts`; `accounts/profile-language.spec.ts`; composer tests in three languages |

AC13 was narrowed at screen approval: the plan had listed tombstones in Platform → Accounts with a Deleted filter,
which showed nothing useful and let anyone cross-reference a person who asked to be erased.

## Threats and mitigations

| Threat | Mitigation | Tests |
|---|---|---|
| Spoofing: a hijacked session changes the e-mail or deletes the account | Single-use sensitive grant (passkey plus TOTP) consumed last; old-address notice; typed e-mail for deletion | `RequestEmailChangeTests.cs`; `DeleteAccountTests.cs`; `SendEmailChangedNoticeHandlerTests.cs` |
| Tampering: two last administrators delete at once | Lock order `PlatformAdministratorLock` → `MembershipLock` per organization ascending → `AccountRowLock`; blockers rechecked under the locks | `AccountDeletionConcurrencyTests.cs` |
| Tampering: two accounts claim the same new address | Unique `UserNameIndex`, one winner, the loser gets `409 emailChange.unavailable` | `EmailChangeConcurrencyTests.cs` |
| Repudiation | Audit in the same transaction with ids and a hashed client address only | handler tests; `ProfilePrivacyTests.cs` |
| Information disclosure: address enumeration through e-mail change | Identical `202` and work; only the mailbox learns the address is taken; the per-address budget is spent only after the grant is valid | `RequestEmailChangeTests.cs` |
| Information disclosure: photo IDOR or XSS | Relation check per request with identical `404`; type by leading bytes; SVG never reaches the server; `nosniff`, sandbox CSP | `GetAccountPhotoTests.cs`; `UploadAccountPhotoTests.cs` |
| Information disclosure: personal data left after deletion | Row-by-row erasure; tombstones hidden from platform views; object keys removed from HTTP client spans (`url.full` keeps only scheme and host) | `DeleteAccountTests.cs`; `ListPlatformAccountsTests.cs`; `ProfilePrivacyTests.cs` |
| Denial of service: code brute force, e-mail spam, slow uploads | 5 attempts per code; per-account and per-address limits; upload body read and size-checked in the endpoint before any lock | `ConfirmEmailChangeTests.cs`; `AccountRateLimitTests.cs`; `UploadAccountPhotoTests.cs` |
| Elevation of privilege: a tombstone reused | Sessions and grants deleted; `Deleted` refused everywhere; profile handlers require `Active`; a freed address creates a fresh account | `DeletedAccountLockoutTests.cs` |

### Residual risks

- A removed photo can stay in a viewer's browser cache because of the immutable cache.
- An orphaned photo object can remain if the commit fails after the upload (Next steps).
- A pending invitation to an address without an account can be claimed through an e-mail change by whoever controls
  that mailbox; the invitation then fails as invalid when accepted. Nothing leaks.
- The deletion confirmation e-mail holds the address in the message queue until delivered (or in failed messages).

## Modules

- **Core**: `Features/Accounts/{Profile/{GetProfile, ChangeName, Photo/{UploadAccountPhoto, RemoveAccountPhoto,
  GetAccountPhoto, DeletePhotoObject}}, Preferences/{ChangeLanguage, ChangeAppearance}, Email/{RequestEmailChange,
  ResendEmailChangeCode, CancelEmailChange, ConfirmEmailChange, SendEmailChangeCode, SendEmailChangedNotice},
  Deletion/{GetAccountDeletion, DeleteAccount, SendAccountDeletedEmail}}`, `AccountNameRules`,
  `SecurityNoticeComposer`, `Common/Images/{ImageFormat, ImageContent}`, `Common/Text/Whitespace`,
  `Platform/Support/SupportContactLines`.
- **Api**: the matching endpoints under `Features/Accounts/...`, a new `/api/accounts` group for photo delivery,
  rate-limit policies, problem codes.
- **Worker**: e-mail change and account deletion e-mail listeners, photo cleanup on the existing cleanup queue.
- **Web**: `features/accounts/{account-area-page, profile, preferences}`, `shared/{photo-picker, name-form,
  brand-logo, account-photo}`, `core/{appearance, account-preferences}`, `public/appearance.js`.

## Data changes

Platform database, additive. Migration `20261214131014_ProfileAndAccount`:

- `AspNetUsers`: `Appearance` (text, default `System`), `PhotoObjectId` and `PhotoContentType` (nullable),
  `ProfileVersion` (integer, the `If-Match` version of the profile, separate from the row version that session writes
  touch) and `DeletedAt` (nullable).
- `AccountStatus` gains `Deleted` (text column, no schema change).
- New table `AccountEmailChanges` (pending and confirmed changes, code hash, attempts, expiry; confirmed rows are kept
  two hours so the old-address notice can be retried) with indexes on `AccountId` and `ExpiresAt`.

Nothing is backfilled; existing accounts start with System appearance and no photo.

## API, configuration and i18n

| Method and path | Purpose | Rate limit |
|---|---|---|
| `GET /api/account/profile` | Name, e-mail, `accountId`, `version`, `photoVersion`, language, appearance | none |
| `PUT /api/account/name` | Rename, `If-Match` | `ProfileChanges` (30 / 15 min) |
| `PUT` / `DELETE /api/account/photo` | Upload raw image / remove, `If-Match` | `PhotoUploads` (20 / 15 min) / `ProfileChanges` |
| `GET /api/accounts/{accountId}/photo?v=` | Photo bytes | none |
| `PUT /api/account/language`, `PUT /api/account/appearance` | Preferences (last write wins) | `ProfileChanges` |
| `POST /api/account/email-change`, `POST …/resend` | Request or resend, identical `202` | `EmailChangeRequests` (5 / 1 h); `EmailChangeEmail` (3 / 1 h per address) |
| `POST /api/account/email-change/confirmation` | Confirm with the code | `EmailChangeVerification` (10 / 15 min) |
| `DELETE /api/account/email-change` | Cancel | none |
| `GET /api/account/deletion`, `DELETE /api/account` | Blockers; delete | `AccountDeletion` (5 / 15 min) |

Sign-in, sign-in code (now `200` with a body instead of `204`) and recovery completion return `language` and
`appearance`. Member and platform account responses carry `photoVersion`. New queues: `email-change-email` and
`account-deletion-email`. The Worker now receives `Support__*`. Limits are documented in `docs/deploy.md`. Every
string and e-mail exists in en, pt-BR and es.

## Decisions during execution and review

- .NET was patched to 10.0.16 / SDK 10.0.405 in a separate commit, because NuGet audit started failing the restore
  on two ASP.NET Core advisories (GHSA-fq9x-gv3c-8fxr, GHSA-47j5-f64q-w7xc).
- A new e-mail change request is refused (`429`, `Retry-After: 5`) while the previous change's old-address notice is
  still waiting to be sent, so the notice is never lost.
- An address taken between request and confirmation answers `409` and the grant must be redone.
- A pending e-mail change is dropped on account deletion.
- Deletion always takes the platform administrator lock first, so a platform grant racing a deletion cannot deadlock.
- Dialogs stay floating under 768 px like the existing dialogs (the plan had suggested full screen).
- The language selector was removed from the Security tab; it remains on public pages and, for now, on the
  signed-in Members and Platform pages (Next steps).
- Shared helpers extracted instead of copied: `name-form` (account and organization names), `ImageContent`
  (bounded body read for photo and logo), `Whitespace.Collapse`, `SecurityNoticeComposer`.

## Later changes

- 2026-12-16, [landing and shells](landing-and-shells.md): the account tabs now render inside the app shell, and the signed-in destination follows the landing-and-shells rule instead of Account → Profile.
