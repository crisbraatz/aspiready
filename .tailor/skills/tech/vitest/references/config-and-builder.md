# Vitest 5 config and the Angular unit-test builder

Sources:
- https://vitest.dev/guide/ (v5.1.2 shown: Vite >= 6.4.0, Node >= 22.12.0; files need `.test.`/`.spec.`; `.vitest/` artifacts dir)
- https://vitest.dev/guide/migration (Vitest 5 breaking changes)
- https://vitest.dev/guide/environment
- https://vitest.dev/guide/coverage
- https://angular.dev/guide/testing
- https://angular.dev/guide/testing/migrating-to-vitest

## Builder (`@angular/build:unit-test`)

Options confirmed on angular.dev: `include`/`exclude` (default `*.spec.ts`, `*.test.ts`), `setupFiles`, `providersFile`, `coverage`, `browsers`, `runnerConfig`, `buildTarget` (default `::development`), `tsConfig` (default `tsconfig.spec.json`), `reporters`. `runnerConfig: true` searches for `vitest-base.config.*`; CLI overrides `test.projects` and `test.include`. Build options like `polyfills`, `assets`, `styles` belong in the build target configuration, not in the test target.

Global providers example (referenced by `providersFile`):

```ts
// src/test-providers.ts
import {Provider} from '@angular/core';
import {provideHttpClientTesting} from '@angular/common/http/testing';

const providers: Provider[] = [provideHttpClientTesting()];
export default providers;
```
(Shape paraphrased from the guide: the guide says the file exports default providers; exact export typing UNVERIFIED.)

Browser mode: `ng test --browsers=chromiumHeadless` needs a provider package (Playwright or WebdriverIO). Not used in this project (jsdom).

## Environments

Built-ins: `node` (default), `jsdom`, `happy-dom`, `edge-runtime`. Per file: first-line comment `// @vitest-environment jsdom`. Browser is not an environment; use a project.

## Coverage

Providers `v8` (default, `@vitest/coverage-v8`) and `istanbul`. Keys under `test.coverage`: `provider`, `enabled`, `include`, `exclude`, `reporter`, `htmlDir`. Set `include` to see untested files. v5: `include`/`exclude` are root-relative and a pattern without wildcards matches the whole directory; `perFile` is not inherited by glob thresholds. Thresholds: see the coverage config reference (not read, UNVERIFIED).

## Mocking cheatsheet (https://vitest.dev/guide/mocking)

```ts
vi.mock(import('./some-path.js'), async (importOriginal) => {
  const mod = await importOriginal();
  return {...mod, mocked: vi.fn()};
});
vi.spyOn(exports, 'method').mockImplementation(() => {});
vi.spyOn(exports, 'getter', 'get').mockReturnValue('mocked');
```
Calls made inside the mocked module itself still use the original code. `unstubGlobals` / `unstubEnvs` reset `vi.stubGlobal` / `vi.stubEnv`.

## Fake timers (https://vitest.dev/guide/mocking/timers)

`vi.useFakeTimers()`, `vi.runAllTimers()`, `vi.advanceTimersByTime(ms)`, `vi.advanceTimersToNextTimer()`, `vi.setTimerTickMode('interval' | 'nextTimerAsync')`. `vi.waitFor`/`vi.waitUntil`/`expect.poll` auto-advance fake timers by their interval.
