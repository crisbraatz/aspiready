# Orval 8 config reference and workflow

Sources:
- https://orval.dev/docs/reference/configuration/output
- https://orval.dev/docs/reference/configuration/input
- https://orval.dev/docs/guides/angular
- https://orval.dev/docs/guides/msw
- https://github.com/orval-labs/orval/tree/master/skills/orval (official skill; files: SKILL.md, angular.md, custom-http-clients.md, mocking-msw.md, advanced-config.md, tooling-workflow.md, others)

## Output (confirmed)

`target`, `schemas` (`string | {path, type: 'typescript'|'zod'|'valibot'|'effect', importPath, splitByTags, routes, mode}` | `false`), `mode` (`single|split|tags|tags-split|tags-operations|tags-operations-split`, default `single`), `client` (default `axios-functions`), `httpClient` (`fetch|axios|angular`, default `fetch`), `mock` (`boolean|object|function`, default false; object keys `indexMockFiles`, `path`, `inline`, `fixtures`, `generators`), `override.mutator` (`string | {path, name, inferred}`), `baseUrl`, `clean`, `workspace`, `namingConvention`, `fileExtension`. Only the first ~100k of 178k characters of the output page were read.

## Input (confirmed)

`target` (string | string[] fallback | object), `filters` (`mode`, `tags`, `operationIds`, `schemas`, `includeUnreferencedSchemas`), `override.transformer` (file or function, runs before validation, can repair a spec), `parserOptions` (`headers`, `externalRefs`), `unsafeDisableValidation`. OpenAPI 3.1 support is not stated on the page read (UNVERIFIED), though the docs mention upgrading older specs to 3.1 internally. Verify with the real server document.

## Angular guide (confirmed)

Example uses `client: 'angular'`, `mode: 'tags-split'`, `mock: true`. `override.angular`: `retrievalClient` (`httpClient|httpResource|both`), `baseUrl: {apiId}`, `runtimeValidation` (Zod; `true` = `{strategy: 'throw'}`, `'both'` logs then rethrows, `requestBodies: true`). `override.paramsFilter: {path, name}` replaces the query param filter. Interceptors are global and cannot tell which generated client sent a request. Generated services are injectable (`providedIn`; official skill lists `provideIn` values `'root'|'any'|''|false`).

## Custom mutator (Angular HttpClient)

Official skill (angular.md) describes a mutator wrapping `http.request` in `lastValueFrom`, a `responseType` function, an error type extending `HttpErrorResponse`, and throwing when no `HttpClient` is passed. The Angular guide page itself shows no mutator example. Prefer interceptors for CSRF and ProblemDetails; use a mutator only for response typing or error typing.

## Mocks (MSW)

Generator keys: `type`, `delay`, `useExamples`, `generateEachHttpStatus`, `baseUrl`, `locale`, `preferredContentType`, `arrayItems`. `indexMockFiles` needs `split`/`tags-split`. Vitest setup:

```ts
import {setupServer} from 'msw/node';
const server = setupServer(...getListPetsMockHandler());
beforeAll(() => server.listen());
afterEach(() => server.resetHandlers());
afterAll(() => server.close());
// per test: server.use(getListPetsMockHandler([]))
```
Discrepancy: orval.dev docs use `mock`, the official skill text mentions `mocks`.

## Hooks and programmatic API

`hooks.afterAllFilesWrite` (string, array or `{command, injectGeneratedDirsAndFiles}`); `import {generate} from 'orval'; await generate('./orval.config.ts')`.

## CI drift check

Project pattern (not Orval docs): build server -> `orval` -> fail when generated folder differs from committed state (`git diff --exit-code`, plus untracked check).
