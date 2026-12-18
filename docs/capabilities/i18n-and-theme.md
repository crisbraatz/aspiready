# Internationalization, theme, and accessibility

The Angular `22.3.4` web application compiles dedicated localized bundles for English (`en`), Brazilian Portuguese (`pt-BR`), and Spanish (`es`), pairs an Angular Material 3 Violet theme with Tailwind CSS `4.3.5`, prevents dark-mode flash before first paint, and enforces WCAG 2.2 AA across every locale, appearance, and viewport.

## Compile-time localization (`@angular/localize`)

- **Locale builds (`src/web/angular.json`)**: `sourceLocale` is `en` (`subPath: "en"`), with XLIFF 2.0 catalogs for `es` (`src/locale/messages.es.xlf`, `subPath: "es"`) and `pt` (`src/locale/messages.pt-BR.xlf`, `subPath: "pt-BR"`, mapped back to `'pt-BR'` by `toLanguageCode()`). Missing translations fail the build (`i18nMissingTranslation: "error"`). API `ProblemDetails` codes map to compiled `$localize` messages in `problem-messages.ts`.
- **Serving via Caddy (`src/proxy/Dockerfile`, `src/proxy/Caddyfile`)**: Production builds run `npm run build -- --localize`, copying `/srv/en/`, `/srv/pt-BR/`, and `/srv/es/` into the proxy image. Caddy serves each locale prefix with SPA fallback (`try_files {path} /<locale>/index.html`) and redirects `/` to `/{$DEFAULT_LOCALE:en}/` (`302`). Locally, AppHost serves `ng serve --configuration en`.

## `multi` vs `single` localization mode

`LocalizationOptions` (`Localization:Mode` default `"multi"`, `Localization:Language` default `"en"`; deploy env `LOCALIZATION_MODE` / `LOCALIZATION_LANGUAGE`) is validated at startup and exposed via `GET /api/localization`:

- In **`multi`** mode, all three locales are active; signed-out pages show `LanguageSelector` and signed-in users change language in **Account -> Preferences** (`PUT /api/account/language`).
- In **`single`** mode, `GET /api/localization` returns only `[Localization:Language]`, `LanguageSelector` and the Preferences language card hide themselves, `PUT /api/account/language` rejects other languages (`400 account.language.unsupported`), and `RequestLanguage.Resolve()` / `AccountEmailLanguage.Choose()` force the configured language for API responses and emails.

## `aspiready-language` cookie and account preference sync

- **Cookie**: `LanguagePreference` writes `aspiready-language=<code>; Path=/; Max-Age=31536000; SameSite=Lax; Secure` client-side and reloads into the selected locale path prefix (`switchLanguage` preserves the current path, query, and hash).
- **Signed-in placement and sync**: Signed-in shells (`AppShell`, `AdminShell`) keep the top bar uncluttered by placing language selection in **Account -> Preferences**. Sign-in (`SignInWithPasskey`, `VerifySignInCode`) and `CompleteRecovery` return `{ language, appearance }`; `SignedInPreferences` immediately applies the saved appearance, updates `aspiready-language`, and reloads into the account's locale build if it differs from the active `LOCALE_ID`.

## Zero-flash Light / Dark / System appearance

- **Pre-paint script (`src/web/public/appearance.js`)**: Loaded synchronously via `<script src="appearance.js"></script>` in `src/web/src/index.html` `<head>` (compatible with Caddy's strict `script-src 'self'` CSP without `'unsafe-inline'`). Before first paint, it reads `localStorage.getItem('aspiready-appearance')` (`'System'`, `'Light'`, or `'Dark'`) and sets `document.documentElement.style.colorScheme` to `'light dark'`, `'light'`, or `'dark'`.
- **Runtime sync and persistence**: `Appearance` tracks `choice` and `effective` (`'light' | 'dark'`) signals, subscribes to `matchMedia('(prefers-color-scheme: dark)')` changes, and updates `BrandLogo` between light and dark SVG assets. `AppearanceToggle` cycles `System -> Light -> Dark -> System`; inside signed-in shells (`saveOnAccount = true`), `AccountAppearance` queues `PUT /api/account/appearance` updates with automatic rollback and snackbar notification on failure.

## Material 3 Violet theme and Tailwind CSS

- **Material 3 tokens**: `_theme-colors.scss` defines M3 palettes around primary Violet (`#7118D6`) and secondary Plum (`#4A2393`). `theme.scss` configures `Plus Jakarta Sans Variable` (`@fontsource-variable/plus-jakarta-sans`), pins light/dark semantic tokens via CSS `light-dark(...)`, enables 2px primary `mat.strong-focus-indicators`, and standardizes radii (`10px` controls, `12px` popovers, `16px` cards, `24px` dialogs, `264px` sidenav).
- **Tailwind v4 bridge (`src/web/src/styles.css`)**: Imports self-hosted `Plus Jakarta Sans` and `JetBrains Mono` variable fonts plus `@import 'tailwindcss'`, resets default Tailwind colors (`--color-*: initial`), and maps semantic utilities (`primary`, `surface`, `surface-container`, `on-surface`, `muted`, `outline`, `error`, `success`) directly to `--mat-sys-*` so templates never hard-code hex values.

## WCAG 2.2 AA accessibility

- **Policy and automated checks**: `ACCESSIBILITY.md` defines the WCAG 2.2 AA target and manual verification expectations. Playwright runs `@axe-core/playwright` (`wcag2a`, `wcag2aa`, `wcag21a`, `wcag21aa`, `wcag22aa`) across all 12 matrix projects (`en`, `pt-BR`, `es` × `light`, `dark` × desktop `1440×900`, mobile `390×844`) alongside keyboard navigation tests (`e2e/shell/keyboard.spec.ts`).
- **Landmarks, skip link, live regions, and reduced motion**: `ShellFrame` exposes a single `<main id="main-content" tabindex="-1">`, `<header>`, and `<aside>` / modal `<mat-sidenav>` wrapping `<nav aria-label="Main navigation">` (`aria-current="page"` on active items). `SkipLink` is the first focusable element and moves focus to `#main-content`. Status and error updates announce through `role="status"`, `role="alert"`, and `aria-live="polite"`. `@media (prefers-reduced-motion: reduce)` and `motion-reduce:transition-none` disable drawer, notice, and control transitions.

## Key files

| File | Role |
| --- | --- |
| `src/Aspiready.Core/Common/Localization/LocalizationOptions.cs` | `Localization:Mode` (`multi`/`single`) and `Localization:Language` |
| `src/Aspiready.Api/Features/Platform/Localization/GetLocalizationSettings/GetLocalizationSettingsEndpoint.cs` | `GET /api/localization` runtime mode and language list |
| `src/web/angular.json` | `@angular/localize` XLIFF 2.0 build config (`en`, `pt-BR`, `es`) |
| `src/web/src/app/core/language/language-preference.ts` | `aspiready-language` cookie and locale-prefix navigation |
| `src/web/src/app/core/account-preferences/signed-in-preferences.ts` | Syncs account language and appearance on sign-in / recovery |
| `src/web/public/appearance.js` | Pre-paint `aspiready-appearance` script loaded in `index.html` |
| `src/web/src/app/core/appearance/appearance.ts` | `Appearance` signal service (`localStorage`, `colorScheme`, `matchMedia`) |
| `src/web/src/styles/theme.scss` | Material 3 Violet theme, `light-dark()` tokens, strong focus indicators |
| `src/web/src/styles.css` | Self-hosted variable fonts, Tailwind v4 `@theme inline` bridge, reduced motion |
| `src/web/src/app/core/layout/skip-link/skip-link.ts` | First-tab-stop "Skip to content" link targeting `#main-content` |
| `src/web/e2e/a11y/a11y.spec.ts` | 12-project Playwright + axe-core WCAG 2.2 AA test suite |
| `ACCESSIBILITY.md` | WCAG 2.2 AA statement, testing scope, and barrier reporting |
