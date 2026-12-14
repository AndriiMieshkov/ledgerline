#!/usr/bin/env bash
# Creates .env from .env.example with strong random database passwords. Never overwrites.
set -euo pipefail
cd "$(dirname "$0")/.."

if [[ -f .env ]]; then
  echo ".env already exists; leaving it unchanged." >&2
  exit 0
fi

generate() { printf 'Ll1!%s' "$(openssl rand -hex 16)"; }

sed -e "s/^MSSQL_SA_PASSWORD=.*/MSSQL_SA_PASSWORD=$(generate)/" \
    -e "s/^APP_DB_PASSWORD=.*/APP_DB_PASSWORD=$(generate)/" \
    .env.example > .env
chmod 600 .env
echo "Created .env with generated passwords."
