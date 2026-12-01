# Aspiready

A template for multi-tenant web products: an ASP.NET Core API, a background worker and an Angular
web app, orchestrated locally by .NET Aspire behind a Caddy reverse proxy with HTTPS.

## Prerequisites

- .NET SDK 10.0 (pinned in `global.json`). Ensure the .NET 10 SDK is first on `PATH`: the build generates
  the OpenAPI document with the `dotnet` it finds there. For a user-level install in `~/.dotnet`, set
  `DOTNET_ROOT=$HOME/.dotnet` and put it before other .NET locations on `PATH`.
- Aspire CLI 17.0 (`dotnet tool install --global Aspire.Cli --version 17.0.0`)
- Node.js 26.14.0 (pinned in `.nvmrc`; `nvm use`)
- A container runtime: Podman or Docker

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
dotnet test --ignore-exit-code 8
dotnet format --verify-no-changes
```

Frontend (from `src/web`):

```bash
npm ci
npm test
npm run lint
npm run build
```

End-to-end tests (from `src/web`, with the stack running and `NODE_EXTRA_CA_CERTS` set):

```bash
npx playwright install chromium
npm run e2e
```

Set `E2E_BASE_URL` to test another address; the default is `https://localhost`.

## Deploy

See [docs/deploy.md](docs/deploy.md).

## License

[MIT](LICENSE)
