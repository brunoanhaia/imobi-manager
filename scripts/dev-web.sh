#!/usr/bin/env bash
# Sobe o painel (Vite) carregando apenas as variáveis VITE_* do .env da raiz.
set -euo pipefail

ROOT="$(cd "$(dirname "${BASH_SOURCE[0]}")/.." && pwd)"
ENV_FILE="${ENV_FILE:-$ROOT/.env}"

# Only VITE_* is meant for the client; backend secrets never reach the Node process.
# shellcheck source=scripts/lib/env.sh
source "$ROOT/scripts/lib/env.sh"
load_env_file "$ENV_FILE" '^VITE_'

cd "$ROOT/apps/web"
exec npm run dev "$@"
