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

set -a
while IFS= read -r line; do
  [[ -z "$line" || "$line" == \#* ]] && continue
  export "$line"
done < "$ENV_FILE"
set +a

# Sem launchSettings o host subiria como Production; o seed de demonstração só roda em Development.
export ASPNETCORE_ENVIRONMENT="${ASPNETCORE_ENVIRONMENT:-Development}"
export ASPNETCORE_URLS="${ASPNETCORE_URLS:-http://localhost:5080}"

cd "$ROOT/apps/api"
exec dotnet run "$@"
