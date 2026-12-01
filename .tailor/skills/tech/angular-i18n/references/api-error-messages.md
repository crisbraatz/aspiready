# Translating API error codes

Sources (Angular mechanics):
- https://angular.dev/guide/i18n/prepare
- https://angular.dev/guide/i18n/manage-marked-text

The pattern below is project design, not an Angular feature. The API returns RFC 9457 ProblemDetails with a stable machine `code` (and `parameters`), and validation errors with a `code` per field. The UI never shows server text; it maps codes to localized messages compiled into each locale build.

## Map

```ts
type ErrorParams = Readonly<Record<string, string | number | boolean | null>>;
type MessageFactory = (p: ErrorParams) => string;

const ERROR_MESSAGES: Readonly<Record<string, MessageFactory>> = {
  'orders.notFound': () => $localize`:@@errors.orders.notFound:Order not found.`,
  'orders.quantityTooLarge': p =>
    $localize`:@@errors.orders.quantityTooLarge:The maximum quantity is ${p['max']}:max:.`,
  'auth.invalidCredentials': () =>
    $localize`:@@errors.auth.invalidCredentials:Email or password is incorrect.`,
};

const FIELD_MESSAGES: Readonly<Record<string, MessageFactory>> = {
  required: () => $localize`:@@validation.required:This field is required.`,
  'email.invalid': () => $localize`:@@validation.email.invalid:Enter a valid email address.`,
  'length.max': p => $localize`:@@validation.length.max:Use at most ${p['max']}:max: characters.`,
};

const FALLBACK = () => $localize`:@@errors.unknown:Something went wrong. Try again.`;

export function messageForCode(code: string | undefined, params: ErrorParams = {}): string {
  return (code && ERROR_MESSAGES[code]?.(params)) || FALLBACK();
}
export function messageForField(code: string | undefined, params: ErrorParams = {}): string {
  return (code && FIELD_MESSAGES[code]?.(params)) || FALLBACK();
}
```

Each `$localize` call is a tagged template literal (required by the extractor), each has a unique custom ID, and each interpolation has a named placeholder (`:max:`) so translators see names.

## Rules

- IDs: `errors.<area>.<code>` and `validation.<code>`; unique across the app.
- One message per code; plurals that depend on `parameters` need ICU, which is template-only per the fetched docs. Render those in a template or create separate singular/plural codes (verify; ICU in `$localize` is not covered by the fetched pages).
- Unknown or missing code: fallback message; log the code and `traceId` for diagnosis, do not show them as text.
- Do not display `title`, `detail` or `errors[].message` from the server.
- Numbers or dates in `parameters` are formatted before interpolation using `LOCALE_ID` (`formatNumber`, `formatDate` from `@angular/common`), not passed raw.
- Signal Forms: map the field `code` to a message in the template via `messageForField(error.code, error.parameters)`; keep client-side validators emitting codes, not text, so one map serves both.
- A unit test asserts every code in the API's published code list has an entry (and the catalogs have it in all locales: `i18nMissingTranslation: "error"` enforces the latter at build).
- Module-level evaluation: the map holds functions so `$localize` runs per use; both work in a per-locale build because text is replaced at compile time, but functions keep parameters lazy.

## Catalog flow

Add code to the map, run `ng extract-i18n --format xlf2`, add `pt-BR` and `es` targets, build. A code absent in the map renders the fallback; a code in the map but absent in a catalog fails the build.
