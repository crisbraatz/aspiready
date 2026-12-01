---
name: orval
description: Use when generating or consuming the typed Angular HttpClient API layer with Orval 8 from the ASP.NET Core openapi.json — orval.config.ts, client angular, tags-split output into src/app/api/generated, mutators and interceptors (CSRF, ProblemDetails), httpResource retrieval mode, optional MSW mocks, regeneration script and CI drift check.
---

# Orval 8 for Angular (generated API client)

Orval's repository ships an official agent skill (`skills/orval/` in https://github.com/orval-labs/orval, with `angular.md`, `custom-http-clients.md`, `mocking-msw.md`, `advanced-config.md`, `tooling-workflow.md`). Prefer it for generic Orval questions (install: `npx skills add orval-labs/orval`). This skill only adds the project wiring and gaps. Sources: SOURCE.md. Depth: `references/`.

Project: ASP.NET Core 10 writes `openapi.json` at build (Microsoft.Extensions.ApiDescription.Server); Angular 22.3 standalone; feature services wrap generated clients with signals/`httpResource`.

## Rules

1. Generated code lives in `src/app/api/generated/` and is never hand-edited. Fix problems in the spec, the config, a mutator or a transformer, then regenerate.
2. The OpenAPI document is the only input. Config in `orval.config.ts` at the Angular workspace root; `input.target` is the local path to the build-emitted `openapi.json` (a string, array of fallbacks, or URL are accepted).
3. Give every operation a unique `operationId` and tags on the server side; method and file names derive from them.
4. Feature code imports the generated services/functions; components do not call `HttpClient` for API endpoints directly.
5. Cross-cutting HTTP behavior (base URL, CSRF header, ProblemDetails mapping, credentials) belongs in Angular `HttpInterceptorFn`s, not in generated files.
6. Commit the generated output and verify it in CI (drift check below).
7. Never use `unsafeDisableValidation` or `parserOptions.externalRefs.allow: ['*']` to silence spec problems.

## Config

```ts
// orval.config.ts
import {defineConfig} from 'orval';

export default defineConfig({
  api: {
    input: {target: '../server/Api/openapi.json'}, // path UNVERIFIED: use the real build output
    output: {
      client: 'angular',
      mode: 'tags-split',
      target: 'src/app/api/generated',
      schemas: 'src/app/api/generated/model',
      clean: true,
      override: {
        angular: {retrievalClient: 'httpClient'}, // or 'httpResource' / 'both'
      },
    },
    hooks: {afterAllFilesWrite: 'prettier --write'},
  },
});
```

Documented facts: `client` default is `axios-functions` (so `angular` must be set); `mode` default `single`; `tags-split` is recommended for large APIs; `schemas` accepts a path string or an object (`path`, `type`, `mode`); `clean: true` wipes `target` and `schemas`; `hooks.afterAllFilesWrite` runs after writing. Whether `target` as a folder works with `tags-split` is as in the Angular guide example (`target: 'src/api/petstore.ts'` with `schemas: 'src/api/model'`): the exact path layout is UNVERIFIED, run once and inspect.

## Retrieval mode

`override.angular.retrievalClient`: `httpClient` (default, service methods), `httpResource` (retrievals become signal-first `httpResource` functions taking signal params; mutations stay on `HttpClient`), `both` (services plus sibling `*.resource.ts`). Generated resource helpers look like:

```ts
export function showPetByIdResource(petId: Signal<string | undefined>): HttpResourceRef<Pet | undefined> {
  return httpResource<Pet>(() => (petId() === undefined ? undefined : `/pets/${petId()}`));
}
```
Check `hasValue()` before `value()`. `httpResource` cannot use mutators that take `HttpClient` as an extra argument.

## Base URL, CSRF, ProblemDetails

- Base URL: an `HttpInterceptorFn` that prefixes `req.url` works for a single API; for several APIs use `override.angular.baseUrl: {apiId: 'name'}` (generates `provide<Name>BaseUrl`). Do not combine with `output.baseUrl` (config error).
- CSRF and credentials: register interceptors with `provideHttpClient(withInterceptors([...]))`; they apply to generated services because those inject `HttpClient`. The project's concrete CSRF/ProblemDetails interceptor design is a project pattern, not Orval documentation.
- ProblemDetails: surface through an error interceptor mapping `HttpErrorResponse` (RFC 9457 body) to an app error type; generated services do not know about it unless the spec declares the error responses. Orval's Angular custom-mutator guidance (typed error extending `HttpErrorResponse`) exists in the official skill; details in `references/config-and-workflow.md`.

## Tests

Use `HttpTestingController` (see the vitest skill) for generated services. Optional MSW mocks: `output.mock` (docs use `mock`, singular; the official skill text uses `mocks`: UNVERIFIED which key 8.x accepts, check types), with `generators: [{type: 'msw'}]`; MSW handlers run under `msw/node` `setupServer` in Vitest.

## Regenerate and verify

```json
{ "scripts": { "api:generate": "orval --config orval.config.ts", "api:check": "npm run api:generate && git diff --exit-code -- src/app/api/generated" } }
```
CI: build the server (emits `openapi.json`), run `api:check`, fail on diff. Note `git diff` ignores untracked new files; add `git status --porcelain -- src/app/api/generated` check or `git add -N`. The `orval --config` flag is named in the official skill; full CLI flags are UNVERIFIED.
