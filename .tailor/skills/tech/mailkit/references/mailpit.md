# Mailpit (local SMTP)

Sources:
- https://mailpit.axllent.org/docs/
- https://mailpit.axllent.org/docs/install/docker/
- https://mailpit.axllent.org/docs/configuration/smtp/
- https://mailpit.axllent.org/docs/api-v1/

## Facts from the docs

- `docker run -d --name=mailpit --restart unless-stopped -p 8025:8025 -p 1025:1025 axllent/mailpit`. 8025 is the web UI, 1025 is SMTP. Port 1025 may be omitted from published ports when only other containers need it.
- Persistence: `-v /path:/data -e MP_DATABASE=/data/mailpit.db`. `MP_MAX_MESSAGES` limits stored messages.
- SMTP default: port 1025, no encryption, no authentication.
- STARTTLS needs `MP_SMTP_TLS_CERT` and `MP_SMTP_TLS_KEY`; `MP_SMTP_REQUIRE_STARTTLS=true` forces it. `MP_SMTP_REQUIRE_TLS=true` requires TLS from the start and disables STARTTLS.
- Auth: `MP_SMTP_AUTH_FILE`, or `MP_SMTP_AUTH="user:password"`; PLAIN and LOGIN accepted. `MP_SMTP_AUTH_ALLOW_INSECURE=true` allows auth without TLS (testing). `--smtp-auth-accept-any` accepts any credentials (no environment variable listed on the page; the compose example on the Docker page uses `MP_SMTP_AUTH_ACCEPT_ANY: 1`).
- REST API under `/api/v1/` (list, search, delete messages; Swagger linked from the API page). A health endpoint is not documented on the pages read: UNVERIFIED.
- The image tag in the docs example is untagged; pin a concrete tag in this project (exact current tag UNVERIFIED).

## Use in this project

- Aspire: `AddContainer("mailpit", "axllent/mailpit", "<pinned tag>")` with endpoints 1025 (internal) and 8025 (published, development only). Never present in staging or production.
- Mail options for the Development environment: host from the Aspire reference, port 1025, `SecureSocketOptions.None`, no credentials.
- To exercise the real TLS path, enable STARTTLS in a test container with a test certificate and use `StartTls`.
