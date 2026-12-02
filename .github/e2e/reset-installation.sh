#!/usr/bin/env bash
set -euo pipefail

source "$(dirname "${BASH_SOURCE[0]}")/common.sh"

compose stop api worker

printf "select format('DROP DATABASE %%I WITH (FORCE);', datname) from pg_database where not datistemplate and datname <> 'postgres';\n" \
  | compose_psql \
  | compose_psql

compose exec -T rabbitmq sh -c 'rabbitmqctl --quiet --no-table-headers list_queues name' < /dev/null \
  | while IFS= read -r queue; do
      compose exec -T rabbitmq rabbitmqctl --quiet purge_queue "$queue" < /dev/null
    done

compose exec -T valkey sh -c 'valkey-cli -a "$VALKEY_PASSWORD" --no-auth-warning FLUSHALL' < /dev/null

compose run --rm --no-deps -T bootstrap

compose up --detach --no-deps --wait worker api
wait_for_api
