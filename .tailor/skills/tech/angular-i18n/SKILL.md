---
name: angular-i18n
description: Use when marking text for translation in an Angular 22 app with i18n attributes and $localize, writing ICU plural/select expressions, extracting and maintaining XLIFF 2.0 catalogs (ng extract-i18n), building per-locale bundles with @angular/localize, formatting dates/numbers/currency per locale, or translating API error codes (ProblemDetails/validation) into localized messages.
---

# Angular i18n (Angular 22.3.4, @angular/localize 22.3.4)

Compile-time i18n: text is marked, extracted to a catalog (XLIFF), translated, and merged at build time. One build per locale; the locale cannot change at runtime without loading another build. Project languages: `en` (source and fallback), `pt-BR`, `es`.

Sources: see SOURCE.md. Depth lives in `references/`.

## Rules

1. Every user-visible fixed string is marked: templates use `i18n`, attributes use `i18n-<attr>`, TypeScript uses `` $localize ``.
2. Every message gets a custom stable ID (`@@area.thing`) so source text edits do not orphan translations. IDs are unique (a duplicate silently reuses the first text).
3. Add `meaning|description` when text is ambiguous or a translator needs context.
4. Never build sentences by concatenating translated pieces; use one message with placeholders or ICU expressions.
5. Never translate with a runtime lookup of raw keys; use `$localize` so the extractor sees it.
6. Do not mark: identifiers, URLs, CSS classes, log messages, test ids, technical enums sent to the API, brand names that stay constant.
7. Formatting (dates, numbers, currency) uses pipes and `LOCALE_ID`, not hand-built strings.
8. The build fails on missing translations (`i18nMissingTranslation: "error"`).

## Setup

```bash
ng add @angular/localize
```

Adds the package, `types: ["@angular/localize"]` in tsconfig and `/// <reference types="@angular/localize" />` in `main.ts`. Default location is `devDependencies`; `--use-at-runtime` moves it to `dependencies` (needed only when `$localize` must exist at runtime, e.g. for non-localized dev serving; verify against your build).

In TS files that use `$localize` explicitly the docs show `import {$localize} from '@angular/localize/init';`. With the types reference in place the global `$localize` is usable; prefer the global form and keep one convention.

## Templates

```html
<h1 i18n="page title|Heading of the sign-in page@@auth.signIn.title">Sign in</h1>

<!-- no extra DOM element -->
<ng-container i18n="@@common.loading">Loading...</ng-container>

<!-- attributes -->
<input matInput i18n-placeholder="@@auth.email.placeholder" placeholder="Email" />
<img [src]="logo" i18n-alt="@@brand.logo.alt" alt="Company logo" />

<!-- named interpolation placeholder -->
<p i18n="@@home.greeting">Hello, {{ name() //i18n(ph="userName") }}!</p>
```

Syntax: `i18n="meaning|description@@id"`; all parts optional; description goes before `@@`. Meaning changes the generated ID; description does not. See `references/marking-text.md`.

## TypeScript

```ts
const title = $localize`:@@orders.list.title:Your orders`;
const hello = $localize`:greeting|Dashboard header@@dash.hello:Hello, ${name}:userName:!`;
```

Form: `` $localize`:meaning|description@@id:text ${expr}:placeholderName:` ``. The text between the colons is metadata; escape a literal colon at the start of the text with `\:`. Do not call `$localize` on a pre-built string; it must be a tagged template literal.

Evaluate `$localize` where the value is used (inside a `computed()` or method) only if it is static text; it is resolved at build time and does not react to signals, so interpolated values are plain arguments.

## ICU (plural / select)

```html
<span i18n="@@cart.items">
  {count(), plural, =0 {Your cart is empty} =1 {1 item} other {{{ count() }} items}}
</span>
<span i18n="@@profile.role">{role(), select, admin {Administrator} member {Member} other {Guest}}</span>
```

Always include `other`. Translators add categories their language needs (CLDR). See `references/icu.md`.

## Extraction and catalogs

```bash
ng extract-i18n --format xlf2 --output-path src/locale --out-file messages.xlf
```

- Source catalog: `src/locale/messages.xlf` (generated, committed, never hand-edited).
- Translations: `src/locale/messages.pt-BR.xlf`, `messages.es.xlf` (XLIFF 2.0).
- After each extraction, add new `<unit>` entries to each target file and translate; do not change `id`s.
- Source locale `en` needs no target file; the source text is used.

See `references/extraction-and-catalogs.md`.

## angular.json (essentials)

```json
"i18n": {
  "sourceLocale": "en",
  "locales": {
    "pt-BR": { "translation": "src/locale/messages.pt-BR.xlf" },
    "es": { "translation": "src/locale/messages.es.xlf" }
  }
},
"architect": { "build": { "options": {
  "localize": true,
  "i18nMissingTranslation": "error"
}}}
```

`localize: true` builds every configured locale into its own subfolder (`/en/`, `/pt-BR/`, `/es/`), sets `<html lang>` and a per-locale `<base href>`. Details, including `sourceLocale` as an object with `subPath`, in the reference.

## Dev server

`ng serve` supports exactly one locale. Use a configuration per locale (`"localize": ["pt-BR"]`) and run `ng serve --configuration=pt-BR`. `localize: true` or several locales on `ng serve` logs a warning and disables localization. AOT is required.

## Modes in this project

- **multi** (default): build all locales; reverse proxy (Caddy) redirects `/` by preference cookie, then `Accept-Language`, then `en`.
- **single**: build one configured locale only; no detection, no locale picker. The app serves from the root.

See `references/serving-and-deploy.md`. Confirm the exact mode switch (build configuration vs. environment variable) in project memory; it is a project decision, not an Angular feature.

## Formatting

Pipes read `LOCALE_ID`, which the localized build sets to the target locale. Locale data for the build locales is included by the CLI during `ng build --localize`. See `references/formatting.md`.

```html
{{ total | currency: 'BRL' }} {{ date | date: 'mediumDate' }} {{ ratio | percent }}
```

Currency code is data (the account's currency), not the locale. Do not infer it from `LOCALE_ID`.

## API error messages

Map ProblemDetails `code` (and per-field validation `code`) to `$localize` messages with custom IDs; interpolate `parameters`; always fall back to a generic localized message. Never display raw server `detail`/`title` text to users. See `references/api-error-messages.md`.

## Locale switcher (multi mode)

A language switch navigates to the same path under another locale prefix (full page load) and writes the preference cookie so the proxy remembers it. It is not a runtime signal change.

## Workflow checklist

1. Mark text with custom IDs. 2. `ng extract-i18n`. 3. Update `pt-BR` and `es` catalogs. 4. `ng build` (fails on missing). 5. Check each locale output renders.

## Pitfalls

- Duplicate custom ID with different text: both render the first translation.
- Editing text of a message without a custom ID changes its generated ID and drops translations.
- Missing `other` in ICU breaks the build/render.
- Plural: `en` only uses `one`/`other`; `es` and `pt-BR` may use `many` for large numbers in CLDR (verify rules per locale with translators).
- ICU `select` and `plural` messages produce extra units in XLIFF; keep the ICU placeholder in the sentence unit.
- Do not use `$localize` in module-level constants evaluated before the locale is set; use functions or class fields.

## References

- [Angular Documentation — Internationalization (i18n)](https://angular.dev/guide/i18n) — Version: Angular 22.3.4 (`@angular/localize` 22.3.4) — Verified: 2026-12-18
- [Angular Documentation — Prepare, Extract, Merge & Deploy i18n](https://angular.dev/guide/i18n/prepare) — Version: Angular 22.3.4 — Verified: 2026-12-18
- [Angular Changelog](https://github.com/angular/angular/blob/main/CHANGELOG.md) — Version: 22.3.4 (patch stability release) — Verified: 2026-12-18
