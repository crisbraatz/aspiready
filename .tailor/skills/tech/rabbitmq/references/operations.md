# Operations: production checklist, security, alarms, monitoring, Docker, restart

Sources: https://www.rabbitmq.com/docs/production-checklist , /access-control , /alarms , /memory ,
/disk-alarms , /management , /prometheus , /persistence-conf , /queues , /download , /upgrade
(all under https://www.rabbitmq.com/docs)

## Users, vhosts, permissions

- Blank node: vhost `/` and user `guest/guest` with full access, loopback only (`loopback_users`). Production:
  delete `guest` (or change password), create an admin user with a generated password.
- One user per application; a vhost per tenant/environment (soft isolation only). For this project: a vhost
  for the app per environment, one user for Api/Worker with the permissions Wolverine needs.
- New users have no permissions; connections are refused until granted on a vhost.
- Permissions are three regexes per vhost: configure (create/delete/alter), write (publish), read (consume).
  `rabbitmqctl set_permissions -p VHOST USER CONFIGURE WRITE READ`; `'^$'` matches nothing. If Wolverine
  auto-provisions topology the user needs configure on its resources; with `ExternallyOwned` resources it can
  be narrower (see wolverine-mapping).
- Commands: `add_user`, `delete_user` (closes connections), `change_password` (then `close_all_user_connections`),
  `set_user_tags`, `list_permissions`, `list_vhosts --silent`, `rabbitmqctl authenticate_user`.
- Disable anonymous login: remove `ANONYMOUS` SASL mechanism, `anonymous_login_user = none`.
- Import definitions (vhosts, users, permissions, topology, policies) at boot or via `rabbitmqadmin` /
  `POST /api/definitions`. Export is not described on the checklist page (UNVERIFIED here).
- TLS for client connections with peer verification recommended; behind a VPS keep AMQP (5672) and
  management (15672) ports off the public internet (firewall or bind to the private network).

## Resource limits and alarms

- Memory alarm: `vm_memory_high_watermark.relative` (default 0.6, recommended 0.4 to 0.7) or `.absolute`
  (units such as `4GiB`). Leave at least 30% of RAM for the OS and at least 256 MiB free. In containers use the
  absolute form. Runtime change `rabbitmqctl set_vm_memory_high_watermark` is lost on restart. The threshold
  does not cap actual usage.
- Disk alarm: `disk_free_limit.absolute` (preferred) or `.relative`; default 50 MB, development only; set about
  equal to installed memory. `rabbitmqctl set_disk_free_limit` is not persistent.
- When an alarm fires, publishing connections are blocked (reads suspended); consume-only connections continue.
  States: `blocking` / `blocked`. Heartbeat monitoring is off while blocked. Clients with `connection.blocked`
  support are notified.
- File descriptors: >= 50K; estimate `(95th percentile connections x 2) + queues`; up to 500K fine.
- Guard rails: limits at cluster, vhost, user, connection, channel and queue level for misbehaving apps.
- Quorum WAL: `raft.wal_max_size_bytes` (default 512 MiB); memory at least 3x, start at 4x; fast disks.
- Keep node clocks in sync (NTP); management statistics drift otherwise.

## Management plugin

- `rabbitmq-plugins enable rabbitmq_management`; UI and HTTP API on port 15672. `rabbitmqadmin` v2 wraps the API.
- Tags: `management`, `policymaker`, `monitoring`, `administrator`. Read-only monitoring user: tag
  `monitoring` and permissions `^$ ^$ ^$`.
- Prefer external monitoring; the UI keeps only recent data and shares broker resources. With Prometheus only,
  `management_agent.disable_metrics_collector = true`.
- Use HTTPS, restrict CORS, review CSP headers.

## Prometheus

- `rabbitmq-plugins enable rabbitmq_prometheus` (every node); `curl -s localhost:15692/metrics`.
- Port `prometheus.tcp.port` (default 15692), interface `prometheus.tcp.ip`, TLS `prometheus.ssl.port`;
  `prometheus.tcp.listener = none` enforces TLS only.
- `/metrics` aggregated (default), `/metrics/per-object`, `/metrics/detailed?family=...&vhost=...&queue=...`
  (prefix `rabbitmq_detailed_`), `/metrics/memory-breakdown` (expensive, scrape rarely).
- Aggregated metrics keep payload constant; per-object suits small deployments.
- Grafana dashboards from RabbitMQ (Overview ID 10991). Tune thresholds to workload.
- Suggested alerts (judgment, not from docs): memory/disk alarm active, queue depth growing, unacked messages
  stuck, connection count dropping to zero, dead-letter queue depth > 0, disk free low.

## Docker with persistent storage

- Docs quick start: `docker run -it --rm --name rabbitmq -p 5672:5672 -p 15672:15672 rabbitmq:4-management`
  (community-maintained image; `4-management` tracks the latest 4.x with the management plugin).
- UNVERIFIED in the docs read: data directory in the image (`/var/lib/rabbitmq` per Docker Hub convention),
  hostname/node-name stability (node data is keyed by node name, so set a fixed `--hostname`), and
  `RABBITMQ_DEFAULT_USER` / `RABBITMQ_DEFAULT_PASS` variables. Verify against the Docker Hub page for
  `rabbitmq` and https://www.rabbitmq.com/docs/relocate (file locations) before relying on them.
- Always mount a named volume for the data directory, pin the minor version tag in staging/production
  (not `latest`), set an absolute memory watermark below the container memory limit, and set a high
  file descriptor ulimit.
- Aspire local: the broker comes from the AppHost (see `.tailor/skills/tech/aspire`); use a persistent volume
  only if local data should survive `dotnet run` restarts.
- The Prometheus port 15692 and management 15672 must not be exposed publicly; put them behind Caddy with
  authentication or keep them on the internal network.

## Behavior on broker restart

- Durable queue metadata is recovered at boot. Persistent messages in durable queues survive; transient
  messages are discarded during recovery; transient queues are deleted on boot.
- Quorum queues persist everything to disk before acting; require durable storage (transient storage forces
  full syncs after restart).
- Connections drop. Clients with automatic recovery reconnect, reopen channels, and redeclare topology and
  consumers. Unacked deliveries are requeued as redelivered; unconfirmed publishes must be treated as undelivered.
- A single node means downtime during restarts and upgrades; with Wolverine the durable outbox keeps outgoing
  messages until the broker is back (see wolverine-mapping; Wolverine's retry timing while the broker is down
  is UNVERIFIED).
- Upgrades: path rules and feature flags in `queues-and-dead-lettering.md`; downgrades unsupported; take a
  volume backup before upgrading.
