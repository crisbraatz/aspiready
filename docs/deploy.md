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
   the proxy (Caddy with the Angular builds). The images are `ghcr.io/<owner>/aspiready-api`,
   `aspiready-worker` and `aspiready-proxy`, tagged with the full commit SHA. It then runs `aspire publish`
   to generate `docker-compose.yaml`, which takes the image references from the `API_IMAGE`,
   `WORKER_IMAGE`, `BOOTSTRAP_IMAGE` and `PROXY_IMAGE` variables, and stores it as a workflow artifact.
   `bootstrap` is the worker image started with the `bootstrap` argument, so no extra image is built.
4. If the repository variable `STAGING_ENABLED` is `true`, the `deploy staging` job runs first.
5. The `deploy production` job runs after staging succeeded or was skipped. It waits for the approval
   rules of the `production` Environment.
6. Each deploy job copies `docker-compose.yaml` and a generated `.env` (with the image references
   for the commit SHA and the settings of section 2) to the server over SSH, runs
   `docker compose pull` and `docker compose up -d --remove-orphans`, and then waits for the site to
   answer over HTTPS.

The stack on the server is: PostgreSQL, RabbitMQ, Valkey, RustFS, the Aspire Dashboard
(`mcr.microsoft.com/aspire/dashboard:17.0.0`), the `bootstrap` step, the API, the worker and the proxy
(Caddy with the Angular builds). Only the proxy publishes ports 80 and 443.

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

   Alternatively, make the three packages public after the first publish (the repository is public) and skip
   the login.

## 2. Credentials and secrets

Create two GitHub Environments in the repository settings, `staging` and `production`. Add the following to
each one (Settings, Environments, select the Environment). Values differ per environment.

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
| `BOOTSTRAP_INSTALLER_EMAIL` | E-mail address that receives the installer invitation (personal data, so a secret) |
| `SMTP_PASSWORD` | Password of the SMTP account; leave it empty (but still create the secret) when the server needs no login |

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
| `SMTP_HOST` | SMTP server host name (required) |
| `SMTP_PORT` | SMTP server port. Default `587` |
| `SMTP_SECURE_SOCKET_OPTIONS` | `StartTls` or `SslOnConnect` only; the deploy fails on any other value. Default `StartTls` |
| `SMTP_USERNAME` | SMTP login; leave empty when the server needs none |
| `SMTP_FROM_ADDRESS` | Sender address of the e-mails (required) |
| `SMTP_FROM_NAME` | Sender name. Default `aspiready` |
| `SUPPORT_EMAIL` | Optional. Support e-mail address shown on the account recovery screen. Empty is allowed |
| `SUPPORT_URL` | Optional. Absolute `http` or `https` address of a support page shown on the account recovery screen. Empty is allowed |

The deploy job writes these names into `.env` (`BOOTSTRAP_INSTALLER_EMAIL` as `INSTALLER_EMAIL` and
`BOOTSTRAP_INSTALLER_LANGUAGE` as `INSTALLER_LANGUAGE`, the others with the same name) and stops with
an error when a required value is empty or an enumerated value is not one of the allowed ones. The compose file maps
them to the .NET configuration keys read by the `bootstrap`, `worker` and `api` services:

| `.env` name | Configuration key | Service |
|---|---|---|
| `INSTALLER_EMAIL` | `Bootstrap__InstallerEmail` | bootstrap |
| `INSTALLER_LANGUAGE` | `Bootstrap__InstallerLanguage` | bootstrap |
| `LOCALIZATION_MODE`, `LOCALIZATION_LANGUAGE` | `Localization__Mode`, `Localization__Language` | api, bootstrap, worker |
| `SMTP_HOST`, `SMTP_PORT`, `SMTP_SECURE_SOCKET_OPTIONS`, `SMTP_USERNAME`, `SMTP_PASSWORD`, `SMTP_FROM_ADDRESS`, `SMTP_FROM_NAME` | `Smtp__Host`, `Smtp__Port`, `Smtp__SecureSocketOptions`, `Smtp__UserName`, `Smtp__Password`, `Smtp__FromAddress`, `Smtp__FromName` | bootstrap, worker |
| `SITE_ADDRESS` | `Site__PublicUrl` (`https://<site address>`), `Passkeys__ServerDomain` | bootstrap, worker, api |
| `SUPPORT_EMAIL`, `SUPPORT_URL` | `Support__Email`, `Support__Url` | api |

Repository variable (Settings, Secrets and variables, Actions, Variables):

| Name | Holds |
|---|---|
| `STAGING_ENABLED` | `true` to deploy to `staging` before `production`. Unset or any other value skips staging |

Rules for secret values: generate them with a password manager, use letters and digits only (the generated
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
   require these status checks before merging: `backend`, `contract drift`, `frontend`,
   `e2e`, `proxy (local)`, `proxy (staging)`, `proxy (production)`,
   `osv-scanner v2.7.1 / osv-scan` and `gitleaks`.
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

The first start of the proxy requests certificates; the final workflow step retries for about two minutes.
If it fails, check `docker compose logs proxy` for ACME errors (DNS, ports 80 and 443, or rate limits).

The dashboard keeps telemetry in memory only, so traces and logs are lost when its container restarts.

### Rate limiting

The invitation endpoints count requests per client address in Valkey, in two separate policies, both over a
15-minute window by default:

| Policy | Endpoints | Default limit | Configuration keys |
|---|---|---|---|
| Token exchange | `POST /api/invitations/exchange` | 10 | `RateLimiting__TokenExchange__PermitLimit`, `RateLimiting__TokenExchange__Window` |
| Other invitation endpoints | `GET /api/invitations/current`, passkey options, acceptance | 30 | `RateLimiting__Invitations__PermitLimit`, `RateLimiting__Invitations__Window` |

Over the limit the API answers 429 with a `Retry-After` header. If Valkey cannot be reached, the API answers
503 and does not let the request through.

### Sign-in, sessions and TOTP

Signed-in devices have a server-side session, ended after 8 hours without use or 24 hours after sign-in,
whichever comes first. A person can end any session, or all the others, on the Security page. The settings
below keep their defaults: the deploy workflow does not expose them, so to change one add the variable to the
service in a Compose override file (`docker-compose.override.yaml` in the deployment directory).

| Configuration key | Service | Default | Holds |
|---|---|---|---|
| `Sessions__IdleTimeout` | api, worker | `08:00:00` | Time without use after which a session ends. Must be greater than zero |
| `Sessions__AbsoluteLifetime` | api, worker | `1.00:00:00` | Time after sign-in after which a session ends. Must not be shorter than the idle timeout |
| `RateLimiting__SignIn__PermitLimit`, `RateLimiting__SignIn__Window` | api | `30`, `00:15:00` | Sign-in options, passkey assertions and challenge reads, per client address |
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
| `Support__Email` | api | empty | Support e-mail address, shown as a `mailto:` link. The deploy workflow sets it from the `SUPPORT_EMAIL` variable |
| `Support__Url` | api | empty | Absolute `http` or `https` address of a support page, shown as a link. The deploy workflow sets it from the `SUPPORT_URL` variable |
| `Support__Message__en`, `Support__Message__pt-BR`, `Support__Message__es` | api | empty | Message shown for the page language, at most 500 characters. Not exposed by the deploy workflow |

When neither an e-mail nor an address is set, the screen tells the person to contact the administrator of this
installation. An invalid value (e-mail format, an address that is not absolute `http` or `https`, a message over
500 characters) stops the API at startup with a message naming the key, never the value. To set the messages,
add them to the `api` service in a Compose override file (`docker-compose.override.yaml` in the deployment
directory):

```yaml
services:
  api:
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
- A TOTP secret is stored encrypted with ASP.NET Core Data Protection, and the key ring is kept in the
  platform database (ADR 0022). Residual risk: a copy of the platform database, such as a backup or a dump,
  holds both the encrypted secrets and the keys that decrypt them, so it reveals every TOTP secret. Treat
  every database backup as a secret, as in section 5.
- Sessions, challenges and codes never appear in logs or audit entries. Audit entries keep identifiers and a
  hash of the client address, not the address.

## 5. Backups

Automated backup routines are a next step. Until they arrive, take backups manually on the VPS from the
deployment directory, and copy them off the host to storage you choose, with a retention you set per
environment (for example daily for 14 days and weekly for 8 weeks in production).

PostgreSQL holds the platform database and, as organizations are added, one database per organization.
Dump each database in custom format, plus the cluster-wide roles and grants:

```bash
backup_dir="backup-$(date +%Y%m%d-%H%M%S)"
mkdir "$backup_dir"
databases="$(docker compose exec -T postgres psql -U postgres -Atc "select datname from pg_database where not datistemplate and datname <> 'postgres'")"
for database in $databases; do
  docker compose exec -T postgres pg_dump -U postgres -Fc "$database" > "$backup_dir/$database.dump"
done
docker compose exec -T postgres pg_dumpall -U postgres --globals-only > "$backup_dir/globals.sql"
```

RustFS stores objects in the `rustfs-data` volume. Stop the service for a consistent copy, archive the
volume, and start it again (find the exact volume name with `docker volume ls`; Compose prefixes it with the
project name, which is the deployment directory name):

```bash
docker compose stop rustfs
docker run --rm -v <project>_rustfs-data:/data:ro -v "$PWD/$backup_dir:/backup" docker.io/library/alpine tar czf /backup/rustfs-data.tgz -C /data .
docker compose start rustfs
```

Optionally archive the `caddy-data` volume the same way, to keep issued certificates and avoid re-issuing
them after a restore.

Restore a database into an empty or existing PostgreSQL instance:

```bash
docker compose exec -T postgres pg_restore -U postgres --clean --if-exists --create -d postgres < "$backup_dir/<database>.dump"
```

Restore RustFS by stopping the service, extracting the archive into the volume and starting it again. Test a
restore on a scratch host before you rely on a backup.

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
