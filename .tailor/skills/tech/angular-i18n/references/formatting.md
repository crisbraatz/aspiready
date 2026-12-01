# Locale-aware formatting

Sources:
- https://angular.dev/guide/i18n/format-data-locale
- https://angular.dev/guide/i18n/locale-id
- https://angular.dev/guide/i18n/import-global-variants

## Facts

- Built-in pipes (`DatePipe`, `CurrencyPipe`, `DecimalPipe`, `PercentPipe`) use the `LOCALE_ID` token.
- Each localized build sets the locale; inside components inject `LOCALE_ID`; outside injection contexts read `$localize.locale` (it does not reflect a custom `LOCALE_ID` provider).
- Pipes accept a per-call locale that overrides the global one: `{{ amount | currency: 'USD' : 'symbol' : '1.2-2' : 'en-US' }}`.
- `en-US` data is included in every Angular install. `ng build --localize` includes data for the configured locales automatically.
- Global-variant data (`import '@angular/common/locales/global/fr';`) is for apps that need global (side-effect) locale data, e.g. non-localized builds; add it in `src/main.ts` for standalone apps.
- `registerLocaleData` is not mentioned in the fetched pages. It is the standard API for registering data when providing `LOCALE_ID` manually (uncertain; verify in the API reference https://angular.dev/api/common/registerLocaleData). Not needed with per-locale builds.

## Usage

```html
{{ createdAt | date: 'medium' }}      <!-- en: Dec 1, 2026, 3:00:00 PM; pt-BR: 1 de dez. de 2026 15:00:00; es: 1 dic 2026, 15:00:00 -->
{{ qty | number: '1.0-2' }}           <!-- en 1,234.5; pt-BR 1.234,5; es 1234,5 (es hides grouping for 4 digits) -->
{{ price | currency: 'BRL' }}         <!-- en R$1,234.50; pt-BR R$ 1.234,50; es 1234,50 R$ -->
{{ ratio | percent: '1.0-1' }}
```

Outputs are illustrative of CLDR behavior, not copied from the docs; verify in the app.

## Rules

- Prefer named date formats (`short`, `mediumDate`, ...) over literal patterns (`dd/MM/yyyy`), which defeat localization.
- Currency code comes from data; the locale only decides symbol placement and separators.
- Material date adapters (Angular Material datepicker) need their own locale configuration: provide `MAT_DATE_LOCALE` matching `LOCALE_ID` (Material API; not covered by the i18n docs, verify).
- Do not format with `toLocaleString` or `Intl` using hard-coded locales; pass `inject(LOCALE_ID)`.
- Use `Intl.DateTimeFormat`/`Intl.RelativeTimeFormat` with `inject(LOCALE_ID)` for cases pipes do not cover.

```ts
const locale = inject(LOCALE_ID);
const rtf = new Intl.RelativeTimeFormat(locale, { numeric: 'auto' });
```
