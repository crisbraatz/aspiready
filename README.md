# Aspiready

A template for multi-tenant web products: an ASP.NET Core API, a background worker and an Angular
web app, orchestrated locally by .NET Aspire behind a Caddy reverse proxy with HTTPS.

## Prerequisites

- .NET SDK 10.0 (pinned in `global.json`). Ensure the .NET 10 SDK is first on `PATH`: the build generates
  the OpenAPI document with the `dotnet` it finds there. For a user-level install in `~/.dotnet`, set
  `DOTNET_ROOT=$HOME/.dotnet` and put it before other .NET locations on `PATH`.
- Aspire CLI 17.0 (`dotnet tool install --global Aspire.Cli --version 17.0.2`)
- Node.js 26.15.1 (pinned in `.nvmrc`; `nvm use`)
- A container runtime: Podman or Docker

<!-- rename-script:start -->
## Rename the template for your product

Run the cross-platform rename script once from the repository root after creating your repository from this template:

```bash
dotnet run rename.cs "Acme Portal"
```

The script updates `brand/product.json`, derives all casing variants (`display`, `lower`, `UPPER`, `Title`, `snake_case`, `kebab-case`, `PascalCase`), renames files, folders, projects, namespaces, cookies, storage keys, container images, backup CLI names, and local domains, syncs the web brand assets and OpenAPI client, and verifies formatting, build, and the fast test tier. On success it removes itself, this section, and its CI check; on failure it keeps itself and explains what failed.
<!-- rename-script:end -->

## Run locally

Enable the repository git hooks once (gitleaks on commit, OSV-Scanner on push; both tools must be
installed):

```bash
git config core.hooksPath .githooks
```

Start the stack and stop it:

```bash
aspire run
aspire stop
```

Aspire starts PostgreSQL, RabbitMQ, Valkey, RustFS, Mailpit, Caddy, the API, the worker and the
Angular dev server, and opens the dashboard with the endpoint of each resource. Use
`aspire run --detach` to keep the terminal free.

If you ran Aspiready before the `v1.0.0` migration squash, remove the previous local PostgreSQL data volume (`podman volume rm` or `docker volume rm` on the Aspire PostgreSQL volume) before starting the stack so `bootstrap` applies the squashed `Initial` migrations cleanly.

### Local URLs

Bookmarks (through Caddy, HTTPS on port 443):

| What | Address |
|---|---|
| Application | https://localhost |
| API reference (Scalar) | https://localhost/api/docs/ |
| Aspire dashboard | https://dashboard.localhost (the login link is printed by `aspire run`) |
| RabbitMQ management | https://rabbitmq.localhost |
| RustFS console | https://rustfs.localhost |
| Mailpit | https://mailpit.localhost |

Fixed ports on the host, for tools and direct access:

| What | Address |
|---|---|
| Aspire dashboard | https://localhost:17025 |
| Angular dev server | http://localhost:4200 |
| API | http://localhost:5080 |
| PostgreSQL | localhost:5432 |
| Valkey | localhost:6379 |
| RabbitMQ AMQP / management | localhost:5672 / http://localhost:15672 |
| RustFS S3 / console | http://localhost:9000 / http://localhost:9001 |
| Mailpit SMTP / UI | localhost:1025 / http://localhost:8025 |

Chrome, Edge and Firefox resolve `*.localhost` automatically. Safari and command-line tools may need
the names in `/etc/hosts`:

```text
127.0.0.1 dashboard.localhost rabbitmq.localhost rustfs.localhost mailpit.localhost
```

These URLs are for local development: port 443 is open on all interfaces, so other devices on the network can reach them.
The tools use their own logins: the dashboard token is in the `aspire run` output, and the RabbitMQ (`guest` and `rabbitmq-password`), RustFS (`rustfs-access-key`, `rustfs-secret-key`) and Mailpit (`aspiready` and `mailpit-ui-password`) credentials are under Parameters in the dashboard.

Docker Desktop and rootful Docker bind port 443 directly. Linux with rootless Podman needs this once, as an administrator:

```bash
sudo sysctl net.ipv4.ip_unprivileged_port_start=443
```

### First run

The first start asks for the `installer-email` parameter: the address that receives the installer
invitation. Enter it in the dashboard prompt (Aspire can save it to the AppHost user secrets), or set it
beforehand:

```bash
dotnet user-secrets set "Parameters:installer-email" you@example.com --project src/Aspiready.AppHost
```

Locally nothing leaves your machine. The `bootstrap` step runs before the API and the worker, creates
the installer invitation and the worker sends the e-mail to Mailpit.

1. Open Mailpit at https://mailpit.localhost (or http://localhost:8025) and sign in with the user
   `aspiready` and the `mailpit-ui-password` parameter from the dashboard.
2. Open the message "Set up your aspiready installation" and follow its link. The link is valid for 24 hours
   and works once. The browser URL loses the `#token=` part as soon as the page loads.
3. Enter your name, create a passkey with your device, save the recovery key (it is shown once) and tick the
   confirmation. The account is ready and you are signed in. The name you type is kept in the browser's
   `sessionStorage` (this tab only) until the account is created, so a reload does not lose it, and removed
   at acceptance.

If the link expires before you use it, restart the stack: `bootstrap` runs on every start and sends a fresh
invitation to the same address while nobody has accepted one. It also sends again an invitation that is
still valid but whose e-mail was never sent (for example the SMTP server was down). A first e-mail can in rare
cases reach a token that was not stored (the send happens before the commit); the next `bootstrap` run then
sends a new one. After the installer account exists, `bootstrap`
does not invite again.

### Podman

Aspire uses Podman automatically when Docker is not installed. To force it:

```bash
export ASPIRE_CONTAINER_RUNTIME=podman
```

Give the Podman machine enough room for the whole stack:

```bash
podman machine set --cpus 4 --memory 8192
podman machine start
```

The integration tests (`dotnet test`) start containers with Testcontainers. On macOS, point them at the
Podman socket and disable Ryuk, the cleanup container, which does not work reliably with Podman and
makes the suite fail:

```bash
export DOCKER_HOST=unix://$(podman machine inspect --format '{{.ConnectionInfo.PodmanSocket.Path}}')
export TESTCONTAINERS_RYUK_DISABLED=true
```

### Trust the local HTTPS certificate

Caddy issues certificates for `localhost` from its own local authority. Copy its root certificate
out of the running Caddy container (find the name with `podman ps`) and trust it once.

macOS:

```bash
podman cp <caddy-container>:/data/caddy/pki/authorities/local/root.crt /tmp/root.crt
sudo security add-trusted-cert -d -r trustRoot -k /Library/Keychains/System.keychain /tmp/root.crt
```

Linux:

```bash
podman cp <caddy-container>:/data/caddy/pki/authorities/local/root.crt /tmp/root.crt
sudo cp /tmp/root.crt /usr/local/share/ca-certificates/root.crt
sudo update-ca-certificates
```

Windows:

```bat
podman cp <caddy-container>:/data/caddy/pki/authorities/local/root.crt %TEMP%/root.crt
certutil -addstore -f "ROOT" %TEMP%/root.crt
```

With Docker, use `docker cp`. Firefox keeps its own store: import `root.crt` under Settings,
Privacy & Security, Certificates, Authorities.

Node does not read the system store. To run Playwright locally, point it at the exported root:

```bash
export NODE_EXTRA_CA_CERTS=/tmp/root.crt
```

## Test and lint

Backend:

```bash
dotnet build
dotnet test
dotnet format --verify-no-changes
```

Frontend (from `src/web`):

```bash
npm ci
npm test
npm run lint
npm run build
```

End-to-end tests run against a separate Docker Compose stack that is generated with `aspire publish`
(the published images, an internal Caddy certificate authority and Mailpit as the SMTP server, with
no web interface login). CI uses the same scripts in `.github/e2e`. From `src/web`:

```bash
npm ci
npx playwright install chromium
npm run e2e:stack:images
npm run e2e:stack:up
```

Then trust the stack's Caddy root certificate and run the tests. On Linux, `bash ../../.github/e2e/trust-caddy-root.sh`
does it for Chromium (it needs `certutil` from `libnss3-tools`). On macOS the script extracts
`caddy-root.crt` into the work folder (`E2E_WORK_DIR`) and prints the SPKI hash of the Caddy intermediate
certificate. You can add the root to the keychain as described above, or skip the keychain and let Chromium
trust only that key by exporting the printed `E2E_CADDY_SPKI` value; Playwright then passes
`--ignore-certificate-errors-spki-list` to Chromium. Other certificate errors still fail the tests.

```bash
export E2E_RESET_COMMAND='bash ../../.github/e2e/reset-installation.sh'
npm run e2e
npm run e2e:stack:down
```

`npm run e2e:stack:down` deletes the stack and its volumes. With Podman, export these first, and use
other host ports when the Aspire stack is running (it holds 443 and 8025):

```bash
export E2E_ENGINE=podman E2E_COMPOSE="podman compose" ASPIRE_CONTAINER_RUNTIME=podman
export E2E_HTTPS_PORT=8443 E2E_MAILPIT_PORT=18025
export E2E_BASE_URL=https://localhost:8443 E2E_MAILPIT_URL=http://localhost:18025
```

| Variable | Meaning | Default |
|---|---|---|
| `E2E_BASE_URL` | Address of the site under test | `https://localhost` |
| `E2E_MAILPIT_URL` | Mailpit API read by the `mailbox` fixture | `http://localhost:8025` |
| `E2E_MAILPIT_USERNAME`, `E2E_MAILPIT_PASSWORD` | Basic-auth credentials when Mailpit asks for them (the Aspire stack does) | unset |
| `E2E_INSTALLER_EMAIL` | Address that receives the installer invitation | `installer@example.test` |
| `E2E_CADDY_SPKI` | SPKI hash of the stack's Caddy intermediate certificate, trusted by Chromium instead of the keychain (printed by `trust-caddy-root.sh` on macOS) | unset |
| `E2E_RESET_COMMAND` | Command run by the `freshInstallation` fixture: drops the platform and organization databases, purges the queues, flushes Valkey and runs `bootstrap` again | required by happy-path specs |
| `E2E_ENGINE`, `E2E_COMPOSE` | Container engine and compose command used by the scripts | `docker`, `docker compose` |
| `E2E_HTTPS_PORT`, `E2E_MAILPIT_PORT` | Host ports of the proxy and of Mailpit | `443`, `8025` |
| `E2E_WORK_DIR` | Folder for the generated compose file, `.env` and certificate | a temporary folder |

Playwright runs one worker: the specs share one installation, and the happy-path specs reset it.

### Test tiers

Aspiready uses three test tiers to keep local checks fast while ensuring thorough regression coverage in CI:

- **Fast** (`node scripts/test-tiers.mjs fast`): Runs backend format verification, build, and the `Unit` trait test suite (`dotnet test --filter-trait "Category=Unit"`), plus script self-tests (`node --test scripts/test-tiers.test.mjs`), and frontend Prettier, ESLint, Vitest, and localized Angular build.
- **Affected** (`node scripts/test-tiers.mjs affected`): Maps changed file paths since `main` (or a custom `--base <ref>` / `--files <paths>` list) to backend integration areas and E2E areas. Automatically expands to the whole layer on shared infrastructure changes, and always runs the smoke set (sign-in, shell, isolation) for non-documentation changes. Supports `--dry-run`, `--skip-fast`, `--skip-e2e`, and `--manage-stack`.
- **Full** (`node scripts/test-tiers.mjs full`, optional `--visual`): Runs the `fast` tier, all 6 backend integration areas, and the complete E2E suite (functional specs on `en-light-desktop`, layout specs also on `en-light-mobile`, localized copy check on `pt-BR` and `es`, and WCAG 2.2 AA accessibility sweep across all 12 projects). Passing `--visual` or setting `E2E_VISUAL=1` runs visual specs across all 12 projects.

#### Local vs CI Policy

- **Local policy**: The **affected** tier (`node scripts/test-tiers.mjs affected`) must pass locally before saving or committing changes.
- **CI policy**: The **full** tier runs in parallel jobs and sharded matrix runners in CI on version tags (`v*`) and manual `workflow_dispatch`.

#### Timeouts and Configuration

Every local runner and CI job timeout is derived dynamically from measured durations recorded in `scripts/test-tiers.config.json` (using short limits for single areas and sized shards for full runs). If suite durations shift, update `measuredMinutes` in `scripts/test-tiers.config.json`.

#### Optional Nightly Schedule

Adopters who want scheduled nightly full runs can add a `schedule:` block to `.github/workflows/ci.yml` (`scripts/test-tiers.mjs` automatically resolves `schedule` events to the `full` tier):

```yaml
on:
  schedule:
    - cron: '0 3 * * *'
```

### Running tests

Integration tests start PostgreSQL 19.0, RabbitMQ 4.4.2 and Valkey 9.2.2 with Testcontainers and share them
across the whole test run. Before each test, Respawn empties the platform database (keeping
`__EFMigrationsHistory`), Wolverine resets its resources and Valkey is flushed. Traits are `Unit` and `Integration`;
run one kind with `dotnet test --filter-trait "Category=Integration"`. Each organization has its own database and its own
connection pool (3 connections per process), so the test PostgreSQL runs with `max_connections=1000`: tests that
create many organizations would exhaust the default of 100.

With Docker (CI and Docker Desktop) nothing needs configuring. With Podman, point Testcontainers at the machine
socket and tell its resource reaper where the socket lives inside the machine:

```bash
export DOCKER_HOST=unix://$(podman machine inspect --format '{{.ConnectionInfo.PodmanSocket.Path}}')
export TESTCONTAINERS_DOCKER_SOCKET_OVERRIDE=/run/podman/podman.sock
dotnet test
```

The reaper needs a rootful Podman machine (`podman machine set --rootful`). If you prefer a rootless machine,
set `TESTCONTAINERS_RYUK_DISABLED=true` on your computer only and remove leftover containers with `podman ps -a`.

## Build on the template

### Add navigation items

The sidebar of the app shell (the organization workspace) and of the admin shell (platform administration)
is built from a registry, so a feature adds its pages without editing the shells (see
`.tailor/decisions/0026-navigation-registry-through-a-multi-provider-token.md`). A feature declares
`NavigationItem`s in `<area>.navigation.ts` and registers them once in `src/web/src/app/app.config.ts`:

```ts
provideNavigation(...organizationNavigation, ...platformNavigation, ...invoiceNavigation)
```

| Field | Meaning |
|---|---|
| `id` | Unique, stable key. Registering the same `id` twice throws when the app starts. |
| `area` | `'app'` (base path `/organizations/:organizationId/`) or `'admin'` (base path `/platform/`). |
| `label` | Already translated: `$localize` with an explicit `@@id`, then add the id to `src/web/src/locale/messages.pt-BR.xlf` and `messages.es.xlf`. |
| `icon` | An `IconName` from `shared/icon/icon.ts`. A new icon is one more Material Symbols path in that map. |
| `path` | Path relative to the area base; `''` is the area home. The route must exist in `organizations.routes.ts` or `platform.routes.ts`. |
| `order` | Ascending sort. Use multiples of 10 to leave room; the foundation uses 10 (Overview), 20 (Members) and 90 (Settings) in the app area, plus 30 (Notes, the example below, which you remove with it), and 10 and 20 in the admin area. Ties keep registration order. |
| `visible` | Optional rule `(context: NavigationContext) => boolean`; absent means always visible. |
| `matches` | Optional extra path prefixes that keep the item active under other prefixes. Pages nested under `path` are already part of the item, so use it only for a different prefix, for example a Members item that stays active on `invitations/...`. |
| `global` | Optional. Marks an item that links to the application root (`/organizations`) instead of an organization, such as the Organizations list shown while no organization is in context. |

`NavigationContext` has `organization` (`{ organizationId, role }` of the organization in the URL, or `null`) and
`isPlatformAdministrator`. The sidebar re-evaluates rules with signals whenever the context changes. A rule only
decides what is shown: the API must still authorize every request, because hiding a link protects nothing.

The active item is the one whose `path` (or `matches`) prefix is the longest match for the current URL and gets
`aria-current="page"`. In the account area (`/account/*`) there is no organization in the URL, so the app
sidebar falls back to the last used organization of this browser while it is still listed and active, and
shows no items otherwise.

Example: an Invoices page visible only to organization Administrators.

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

Then add the lazy route `invoices` (nested pages such as `invoices/:invoiceId` stay active automatically) under the
organization routes, render the page inside `app-shell-page`, and keep `main` out of it: the shell owns the single
`<main id="main-content">`.

Bundle budget: item files are imported by `app.config.ts`, so they ship in the initial bundle (the production
budget warns at 500 kB and fails at 1 MB). Keep them to data and tiny rules: import no components, services or
page code, and keep the pages behind `loadComponent` or `loadChildren`.

### Organization notes (example)

The notes page is a small example business feature. It exists only to show how a feature that belongs to one
organization is built on this template, and you remove it before building the real product (steps below). One path
through it proves the foundation:

- The API answers only members of an active organization. `OrganizationWorkspace` checks the membership in the
  platform database first and answers `404` to everyone else without opening the organization database.
- The note is written to the organization's own database, together with a row in its `OrganizationActivities`
  history (ids only), in one transaction.
- Deleting someone else's note queues an e-mail in that same transaction (the organization outbox). The worker
  delivers it.
- The notes tables come from one migration lineage, `OrganizationDbContext`, that `bootstrap` applies to every
  organization database, including the ones that already exist.

To write an organization feature of your own:

1. Put the entity and its `IEntityTypeConfiguration` under `src/Aspiready.Core/Features/<Feature>` and mark the
   configuration with `[OrganizationDatabase]`. Without the attribute it lands in the platform model. Add a
   `DbSet` to `OrganizationDbContext`.
2. Create the migration for the organization context. The tool manifest in the repository provides `dotnet ef`:

   ```bash
   dotnet ef migrations add <Name> --context OrganizationDbContext \
     --project src/Aspiready.Core --startup-project src/Aspiready.Api \
     --output-dir Infrastructure/Persistence/OrganizationDatabase/Migrations
   ```

   `bootstrap` runs on every start and applies it to every organization database. An organization whose migration
   failed answers `503 organization.unavailable` on its own routes until `bootstrap` succeeds; the others keep
   working.
3. Have the endpoint call `OrganizationWorkspace.InvokeAsync` with the account id, the organization id and a
   command that takes the `OrganizationMember` the workspace builds. The handler receives `OrganizationDbContext`
   for the organization database. Write the change and its `OrganizationActivity` row through that context, and
   look up names and photos with `OrganizationPeople`. Never take a second `DbContext` in the handler.
4. A handler that only reads the platform database and does not write to the organization database (for example,
   the worker handler that sends the e-mail) is marked `[NonTransactional]`, so its inbox row still ends as handled.

The reasons are in `.tailor/decisions/0027-organization-data-access-and-business-activity.md`. Every organization adds
connection pools: plan PostgreSQL `max_connections` for organizations times the pool size (3 per organization and
process, see `OrganizationConnectionFactory`). The AppHost sets `max_connections=800`; the formula and how to
recompute it are in [Database connections](docs/deploy.md#database-connections).

### Remove the notes example

Do this before you build the real product, in this order:

1. Delete the folders and files of the feature:
   - `src/Aspiready.Core/Features/Notes` (handlers, e-mail templates and `NoteNotificationHostingExtensions`)
   - `src/Aspiready.Api/Features/Notes`
   - `src/web/src/app/features/notes`
   - `tests/Aspiready.Tests/Features/Notes`, `tests/Aspiready.Tests/Support/NoteScenario.cs` and
     `tests/Aspiready.Tests/Api/Infrastructure/RateLimiting/NoteRateLimitTests.cs`
   - `src/web/e2e/notes`, `src/web/e2e/support/note-flow.ts`, `src/web/e2e/support/note-strings.ts` and
     `src/web/e2e/visual/notes-screens.spec.ts`
2. Remove the registrations that pointed to it:
   - `OrganizationDbContext`: the `Notes` DbSet.
   - Api: the `noteReading` and `noteChanges` route groups in `Program.cs` (with the `using`s), the
     `NoteChanges` policy (`RateLimitPolicies`, `RateLimitingOptions`, `RateLimitingHostingExtensions`), the `note.*`
     codes in `ProblemCodes` and `ApiProblems`.
   - Messaging: `NoteNotificationEmailQueue`, its listener and the `SendNoteDeletedEmailCommand` publish rule in
     `MessagingHostingExtensions`, and the queue in `tests/Aspiready.Tests/Infrastructure/IntegrationFixture.cs`
     (and `RabbitMqQueueTests`).
   - Worker: `AddNoteNotificationDelivery()` in `WorkerHostingExtensions`.
   - Web: the `notesNavigation` line in `src/web/src/app/app.config.ts`, the `:organizationId/notes` route in
     `organizations.routes.ts` and the `stickyNote` icon in `shared/icon/icon.ts` if nothing else uses it.
   - Tests and tier config that name notes outside the folders above: `OrganizationModelTests`,
     `OrganizationNotesMigrationTests`, `BootstrapRunnerTests.ExistingOrganizationDatabasesReceivePendingMigrations`
     (rewrite them for the tables that remain), `src/web/e2e/a11y/a11y.spec.ts`,
     `src/web/e2e/localization/copy-check.spec.ts`, `scripts/test-tiers.config.json` (remove the `notes` area
     rules and `notes-isolation` smoke entries), and `scripts/test-tiers.test.mjs`.
   - Docs: the "Organization notes" section and the "Note changes" row in `docs/deploy.md`.
3. Add a new migration that drops the table. Never delete the `Initial` migration or edit it: it is
   already applied in every organization database, and the history of each database must stay consistent.

   ```bash
   dotnet ef migrations add RemoveNotes --context OrganizationDbContext \
     --project src/Aspiready.Core --startup-project src/Aspiready.Api \
     --output-dir Infrastructure/Persistence/OrganizationDatabase/Migrations
   ```

   Check that it drops `Notes` and nothing else, then run `bootstrap`: it applies the drop to every organization
   database. Keep `OrganizationActivities`, `OrganizationWorkspace`, `OrganizationPeople`, the Api files in
   `src/Aspiready.Api/Features/Organizations/People` and `Workspace`, and the web `shared/organization-person` component: they are the foundation of your own features. Delete the old
   `NoteCreated`, `NoteEdited` and `NoteDeleted` activity rows in the same migration if you do not want to keep them.
4. From `src/web`, run `npm run api:generate`, then remove the `notes.*` units and `shell.nav.notes` from
   `src/web/src/locale/messages.xlf`, `messages.pt-BR.xlf` and `messages.es.xlf` (`npx ng extract-i18n` regenerates the
   source file). Run `dotnet build`, `dotnet test`, `dotnet format --verify-no-changes`, and `npm test`,
   `npm run lint` and `npm run build` in `src/web`.

## Deploy

See [docs/deploy.md](docs/deploy.md). The published Compose stack includes automated, client-side encrypted
PostgreSQL and RustFS backups; see [Backups](docs/deploy.md#5-backups) for setup, monitoring and restore
steps.

## License

[MIT](LICENSE)
