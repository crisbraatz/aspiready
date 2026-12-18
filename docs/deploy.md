# Deploy guide

Step by step to put Aspiready online on a Linux VPS with Docker Compose. Tailor generated the pipeline
files `.github/workflows/deploy.yml` and `.github/workflows/deploy-environment.yml`; these steps happen
on your VPS, DNS provider and GitHub, and are done by you. Tailor never deploys, creates accounts or
handles credentials.

## How the pipeline works

1. A push to `main` runs the `ci` workflow.
2. When `ci` succeeds, the `deploy` workflow starts for the same commit.
3. The `publish` job logs in to `ghcr.io` with the workflow token and builds the images:
   `dotnet publish /t:PublishContainer` for the API and the worker, and `docker build` plus `docker push` for
   the proxy (Caddy with the Angular builds) and the backup service. The four images are
   `ghcr.io/<owner>/aspiready-api`, `aspiready-worker`, `aspiready-proxy` and `aspiready-backup`, tagged with
   the full commit SHA. It then runs `aspire publish` to generate `docker-compose.yaml`, which takes the image
   references from the `API_IMAGE`, `WORKER_IMAGE`, `BOOTSTRAP_IMAGE`, `PROXY_IMAGE` and `BACKUP_IMAGE`
   variables, and stores it as a workflow artifact. `bootstrap` is the worker image started with the `bootstrap`
   argument, so no extra image is built.
4. If the repository variable `STAGING_ENABLED` is `true`, the `deploy staging` job runs first.
5. The `deploy production` job runs after staging succeeded or was skipped. It waits for the approval
   rules of the `production` Environment.
6. Each deploy job copies `docker-compose.yaml` and a generated `.env` (with the image references
   for the commit SHA and the settings of section 2) to the server over SSH, runs
   `docker compose pull` and `docker compose up -d --remove-orphans`, and then waits for the site to
   answer over HTTPS.

The stack on the server is: PostgreSQL, RabbitMQ, Valkey, RustFS, the Aspire Dashboard
(`mcr.microsoft.com/aspire/dashboard:17.0.1`), the `bootstrap` step, the API, the worker, the proxy
(Caddy with the Angular builds) and the `backup` service (non-root, no exposed ports, no Docker socket).
Only the proxy publishes ports 80 and 443.

`bootstrap` runs to completion on every deploy that changes its image (every new commit), after PostgreSQL and RabbitMQ report healthy and before the
API and the worker start (`docker compose up` waits for it to exit successfully). It creates the platform
database when missing, applies the migrations and, until the installer account exists, prepares the installer
invitation. It never restarts on its own (`restart: "no"`). If it fails, the API and the worker do not start:
read `docker compose logs bootstrap`.

The Compose network uses the fixed subnet `172.30.0.0/24` (set in the AppHost). The API trusts forwarded
headers only from that subnet and refuses to start without a configured network outside Development, so
make sure the subnet does not overlap a network already used on the VPS. The API and the worker send
telemetry to the dashboard with `DASHBOARD_OTLP_API_KEY`. The API reference (Scalar, at `/api/docs/`) is
on in `staging` and off in `production`; the deploy workflow sets `API_REFERENCE_ENABLED` accordingly.

## 1. Account

You need a Linux VPS per environment, a domain, and a GitHub repository with Actions enabled.

1. Create the VPS (one for `production`; one more for `staging` if you enable it). Ports 80 and 443 are
   bound by the proxy, so two environments cannot share a host.
2. Install Docker Engine and the Docker Compose plugin from Docker's official repository for your
   distribution.
3. Create a deploy user without a password and without `sudo`, and add it to the `docker` group. Membership
   of that group is root-equivalent on the host, so use this user for deployments only.
4. Generate a dedicated SSH key pair on your machine and add the public key to the deploy user's
   `~/.ssh/authorized_keys`:

   ```bash
   ssh-keygen -t ed25519 -f aspiready-deploy -C aspiready-deploy -N ""
   ```

5. Open the firewall for inbound TCP 22, 80 and 443 only. The dashboard container publishes no host port and is
   served only through the proxy.
6. Create DNS `A` (and `AAAA`) records for two names pointing to the VPS: the site address (for example
   `app.example.com`) and the dashboard address (for example `dashboard.example.com`). Caddy requests
   Let's Encrypt certificates for both on first start, so the records must resolve before the first deploy.
7. Create the deployment directory on the VPS, owned by the deploy user, for example `/opt/aspiready`.
8. Log the deploy user in to GitHub Container Registry so the server can pull the images. Create a token
   with only the `read:packages` scope and run, on the VPS:

   ```bash
   docker login ghcr.io -u <github-user>
   ```

   Alternatively, make the four packages public after the first publish (the repository is public) and skip
   the login.

## 2. Credentials and secrets

Create two GitHub Environments in the repository settings, `staging` and `production`. Add the following to
each one (Settings, Environments, select the Environment). Values differ per environment. For the full
reference of all application settings (including keys not exposed by the deploy workflow), see
[Configuration reference](configuration.md).

Environment secrets:

| Name | Holds |
|---|---|
| `DEPLOY_HOST` | Host name or IP address of the VPS |
| `DEPLOY_USER` | The deploy user |
| `DEPLOY_SSH_KEY` | The private key generated in step 1 (the whole file) |
| `DEPLOY_KNOWN_HOSTS` | The server's host key line, from `ssh-keyscan -t ed25519 <host>`; verify the fingerprint against the one reported by your provider's console |
| `POSTGRES_PASSWORD` | Password of the `postgres` superuser |
| `RABBITMQ_PASSWORD` | Password of the RabbitMQ `guest` user |
| `VALKEY_PASSWORD` | Valkey password |
| `RUSTFS_ACCESS_KEY` | RustFS access key (20 or more characters) |
| `RUSTFS_SECRET_KEY` | RustFS secret key (40 or more characters) |
| `DASHBOARD_BROWSER_TOKEN` | Token that signs in to the Aspire Dashboard |
| `DASHBOARD_OTLP_API_KEY` | API key for telemetry sent to the dashboard |
| `DATA_PROTECTION_KEY` | Required in both `staging` and `production`. 32-byte Base64 master key (`openssl rand -base64 32`) used to encrypt ASP.NET Core Data Protection keys at rest with AES-256-GCM. Keep a copy in a secret manager outside both the VPS and the backup bucket |
| `DATA_PROTECTION_PREVIOUS_KEYS` | Optional. Empty (create an empty secret) or a comma-separated list of previous 32-byte Base64 keys used during zero-downtime rotation to decrypt older key-ring rows |
| `BOOTSTRAP_INSTALLER_EMAIL` | E-mail address that receives the installer invitation (personal data, so a secret) |
| `SMTP_PASSWORD` | Password of the SMTP account; leave it empty (but still create the secret) when the server needs no login |
| `BACKUP_ENCRYPTION_PASSWORD` | Passphrase for client-side `restic` encryption. Required in `production` and whenever `BACKUP_REPOSITORY` is set; leave empty when `BACKUP_REPOSITORY` is empty. Keep a copy outside the VPS and outside the backup bucket |
| `BACKUP_S3_ACCESS_KEY` | Access key for the off-host backup bucket. Required when `BACKUP_REPOSITORY` starts with `s3:`; leave empty when `BACKUP_REPOSITORY` is empty |
| `BACKUP_S3_SECRET_KEY` | Secret key for the off-host backup bucket. Required when `BACKUP_REPOSITORY` starts with `s3:`; leave empty when `BACKUP_REPOSITORY` is empty |

Environment variables:

| Name | Holds |
|---|---|
| `DEPLOY_PATH` | Absolute deployment directory on the VPS, for example `/opt/aspiready` |
| `SITE_ADDRESS` | Public host name of the application |
| `DASHBOARD_ADDRESS` | Public host name of the dashboard |
| `ACME_EMAIL` | Contact e-mail for Let's Encrypt |
| `BOOTSTRAP_INSTALLER_LANGUAGE` | Language of the invitation e-mail and link: `en`, `pt-BR` or `es`. Default `en` |
| `LOCALIZATION_MODE` | `multi` shows the language selector, `single` hides it. Default `multi` |
| `LOCALIZATION_LANGUAGE` | Language used in `single` mode and as the default: `en`, `pt-BR` or `es`. Default `en` |
| `STORAGE_BUCKET` | Name of the private RustFS bucket (3 to 63 lowercase letters, digits and hyphens). Default `aspiready`. Do not change it after organizations have logos |
| `ORGANIZATIONS_ALLOW_MULTIPLE` | `true` lets platform administrators create more than one organization, `false` keeps a single organization. Default `false` |
| `SMTP_HOST` | SMTP server host name (required) |
| `SMTP_PORT` | SMTP server port. Default `587` |
| `SMTP_SECURE_SOCKET_OPTIONS` | `StartTls` or `SslOnConnect` only; the deploy fails on any other value. Default `StartTls` |
| `SMTP_USERNAME` | SMTP login; leave empty when the server needs none |
| `SMTP_FROM_ADDRESS` | Sender address of the e-mails (required) |
| `SMTP_FROM_NAME` | Sender name. Default `aspiready` |
| `SUPPORT_EMAIL` | Optional. Support e-mail address shown on the account recovery screen. Empty is allowed |
| `SUPPORT_URL` | Optional. Absolute `http` or `https` address of a support page shown on the account recovery screen. Empty is allowed |
| `BACKUP_REPOSITORY` | Off-host `restic` repository URL (for example `s3:https://<endpoint>/<bucket>`). Required in `production`; optional in `staging` (empty keeps `backup` healthy and idle/disabled). Partial backup settings fail the deploy in every environment |
| `BACKUP_S3_REGION` | Region sent to the backup S3 endpoint. Default `us-east-1` |
| `BACKUP_SCHEDULE` | Cron schedule (UTC) for automated backups. Default `0 3 * * *` |
| `BACKUP_CHECK_SCHEDULE` | Cron schedule (UTC) for repository integrity checks (`restic check`). Default `0 4 * * 0` |
| `BACKUP_KEEP_DAILY` | Daily snapshots retained (non-negative integer). Default `14` |
| `BACKUP_KEEP_WEEKLY` | Weekly snapshots retained (non-negative integer). Default `8` |
| `BACKUP_KEEP_MONTHLY` | Monthly snapshots retained (non-negative integer). Default `6`. At least one of daily, weekly or monthly must be greater than zero |
| `BACKUP_HEALTHCHECK_URL` | Optional. Absolute `http://` or `https://` dead-man's-switch URL without whitespace. Default empty |

The deploy job writes these names into `.env` (`BOOTSTRAP_INSTALLER_EMAIL` as `INSTALLER_EMAIL` and
`BOOTSTRAP_INSTALLER_LANGUAGE` as `INSTALLER_LANGUAGE`, the others with the same name) and stops with
an error when a required value is empty, backup configuration is partial, or an enumerated value is not one of
the allowed ones. The compose file maps them to the .NET configuration keys read by the `bootstrap`, `worker`
and `api` services, and to the environment variables read by the `backup` service:

| `.env` name | Configuration key / container variable | Service |
|---|---|---|
| `INSTALLER_EMAIL` | `Bootstrap__InstallerEmail` | bootstrap |
| `INSTALLER_LANGUAGE` | `Bootstrap__InstallerLanguage` | bootstrap |
| `DATA_PROTECTION_KEY`, `DATA_PROTECTION_PREVIOUS_KEYS` | `DataProtection__KeyEncryptionKey`, `DataProtection__PreviousKeyEncryptionKeys` | api |
| `LOCALIZATION_MODE`, `LOCALIZATION_LANGUAGE` | `Localization__Mode`, `Localization__Language` | api, bootstrap, worker |
| `SMTP_HOST`, `SMTP_PORT`, `SMTP_SECURE_SOCKET_OPTIONS`, `SMTP_USERNAME`, `SMTP_PASSWORD`, `SMTP_FROM_ADDRESS`, `SMTP_FROM_NAME` | `Smtp__Host`, `Smtp__Port`, `Smtp__SecureSocketOptions`, `Smtp__UserName`, `Smtp__Password`, `Smtp__FromAddress`, `Smtp__FromName` | bootstrap, worker |
| `RUSTFS_ACCESS_KEY`, `RUSTFS_SECRET_KEY`, `STORAGE_BUCKET` | `Storage__AccessKey`, `Storage__SecretKey`, `Storage__Bucket` (and `Storage__ServiceUrl`, fixed to the `rustfs` service) | api, bootstrap, worker |
| `POSTGRES_PASSWORD`, `RUSTFS_ACCESS_KEY`, `RUSTFS_SECRET_KEY`, `STORAGE_BUCKET` | `POSTGRES_PASSWORD`, `STORAGE_ACCESS_KEY`, `STORAGE_SECRET_KEY`, `STORAGE_BUCKET` (plus fixed `POSTGRES_HOST=postgres`, `POSTGRES_PORT=5432`, `POSTGRES_USER=postgres` and `STORAGE_SERVICE_URL` for `rustfs`) | backup |
| `BACKUP_REPOSITORY`, `BACKUP_ENCRYPTION_PASSWORD`, `BACKUP_S3_ACCESS_KEY`, `BACKUP_S3_SECRET_KEY`, `BACKUP_S3_REGION`, `BACKUP_SCHEDULE`, `BACKUP_CHECK_SCHEDULE`, `BACKUP_KEEP_DAILY`, `BACKUP_KEEP_WEEKLY`, `BACKUP_KEEP_MONTHLY`, `BACKUP_HEALTHCHECK_URL` | Same environment variable names | backup |
| `ORGANIZATIONS_ALLOW_MULTIPLE` | `Organizations__AllowMultiple` | api, bootstrap, worker |
| `SITE_ADDRESS` | `Site__PublicUrl` (`https://<site address>`), `Passkeys__ServerDomain` | bootstrap, worker, api |
| `SUPPORT_EMAIL`, `SUPPORT_URL` | `Support__Email`, `Support__Url` | api, worker |

Repository variable (Settings, Secrets and variables, Actions, Variables):

| Name | Holds |
|---|---|
| `STAGING_ENABLED` | `true` to deploy to `staging` before `production`. Unset or any other value skips staging |

Rules for secret values: generate them with a password manager, use letters and digits only — except
`DATA_PROTECTION_KEY` and `DATA_PROTECTION_PREVIOUS_KEYS`, which use Base64 — (the generated
`.env` wraps values in single quotes, so a single quote or a line break breaks it: the deploy job stops with an
error, naming the setting but never its value, when any rendered value contains a single quote or a line
break), and never reuse a value between environments. The workflow never prints them. If one leaks, rotate it and delete the affected log.

Approval rules for the `production` Environment: add required reviewers (Settings, Environments,
`production`, Required reviewers). The reviewer rule lives only in GitHub settings, not in the workflow.

### Production approval only when staging is on

The default implemented in `deploy.yml` always requires approval for `production`. When staging is off,
that approval is the only gate; when staging is on, the approval comes after a successful staging deploy.

If you want approval only when staging is on, use one of these options.

- Option A (default, no change): `production` always has required reviewers. Approving is a one-click step
  when you do not need the pause.
- Option B: two Environments. Keep `production` with required reviewers and create `production-direct`
  with the same secrets and variables and no reviewers. In `deploy.yml`, change the `environment` input of
  the `deploy-production` job to
  `${{ vars.STAGING_ENABLED == 'true' && 'production' || 'production-direct' }}`. The `app-environment`
  input stays `production`, so the proxy still runs in production mode.

## 3. Connect the repository

1. Settings, Actions, General: allow GitHub Actions, and keep the default workflow permissions read-only;
   the workflows request the permissions they need.
2. Protect `main` (Settings, Branches, add a branch protection rule or ruleset): require a pull request and
   require the `verify` status check before merging (which gates on all planned CI jobs: `backend`, `contract drift`,
   `frontend`, `e2e`, `proxy`, `backup`, `osv-scanner`, and `gitleaks`).
3. Optional: add a CODEOWNERS entry for `.github/workflows/` so workflow changes need your approval.
4. Enable Dependabot alerts. `.github/dependabot.yml` already schedules weekly updates for GitHub Actions,
   NuGet and npm.

## 4. First deploy

1. Check that DNS resolves for both names, that the VPS accepts the deploy key
   (`ssh -i aspiready-deploy <user>@<host> docker compose version`) and that the VPS can pull from
   `ghcr.io`.
2. Set the repository variable `STAGING_ENABLED` to `true` if you want to start with staging.
3. Merge a change into `main` through a pull request. Wait for `ci` to pass; the `deploy` workflow starts.
4. If the `publish` job created the packages as private, confirm that the VPS login from step 1 can read
   them.
5. Approve the deployment when GitHub asks (required reviewers on `staging` or `production`).
6. Accept the installer invitation (next section).
7. Verify:
   - `https://<site address>/` answers over HTTPS and redirects to the language path.
   - `https://<dashboard address>/login?t=<DASHBOARD_BROWSER_TOKEN>` opens the dashboard and lists the API
     and the worker.
   - On the VPS, `docker compose ps` in the deployment directory shows every service running.

### The installer invitation

There is no default account. The first deploy creates an invitation for `BOOTSTRAP_INSTALLER_EMAIL` and the
worker sends it to that address through your SMTP server. Open the link in the e-mail, enter your name,
create a passkey, save the recovery key (shown once) and confirm that you saved it. The account is ready and
you are signed in.

- The link is valid for 24 hours and works once. The invitation stores only a hash of the token.
- `bootstrap` runs on every deploy of a new commit. When the pending invitation expired, it marks it
  expired and the worker sends a new invitation to the same address (automatic re-invite). After the
  installer account exists, it neither invites nor sends anything.
- If the e-mail could not be sent (for example the SMTP server was down and the message was dead-lettered),
  the next `bootstrap` run sends it again: a pending invitation that is still valid and was never sent is
  re-sent, while one that was already sent is left alone.
- Residual risk of send-then-commit: the worker sends the e-mail first and then records the send. If the
  record fails after the e-mail left, a first e-mail can be delivered for a token that was not stored, so
  that link does not work. The next `bootstrap` run sends the invitation again with a new token.
- If the e-mail does not arrive, check `docker compose logs worker` and your SMTP settings. After the
  invitation expires, deploy a new commit, or run `docker compose run --rm --no-deps bootstrap` on the
  server, to get a new one.
- Residual risk: whoever can read the mailbox of `BOOTSTRAP_INSTALLER_EMAIL` during those 24 hours can create
  the installer account, so use an address only you control, with its own sign-in protection, and accept the
  invitation as soon as it arrives.

### Organizations

The installer account owns the first organization. After it accepts the installer invitation and saves the
recovery key, the application asks for the organization name (and, optionally, a logo) before anything else.
Names are unique ignoring case and extra spaces.

- `ORGANIZATIONS_ALLOW_MULTIPLE=false` (the default) keeps one organization: the Platform, Organizations
  page disables the create button and the API answers `409 organization.multipleNotAllowed`. Bootstrap refuses
  to start in this mode while more than one organization exists, so switch the variable to `true` before
  redeploying an installation that already has several. `true` lets platform administrators create more
  organizations (Platform administration, Organizations).
- Creating an organization records it as "needs configuration", queues the creation of its PostgreSQL database
  (named `org_` plus 32 hexadecimal digits, shown on the Platform page with a Copy action) and an invitation for
  the responsible e-mail address. The worker creates and migrates the database first and only then sends the
  e-mail, so the list shows "preparing" until the database is ready. Failures are retried with back-off and
  other organizations are not blocked; `docker compose logs worker` shows them. A bootstrap run queues the
  creation again for any database that was never provisioned.
- The organization invitation is valid for 24 hours, counted from sending, works once, and is e-mailed in the
  creator's language. While it is pending, a platform administrator can resend it (the previous link stops
  working), cancel it or change the address. After a cancel or an expiry, resend or change e-mail invites
  again. A platform administrator or the installer can be the responsible of another organization; they become
  administrator of that organization only.
- The responsible person is administrator of their organization only, never a platform administrator, and renames
  the organization or changes its logo under Organization settings.
- Dropping an organization is not part of the application. The database and its `DatabaseLocations` row stay
  until you remove them by hand.

### Members and member invitations

Administrators of an organization invite people with a role (Administrator or Member), change roles, block,
unblock and remove members. Roles and statuses apply on the next request of the affected person, and every change
sends them an e-mail in their language.

- A member invitation is valid for 24 hours from sending, works once and is e-mailed in the language of the
  invitation. `Invitations__MemberValidity` (api and worker, default `1.00:00:00`) changes the validity and must be
  greater than zero. The organization invitation keeps its own 24 hours.
- Expired invitations stay in the pending list with an "Expired" state until an administrator resends, changes or
  cancels them; inviting the same address again replaces them.
- The organization always keeps at least one active administrator: the last one cannot be demoted, blocked or
  removed, also under concurrent requests. Removed people keep their membership row (with the original creation
  date) so an administrator can invite them again.
- Every active member of an active organization sees the names and e-mail addresses of the other active members.

### Organization notes

Notes are an example feature that lives in each organization's own database (see [Building features](building-features.md)).
Every member of an active organization reads and writes notes; an administrator can also delete notes of other people.

- Limits: a title has 1 to 120 characters and a body up to 4000. Lists show 20 notes per page and a note's history
  shows its 20 latest changes. These limits are fixed in code. Changes are limited per account (see the table in
  the "Rate limiting" section, "Note changes").
- A database whose latest migration failed answers `503 organization.unavailable` on notes routes only; other
  organizations are not affected. Check `docker compose logs bootstrap` and run it again after fixing the cause.
- When an administrator deletes a note written by someone else, the worker sends the author one e-mail through the
  queue `note-notification-email`, in the author's language. The e-mail names the organization and the time and never
  contains the note title or body. Nothing is sent when the author deletes their own note or the account is deleted.
- Titles, bodies and search terms are never written to logs, traces or the activity history, which keeps only
  identifiers.

### Object storage

Organization logos live in RustFS, an S3-compatible store, in one private bucket (`STORAGE_BUCKET`, created by
`bootstrap`). Objects are named `orgs/<organization id>/logo/<object id>`, nothing is presigned and nothing is
public: the API reads the object and serves it only to members of the organization and platform administrators.

- `RUSTFS_ACCESS_KEY` and `RUSTFS_SECRET_KEY` are the only credentials; the S3 port 9000 is reachable only on the
  Compose network. RustFS must report healthy (the Compose healthcheck calls `/health`) before `bootstrap` runs.
- `bootstrap` creates the bucket and exits with an error that names `Storage__ServiceUrl` and `Storage__Bucket`
  when RustFS stays unreachable for 60 seconds, so the API and the worker do not start.
- While running, a RustFS outage does not stop the application: the readiness checks of Valkey and RustFS report
  `Degraded` (HTTP 200), PostgreSQL and RabbitMQ still fail readiness. Pages show initials instead of logos, a
  logo upload answers `503 storage.unavailable`, and an organization can still be configured without a logo.
- Replaced and removed logos are deleted by the worker (queue `object-storage-cleanup`); a failed deletion is
  retried. Objects of an organization whose database you removed by hand stay in the bucket.
- The `backup` service backs up the private RustFS bucket over S3 together with PostgreSQL (section 5).

The first start of the proxy requests certificates; the final workflow step retries for about two minutes.
If it fails, check `docker compose logs proxy` for ACME errors (DNS, ports 80 and 443, or rate limits).

The dashboard keeps telemetry in memory only, so traces and logs are lost when its container restarts.

### Rate limiting

The invitation endpoints count requests per client address in Valkey, in separate policies over a 15-minute
window by default. Organization creation and invitation management count per signed-in account instead:

| Policy | Endpoints | Default limit | Configuration keys |
|---|---|---|---|
| Token exchange | `POST /api/invitations/exchange` | 10 | `RateLimiting__TokenExchange__PermitLimit`, `RateLimiting__TokenExchange__Window` |
| Other invitation endpoints | `GET /api/invitations/current`, passkey options, acceptance | 30 | `RateLimiting__Invitations__PermitLimit`, `RateLimiting__Invitations__Window` |
| Organization creation | `POST /api/platform/organizations`, counted per account | 10 per hour | `RateLimiting__OrganizationCreation__PermitLimit`, `RateLimiting__OrganizationCreation__Window` |
| Organization invitation management | Resend (`POST /api/platform/organizations/{id}/invitation/resend`) and change e-mail (`PUT /api/platform/organizations/{id}/invitation`), counted per account | 10 | `RateLimiting__OrganizationInvitations__PermitLimit`, `RateLimiting__OrganizationInvitations__Window` |
| Organization rename and configuration | `PUT /api/organizations/{id}/name` and `POST /api/organizations/{id}/configuration`, counted per account | 20 | `RateLimiting__OrganizationChanges__PermitLimit`, `RateLimiting__OrganizationChanges__Window` |
| Member invitations | Invite, resend and change e-mail (`POST /api/organizations/{id}/invitations`, `POST .../invitations/{invitationId}/resend`, `PUT .../invitations/{invitationId}`), counted per account | 10 | `RateLimiting__OrganizationInvitations__PermitLimit`, `RateLimiting__OrganizationInvitations__Window` (the same policy as organization invitation management) |
| Member invitations sent by an organization | The same three routes, counted per organization and only for its active administrators, so several administrators share one budget | 50 per hour | `RateLimiting__OrganizationInvitationSending__PermitLimit`, `RateLimiting__OrganizationInvitationSending__Window` |
| Membership changes | Change role (`PUT /api/organizations/{id}/members/{accountId}/role`), block and unblock (`POST` and `DELETE .../block`) and remove (`DELETE .../members/{accountId}`), counted per account | 30 | `RateLimiting__MembershipChanges__PermitLimit`, `RateLimiting__MembershipChanges__Window` |
| Platform changes | Block and unblock an account (`POST` and `DELETE /api/platform/accounts/{accountId}/block`), make and remove a platform administrator (`POST /api/platform/accounts/{accountId}/platform-administrator` and `.../revocation`), suspend and reactivate an organization (`POST` and `DELETE /api/platform/organizations/{id}/suspension`) and cancel the responsible invitation (`DELETE /api/platform/organizations/{id}/invitation`), counted per account | 30 | `RateLimiting__PlatformChanges__PermitLimit`, `RateLimiting__PlatformChanges__Window` |
| Profile changes | `PUT /api/account/name`, `PUT /api/account/language`, `PUT /api/account/appearance` and `DELETE /api/account/photo`, counted per account | 30 | `RateLimiting__ProfileChanges__PermitLimit`, `RateLimiting__ProfileChanges__Window` |
| Profile photo upload | `PUT /api/account/photo`, counted per account | 20 | `RateLimiting__PhotoUploads__PermitLimit`, `RateLimiting__PhotoUploads__Window` |
| E-mail change requests | `POST /api/account/email-change` and `POST /api/account/email-change/resend`, counted per account | 5 per hour | `RateLimiting__EmailChangeRequests__PermitLimit`, `RateLimiting__EmailChangeRequests__Window` |
| E-mail change messages per address | The code or notice e-mail sent to a new address, counted per address (hashed); beyond it the request still answers the same `202` and sends nothing | 3 per hour | `RateLimiting__EmailChangeEmail__PermitLimit`, `RateLimiting__EmailChangeEmail__Window` |
| E-mail change verification | `POST /api/account/email-change/confirmation`, counted per account | 10 | `RateLimiting__EmailChangeVerification__PermitLimit`, `RateLimiting__EmailChangeVerification__Window` |
| Account deletion | `DELETE /api/account`, counted per account | 5 | `RateLimiting__AccountDeletion__PermitLimit`, `RateLimiting__AccountDeletion__Window` |
| Organization logo upload | `PUT /api/organizations/{id}/logo`, counted per account | 20 | `RateLimiting__LogoUploads__PermitLimit`, `RateLimiting__LogoUploads__Window` |
| Note changes | Create, edit and delete a note (`POST /api/organizations/{id}/notes`, `PUT` and `DELETE .../notes/{noteId}`), counted per account; reading and searching notes is not limited | 60 | `RateLimiting__NoteChanges__PermitLimit`, `RateLimiting__NoteChanges__Window` |

#### General limits

Every request under `/api` also passes the general limits, whatever the endpoint, including paths that do not exist.
They are counted in Valkey over one shared window (`RateLimiting__General__Window`, default one minute). A request
over a general limit gets `429` with the code `rateLimit.general` and a `Retry-After` header. If a specific policy
above trips first, it answers with `rateLimit.exceeded` instead. `/health/*`, `/api/docs` and `/api/openapi/*` are
neither counted nor limited.

| Layer | Counted for | Default limit per window | Configuration key |
|---|---|---|---|
| Anonymous per client address | Requests without a session, per trusted client address | 120 | `RateLimiting__General__AnonymousPerClientAddress` |
| Client address ceiling | All requests from one trusted client address, signed in or not | 2400 | `RateLimiting__General__ClientAddressCeiling` |
| Account | Requests of one signed-in account | 600 | `RateLimiting__General__Account` |
| Organization | Requests on `/api/organizations/{id}/...`, summed over the organization's active members. Outsiders, platform administrators without membership, blocked or removed members and suspended organizations are not counted | 6000 | `RateLimiting__General__Organization` |
| Window | Shared by the four layers | `00:01:00` | `RateLimiting__General__Window` |

- Every limit must be greater than zero, the ceiling must not be below the anonymous limit and the window must be at
  least one second; otherwise the API refuses to start.
- The client address is the one the reverse proxy forwards (`ForwardedHeaders__KnownNetworks` must list the proxy
  network). IPv4-mapped IPv6 addresses count as their IPv4 address and IPv6 addresses count per `/64` network.
- One sign-in page load makes two or three anonymous API calls, so many people behind one shared address (an office
  or a mobile network) can reach the anonymous limit; raise `AnonymousPerClientAddress` and the ceiling if that
  happens.
- The organization layer checks the membership with two small queries after the address and account layers allowed
  the request.

Over the limit the API answers 429 with a `Retry-After` header. If Valkey cannot be reached:

- The specific policies above answer `503` and do not let the request through.
- The general limits keep working with in-memory counters of the same values, one set per API instance, so the
  effective limit is multiplied by the number of API replicas while the outage lasts. The API logs one warning when
  it starts using them ("in-memory per-instance counters") and one information message when Valkey answers again.
  Neither names a client address. Requests do not wait for the Valkey command timeout while it is disconnected.
- Before `bootstrap` has created the installation secret, the address layers cannot hash the client address, so
  they use the same in-memory counters, never written to Valkey.
- After a Valkey command times out or fails, the API keeps using the in-memory counters for five seconds before it
  asks Valkey again, so one outage does not make every layer of every request wait for the timeout.
- The readiness endpoint reports `Degraded` with HTTP 200 so the rest of the application keeps working.
- A PostgreSQL failure during the organization-layer membership check answers `500`: that request needs the database
  anyway, so the limit does not hide the failure.

#### Edge protection

The limits in the application are a safety net per instance, not a defense against a distributed attack: many
addresses together, or traffic that never reaches the API, are outside what they can stop. Put edge protection in
front of the proxy for that: rate rules on a CDN or WAF, the DDoS protection of your hosting provider, or Caddy at
the edge of your own network.

### Database connections

Every process (API and worker) keeps its own connection pools: the platform database (20, shared with Wolverine's
message store), the tenant registry (2), the maintenance connection to the `postgres` database (3) and one pool of 3
per organization database. PostgreSQL starts with `max_connections=800`, set by the AppHost in the generated Compose
file (`-c max_connections=800`), and the end-to-end stack inherits it.

The worst case, for N organizations, A API replicas and W worker replicas, is:

```text
(A + W) × (platform 20 + registry 2 + maintenance 3 + N × organization 3)
  + bootstrap (20 + 2 + 3 + N × 1, it migrates organization databases one after another and overlaps the API and
    the worker during a deploy)
  + superuser_reserved_connections 3 + operations headroom 10
```

For 100 organizations with one API and one worker: 2 × 325 + 125 + 13 = 788, which fits in 800. To recompute for more
organizations or replicas, replace N, A and W and compare the result with `max_connections`; if it is higher, raise
`PostgresConnectionLimit.MaxConnections` in `src/Aspiready.AppHost`, lower the pool sizes or put a pooler such as
PgBouncer in front. `ConnectionBudgetTests` computes this formula from the pool constants in the code and fails when
the result for 100 organizations exceeds the configured value.

A higher `max_connections` costs little: PostgreSQL reserves a small amount of shared memory for each slot and starts a
backend process only when a connection opens, so idle slots are cheap.

### Sign-in, sessions and TOTP

Signed-in devices have a server-side session, ended after 8 hours without use or 24 hours after sign-in,
whichever comes first. A person can end any session, or all the others, on the Security page. The settings
below keep their defaults: the deploy workflow does not expose them, so to change one add the variable to the
service in a Compose override file (`docker-compose.override.yaml` in the deployment directory).

| Configuration key | Service | Default | Holds |
|---|---|---|---|
| `Sessions__IdleTimeout` | api, worker | `08:00:00` | Time without use after which a session ends. Must be greater than zero |
| `Sessions__AbsoluteLifetime` | api, worker | `1.00:00:00` | Time after sign-in after which a session ends. Must not be shorter than the idle timeout |
| `RateLimiting__SignIn__PermitLimit`, `RateLimiting__SignIn__Window` | api | `30`, `00:15:00` | Passkey assertions and the challenge read and cancel of the code step, per client address |
| `RateLimiting__SignInOptions__PermitLimit`, `RateLimiting__SignInOptions__Window` | api | `120`, `00:15:00` | Sign-in passkey options (`POST /api/auth/sign-in/passkey-options`), which the sign-in page requests on every load, per client address; they do not spend the `SignIn` limit |
| `RateLimiting__TotpVerification__PermitLimit`, `RateLimiting__TotpVerification__Window` | api | `10`, `00:15:00` | TOTP code checks (sign-in, grant, enrollment), counted separately per account and per client address |
| `RateLimiting__Grants__PermitLimit`, `RateLimiting__Grants__Window` | api | `20`, `00:15:00` | Passkey step of sensitive operations, counted separately per account and per client address |
| `Totp__Issuer` | api | `aspiready` | Name that authenticator apps show for the account. Must not be empty |
| `Maintenance__PurgeInterval` | worker | `00:15:00` | How often the worker deletes expired sessions, sign-in challenges, grants, used TOTP codes, pending TOTP keys and abandoned recoveries. At least one second |

Use the same `Sessions__*` values on the API and the worker: the worker uses them to decide which sessions
expired. The rate limits answer 429 with `Retry-After`, and 503 when Valkey cannot be reached, as above.
There is no account lockout: five wrong codes discard the partial sign-in or fail the grant, and the person
starts again.

### Account recovery

A person who lost every passkey opens "Lost access?" on the sign-in page, enters the e-mail of the account and
receives a 6-digit code (valid 15 minutes, one use). The code and the account's recovery key together open a
15-minute recovery session, in which the person creates a new passkey (and a new authenticator secret when
two-step verification is on). Completing the recovery replaces every passkey, the authenticator secret and
the recovery key, ends every session of the account, and signs the person in on the current device. The new
recovery key is shown once. The page answers the same way for every e-mail address, so it never reveals
whether an account exists; the Worker alone decides whether a code e-mail is sent.

When the proof fails five times, or the person has no recovery key, the screen shows the support contacts.
They come from configuration and are all optional:

| Configuration key | Service | Default | Holds |
|---|---|---|---|
| `Support__Email` | api, worker | empty | Support e-mail address, shown as a `mailto:` link and in the notice sent to the old address after an e-mail change. The deploy workflow sets it from the `SUPPORT_EMAIL` variable |
| `Support__Url` | api, worker | empty | Absolute `http` or `https` address of a support page, shown as a link and in the same notice. The deploy workflow sets it from the `SUPPORT_URL` variable |
| `Support__Message__en`, `Support__Message__pt-BR`, `Support__Message__es` | api, worker | empty | Message shown for the page language and in the same notice, at most 500 characters. Not exposed by the deploy workflow |

When neither an e-mail nor an address is set, the screen tells the person to contact the administrator of this
installation. An invalid value (e-mail format, an address that is not absolute `http` or `https`, a message over
500 characters) stops the API at startup with a message naming the key, never the value. To set the messages,
add them to the `api` and `worker` services in a Compose override file (`docker-compose.override.yaml` in the
deployment directory):

```yaml
services:
  api:
    environment:
      Support__Message__en: "Reply within one business day at the address below."
      Support__Message__pt-BR: "Responderemos em até um dia útil no endereço abaixo."
      Support__Message__es: "Responderemos en un día hábil a la dirección indicada."
  worker:
    environment:
      Support__Message__en: "Reply within one business day at the address below."
      Support__Message__pt-BR: "Responderemos em até um dia útil no endereço abaixo."
      Support__Message__es: "Responderemos en un día hábil a la dirección indicada."
```

The recovery limits count in Valkey and keep their defaults; add the keys to the `api` service in the same
override file to change one. Over the limit the API answers 429 with `Retry-After`, and 503 when Valkey cannot
be reached, as above. Each recovery also allows at most 5 wrong proofs, and the authenticator confirmation allows
5 wrong codes per new secret.

| Configuration key | Service | Default | Holds |
|---|---|---|---|
| `RateLimiting__RecoveryRequests__PermitLimit`, `RateLimiting__RecoveryRequests__Window` | api | `10`, `00:15:00` | Starting a recovery and asking for a new code, per client address |
| `RateLimiting__RecoveryEmail__PermitLimit`, `RateLimiting__RecoveryEmail__Window` | api | `3`, `01:00:00` | Code e-mails per e-mail address, counted on start and resend. Beyond it the request still answers the same `202` and no e-mail is queued |
| `RateLimiting__RecoveryVerification__PermitLimit`, `RateLimiting__RecoveryVerification__Window` | api | `10`, `00:15:00` | Proof submissions, per client address |
| `RateLimiting__RecoverySession__PermitLimit`, `RateLimiting__RecoverySession__Window` | api | `30`, `00:15:00` | Calls made during the recovery session (new passkey, authenticator secret, completion), per client address |

Residual risks:

- Whoever holds both the mailbox of the account and its recovery key can recover the account: recovery always
  needs both proofs and neither opens a session alone. Keep recovery keys offline and apart from the mailbox.
- Anyone can spend the hourly code budget of an e-mail address by asking for codes in its name, which delays
  that person's recovery by up to an hour. No account is locked and nothing changes on the account.
- The code e-mail is sent first and its hash is committed afterwards, as for invitations. If the commit is lost
  the person gets a code that never verifies and asks for a new one after 60 seconds. A code is never stored in
  plain text.
- Some platform authenticators replace a local passkey of the same account when the new passkey is created, even
  if the recovery is then abandoned. The server never changes the account until completion, so the person can
  still sign in on another device, or start the recovery again.
- Abandoned recoveries are deleted by the Worker every `Maintenance__PurgeInterval` and never touch the account.

Requirements and risks:

- Keep the server clock synchronized with NTP (for example `chrony` or `systemd-timesyncd`). TOTP codes
  depend on the time; a skewed clock rejects correct codes and widens the window for old ones.
- A TOTP secret is stored encrypted with ASP.NET Core Data Protection, and the key ring in
  `DataProtectionKeys` is encrypted at rest with AES-256-GCM using `DATA_PROTECTION_KEY` (ADR 0030) in strict
  mode (plaintext or untrusted key rows are rejected on both load and store). An isolated copy or SQL dump of
  the `platform` database alone cannot decrypt TOTP secrets or forge Data Protection cookies without
  `DATA_PROTECTION_KEY`. Still treat every database backup as a secret, as in section 5.
- Sessions, challenges and codes never appear in logs or audit entries. Audit entries keep identifiers and a
  hash of the client address, not the address.

#### Rotating `DATA_PROTECTION_KEY`

To rotate the Data Protection master key without signing people out or breaking TOTP verification:

1. Generate a new 32-byte Base64 key:

   ```bash
   openssl rand -base64 32
   ```

2. In the target GitHub Environment (`staging` or `production`), copy the current value of
   `DATA_PROTECTION_KEY` into `DATA_PROTECTION_PREVIOUS_KEYS`. If `DATA_PROTECTION_PREVIOUS_KEYS` already
   holds older keys, append the current key separated by a comma with no spaces.
3. Replace `DATA_PROTECTION_KEY` with the newly generated key and save a copy in your secret manager outside
   both the VPS and the backup bucket.
4. Deploy. Newly generated Data Protection keys are encrypted with `DATA_PROTECTION_KEY`, while existing
   key-ring rows encrypted under previous keys continue to decrypt transparently.
5. Keep each retired master key in `DATA_PROTECTION_PREVIOUS_KEYS` until every `DataProtectionKeys` row
   encrypted under it has been retired and no active TOTP secrets depend on it (or TOTP secrets have been
   re-encrypted), then remove that key from `DATA_PROTECTION_PREVIOUS_KEYS` and deploy again.

Residual risks:

- **Losing the master key**: losing `DATA_PROTECTION_KEY` (or removing a still-required key from
  `DATA_PROTECTION_PREVIOUS_KEYS`) prevents decrypting existing TOTP secrets and invalidates active
  Data Protection cookies; affected accounts must recover with their recovery key.
- **Live VPS compromise**: an attacker with root or process-memory access on the running VPS can read both
  the environment variables and the database. Environments that require hardware key isolation can replace the
  `IXmlEncryptor` with an external KMS-backed implementation.

## 5. Backups

The Compose stack runs a dedicated `backup` service built on `postgres:19.0-alpine` with `restic 0.20.0`,
`rclone 1.76.1` and `supercronic v0.2.52`. It runs as a non-root user (`UID/GID 10001`), mounts no Docker
socket, exposes no host ports, and stores its cache and health status in the `backup-state` named volume.

### How automated backups work

Each scheduled or on-demand backup acquires an exclusive file lock (`flock`) so runs never overlap, initializes
the `restic` repository automatically on first use, and captures all persistent state with zero downtime:

- **PostgreSQL cluster globals**: `pg_dumpall --globals-only`.
- **Every application database**: discovers every non-template user database automatically (`platform` and every
  `org_*` database) and dumps each one with `pg_dump --format=custom --compress=0` so `restic` deduplicates
  blocks across snapshots.
- **Private RustFS bucket**: copies `STORAGE_BUCKET` over the internal S3 API with `rclone`, without stopping
  RustFS.

The staged files are uploaded as a single client-side encrypted `restic` snapshot (`--tag aspiready --host aspiready`),
and older snapshots are pruned with `restic forget --prune` using the configured daily, weekly and monthly
retention counts (default `14` daily, `8` weekly, `6` monthly). By default, `supercronic` runs backups at
`0 3 * * *` (03:00 UTC daily) and runs `restic check` at `0 4 * * 0` (04:00 UTC every Sunday).

Keep `BACKUP_ENCRYPTION_PASSWORD` outside the VPS and outside the backup bucket (for example in a password
manager). Without it, no snapshot can be decrypted.

### Per-environment configuration

Configure the backup secrets and variables in each GitHub Environment (section 2):

- **Production (required)**: provision a dedicated off-host S3-compatible bucket and set `BACKUP_REPOSITORY`,
  `BACKUP_ENCRYPTION_PASSWORD`, `BACKUP_S3_ACCESS_KEY` and `BACKUP_S3_SECRET_KEY`. Examples of `BACKUP_REPOSITORY`:
  - Cloudflare R2: `s3:https://<account-id>.r2.cloudflarestorage.com/<bucket>` (keep `BACKUP_S3_REGION=us-east-1`
    or set `auto`)
  - AWS S3: `s3:https://s3.<region>.amazonaws.com/<bucket>` (set `BACKUP_S3_REGION=<region>`)
  - Backblaze B2: `s3:https://s3.<region>.backblazeb2.com/<bucket>` (set `BACKUP_S3_REGION=<region>`)
- **Staging (optional)**:
  - *Disabled*: leave `BACKUP_REPOSITORY`, `BACKUP_ENCRYPTION_PASSWORD`, `BACKUP_S3_ACCESS_KEY` and
    `BACKUP_S3_SECRET_KEY` empty. The `backup` container enters a healthy idle state and logs once that backups
    are disabled.
  - *Enabled with shorter retention*: point `BACKUP_REPOSITORY` at a separate staging bucket with its own
    password and credentials, and override retention — for example `BACKUP_KEEP_DAILY=3`,
    `BACKUP_KEEP_WEEKLY=0` and `BACKUP_KEEP_MONTHLY=0`.

Partial configuration (such as setting backup secrets while `BACKUP_REPOSITORY` is empty, or configuring an
`s3:` repository without both S3 keys) fails the deploy before SSH in every environment.

### Monitoring and failure alerts

- **Container healthcheck**: `docker compose ps` reports `backup` as `healthy` while disabled, idle, or after a
  successful backup or integrity check, and switches to `unhealthy` if the latest backup or `restic check` fails.
- **Structured logs**: run `docker compose logs backup` to read JSON log events (secrets and personal data are
  never logged).
- **Dead-man's-switch alerts**: set `BACKUP_HEALTHCHECK_URL` to a check URL from a service such as
  Healthchecks.io or Uptime Kuma. Each backup pings `<url>/start` when it begins, `<url>` when it succeeds, and
  `<url>/fail` if a backup or scheduled integrity check fails — alerting you both on explicit errors and when
  scheduled runs stop arriving.

### On-demand operator commands

Run these from the deployment directory on the VPS:

```bash
# Run a backup and retention prune immediately
docker compose exec backup aspiready-backup backup-now

# List retained snapshots
docker compose exec backup aspiready-backup snapshots

# Run a repository integrity check
docker compose exec backup aspiready-backup check
```

### Restore runbook

Restoring is destructive: it terminates active PostgreSQL sessions, drops and recreates every database recorded
in the snapshot, and synchronizes `STORAGE_BUCKET` in RustFS to match the snapshot (`rclone sync`). The
`restore` command requires `--confirm-destructive` and refuses to run without it.

#### Restore in place on an existing VPS

From the deployment directory:

1. List snapshots and note the target snapshot ID (or use `latest`):

   ```bash
   docker compose exec backup aspiready-backup snapshots
   ```

2. Stop `api` and `worker` so nothing writes to PostgreSQL or RustFS during the restore (`postgres`, `rustfs`
   and `backup` stay up):

   ```bash
   docker compose stop api worker
   ```

3. Restore `latest` (or replace `latest` with a specific snapshot ID):

   ```bash
   docker compose exec backup aspiready-backup restore latest --confirm-destructive
   ```

4. Start `api` and `worker` again:

   ```bash
   docker compose start api worker
   ```

5. Check `docker compose ps` and verify that the site loads with the restored organizations, data and logos.

#### Restore onto a brand-new VPS

1. Prepare the VPS and deployment directory (section 1) with `docker-compose.yaml` and `.env` containing the
   same `BACKUP_REPOSITORY`, `BACKUP_ENCRYPTION_PASSWORD`, S3 credentials, `POSTGRES_PASSWORD`,
   `RUSTFS_ACCESS_KEY`, `RUSTFS_SECRET_KEY`, `STORAGE_BUCKET`, `DATA_PROTECTION_KEY` (and
   `DATA_PROTECTION_PREVIOUS_KEYS`, if set).
2. Pull the images and start only `postgres` and `rustfs` until both are healthy:

   ```bash
   docker compose pull
   docker compose up -d --wait postgres rustfs
   ```

3. Run a one-off restore container with `--no-deps` so `bootstrap` does not run before the restore:

   ```bash
   docker compose run --rm --no-deps backup restore latest --confirm-destructive
   ```

4. Start the full stack:

   ```bash
   docker compose up -d --remove-orphans
   ```

   `bootstrap` runs against the restored databases, confirms migrations are up to date, and skips the installer
   invitation because the installer account already exists.

Test a full restore onto a scratch host before relying on backups for recovery.

### Residual risks and optional volumes

- **Compromised VPS and pruning permissions**: because `restic forget --prune` deletes obsolete pack files using
  the configured S3 credentials, a compromised host could attempt to delete backup data. Use a dedicated,
  least-privilege S3 credential scoped only to the backup bucket, and enable provider-side bucket versioning or
  Object Lock so deleted or overwritten pack files remain recoverable at the storage provider.
- **TOTP secrets inside database backups**: the `platform` database holds encrypted TOTP secrets and the
  AES-256-GCM encrypted Data Protection key ring (ADR 0030), so a database dump or snapshot alone cannot
  decrypt TOTP secrets without `DATA_PROTECTION_KEY`. Client-side `restic` encryption also protects every
  snapshot in transit and at rest in the bucket, so store both `BACKUP_ENCRYPTION_PASSWORD` and
  `DATA_PROTECTION_KEY` outside the VPS and outside the backup bucket.
- **`caddy-data` volume**: automated backups cover PostgreSQL and RustFS only. Archiving the `caddy-data` volume
  remains optional if you want to keep issued ACME certificates across a VPS rebuild; otherwise Caddy requests
  fresh certificates automatically once DNS points to the host.

## 6. Rollback

Every deployment uses images tagged with the commit SHA, and the server keeps the previous environment file
as `.env.previous`.

- Through GitHub: open the `deploy` workflow run of the last good commit (Actions, deploy) and choose
  Re-run all jobs. The run publishes the same tags again, deploys that commit and asks for the same
  approvals.
- Directly on the VPS, from the deployment directory:

  ```bash
  cp .env.previous .env
  docker compose pull
  docker compose up -d --remove-orphans
  ```

Rollback changes application images only. Database changes are not reverted; if a release changed the
schema, restore the matching database backup from section 5 before or after rolling back, as appropriate.
