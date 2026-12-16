# Landing and the app, admin and account shells

Delivered 2026-12-16 · `tailor-add-feature`

## Problem

Every signed-in page was a centered panel with no navigation. People landed on Account → Profile after sign-in,
reached the platform pages through a provisional link in Security, switched organizations through the list page
and saw a language selector on pages where it changed only the local locale. `/` had no public page. Adopters of
the template had no place to add their own pages to a menu.

## Solution

A public landing at `/` with Sign in as the only action (accounts are created by invitation). After sign-in, a
destination rule picks the right place. Organization pages, the account area and the no-organization page live in
an app shell: a collapsible sidebar plus a top bar with the organization switcher, a quick appearance toggle and
the avatar menu. `/platform` lives in an admin shell with a Plum badge and "Back to app". Sidebar items come from a
navigation registry that features fill through `provideNavigation(...)` (ADR 0026). Signed-out pages keep the
centered panel with the language selector and the appearance toggle centered under the card. Signed-in pages
have no language selector; the language changes only in Account → Preferences.

## Flow

1. `/` shows the landing to signed-out people: logo, headline, lede, **Sign in**, the note "Accounts are created
   by invitation." and the Ready Peak framing an app-shell miniature. The check strokes in once per page load and
   is drawn at once under reduced motion. Under 768 px a menu button opens a bottom sheet with Sign in, language
   and appearance. The page fits one viewport and scrolls only when the content cannot fit (zoom, short windows).
2. Signed-in people on `/` and after sign-in go to: a valid internal `returnUrl`; else an administered organization
   needing configuration; else the last used organization in this browser, if still listed and active; else the
   only active organization; else `/organizations` (several, or none). Platform administrators without an
   organization go to `/platform/organizations`.
3. `/organizations/:organizationId` is the organization overview: the name with its logo and one card that
   explains the page to adopters. Visiting any organization page records it as the last used organization.
4. The sidebar is 264 px and collapses to 76 px at ≥ 1024 px (the choice persists); under 1024 px it is a modal
   drawer. Items are Overview, Members and Settings (Administrators only). On `/organizations` without an
   organization in context the sidebar shows Organizations.
5. The switcher lists the active organizations with role and "All organizations". Choosing one keeps the current
   section when that organization shows it, otherwise opens its overview. Long names are truncated and the list
   scrolls.
6. The avatar menu shows name, e-mail, Profile, Preferences, Security, Platform administration (platform
   administrators only) and Sign out. The appearance toggle cycles System → Light → Dark and saves on the account.
7. The account area (`/account/profile`, `/preferences`, `/security`) renders in the app shell with the tabs; its
   sidebar shows the last used organization's items.
8. A person whose memberships were all removed or blocked, or whose organizations are suspended, still signs in
   (business rule 8) and sees "You're not part of any organization yet" on `/organizations`.

## Acceptance criteria

| # | Criterion | Tests |
|---|---|---|
| AC1 | The landing at `/` (every locale) shows logo, headline, lede, Sign in as the only primary action, the invitation note and the Ready Peak; the check strokes in once per load and is drawn under reduced motion; no Create account; language (multi mode) and appearance in the top bar ≥ 768 px. It fits one viewport at 390, 768, 1024 and 1440 px and scrolls vertically only when its content cannot fit. | `landing-page.spec.ts`; `ready-peak.spec.ts`; e2e `landing/landing.spec.ts`; `visual/landing-screens.spec.ts` |
| AC2 | Under 768 px the menu button opens a sheet with Sign in, language and appearance; focus moves in and is trapped, Escape or Close dismisses it and focus returns to the button; the hero Sign in is full width. | `landing-menu-sheet.spec.ts`; e2e `landing/landing.spec.ts` |
| AC3 | After sign-in and on `/` when signed in, the destination follows flow step 2; external, protocol-relative, backslash and control-character `returnUrl` values are ignored. | `signed-in-destination.spec.ts`; `last-organization.spec.ts`; `return-url.spec.ts`; `landing-guard.spec.ts`; `sign-in-page.spec.ts`; e2e `shell/signed-in-destination.spec.ts` |
| AC4 | The organization overview shows name, logo and the explanatory card, Overview first and active, records the last used organization; `403`/`404` returns to My organizations with the access notice. | `organization-overview-page.spec.ts`; e2e `shell/app-shell.spec.ts` |
| AC5 | Sidebar 264/76 px with tooltips and accessible names when collapsed, persisted; under 1024 px a modal drawer with focus trap, Escape, backdrop, focus return and close on navigation; transitions removed under reduced motion. | `sidebar.spec.ts`; `sidebar-state.spec.ts`; `app-shell.spec.ts`; e2e `shell/app-shell.spec.ts` |
| AC6 | Sidebar items come only from `provideNavigation(...)`, sorted by `order`, filtered by each item's visibility signal, the active one `aria-current="page"`; Settings only for Administrators. | `navigation.spec.ts`; `provide-navigation.spec.ts`; `organizations.navigation.spec.ts`; e2e `shell/app-shell.spec.ts` |
| AC7 | The switcher lists active organizations with role plus "All organizations"; switching keeps the section when visible (member detail maps to Members), else opens the overview; absent in the admin shell. | `organization-switcher.spec.ts`; `section-target.spec.ts`; e2e `shell/app-shell.spec.ts` |
| AC8 | The appearance toggle cycles and saves (restoring the previous choice on failure) with a name that states current and next; the avatar menu has the entries of flow step 6; name and photo changes show without reload. | `appearance-toggle.spec.ts`; `account-appearance.spec.ts`; `account-menu.spec.ts`; `current-account.spec.ts`; `sign-out.spec.ts`; e2e `shell/app-shell.spec.ts`; `accounts/appearance.spec.ts` |
| AC9 | No language selector on any signed-in page or on organization configuration. | `members-page.spec.ts`; `organizations-page.spec.ts`; `platform-*-page.spec.ts`; e2e `shell/app-shell.spec.ts` |
| AC10 | `/platform/*` renders in the admin shell (Plum badge, Plum line, no switcher, Back to app, toggle, avatar menu; Organizations and Accounts from the registry); `app-platform-header` is gone; a revoked administrator sees the forbidden page. | `admin-shell.spec.ts`; `platform.navigation.spec.ts`; e2e `shell/admin-shell.spec.ts`; `platform/*.spec.ts` |
| AC11 | The account area renders in the app shell with title "Account" and the tabs; Security has no Platform section. | `account-area-page.spec.ts`; `security-page.spec.ts`; e2e `shell/app-shell.spec.ts` |
| AC12 | Signed-out pages keep the centered panel with language and appearance centered under the card; organization configuration keeps the panel without a language selector. | `signed-out-controls.spec.ts`; `account-panel.spec.ts`; `visual/account-screens.spec.ts`; `visual/recovery-screens.spec.ts` |
| AC13 | The registry is documented for adopters (README "Add navigation items") and recorded in ADR 0026. | review of `README.md` and ADR 0026 |
| AC14 | Every new or moved screen exists in en, pt-BR and es, uses existing tokens, passes axe WCAG 2.2 AA in light and dark at 390, 768, 1024 and 1440 px, is keyboard operable with visible focus, has "Skip to content" as the first tab stop and a localized page title. | `skip-link.spec.ts`; e2e `shell/keyboard.spec.ts`; `visual/shell-screens.spec.ts`; `visual/landing-screens.spec.ts`; `ng build --localize` |

AC1 was relaxed during review: a landing that never scrolls breaks WCAG 1.4.10 (reflow) at 400 % zoom.

## Threats and mitigations

| Threat | Mitigation | Tests |
|---|---|---|
| Open redirect through `returnUrl` | `toReturnUrl` accepts only a single leading `/`, no backslashes or control characters; destinations are router commands from server ids | `return-url.spec.ts`; `signed-in-destination.spec.ts` |
| Tampering with the stored last organization | UUID format checked on read and validated against the server list before use | `last-organization.spec.ts` |
| Information disclosure: stale account or organizations after a `401` or sign-out | `SessionReset` clears the caches from the interceptor, Sign out and the destination resolver; open dialogs close before the redirect | `sign-out.spec.ts`; `authentication-redirect-interceptor.spec.ts` |
| Elevation of privilege through hidden or shown menu items | Visibility is presentation only; every API route keeps its server authorization (platform rule 14j, membership checks) | existing backend authorization tests; e2e `shell/admin-shell.spec.ts` |

Local storage holds only `aspiready-organization` (an id) and `aspiready-sidebar`; no personal data.

## Modules

- **Web**: `core/navigation` (registry, context, destination, last organization, section target), `core/layout`
  (`shell-frame`, `app-shell`, `admin-shell`, `sidebar`, `top-bar`, `organization-switcher`, `account-menu`,
  `skip-link`), `core/session` (`current-account`, `my-organizations`, `session-reset`), `core/auth/sign-out`,
  `core/account-preferences/account-appearance`, `features/landing`, `features/organizations/overview`,
  `organizations.navigation.ts`, `platform.navigation.ts`, `shared/{shell-page, appearance-toggle,
  signed-out-controls, brand-mark, member-role}`. `features/platform/platform-header` was removed.
- **Core, Api, Worker**: unchanged.

## Data changes

None. No schema, endpoint, configuration or dependency change.

## Decisions during execution and review

- The no-organization page is the `/organizations` empty state, not a new route; its sidebar shows a global
  Organizations item (`NavigationItem.global`).
- `NavigationItem.matches` keeps an item active under other path prefixes (Members under `invitations`).
- Organization configuration stays outside the shells; after configuring, and after accepting a member invitation,
  people land on the organization overview.
- The authentication redirect interceptor imports `MatDialog` lazily to keep the initial bundle under budget
  (about 395 kB of 500 kB).
- The bottom sheet's enter and exit timing stays Material's default; aligning it to the motion tokens was not simple.
- Screen approval saw English, light, 1440 px only; the visual review covered every width, theme and locale.
