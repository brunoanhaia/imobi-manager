#!/usr/bin/env bash
# Falha se houver segredo versionado na árvore atual.
# Roda no CI e localmente: ./scripts/check-secrets.sh
set -euo pipefail

cd "$(dirname "${BASH_SOURCE[0]}")/.."
falhou=0
# Regex literals and fake fixtures in these two files would match themselves.
excluir=(':!scripts/check-secrets.sh' ':!scripts/test-scripts.sh')

# 1. Arquivos .env (exceto o exemplo, que não tem valores).
envs=$(git ls-files | grep -E '(^|/)\.env($|\.)' | grep -vE '\.env\.example$' || true)
if [[ -n "$envs" ]]; then
  echo "erro: arquivo(s) .env versionado(s):" >&2
  echo "$envs" >&2
  falhou=1
fi

# 2. Sensitive keys with a filled value in any tracked JSON (appsettings or elsewhere).
jsons=$(git ls-files -- '*.json')
# shellcheck disable=SC2086 # word splitting intended: one path per file
if [[ -n "$jsons" ]] && grep -nIE '"[^"]*(Secret|Token|Password|Pwd|Senha|ApiKey|AccessKey|PrivateKey)[^"]*"[[:space:]]*:[[:space:]]*"[^"]+"' $jsons 2>/dev/null; then
  echo "erro: segredo preenchido em JSON — use variável de ambiente." >&2
  falhou=1
fi

# 3. Connection strings com senha embutida em qualquer arquivo versionado.
if git grep -nIE -- '(Password|Pwd)=[^;"[:space:]]+' -- . "${excluir[@]}" 2>/dev/null; then
  echo "erro: connection string com senha embutida na árvore." >&2
  falhou=1
fi

# 4. Chaves privadas em qualquer arquivo versionado.
if git grep -nIE -- '-----BEGIN [A-Z0-9 ]*PRIVATE KEY-----' -- . "${excluir[@]}" 2>/dev/null; then
  echo "erro: chave privada versionada na árvore." >&2
  falhou=1
fi

# 5. Valores que já vazaram uma vez (defesa contra regressão).
if git grep -nE 'dev-token-imobi|Admin@123|Financeiro@123|Corretor@123|imobi12345|dev-apenas-local' \
     -- . "${excluir[@]}" 2>/dev/null; then
  echo "erro: valor sensível conhecido encontrado na árvore." >&2
  falhou=1
fi

if [[ "$falhou" -ne 0 ]]; then
  exit 1
fi

echo "ok: nenhum segredo versionado."
