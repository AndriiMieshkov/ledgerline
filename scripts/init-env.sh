#!/usr/bin/env bash
# Creates .env from .env.example, or adds variables missing from an existing .env.
# Secrets are generated; existing values are never changed.
set -euo pipefail
cd "$(dirname "$0")/.."

touch .env
chmod 600 .env

generate() {
  case "$1" in
    *_PASSWORD) printf 'Ll1!%s' "$(openssl rand -hex 16)" ;;
    JWT_SIGNING_KEY) openssl rand -base64 48 ;;
    *) printf '%s' "$2" ;;
  esac
}

added=0
while IFS='=' read -r name default; do
  [[ -z "$name" || "$name" == \#* ]] && continue
  if ! grep -q "^${name}=" .env; then
    printf '%s=%s\n' "$name" "$(generate "$name" "$default")" >> .env
    added=$((added + 1))
  fi
done < .env.example

echo ".env ready (${added} variable(s) added)."
