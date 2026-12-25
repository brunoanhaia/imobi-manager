#!/usr/bin/env bash
# Fails if a secret is committed to the current tree.
# Runs in CI and locally: ./scripts/check-secrets.sh
set -euo pipefail

cd "$(dirname "${BASH_SOURCE[0]}")/.."
falhou=0

# git grep: 0 = matches, 1 = no matches, >1 = scan error.
scan_git_grep() {
  local out status
  if out=$(git grep "$@" -- . ':!scripts/check-secrets.sh' 2>&1); then
    status=0
  else
    status=$?
  fi
  if [[ $status -gt 1 ]]; then
    echo "error: secret scan failed: $out" >&2
    exit 1
  fi
  printf '%s' "$out"
}

# 1. .env files (except the example, which has no values).
envs=$(git ls-files | grep -E '(^|/)\.env($|\.)' | grep -vE '\.env\.example$' || true)
if [[ -n "$envs" ]]; then
  echo "error: tracked .env file(s):" >&2
  echo "$envs" >&2
  falhou=1
fi

# 2. Sensitive keys with a value in appsettings (report locations only).
secret_locations=$(grep -nE '"(Secret|Token|MinioAccessKey|MinioSecretKey|ApiKey|Senha|Password)"[[:space:]]*:[[:space:]]*"[^"]+"' \
  apps/api/appsettings*.json 2>/dev/null | cut -d: -f1,2 || true)
if [[ -n "$secret_locations" ]]; then
  echo "error: secret value in appsettings — use an environment variable." >&2
  echo "$secret_locations" >&2
  falhou=1
fi

# 3. Connection strings with a nonempty password within its own parameter.
has_real_password() {
  local match value
  while IFS= read -r match; do
    value="${match#*=}"
    [[ "$value" != "***" ]] && return 0
  done < <(printf '%s\n' "$1" | grep -oE '([Pp]assword|[Pp]wd)=([^;"]*)' || true)
  return 1
}

conn_raw=$(scan_git_grep -nIE "\"(Database|ConnectionString|ConnectionStrings)\"[[:space:]]*:[[:space:]]*\"[^\"]*([Pp]assword|[Pp]wd)=([^;\"[:space:]][^;\"]*|'[^']+'|\\\\?\"[^\"]+\\\\?\")")
conn_matches=$(printf '%s\n' "$conn_raw" | while IFS= read -r hit; do
  [[ -z "$hit" ]] && continue
  content="${hit#*:*:}"
  if has_real_password "$content"; then
    printf '%s\n' "$hit" | cut -d: -f1,2
  fi
done || true)
if [[ -n "$conn_matches" ]]; then
  echo "error: connection string with embedded password found:" >&2
  echo "$conn_matches" >&2
  falhou=1
fi

# 4. Private keys anywhere in tracked files.
key_matches=$(scan_git_grep -nE -e '-----BEGIN ([A-Z]+ )?PRIVATE KEY-----' | cut -d: -f1,2)
if [[ -n "$key_matches" ]]; then
  echo "error: private key found in the tree:" >&2
  echo "$key_matches" >&2
  falhou=1
fi

# 5. Values that leaked once (regression guard; report locations only).
leak_raw=$(scan_git_grep -nE 'dev-token-imobi|Admin@123|Financeiro@123|Corretor@123|imobi12345|dev-apenas-local')
if [[ -n "$leak_raw" ]]; then
  echo "error: known leaked value found in the tree:" >&2
  echo "$leak_raw" | cut -d: -f1,2 >&2
  falhou=1
fi

if [[ "$falhou" -ne 0 ]]; then
  exit 1
fi

echo "ok: no tracked secrets found."
