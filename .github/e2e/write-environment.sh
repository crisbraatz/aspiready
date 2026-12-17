#!/usr/bin/env bash
set -euo pipefail

source "$(dirname "${BASH_SOURCE[0]}")/common.sh"

mkdir -p "$E2E_WORK_DIR"
umask 077

random_value() {
  openssl rand -hex 16
}

{
  printf "ENVIRONMENT='local'\n"
  printf "API_PORT='8080'\n"
  printf "API_REFERENCE_ENABLED='false'\n"
  printf "API_IMAGE='aspiready-api:%s'\n" "$E2E_IMAGE_TAG"
  printf "WORKER_IMAGE='aspiready-worker:%s'\n" "$E2E_IMAGE_TAG"
  printf "BOOTSTRAP_IMAGE='aspiready-worker:%s'\n" "$E2E_IMAGE_TAG"
  printf "PROXY_IMAGE='aspiready-proxy:%s'\n" "$E2E_IMAGE_TAG"
  printf "BACKUP_IMAGE='aspiready-backup:%s'\n" "$E2E_IMAGE_TAG"
  printf "SITE_ADDRESS='localhost'\n"
  printf "DASHBOARD_ADDRESS='dashboard.localhost'\n"
  printf "ACME_EMAIL='e2e@example.test'\n"
  printf "POSTGRES_PASSWORD='%s'\n" "$(random_value)"
  printf "RABBITMQ_PASSWORD='%s'\n" "$(random_value)"
  printf "VALKEY_PASSWORD='%s'\n" "$(random_value)"
  printf "RUSTFS_ACCESS_KEY='%s'\n" "$(random_value)"
  printf "RUSTFS_SECRET_KEY='%s'\n" "$(random_value)$(random_value)"
  printf "STORAGE_BUCKET='aspiready'\n"
  printf "ORGANIZATIONS_ALLOW_MULTIPLE='true'\n"
  printf "DASHBOARD_BROWSER_TOKEN='%s'\n" "$(random_value)"
  printf "DASHBOARD_OTLP_API_KEY='%s'\n" "$(random_value)"
  printf "INSTALLER_EMAIL='%s'\n" "${E2E_INSTALLER_EMAIL:-installer@example.test}"
  printf "INSTALLER_LANGUAGE='en'\n"
  printf "LOCALIZATION_MODE='multi'\n"
  printf "LOCALIZATION_LANGUAGE='en'\n"
  printf "SMTP_HOST='mailpit'\n"
  printf "SMTP_PORT='1025'\n"
  printf "SMTP_SECURE_SOCKET_OPTIONS='None'\n"
  printf "SMTP_USERNAME=''\n"
  printf "SMTP_PASSWORD=''\n"
  printf "SMTP_FROM_ADDRESS='no-reply@example.test'\n"
  printf "SMTP_FROM_NAME='aspiready'\n"
  printf "SUPPORT_EMAIL=''\n"
  printf "SUPPORT_URL=''\n"
  printf "BACKUP_REPOSITORY=''\n"
  printf "BACKUP_ENCRYPTION_PASSWORD=''\n"
  printf "BACKUP_S3_ACCESS_KEY=''\n"
  printf "BACKUP_S3_SECRET_KEY=''\n"
  printf "BACKUP_S3_REGION='us-east-1'\n"
  printf "BACKUP_SCHEDULE='0 3 * * *'\n"
  printf "BACKUP_CHECK_SCHEDULE='0 4 * * 0'\n"
  printf "BACKUP_KEEP_DAILY='14'\n"
  printf "BACKUP_KEEP_WEEKLY='8'\n"
  printf "BACKUP_KEEP_MONTHLY='6'\n"
  printf "BACKUP_HEALTHCHECK_URL=''\n"
} > "$E2E_WORK_DIR/.env"
