# shellcheck shell=bash
# Load a .env file exporting only the keys matching a regex.
# Usage: load_env_file <file> <key-regex>
# Handles CRLF, a missing trailing newline and quoted values.
load_env_file() {
  local file="$1" allow="$2" line key val
  [[ -f "$file" ]] || return 0
  while IFS= read -r line || [[ -n "$line" ]]; do
    line="${line%$'\r'}"
    if [[ -z "$line" || "$line" == \#* || "$line" != *=* ]]; then
      continue
    fi
    key="${line%%=*}"
    val="${line#*=}"
    if [[ "$val" =~ ^\".*\"$ || "$val" =~ ^\'.*\'$ ]]; then
      val="${val:1:${#val}-2}"
    fi
    if [[ ! "$key" =~ ^[A-Za-z_][A-Za-z0-9_]*$ ]]; then
      continue
    fi
    if [[ "$key" =~ $allow ]]; then
      export "$key=$val"
    fi
  done < "$file"
}
