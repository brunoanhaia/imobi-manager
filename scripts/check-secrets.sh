#!/usr/bin/env bash
# Fails if a secret is committed to the current tree.
# Runs in CI and locally: ./scripts/check-secrets.sh
set -euo pipefail

cd "$(dirname "${BASH_SOURCE[0]}")/.."
falhou=0

# 1. .env files (except the example, which has no values).
envs=$(git ls-files | grep -E '(^|/)\.env($|\.)' | grep -vE '\.env\.example$' || true)
if [[ -n "$envs" ]]; then
  echo "error: tracked .env file(s):" >&2
  echo "$envs" >&2
  falhou=1
fi

# 2. Sensitive keys with a value in appsettings.
if grep -nE '"(Secret|Token|MinioAccessKey|MinioSecretKey|ApiKey|Senha|Password)"[[:space:]]*:[[:space:]]*"[^"]+"' \
     apps/api/appsettings*.json 2>/dev/null; then
  echo "error: secret value in appsettings — use an environment variable." >&2
  falhou=1
fi

# 3. Connection strings with an embedded password anywhere in tracked files.
conn_matches=$(git grep -nIE '"(Database|ConnectionString|ConnectionStrings)"[[:space:]]*:[[:space:]]*"[^"]*([Pp]assword|[Pp]wd)=[^"]+"' \
  -- . ':!scripts/check-secrets.sh' 2>/dev/null | grep -vE '\*\*\*' || true)
if [[ -n "$conn_matches" ]]; then
  echo "error: connection string with embedded password found:" >&2
  echo "$conn_matches" >&2
  falhou=1
fi

# 4. Private keys anywhere in tracked files.
key_matches=$(git grep -nE '-----BEGIN ([A-Z]+ )?PRIVATE KEY-----' \
  -- . ':!scripts/check-secrets.sh' 2>/dev/null || true)
if [[ -n "$key_matches" ]]; then
  echo "error: private key found in the tree:" >&2
  echo "$key_matches" >&2
  falhou=1
fi

# 5. Values that leaked once (regression guard).
if git grep -nE 'dev-token-imobi|Admin@123|Financeiro@123|Corretor@123|imobi12345|dev-apenas-local' \
     -- . ':!scripts/check-secrets.sh' 2>/dev/null; then
  echo "error: known leaked value found in the tree." >&2
  falhou=1
fi

if [[ "$falhou" -ne 0 ]]; then
  exit 1
fi

echo "ok: no tracked secrets found."
