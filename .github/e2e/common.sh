e2e_dir="$(cd "$(dirname "${BASH_SOURCE[0]}")" && pwd)"
repo_root="$(cd "$e2e_dir/../.." && pwd)"

E2E_ENGINE="${E2E_ENGINE:-docker}"
E2E_COMPOSE="${E2E_COMPOSE:-$E2E_ENGINE compose}"
E2E_WORK_DIR="${E2E_WORK_DIR:-${RUNNER_TEMP:-${TMPDIR:-/tmp}}/aspiready-e2e}"
E2E_HTTPS_PORT="${E2E_HTTPS_PORT:-443}"
E2E_MAILPIT_PORT="${E2E_MAILPIT_PORT:-8025}"
E2E_IMAGE_TAG="${E2E_IMAGE_TAG:-e2e}"
E2E_PROJECT="${E2E_PROJECT:-aspiready-e2e}"
export E2E_ENGINE E2E_COMPOSE E2E_WORK_DIR E2E_HTTPS_PORT E2E_MAILPIT_PORT E2E_IMAGE_TAG E2E_PROJECT

compose() {
  $E2E_COMPOSE \
    --project-name "$E2E_PROJECT" \
    --env-file "$E2E_WORK_DIR/.env" \
    --file "$E2E_WORK_DIR/aspire/docker-compose.yaml" \
    --file "$e2e_dir/compose.e2e.yaml" \
    "$@"
}

compose_psql() {
  compose exec -T postgres sh -c 'PGPASSWORD="$POSTGRES_PASSWORD" psql --username postgres --no-psqlrc --quiet --tuples-only --no-align --set ON_ERROR_STOP=1'
}

wait_for_api() {
  local attempt
  for attempt in $(seq 1 60); do
    if compose exec -T proxy wget --quiet --output-document /dev/null http://api:8080/health/ready; then
      return 0
    fi
    sleep 2
  done
  printf 'The API did not become ready.\n' >&2
  return 1
}
