# Design — aspiready

## References

- **Landing — Pocket (Tailwind Plus template)**: https://pocket.tailwindui.com
  What the user likes: a big, direct headline, generous whitespace, one accent color, a product mockup,
  subtle background graphics and one clear call to action. The user's adjustment: the landing has no
  scroll at all; it is a single viewport with only a strong navbar and a modern, creative hero, because
  aspiready is a template and only the main part matters. No alternating sections.
- **App and admin — TailAdmin**: https://demo.tailadmin.com
  What the user likes: light gray page background, white cards with about 16 px radius and thin borders,
  a collapsible sidebar, a clean top bar, a per-card actions menu, KPI cards with delta badges, light
  charts and tables, and a true dark theme. Recolored with the brand purple and Plus Jakarta Sans.
- Both are commercial templates: inspiration only. Never copy their code, markup, illustrations or assets.

## Brand

- **Name**: single-source product name in repo-root `product.json` (`{"name": "aspiready"}`), from which
  display, lower, UPPER, Title, `snake_case`, `kebab-case`, and `PascalCase` variants are generated for page
  titles, `index.html`, 3-language e-mails, and the TOTP issuer default.
- **Mark**: an angular capital A whose crossbar is a check mark. The wordmark highlights "re" (aspi-re-ady).
- **Files** (`brand/`, image assets only — no JSON or metadata files): `aspiready-logo-light.svg|png`,
  `aspiready-logo-dark.svg|png`, `aspiready-icon-light.svg|png`, `aspiready-icon-dark.svg|png`, and
  `aspiready.png` (1920×1080 Open Graph showcase on deep violet with a faint grid). Theme modes: `light-dark`.
  Angular serves logos directly from `brand/` via its assets configuration (no duplicate copy in `src/web/public/`).
  Platform icons are generated from the icon files (light on light surfaces, dark on dark surfaces).
- **Colors from the brand**: light ink `#240D43`, primary `#7118D6`, secondary `#4A2393`; dark ink
  `#F4E9FF`, primary `#BE86FF`, secondary `#D5B8FA`, background `#1E0F36`.
- **Typefaces**: Plus Jakarta Sans (UI, variable, SIL OFL) and JetBrains Mono (codes only, variable,
  SIL OFL), both self-hosted with the build; never loaded from a third-party CDN.

## Tokens

### Color (light / dark)

| Name | Role | Light | Dark | Material token |
|---|---|---|---|---|
| Ink | text, icons | `#240D43` | `#F4E9FF` | `on-surface` |
| Violet | primary actions, focus, active state | `#7118D6` | `#BE86FF` | `primary` |
| Plum / Lavender | secondary emphasis, admin marker | `#4A2393` | `#D5B8FA` | `secondary` |
| Canvas | page background | `#F6F4FA` | `#1E0F36` | `surface` |
| Surface | cards, sidebar, top bar | `#FFFFFF` | `#2A1A47` | `surface-container` |
| Line | card borders, dividers | `#E4DEEE` | `#3D2A62` | `outline-variant` |

Supporting values (derived, not brand colors):

| Name | Light | Dark | Use |
|---|---|---|---|
| Muted ink | `#5B4A78` | `#B7A6D1` | secondary text (`on-surface-variant`) |
| Control outline | `#8A7BA6` | `#8A7BA6` | input and control boundaries, ≥ 3:1 (`outline`) |
| On violet | `#FFFFFF` | `#1E0F36` | text on primary (`on-primary`) |
| On plum | `#FFFFFF` | `#1E0F36` | text on secondary (`on-secondary`) |
| Danger | `#B3261E` | `#FFB4AB` | errors (`error`) |
| Success | `#1B7F4B` | `#7DDBA3` | positive deltas, confirmations (custom `--color-success`) |

Contrast (WCAG 2.2): Ink on Canvas 15.9:1 (light) / 15.3:1 (dark); Violet on Canvas 6.9:1 / 6.8:1;
Muted ink on Surface 7.8:1 / 7.0:1; On violet on Violet 7.5:1 / 6.8:1; Danger on Surface 6.5:1 / 9.3:1;
Success on Surface 5.0:1 / 9.4:1; Control outline on Surface 3.8:1 / 4.0:1. Line is decorative only
(never the sole boundary of a control).

Source of truth: Angular Material system tokens (`--mat-sys-*`), pinned to these exact hex values with
`mat.theme-overrides` and `light-dark()`. Tailwind's `@theme` aliases them. Components and templates never
contain a hex value.

### Type

- **Plus Jakarta Sans** (variable 200–800): every UI text. Weights used: 400 body, 500 labels, 600 titles,
  700 page titles and KPI values, 800 landing display only.
- **JetBrains Mono** (variable): recovery keys, TOTP codes, identifiers. Never for labels or data captions.
- Scale (the classic typographic scale, in px): 12, 14, 16, 18, 21, 24, 36, 48, 60, 72.

| Role | Size / line height | Weight | Tracking |
|---|---|---|---|
| Display (landing hero) | `clamp(48px, 3rem + 2.5vw, 72px)` / 1.04 | 800 | -0.035em |
| Page title | 24 / 32 | 700 | -0.015em |
| Card title | 18 / 26 | 600 | -0.01em |
| Lede (landing) | 18 / 29 | 400 | 0 |
| Body (app) | 14 / 21 | 400 | 0 |
| Body (landing, account) | 16 / 25 | 400 | 0 |
| Label, button | 14 / 20 | 500 | 0 |
| Caption | 12 / 17 | 400 | 0.005em |
| KPI value | 36 / 40 | 700 | -0.02em, tabular numbers |
| Code (mono) | 16 / 24 | 500 | 0.06em |

Line length under 72 characters for running text; headlines 12–18 characters per line on the landing.
Sentence case everywhere; no all-caps labels.

### Spacing

4 px base: 4, 8, 12, 16, 20, 24, 32, 40, 48, 64, 96. Card padding 24 (20 under 768 px), gap between cards
24 (16 under 768 px), page gutter 24 (16 under 768 px), sidebar item height 40.

### Radii (hierarchy, not one value)

| Element | Radius |
|---|---|
| Inputs, buttons, chips, segmented controls | 10 px |
| Menus, popovers, tooltips, toasts | 12 px |
| Cards, sidebar panel, table containers | 16 px |
| Dialogs, hero mockup frame | 24 px |
| Avatars, badges, switches | full |

### Shadows

- Cards: none. A 1 px Line border separates them from the Canvas.
- Raised (menus, popovers): `0 12px 32px -12px rgb(36 13 67 / 0.22)`; dark: `0 12px 32px -12px rgb(0 0 0 / 0.55)`.
- Overlay (dialogs, mobile drawer): `0 24px 64px -16px rgb(36 13 67 / 0.32)`; dark: `0 24px 64px -16px rgb(0 0 0 / 0.65)`.
- Focus: 2 px Violet ring with 2 px offset in the Canvas color; never removed.

### Motion

| Token | Value | Use |
|---|---|---|
| fast | 120 ms | hover, press, toggles |
| base | 200 ms | menus, popovers, tabs |
| slow | 280 ms | sidebar collapse, drawer, dialog |
| signature | 900 ms | the check stroke on the landing, once per page load |
| standard easing | `cubic-bezier(0.2, 0, 0, 1)` | most transitions |
| enter easing | `cubic-bezier(0, 0, 0, 1)` | elements appearing |
| exit easing | `cubic-bezier(0.3, 0, 1, 1)` | elements leaving |

`prefers-reduced-motion: reduce` removes every non-essential transition; the check is shown drawn.

### Theme overrides

- Sidenav (the drawer and the shell container): square container, 264 px wide, Surface background, no
  divider, Overlay shadow, Canvas content background and the same scrim as dialogs; width and drawer
  transitions use the slow duration with the standard easing and are removed under reduced motion.
- Bottom sheet (landing menu): 24 px top radius, Surface background, Overlay shadow, same scrim as dialogs.
- Dialogs: 24 px radius, Surface background, Overlay shadow.

## Layout principles

- Left-aligned everywhere except the account sign-in panel, which is centered.
- Breakpoints 390, 768, 1024, 1440. Content max width 1440 px.
- Landing: exactly one viewport (`100dvh`), no footer, no sections below; it never scrolls at 390, 768, 1024 and 1440 px,
  and scrolls vertically (never sideways) only when the content cannot fit (zoom, landscape phone).
- App and admin: sidebar 264 px, collapsible to 76 px (icons only, each item keeps its name and a tooltip)
  at ≥ 1024 px; under 1024 px it becomes a modal drawer over the content. Top bar 64 px on the Surface with
  a bottom Line. The collapse choice is remembered per browser.
- Language is chosen on the landing and on signed-out pages. Signed-in top bars carry no language selector;
  language changes only in Account → Preferences.
- Pages: title row (page title left, one primary page action right), then a 12-column grid of cards.
  KPI rows may give the first card two columns; cards are not all the same size by default.
- Each card has at most one actions menu, top right. Tables live inside cards, without zebra stripes.
- Density: comfortable (Material density 0); tables may use -2.
- Light, dark and system schemes; system is the default; an explicit choice is remembered.

### Landing (1440, single viewport)

```
+------------------------------------------------------------------------------------+
| [A aspiready]                                          English v   (scheme)   Sign in |  64
|                                                                                    |
|   . . . . . . . . . . . . faint construction grid (Line, 48 px) . . . . . . . . . . |
|                                                        /\                          |
|   Headline, display, 2-3 lines,                       /  \     Ready Peak:         |
|   left aligned                                       /    \    the A chevron as    |
|                                                     /  v   \   1.5 px construction |
|   Lede, 18 px, up to 52 characters                 /  ----  \  lines; the check    |
|   per line                                        / | app  | \ strokes in once     |
|                                                  /  | shell|  \                    |
|   [ Sign in ]                                   /   | mock |   \                   |
|   Accounts are created by invitation.          +----+------+----+                  |
+------------------------------------------------------------------------------------+
```

Sign in is the only primary action: accounts are created by invitation, so the landing has no Create
account. The language control (a compact text button with a menu, shown only when the installation offers
more than one language) and the appearance toggle sit in the top bar from 768 px. Signed-in visitors who
open the landing are sent to their destination.

Under 768 px (390 shown): logo and a menu button; headline, lede and a full-width Sign in stacked; the peak
and mockup shrink behind the lower third and are cropped, never pushing the page into scroll. The menu
button opens a bottom sheet.

```
+--------------------------------------+     +--------------------------------------+
| [A aspiready]                  [=]   |     |  (dimmed landing)                    |
|                                      |     +--------------------------------------+
| Headline                             |     | Menu                          [x]    |
| Lede                                 |     | [            Sign in            ]    |
| [             Sign in            ]   |     | Language            English v        |
| Accounts are created by invitation.  |     | Appearance          (scheme)         |
|          peak + mockup, cropped      |     +--------------------------------------+
+--------------------------------------+       24 px top radius, Overlay shadow,
                                                focus trapped, Escape or Close dismisses
```

### App shell (signed in, organization workspace)

```
+------------+-----------------------------------------------------------------+
| [A aspiready]| [=]  [logo] Organization v                    (scheme) (avatar v) |  64
|------------+-----------------------------------------------------------------|
| nav item   |  Page title                                     [Primary action] |
| nav item   |                                                                  |
| nav item   |  +---------------------------+ +-------------+ +-------------+  |
|            |  | card (16 px, 1 px Line)   | | card        | | card        |  |
|            |  +---------------------------+ +-------------+ +-------------+  |
|            |  +------------------------------------------------------------+ |
|            |  | card with table                                     [...]  | |
|------------|  +------------------------------------------------------------+ |
| [<] collapse|                                                                 |
+------------+-----------------------------------------------------------------+
```

The top bar has no language selector. The avatar menu shows name and e-mail, Profile, Preferences, Security,
Platform administration (platform administrators only) and Sign out. The appearance toggle cycles System,
Light, Dark and saves the choice on the account. The organization switcher is the organization context; it
keeps the current section when the target organization has it and otherwise opens its Overview.

Navigation items come from features: each feature registers its items with `provideNavigation(...)` and the
sidebar renders them filtered by role (ADR 0026); the shells never list pages themselves.

Frame slots. `app-shell-frame` owns the whole viewport (`100dvh`): skip link first, sidenav container,
sidebar, top bar and one `<main id="main-content" tabindex="-1">` holding the router outlet. The app and
admin shells fill the top bar through `topBarStart` (switcher, or badge and Back to app), `topBarEnd`
(appearance toggle, avatar menu) and `belowTopBar` (the admin Plum line). Pages render inside the shell
page frame, a title row (page title left, optional primary action right) over the content. Pages never
render their own `main`, logo or language selector: there is exactly one `main` per page.

Organization overview (`/organizations/:organizationId`, the destination after sign-in):

```
+--------------+---------------------------------------------------------------------------+
| [A aspiready]| [logo] Acme Corp v                                     (scheme)  (avatar v) |  64
|--------------+---------------------------------------------------------------------------|
| > Overview   |  [logo] Acme Corp                                                         |
|   Members    |                                                                           |
|   Settings   |  +---------------------------------------------------------------------+  |
|              |  | Nothing here yet                                                    |  |
|              |  | This is the home of Acme Corp. Features built on aspiready add      |  |
|--------------|  | their pages here and in the sidebar.                                |  |
| [<] Collapse |  +---------------------------------------------------------------------+  |
+--------------+---------------------------------------------------------------------------+
```

The active item is Violet text on a Violet 8% tint, 40 px rows. The overview is one honest empty-state card
that explains the page to adopters; it never fakes KPIs. Under 1024 px the sidebar is a 264 px drawer opened
from the menu button in the top bar.

No-organization page (`/organizations` when the account has none; platform administrators get a secondary
link to platform administration):

```
+--------------+---------------------------------------------------------------------------+
| [A aspiready]| Choose an organization v                               (scheme)  (avatar v) |
|--------------+---------------------------------------------------------------------------|
|              |  Organizations                                                            |
|  (no items)  |  +---------------------------------------------------------------------+  |
|              |  | You're not part of any organization yet                             |  |
|              |  | An administrator of an organization can invite you. Open the link   |  |
|              |  | in the invitation e-mail to join.                                   |  |
|              |  | Go to platform administration   (platform administrators only)      |  |
|              |  +---------------------------------------------------------------------+  |
+--------------+---------------------------------------------------------------------------+
```

### Admin shell (platform administration)

```
+------------+-----------------------------------------------------------------+
| [A aspiready]| (Platform admin)  <- Back to app                (scheme) (avatar v) |
|============+=================================================================|  2 px Plum line
| Organizations|  Page title                                   [Primary action] |
| Accounts   |  cards and tables as in the app shell                            |
+------------+-----------------------------------------------------------------+
```

Same frame as the app; it is told apart by the Plum "Platform admin" badge, a 2 px Plum line under the
top bar and the absence of the organization switcher. "Back to app" returns to the last used
organization's overview (otherwise My organizations); under 768 px it is an icon with an accessible name.

### Account area

Signed out (sign in, passkey, TOTP, recovery):

```
+------------------------------------------------------------+
|                          Canvas                            |
|                     [A aspiready]                          |
|              +------------------------------+              |
|              | Title (24)                   |  max 440 px  |
|              | Body (16)                    |  16 px radius|
|              | [ field ]                    |              |
|              | [ Primary action           ] |              |
|              | Secondary link               |              |
|              +------------------------------+              |
|              Language v   (scheme)   (centered together)   |
+------------------------------------------------------------+
```

The language selector (when the installation offers more than one language) and the appearance toggle sit
together, centered under the card. Organization configuration, which is signed in, keeps the centered panel
without them.

Signed in (profile, preferences, security): inside the app shell; page title "Account", a horizontal tab bar
for the account sections, cards below, left aligned within the content width. The sidebar shows the last used
organization's items when it is still accessible.

## Signature

**The Ready Peak.** The A mark's chevron, drawn as large 1.5 px construction lines in Line and Violet over
a faint 48 px grid (the grid of the brand showcase), framing a static miniature of the app shell on the
landing. Its check mark strokes in once on load (900 ms, enter easing). It appears only on the landing
hero; the app, admin and account areas stay quiet and echo it only through the logo.

## Avoid

- A landing that scrolls, or alternating sections below the hero.
- Copying code, markup, illustrations or assets from Pocket or TailAdmin.
- Generic defaults: shadows under cards, one radius on everything, gradient washes or glows, ALL-CAPS
  eyebrow labels, `A · B · C` meta strings, `WORD — fragment` labels, monospace for data labels, `→` in
  button text, a single accented word in a headline, numbered markers on content that is not a sequence,
  entrance animations on every element.
