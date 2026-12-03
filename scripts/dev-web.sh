#!/usr/bin/env bash
# Sobe o painel (Vite) carregando o .env da raiz.
set -euo pipefail

ROOT="$(cd "$(dirname "${BASH_SOURCE[0]}")/.." && pwd)"
ENV_FILE="${ENV_FILE:-$ROOT/.env}"

if [[ -f "$ENV_FILE" ]]; then
  set -a
  while IFS= read -r line; do
    [[ -z "$line" || "$line" == \#* ]] && continue
    export "$line"
  done < "$ENV_FILE"
  set +a
fi

cd "$ROOT/apps/web"
exec npm run dev "$@"
