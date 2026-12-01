# Locators and assertions

Sources: https://playwright.dev/docs/locators, https://playwright.dev/docs/best-practices

## Priority

1. `getByRole(role, { name })`: reflects how users and assistive technology perceive the page. Always pass the accessible name (string or regex such as `/submit/i`).
2. `getByLabel`: form fields by their label (matches Angular Material `mat-label`/`aria-label` when properly associated).
3. `getByText`: non-interactive text.
4. `getByPlaceholder`, `getByAltText`, `getByTitle`.
5. `getByTestId`: fallback when role/text do not work; the app owns `data-testid` (configure `testIdAttribute` in `use` only if the project chooses another attribute).
6. `page.locator(css)`: last resort. No XPath, no long chains.

If a role locator is hard to write, the markup probably has an accessibility defect: fix the app, do not fall back silently.

## Narrowing and strictness

```ts
page.getByRole('listitem').filter({ hasText: 'Product 2' })
  .getByRole('button', { name: 'Add to cart' });
```
- Locators are strict: an action on a locator matching more than one element throws. Narrow with `filter({ hasText | hasNotText | has | hasNot })`, `and()`, `or()`.
- `first()`, `last()`, `nth()` bypass strictness and are not recommended; the target may change.
- `getByRole` options documented on the locators page: `name`. Other role options (`exact`, `level`, `checked`, ...) exist in the API reference but were not read **(uncertain)**.

## Assertions (web-first)

```ts
await expect(page.getByRole('heading', { name: 'Dashboard' })).toBeVisible();
await expect(page).toHaveURL(/\/en\/dashboard/);
await expect(page.getByRole('status')).toHaveText(/saved/i);
```
- Auto-retrying assertions wait for the condition. Do not write `expect(await locator.isVisible()).toBe(true)`: it returns immediately.
- Actions auto-wait and re-locate on every call; re-renders between calls are handled.

## No fixed waits

- Never `page.waitForTimeout(...)`.
- Wait on a user-visible outcome: an assertion on a locator, `page.waitForURL(...)`, `locator.waitFor()` (the accessibility guide uses it to wait for a flyout before scanning).
- For Angular, wait for the visible result of the async work (a heading, a row), not for "stability".

## Localized text

In `pt-BR` and `es` projects the visible names differ. Keep a typed map next to the specs:

```ts
export const strings = {
  'en-US': { signIn: 'Sign in' },
  'pt-BR': { signIn: 'Entrar' },
  es: { signIn: 'Iniciar sesión' },
} as const;
```
Read the project locale via a fixture; prefer role + test id for structure and use `strings` only where the text itself is under test. (Example strings are illustrative; take real ones from the app's translation files.)

## Isolation

Each test has its own context (storage, cookies) and its own data. Share signed-in state only through the setup project and `storageState`.
