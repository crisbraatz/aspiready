# Angular + Vitest patterns that complement testing-fundamentals

Sources:
- https://angular.dev/guide/zoneless (testing zoneless in TestBed)
- https://angular.dev/guide/testing/components-basics
- https://angular.dev/guide/testing/components-scenarios
- https://angular.dev/guide/testing/services
- https://angular.dev/guide/http/testing
- https://angular.dev/guide/testing/using-component-harnesses
- https://angular.dev/guide/forms/signals/testing
- https://angular.dev/guide/signals/resource

## Zoneless TestBed

TestBed is zoneless by default even if zone.js is loaded. `provideZonelessChangeDetection()` is optional; `provideZoneChangeDetection()` opts out. Avoid `fixture.detectChanges()`; `await fixture.whenStable()` instead. `TestBed.compileComponents()` is only needed with `@defer`. Do not reconfigure TestBed after `createComponent`.

## Component providers

Providers set in `configureTestingModule` do not reach a component's own `providers`. Use `TestBed.overrideComponent(Cmp, {set: {providers: [...]}})`.

## HttpTestingController

Place `provideHttpClient(...)` (with interceptors) before `provideHttpClientTesting()`. `expectOne`, `match`, `expectNone`; `req.flush(body, {status, statusText})`, `req.error(new ProgressEvent('network error'))` (status 0). Call `verify()` in `afterEach`. Testing `httpResource` is not covered by the docs read (UNVERIFIED): practical approach is the same controller, flush after the signal params change, then `await fixture.whenStable()`.

## Resource status

`idle`, `loading`, `reloading`, `resolved`, `error`, `local`. Deferred-loader technique:

```ts
let finish!: (v: {firstName: string}) => void;
const res = TestBed.runInInjectionContext(() =>
  resource({params: () => ({id: 1}), loader: () => new Promise((r) => (finish = r))}),
);
expect(res.status()).toBe('loading');
finish({firstName: 'Alice'});
await vi.waitFor(() => expect(res.status()).toBe('resolved'));
```
(`vi.waitFor` use here is the author's composition, not a documented Angular pattern.)

## Harnesses

`TestbedHarnessEnvironment.loader(fixture)`, `.documentRootLoader(fixture)` (dialogs, overlays), `.harnessForFixture(fixture, Harness)`. Queries: `getHarness`, `getAllHarnesses`, `getHarnessAtIndex`, `countHarnesses`, `hasHarness`, child loaders `getChildLoader('.sel')`. Filters: `Harness.with({...})` or `new HarnessPredicate(Harness, {selector})`. Use `parallel(() => [...])` to batch reads; `manualChangeDetection` for pending async work. Material guide: https://material.angular.dev/cdk/test-harnesses (not fetched; UNVERIFIED).

## Signal Forms

Import from `@angular/forms/signals` (`form`, `required`, `FormField` directive, bound as `[formField]`). Isolated tests need an injector. Stable/experimental status in 22 is UNVERIFIED.

```ts
const profileForm = form(signal({name: ''}), (p) => { required(p.name); },
  {injector: TestBed.inject(Injector)});
expect(profileForm.name().errors()).toEqual([expect.objectContaining({kind: 'required'})]);
```

## $localize-marked code

No official testing guidance found (UNVERIFIED). Guidance: ensure `@angular/localize` types in `tsconfig.spec.json`; confirm runtime `$localize` init in the test setup.
