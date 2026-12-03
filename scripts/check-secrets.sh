#!/usr/bin/env bash
# Falha se houver segredo versionado na árvore atual.
# Roda no CI e localmente: ./scripts/check-secrets.sh
set -euo pipefail

cd "$(dirname "${BASH_SOURCE[0]}")/.."
falhou=0

# 1. Arquivos .env (exceto o exemplo, que não tem valores).
envs=$(git ls-files | grep -E '(^|/)\.env($|\.)' | grep -vE '\.env\.example$' || true)
if [[ -n "$envs" ]]; then
  echo "erro: arquivo(s) .env versionado(s):" >&2
  echo "$envs" >&2
  falhou=1
fi

# 2. Chaves sensíveis com valor preenchido no appsettings.
if grep -nE '"(Secret|Token|MinioAccessKey|MinioSecretKey|ApiKey|Senha)"[[:space:]]*:[[:space:]]*"[^"]+"' \
     apps/api/appsettings*.json 2>/dev/null; then
  echo "erro: segredo preenchido em appsettings — use variável de ambiente." >&2
  falhou=1
fi

# 3. Valores que já vazaram uma vez (defesa contra regressão).
if git grep -nE 'dev-token-imobi|Admin@123|Financeiro@123|Corretor@123|imobi12345|dev-apenas-local' \
     -- . ':!scripts/check-secrets.sh' 2>/dev/null; then
  echo "erro: valor sensível conhecido encontrado na árvore." >&2
  falhou=1
fi

if [[ "$falhou" -ne 0 ]]; then
  exit 1
fi

echo "ok: nenhum segredo versionado."
