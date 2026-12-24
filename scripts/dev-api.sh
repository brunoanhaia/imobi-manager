#!/usr/bin/env bash
# Sobe a API carregando os segredos do .env (nunca versionado).
set -euo pipefail

ROOT="$(cd "$(dirname "${BASH_SOURCE[0]}")/.." && pwd)"
ENV_FILE="${ENV_FILE:-$ROOT/.env}"

if [[ ! -f "$ENV_FILE" ]]; then
  echo "erro: $ENV_FILE não encontrado." >&2
  echo "copie .env.example para .env e preencha os valores." >&2
  exit 1
fi

# The API is the one process that needs every key.
# shellcheck source=scripts/lib/env.sh
source "$ROOT/scripts/lib/env.sh"
load_env_file "$ENV_FILE" '.'

cd "$ROOT/apps/api"
exec dotnet run "$@"
