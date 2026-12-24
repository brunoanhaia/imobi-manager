#!/usr/bin/env bash
# Self-test for scripts/check-secrets.sh and the dev-*.sh .env loaders.
set -euo pipefail

SRC="$(cd "$(dirname "${BASH_SOURCE[0]}")/.." && pwd)"
TMP="$(mktemp -d)"
trap 'rm -rf "$TMP"' EXIT
falhou=0

# --- check-secrets.sh: each case is a throwaway git repo with one fixture. ---
run_case() {
  local nome="$1" esperado="$2" fixture="$3"
  local repo="$TMP/$nome"
  mkdir -p "$repo/scripts"
  cp "$SRC/scripts/check-secrets.sh" "$repo/scripts/"
  git -C "$repo" init -q
  git -C "$repo" config user.email t@example.com
  git -C "$repo" config user.name t
  printf 'echo ok\n' > "$repo/README.md"
  ( cd "$repo" && eval "$fixture" )
  git -C "$repo" add -A
  git -C "$repo" commit -qm init
  local rc=0
  bash "$repo/scripts/check-secrets.sh" > "$TMP/$nome.log" 2>&1 || rc=$?
  if [[ "$rc" -ne "$esperado" ]]; then
    echo "FALHOU $nome: esperado exit $esperado, obtido $rc" >&2
    cat "$TMP/$nome.log" >&2
    falhou=1
  else
    echo "ok $nome"
  fi
}

run_case limpo 0 ':'
run_case env-exemplo-ignorado 0 'echo "Jwt__Secret=" > .env.example'
run_case env-versionado 1 'echo "Jwt__Secret=x" > .env'
run_case json-appsettings 1 'mkdir -p apps/api && echo "{\"Jwt\":{\"Secret\": \"valor\"}}" > apps/api/appsettings.json'
run_case json-fora-appsettings 1 'mkdir -p apps/site && echo "{\"Password\": \"valor\"}" > apps/site/config.json'
run_case connection-string 1 'mkdir -p apps/api && echo "{\"ConnectionStrings\":{\"Database\":\"Host=db;Password=valor\"}}" > apps/api/appsettings.json'
run_case chave-privada 1 'printf -- "-----BEGIN RSA PRIVATE KEY-----\nabc\n" > key.pem'
run_case valor-vazado 1 'echo "token: dev-token-imobi" > notes.txt'

# --- dev-*.sh: a fake npm/dotnet prints the exported environment. ---
mkdir -p "$TMP/bin"
printf '#!/usr/bin/env bash\nenv\n' > "$TMP/bin/npm"
cp "$TMP/bin/npm" "$TMP/bin/dotnet"
chmod +x "$TMP/bin/npm" "$TMP/bin/dotnet"

ENVF="$TMP/dev.env"
printf '%s\n' \
  'Jwt__Secret=supersecret' \
  'ConnectionStrings__Database=Host=localhost;Password=leak' \
  'VITE_API_URL=http://localhost:5080' \
  'NEXT_PUBLIC_API_URL=http://localhost:5080' \
  'API_TOKEN=site-token' \
  'VITE_QUOTED="hello world"' > "$ENVF"
printf 'VITE_WIN=http://win\r\n' >> "$ENVF"
printf '%s' 'VITE_LAST=no-newline' >> "$ENVF" # no trailing newline on purpose

loaded() {
  env -i PATH="$TMP/bin:/usr/local/bin:/usr/bin:/bin" ENV_FILE="$ENVF" \
    bash "$SRC/scripts/$1" run 2>/dev/null \
    | grep -E '^(Jwt__Secret|ConnectionStrings__Database|NEXT_PUBLIC_|VITE_|API_TOKEN=)' | sort || true
}

assert_eq() {
  if [[ "$3" != "$2" ]]; then
    echo "FALHOU $1" >&2
    diff <(printf '%s\n' "$2") <(printf '%s\n' "$3") >&2 || true
    falhou=1
  else
    echo "ok $1"
  fi
}

assert_eq dev-web "$(printf '%s\n' \
  'VITE_API_URL=http://localhost:5080' \
  'VITE_LAST=no-newline' \
  'VITE_QUOTED=hello world' \
  'VITE_WIN=http://win' | sort)" "$(loaded dev-web.sh)"

assert_eq dev-site "$(printf '%s\n' \
  'API_TOKEN=site-token' \
  'NEXT_PUBLIC_API_URL=http://localhost:5080' | sort)" "$(loaded dev-site.sh)"

assert_eq dev-api "$(printf '%s\n' \
  'API_TOKEN=site-token' \
  'ConnectionStrings__Database=Host=localhost;Password=leak' \
  'Jwt__Secret=supersecret' \
  'NEXT_PUBLIC_API_URL=http://localhost:5080' \
  'VITE_API_URL=http://localhost:5080' \
  'VITE_LAST=no-newline' \
  'VITE_QUOTED=hello world' \
  'VITE_WIN=http://win' | sort)" "$(loaded dev-api.sh)"

# --- the real repository must stay clean. ---
if bash "$SRC/scripts/check-secrets.sh" > "$TMP/real.log" 2>&1; then
  echo "ok repo-limpo"
else
  echo "FALHOU repo-limpo" >&2
  cat "$TMP/real.log" >&2
  falhou=1
fi

if [[ "$falhou" -ne 0 ]]; then
  exit 1
fi

echo "ok: todos os casos passaram."
