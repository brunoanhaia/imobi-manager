#!/usr/bin/env bash
# Starts the Next.js site loading NEXT_PUBLIC_*, server-only API_TOKEN and API_INTERNAL_URL from the root .env.
set -euo pipefail

ROOT="$(cd "$(dirname "${BASH_SOURCE[0]}")/.." && pwd)"
ENV_FILE="${ENV_FILE:-$ROOT/.env}"

if [[ ! -f "$ENV_FILE" ]]; then
  echo "erro: $ENV_FILE não encontrado." >&2
  echo "copie .env.example para .env e preencha os valores." >&2
  exit 1
fi

while IFS= read -r line || [[ -n "$line" ]]; do
  line="${line%$'\r'}"
  [[ -z "$line" || "$line" == \#* || "$line" != *=* ]] && continue
  key="${line%%=*}"
  [[ "$key" == NEXT_PUBLIC_* || "$key" == API_TOKEN || "$key" == API_INTERNAL_URL ]] || continue
  value="${line#*=}"
  if [[ ( "$value" == \"*\" && "$value" == *\" ) || ( "$value" == \'*\' && "$value" == *\' ) ]]; then
    value="${value:1:${#value}-2}"
  fi
  export "$key=$value"
done < "$ENV_FILE"

cd "$ROOT/apps/site"
exec npm run dev "$@"
