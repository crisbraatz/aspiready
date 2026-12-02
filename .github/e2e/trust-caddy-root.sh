#!/usr/bin/env bash
set -euo pipefail

source "$(dirname "${BASH_SOURCE[0]}")/common.sh"

root_certificate="$E2E_WORK_DIR/caddy-root.crt"
intermediate_certificate="$E2E_WORK_DIR/caddy-intermediate.crt"
nss_database="sql:$HOME/.pki/nssdb"

extracted=false
for attempt in $(seq 1 30); do
  if compose cp proxy:/data/caddy/pki/authorities/local/root.crt "$root_certificate" 2>/dev/null; then
    extracted=true
    break
  fi
  sleep 2
done

if [ "$extracted" != true ]; then
  printf 'The Caddy root certificate was not created.\n' >&2
  exit 1
fi

if [ "$(uname -s)" != "Linux" ]; then
  compose cp proxy:/data/caddy/pki/authorities/local/intermediate.crt "$intermediate_certificate"
  spki_hash="$(openssl x509 -in "$intermediate_certificate" -noout -pubkey \
    | openssl pkey -pubin -outform der \
    | openssl dgst -sha256 -binary \
    | openssl base64)"
  printf 'Either trust %s in the system keychain, or run Playwright with:\n' "$root_certificate"
  printf '  export E2E_CADDY_SPKI=%s\n' "$spki_hash"
  exit 0
fi

mkdir -p "$HOME/.pki/nssdb"
if [ ! -f "$HOME/.pki/nssdb/cert9.db" ]; then
  certutil -N -d "$nss_database" --empty-password
fi
certutil -A -d "$nss_database" -t "C,," -n aspiready-e2e-caddy-root -i "$root_certificate"
certutil -L -d "$nss_database" -n aspiready-e2e-caddy-root > /dev/null
