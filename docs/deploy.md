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
   `WORKER_IMAGE` and `PROXY_IMAGE` variables, and stores it as a workflow artifact.
4. If the repository variable `STAGING_ENABLED` is `true`, the `deploy staging` job runs first.
5. The `deploy production` job runs after staging succeeded or was skipped. It waits for the approval
   rules of the `production` Environment.
6. Each deploy job copies `docker-compose.yaml` and a generated `.env` (with the three image references
   for the commit SHA) to the server over SSH, runs
   `docker compose pull` and `docker compose up -d --remove-orphans`, and then waits for the site to
   answer over HTTPS.

The stack on the server is: PostgreSQL, RabbitMQ, Valkey, RustFS, the Aspire Dashboard
(`mcr.microsoft.com/aspire/dashboard:17.0.0`), the API, the worker and the proxy (Caddy with the Angular
builds). Only the proxy publishes ports 80 and 443.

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

Environment variables:

| Name | Holds |
|---|---|
| `DEPLOY_PATH` | Absolute deployment directory on the VPS, for example `/opt/aspiready` |
| `SITE_ADDRESS` | Public host name of the application |
| `DASHBOARD_ADDRESS` | Public host name of the dashboard |
| `ACME_EMAIL` | Contact e-mail for Let's Encrypt |

Repository variable (Settings, Secrets and variables, Actions, Variables):

| Name | Holds |
|---|---|
| `STAGING_ENABLED` | `true` to deploy to `staging` before `production`. Unset or any other value skips staging |

Rules for secret values: generate them with a password manager, use letters and digits only (the generated
`.env` wraps values in single quotes, so a single quote or a line break breaks it), and never reuse a value
between environments. The workflow never prints them. If one leaks, rotate it and delete the affected log.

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
   `e2e (no stack in CI)`, `proxy (local)`, `proxy (staging)`, `proxy (production)`,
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
6. Verify:
   - `https://<site address>/` answers over HTTPS and redirects to the language path.
   - `https://<dashboard address>/login?t=<DASHBOARD_BROWSER_TOKEN>` opens the dashboard and lists the API
     and the worker.
   - On the VPS, `docker compose ps` in the deployment directory shows every service running.

The first start of the proxy requests certificates; the final workflow step retries for about two minutes.
If it fails, check `docker compose logs proxy` for ACME errors (DNS, ports 80 and 443, or rate limits).

The dashboard keeps telemetry in memory only, so traces and logs are lost when its container restarts.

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
