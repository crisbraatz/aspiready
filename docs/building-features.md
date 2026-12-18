# Building features

This guide covers how Aspiready organizes vertical slices, how to add navigation items and organization-scoped features, how to regenerate the OpenAPI client, how to run test tiers, and how to remove the example notes feature before building your product.

## Vertical slice layout

Features are organized by capability across four matching trees:

```text
src/Aspiready.Core/Features/<Area>/<Capability>/<Operation>/
  CreateInvoiceCommand.cs
  CreateInvoiceHandler.cs
  CreateInvoiceValidator.cs
  ...

src/Aspiready.Api/Features/<Area>/<Capability>/<Operation>/
  CreateInvoiceEndpoint.cs
  CreateInvoiceRequest.cs
  ...

src/web/src/app/features/<area>/
  <area>.navigation.ts
  <area>.routes.ts
  <page-component>/
  ...

tests/Aspiready.Tests/Features/<Area>/<Capability>/<Operation>/
  CreateInvoiceTests.cs

src/web/e2e/<area>/
  <area>.spec.ts
```

- **Core (`src/Aspiready.Core/Features`)** holds commands, queries, Wolverine handlers, FluentValidation validators, entities, `IEntityTypeConfiguration<T>` classes, and localized `.resx` e-mail templates (`en`, `pt-BR`, `es`).
- **API (`src/Aspiready.Api/Features`)** holds thin Minimal API endpoints, HTTP request/response DTOs, and ProblemDetails mappers. Endpoints are registered in `src/Aspiready.Api/Program.cs` inside route groups that apply `.RequireAuthorization()`, `.AddEndpointFilter<AntiforgeryEndpointFilter>()`, and an explicit `.RequireRateLimit(...)` policy where appropriate.
- **Web (`src/web/src/app/features`)** holds standalone Angular components, lazy-loaded routes, and sidebar navigation definitions.
- **Tests (`tests/Aspiready.Tests` and `src/web/e2e`)** mirror the feature layout so `scripts/test-tiers.mjs` can map changed paths to affected test areas.

## Adding sidebar navigation items

The sidebars of the app shell (organization workspace) and admin shell (platform administration) are populated from a registry so new features register their own links without editing shell components.

Declare `NavigationItem` entries in `<area>.navigation.ts` and register them once in `src/web/src/app/app.config.ts`:

```ts
provideNavigation(...organizationNavigation, ...platformNavigation, ...invoiceNavigation)
```

| Field | Meaning |
|---|---|
| `id` | Unique, stable key. Registering the same `id` twice throws at application startup. |
| `area` | `'app'` (base path `/organizations/:organizationId/`) or `'admin'` (base path `/platform/`). |
| `label` | Translated string using `$localize` with an explicit `@@id`; add matching translations to `src/web/src/locale/messages.pt-BR.xlf` and `messages.es.xlf`. |
| `icon` | An `IconName` from `src/web/src/app/shared/icon/icon.ts`. Add a new Material Symbols SVG path there when you need a new icon. |
| `path` | Path relative to the area base (`''` is the area home). The matching route must exist in `organizations.routes.ts` or `platform.routes.ts`. |
| `order` | Ascending sort key. Use multiples of 10 to leave room. Foundation items use `5` (Organizations global fallback), `10` (Overview), `20` (Members), `30` (Notes example, removed with the example), and `90` (Settings) in `'app'`, plus `10` (Organizations) and `20` (Accounts) in `'admin'`. Ties keep registration order. |
| `visible` | Optional predicate `(context: NavigationContext) => boolean`; omitted means always visible. |
| `matches` | Optional extra path prefixes that keep the item active under other routes. Nested routes under `path` stay active automatically, so use `matches` only for separate prefixes (for example, keeping Members active under `invitations/...`). |
| `global` | Optional boolean. Links to the application root (`/organizations`) instead of an organization, used when no organization is in context. |

`NavigationContext` provides `organization` (`{ organizationId, role }` for the organization in the URL, or `null`) and `isPlatformAdministrator`. The sidebar recomputes visibility with signals whenever context changes. Visibility rules control UI display only — every API endpoint must enforce authorization on the server.

The active item is the one whose `path` (or `matches`) prefix is the longest match for the current URL and receives `aria-current="page"`. Inside the account area (`/account/*`), where no organization is in the URL, the app sidebar falls back to the browser's last used organization while it remains listed and active, and shows no organization items otherwise.

### Example: administrator-only Invoices page

```ts
import type { NavigationItem } from '../../core/navigation/navigation-item';
import { isAdministrator } from '../../shared/member-role/member-role';

export const invoiceNavigation: readonly NavigationItem[] = [
  {
    id: 'invoices',
    area: 'app',
    label: $localize`:@@shell.nav.invoices:Invoices`,
    icon: 'settings',
    path: 'invoices',
    order: 50,
    visible: ({ organization }) => organization !== null && isAdministrator(organization.role),
  },
];
```

Add the lazy `invoices` route under `src/web/src/app/features/organizations/organizations.routes.ts` (nested routes such as `invoices/:invoiceId` keep the sidebar item active automatically), wrap the page content in `app-shell-page`, and do not add a `<main>` element — the shell owns the single `<main id="main-content">`.

**Initial bundle budget**: navigation files are imported by `app.config.ts` and therefore land in the initial bundle (production warns at 500 kB and fails at 1 MB). Keep navigation files to plain data and small predicates — never import page components or feature services there, and keep routes behind `loadComponent` or `loadChildren`.

## Building organization-scoped features

Each organization has its own PostgreSQL database (`org_<32 hex chars>`), isolated from both the `platform` database and every other organization. The notes example (`src/Aspiready.Core/Features/Notes`) demonstrates the full pattern:

1. **Define the entity and configuration with `[OrganizationDatabase]`**

   Place the entity and its `IEntityTypeConfiguration<T>` under `src/Aspiready.Core/Features/<Area>` and decorate the configuration class with `[OrganizationDatabase]` (`src/Aspiready.Core/Infrastructure/Persistence/OrganizationDatabaseAttribute.cs`). Without `[OrganizationDatabase]`, `PlatformDbContext` picks it up instead. Add the corresponding `DbSet<T>` to `OrganizationDbContext` (`src/Aspiready.Core/Infrastructure/Persistence/OrganizationDbContext.cs`).

2. **Create an `OrganizationDbContext` migration**

   Use the local `dotnet ef` tool from the repository root:

   ```bash
   dotnet ef migrations add <Name> --context OrganizationDbContext \
     --project src/Aspiready.Core --startup-project src/Aspiready.Api \
     --output-dir Infrastructure/Persistence/OrganizationDatabase/Migrations
   ```

   On every start or deploy, `bootstrap` applies pending migrations to every organization database. If one organization's migration fails, only that organization's workspace routes return `503 organization.unavailable` until `bootstrap` succeeds; other organizations stay available.

3. **Enter through `OrganizationWorkspace.InvokeAsync`**

   Have the Minimal API endpoint call `OrganizationWorkspace.InvokeAsync` (`src/Aspiready.Core/Features/Organizations/Workspace/OrganizationWorkspace.cs`) with the caller's `accountId`, the route `organizationId`, and a message factory receiving the resolved `OrganizationMember`.

   - `OrganizationWorkspace` checks active membership in `PlatformDbContext` first and returns `NotFound` (`404`) to non-members without opening the organization database.
   - It verifies the organization database is at the current schema version and returns `Unavailable` (`503 organization.unavailable`) if not.
   - It dispatches the command or query via Wolverine's `InvokeForTenantAsync` so the handler receives an `OrganizationDbContext` connected to that organization's database.

4. **Follow the single-context and decision-before-mutation rules**

   - Inject `OrganizationDbContext` into tenant handlers — never inject a second `DbContext` into the same handler.
   - **Decision before mutation**: acquire any row locks, load the target entity, and evaluate every authorization and business rule **before** mutating entities, adding `OrganizationActivity` rows, or returning outgoing messages. A rejected operation must write nothing and queue nothing.
   - Record business history in `organization.OrganizationActivities` (identifiers and action names only — never titles, bodies, search terms, or personal data) in the same transaction as the state change.
   - Return outgoing Wolverine messages (such as notification commands) from the handler tuple so Wolverine persists them in the organization database's transactional outbox in the same transaction.

5. **Resolve people with `OrganizationPeople`**

   Organization databases store `AccountId` references rather than duplicating user profiles. Use `OrganizationPeople.ResolveAsync` (`src/Aspiready.Core/Features/Organizations/People/OrganizationPeople.cs`) to look up names and profile photo versions from the platform database while handling active members, former members, and deleted accounts consistently.

6. **Mark read-only platform Worker handlers `[NonTransactional]`**

   When a background Worker handler (such as sending an e-mail notification) only reads from `PlatformDbContext` and does not write to a database, decorate the handler class with `[NonTransactional]` (`Wolverine.Attributes`), as in `SendNoteDeletedEmailHandler`. This ensures Wolverine still marks the inbox envelope as handled cleanly.

> **Connection planning**: each organization adds connection pools (3 connections per organization per API/worker process). See [Database connections](deploy.md#database-connections) for the `max_connections` formula and when to adjust `PostgresConnectionLimit.MaxConnections`.

## OpenAPI and Angular client workflow

The API generates its OpenAPI specification on build, and Orval generates the typed Angular `HttpClient` services and models from it (`src/web/orval.config.ts`).

Whenever you add or change an API endpoint, request, or response:

1. Rebuild the API to update `src/Aspiready.Api/openapi/Aspiready.Api.json` (ensure the .NET 10 SDK is first on `PATH`):

   ```bash
   dotnet build src/Aspiready.Api/Aspiready.Api.csproj
   ```

2. Regenerate the Angular client from `src/web`:

   ```bash
   npm run api:generate
   ```

   Orval clears and regenerates `src/web/src/app/api/generated/` and formats the generated files with Prettier.

3. Commit both the updated OpenAPI JSON and the generated TypeScript files. The CI `contract drift` job repeats both commands and fails if either directory has uncommitted changes.

## Verifying changes with test tiers

Aspiready uses three test tiers driven by `scripts/test-tiers.mjs` and `scripts/test-tiers.config.json`:

| Tier | Command | What it runs |
|---|---|---|
| **Fast** | `node scripts/test-tiers.mjs fast` | `dotnet format --verify-no-changes`, Release build, `Unit` trait tests (`dotnet test --filter-trait "Category=Unit"`), `node --test scripts/test-tiers.test.mjs`, `npm run brand:check`, Prettier check, ESLint, Vitest, and localized Angular build |
| **Affected** | `node scripts/test-tiers.mjs affected` | Runs `fast`, maps files changed since `main` (or `--base <ref>` / `--files <paths>`) to affected backend integration areas and E2E areas, expands automatically on shared infrastructure changes, and always includes the smoke set for non-doc changes. Supports `--dry-run`, `--skip-fast`, `--skip-e2e`, and `--manage-stack` |
| **Full** | `node scripts/test-tiers.mjs full` | Runs `fast`, all backend integration areas, and the full E2E suite (functional specs, mobile layout specs, `pt-BR`/`es` localized copy checks, and WCAG 2.2 AA accessibility sweep). Pass `--visual` (or set `E2E_VISUAL=1`) to run screenshot specs across all 12 browser projects |

When you add a new feature area, register its path patterns and test namespaces/specs in `scripts/test-tiers.config.json` (and update `scripts/test-tiers.test.mjs`) so `affected` runs pick it up automatically.

## Remove the notes example

The notes feature is a sample organization-scoped slice intended to be removed before you build your product. Follow these steps in order:

1. **Delete the notes feature files and folders**:
   - `src/Aspiready.Core/Features/Notes` (entities, handlers, e-mail templates, and `NoteNotificationHostingExtensions`)
   - `src/Aspiready.Api/Features/Notes`
   - `src/web/src/app/features/notes`
   - `tests/Aspiready.Tests/Features/Notes`, `tests/Aspiready.Tests/Support/NoteScenario.cs`, and `tests/Aspiready.Tests/Api/Infrastructure/RateLimiting/NoteRateLimitTests.cs`
   - `src/web/e2e/notes`, `src/web/e2e/support/note-flow.ts`, `src/web/e2e/support/note-strings.ts`, and `src/web/e2e/visual/notes-screens.spec.ts`

2. **Remove registrations and references outside those folders**:
   - **Persistence**: remove `public DbSet<Note> Notes` from `src/Aspiready.Core/Infrastructure/Persistence/OrganizationDbContext.cs`.
   - **API**: remove the `noteReading` and `noteChanges` route groups (and unused `using`s) from `src/Aspiready.Api/Program.cs`; remove `NoteChanges` from `RateLimitPolicies`, `RateLimitingOptions`, and `RateLimitingHostingExtensions`; remove `note.*` entries from `ProblemCodes` and `ApiProblems`.
   - **Messaging**: remove `NoteNotificationEmailQueue`, its listener, and the `SendNoteDeletedEmailCommand` publish rule from `MessagingHostingExtensions`, and remove the queue from `tests/Aspiready.Tests/Infrastructure/IntegrationFixture.cs` and `tests/Aspiready.Tests/Infrastructure/Messaging/RabbitMqQueueTests.cs`.
   - **Worker**: remove `AddNoteNotificationDelivery()` from `src/Aspiready.Worker/Hosting/WorkerHostingExtensions.cs`.
   - **Web**: remove `notesNavigation` from `src/web/src/app/app.config.ts`, remove the `:organizationId/notes` route from `src/web/src/app/features/organizations/organizations.routes.ts`, and remove the `stickyNote` icon from `src/web/src/app/shared/icon/icon.ts` if nothing else uses it.
   - **Tests and tier config**: update `OrganizationModelTests`, `OrganizationNotesMigrationTests`, and `BootstrapRunnerTests.ExistingOrganizationDatabasesReceivePendingMigrations` for the remaining tables; remove notes visits/checks from `src/web/e2e/a11y/a11y.spec.ts` and `src/web/e2e/localization/copy-check.spec.ts`; remove the `notes` area rules, `NoteIsolationTests` backend smoke class, and `e2e/notes/notes-isolation.spec.ts` E2E smoke entry from `scripts/test-tiers.config.json` and update `scripts/test-tiers.test.mjs`.
   - **Docs**: remove the "Organization notes" section and "Note changes" rate-limit row from `docs/deploy.md`, and remove the `NoteChanges` row from `docs/configuration.md`.

3. **Add a migration that drops the `Notes` table**:

   Never delete or edit the squashed `Initial` migration (`src/Aspiready.Core/Infrastructure/Persistence/OrganizationDatabase/Migrations/20261217231713_Initial.cs`): it is already recorded in `__EFMigrationsHistory` of existing organization databases. Instead, add a forward migration:

   ```bash
   dotnet ef migrations add RemoveNotes --context OrganizationDbContext \
     --project src/Aspiready.Core --startup-project src/Aspiready.Api \
     --output-dir Infrastructure/Persistence/OrganizationDatabase/Migrations
   ```

   Inspect the generated migration to verify it drops `Notes` and nothing else (optionally delete legacy `NoteCreated`, `NoteEdited`, and `NoteDeleted` rows from `OrganizationActivities` in the same migration). Run `bootstrap` to apply the migration across existing organization databases.

   **Keep the shared workspace foundation**: retain `OrganizationActivities`, `OrganizationWorkspace`, `OrganizationPeople`, `src/Aspiready.Api/Features/Organizations/People`, `src/Aspiready.Api/Features/Organizations/Workspace`, and `src/web/src/app/shared/organization-person` — your own organization features build on them.

4. **Regenerate contracts, clean translations, and verify**:

   ```bash
   dotnet build src/Aspiready.Api/Aspiready.Api.csproj
   ```

   From `src/web`:

   ```bash
   npm run api:generate
   npx ng extract-i18n
   ```

   Remove the obsolete `notes.*` and `shell.nav.notes` units from `src/web/src/locale/messages.pt-BR.xlf` and `src/web/src/locale/messages.es.xlf`, then run `node scripts/test-tiers.mjs affected` (or `fast` plus targeted integration tests) to confirm everything builds, formats, and passes.
