#!/usr/bin/env bash
set -euo pipefail

source "$(dirname "${BASH_SOURCE[0]}")/common.sh"

runtime_architecture() {
  case "$(uname -m)" in
    arm64 | aarch64) printf 'arm64' ;;
    *) printf 'x64' ;;
  esac
}

build_dotnet_image() {
  local project="$1"
  local archive="$E2E_WORK_DIR/$project.tar.gz"

  dotnet publish "$repo_root/src/Aspiready.$2" \
    --configuration Release --os linux --arch "$(runtime_architecture)" /t:PublishContainer \
    -p:ContainerRepository="aspiready-$project" \
    -p:ContainerImageTags="$E2E_IMAGE_TAG" \
    -p:ContainerArchiveOutputPath="$archive"
  $E2E_ENGINE load --input "$archive"
}

keep_lock_files() {
  local lock_file
  rm -rf "$E2E_WORK_DIR/locks"
  while IFS= read -r lock_file; do
    mkdir -p "$E2E_WORK_DIR/locks/$(dirname "${lock_file#"$repo_root"/}")"
    cp "$lock_file" "$E2E_WORK_DIR/locks/${lock_file#"$repo_root"/}"
  done < <(find "$repo_root/src" "$repo_root/tests" -name packages.lock.json -not -path '*/node_modules/*')
}

restore_lock_files() {
  (cd "$E2E_WORK_DIR/locks" && find . -name packages.lock.json -exec cp {} "$repo_root/{}" \;)
}

build_images() {
  mkdir -p "$E2E_WORK_DIR"
  keep_lock_files
  trap restore_lock_files EXIT
  build_dotnet_image api Api
  build_dotnet_image worker Worker
  $E2E_ENGINE build \
    --file "$repo_root/src/proxy/Dockerfile" \
    --tag "aspiready-proxy:$E2E_IMAGE_TAG" \
    "$repo_root/src"
  $E2E_ENGINE build \
    --file "$repo_root/src/backup/Dockerfile" \
    --tag "aspiready-backup:$E2E_IMAGE_TAG" \
    "$repo_root/src"
}

publish_compose() {
  Parameters__environment=local \
    Parameters__site_address=localhost \
    Parameters__dashboard_address=dashboard.localhost \
    Parameters__acme_email=e2e@example.test \
    aspire publish --non-interactive --output-path "$E2E_WORK_DIR/aspire"
}

start_stack() {
  bash "$e2e_dir/write-environment.sh"
  publish_compose
  compose up --detach --no-build --pull missing
  wait_for_api
}

case "${1:-}" in
  images)
    build_images
    ;;
  up)
    start_stack
    ;;
  down)
    compose down --volumes --remove-orphans
    ;;
  logs)
    compose logs --no-color
    ;;
  *)
    printf 'Usage: stack.sh images|up|down|logs\n' >&2
    exit 2
    ;;
esac
