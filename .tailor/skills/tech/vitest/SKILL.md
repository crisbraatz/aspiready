---
name: vitest
description: Use when writing or fixing unit and component tests in an Angular 22 zoneless app that runs Vitest 5 through the @angular/build:unit-test builder with jsdom — vi.fn/vi.spyOn/vi.mock, fake timers, coverage, TestBed with signals and resources, HttpTestingController, component harnesses, Signal Forms tests, and tests of $localize-marked code. Playwright e2e is out of scope.
---

# Vitest 5 with Angular 22 (unit-test builder)

Project: Angular 22.3.4 zoneless, Vitest 5.1.2, jsdom 31.3.0, run with `ng test`. Playwright covers e2e; never use Vitest for browser flows. Fundamentals of TestBed and fixtures live in `angular/angular-developer/references/testing-fundamentals.md` and `component-harnesses.md`; this skill adds Vitest specifics and complementary patterns. Sources: SOURCE.md. Depth: `references/`.

## Rules

1. Run tests through `ng test` (builder `@angular/build:unit-test`), not bare `vitest`. CI: `CI=true ng test` or `ng test --no-watch --no-progress`; coverage: `ng test --coverage`.
2. Import from `vitest` explicitly (`import {describe, expect, it, vi} from 'vitest'`); Angular docs examples do so and the schematic can add imports when globals are off.
3. Test files are `*.spec.ts` / `*.test.ts` (builder default `include`).
4. No `fakeAsync`/`flush`/`waitForAsync` (they need `zone.js/plugins/vitest-patch`; Angular recommends native `async` tests and Vitest fake timers).
5. Zoneless is the TestBed default. Prefer `await fixture.whenStable()` over `fixture.detectChanges()`; change state through signals or `fixture.componentRef.setInput(...)`, never by assigning component fields (throws `ExpressionChangedAfterItHasBeenCheckedError` for OnPush).
6. Test through harnesses or DOM behavior a user sees, not private members.
7. Mock at the boundary: `HttpTestingController` for HTTP, `vi.fn()` stubs for services, MSW only if Orval mocks are adopted (see the orval skill).
8. Every test is independent: no shared mutable state, no order dependence, restore globals.

## Vitest 5 behaviors to know

- `clearMocks` defaults to `true` (call history reset before each test). Use `mockReset()`/`vi.restoreAllMocks()` when implementations must be undone too.
- `vi.mock`, `vi.unmock`, `vi.hoisted` must be top-level statements (calling them inside functions throws). `vi.doMock` is exempt.
- `vi.mock` is hoisted above imports; use `importOriginal` to keep the real module and override part of it.
- Unawaited `resolves`/`rejects` assertions now fail the test: always `await expect(p).resolves...`.
- `toThrow('')` matches any error; use `/^$/` for empty messages.
- `expect.poll` rejects on timeout.
- `.vitest/` holds generated artifacts: gitignore it.

## Pattern: service with a stub dependency

```ts
import {TestBed} from '@angular/core/testing';
import {describe, expect, it, vi, beforeEach} from 'vitest';
import type {Mocked} from 'vitest';

describe('InvoiceService', () => {
  const tax: Mocked<TaxCalculator> = {calculate: vi.fn()};
  beforeEach(() => {
    tax.calculate.mockReturnValue(21);
    TestBed.configureTestingModule({providers: [{provide: TaxCalculator, useValue: tax}]});
  });

  it('applies tax', () => {
    expect(TestBed.inject(InvoiceService).total(100)).toBe(121);
    expect(tax.calculate).toHaveBeenCalledExactlyOnceWith(100);
  });
});
```

## Pattern: component with signal input and zoneless

```ts
const fixture = TestBed.createComponent(HeroCard);
fixture.componentRef.setInput('hero', {id: 1, name: 'Ada'});
await fixture.whenStable();
expect(fixture.nativeElement.querySelector('h2').textContent).toContain('Ada');
```

Outputs (`output()`) expose `subscribe`, which notifies synchronously: subscribe in the test, then trigger the event.

## Pattern: fake timers (debounce, polling)

```ts
beforeEach(() => vi.useFakeTimers());
afterEach(() => vi.useRealTimers());

it('debounces search', async () => {
  const fixture = TestBed.createComponent(Search);
  await fixture.whenStable();
  // type into input, then:
  await vi.advanceTimersByTimeAsync(300); // or vi.runAllTimersAsync()
  await fixture.whenStable();
  expect(fixture.nativeElement.textContent).toContain('results');
});
```

Angular docs use `vi.useFakeTimers()` + `await vi.runAllTimersAsync()`. Do not combine fake timers with a real `whenStable` that waits on a real timer (it would hang); advance first. `vi.advanceTimersByTimeAsync`/`useRealTimers`/`setSystemTime` are not described on the guide pages read: see the API page (UNVERIFIED here).

## Pattern: HTTP

```ts
TestBed.configureTestingModule({
  providers: [provideHttpClient(withInterceptors([csrfInterceptor])), provideHttpClientTesting()],
});
const http = TestBed.inject(HttpTestingController);
afterEach(() => http.verify());

const req = http.expectOne({method: 'POST', url: '/api/items'});
req.flush({title: 'Invalid'}, {status: 400, statusText: 'Bad Request'});
```

`provideHttpClient(...)` must come before `provideHttpClientTesting()`. Global default: put `provideHttpClientTesting()` in the file referenced by the builder's `providersFile`.

## Pattern: harnesses

```ts
const loader = TestbedHarnessEnvironment.loader(fixture);
const button = await loader.getHarness(MatButtonHarness.with({text: 'Save'}));
await button.click();
const root = TestbedHarnessEnvironment.documentRootLoader(fixture); // overlays, dialogs, menus
```

Harness methods are async: always `await`. Harnesses handle change detection and stability themselves.

## Resources and signals

`resource`/`httpResource` expose `status()` (`idle|loading|reloading|resolved|error|local`). Control the loader with a deferred promise, assert `loading`, resolve, `await fixture.whenStable()`, assert `resolved`. Check `hasValue()` before `value()`. See `references/angular-patterns.md`.

## Signal Forms

Isolated tests: pass `{injector: TestBed.inject(Injector)}` to `form()` or wrap in `TestBed.runInInjectionContext`, then assert via field signals (`valid()`, `errors()`). Use component tests only for DOM concerns.

## $localize

Tests run in the source locale; `$localize` needs `@angular/localize` types and its polyfill loaded for the test target. How to load `@angular/localize/init` in the unit-test builder is UNVERIFIED (not in the docs read): check `setupFiles`/`polyfills` with the project. Assert on source-locale text or on message IDs only if visible.

## Config

Builder options (guide): `include`, `exclude`, `setupFiles`, `providersFile`, `coverage`, `browsers`, `runnerConfig`, `buildTarget`, `tsConfig`. See `references/config-and-builder.md`.

## jsdom 31.3.0 notes

- Faster `new JSDOM()`, shadow DOM slot assignment, and `getComputedStyle()` under `@scope` rules; replaces `canvas` with `@napi-rs/canvas` for optional canvas decoding.
- Fixes `__Host-` / `__Secure-` cookie prefix validation, iframe `contentWindow`/`contentDocument` cleanup on removal, and removes legacy direct construction of `XPathExpression`/`XPathResult` (use `document.createExpression()` / `document.evaluate()`).

## References

- [Vitest Guide & Migration](https://vitest.dev/guide/) — Version: Vitest 5.1.2 — Verified: 2026-12-01
- [Angular Testing Guide (Vitest Builder, Harnesses, Signal Forms)](https://angular.dev/guide/testing) — Version: Angular 22.3.4 — Verified: 2026-12-18
- [jsdom Releases (v31.3.0)](https://github.com/jsdom/jsdom/releases) — Version: jsdom 31.3.0 — Verified: 2026-12-18
