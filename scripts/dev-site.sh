#!/usr/bin/env bash
# Sobe o site público (Next.js) carregando apenas variáveis públicas e as do SSR.
set -euo pipefail

ROOT="$(cd "$(dirname "${BASH_SOURCE[0]}")/.." && pwd)"
ENV_FILE="${ENV_FILE:-$ROOT/.env}"

if [[ ! -f "$ENV_FILE" ]]; then
  echo "erro: $ENV_FILE não encontrado." >&2
  echo "copie .env.example para .env e preencha os valores." >&2
  exit 1
fi

# NEXT_PUBLIC_* goes to the client; API_TOKEN is the server-only token for SSR route handlers.
# shellcheck source=scripts/lib/env.sh
source "$ROOT/scripts/lib/env.sh"
load_env_file "$ENV_FILE" '^(NEXT_PUBLIC_|API_TOKEN$)'

cd "$ROOT/apps/site"
exec npm run dev "$@"
