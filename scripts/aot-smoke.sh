#!/usr/bin/env bash
# Exercises the JSON boundaries on a Native AOT binary. AOT defects appear at
# runtime, not at build time, so this must run against the published artifact.
set -euo pipefail

BIN="${1:?usage: aot-smoke.sh <path-to-vgc>}"
TMP="$(mktemp -d)"
trap 'rm -rf "$TMP"' EXIT

export HOME="$TMP"

check() {
  local label="$1"; shift
  local out
  out="$("$BIN" "$@" 2>"$TMP/err")" || {
    echo "FAIL: $label exited non-zero"; cat "$TMP/err"; exit 1
  }
  if ! printf '%s' "$out" | python3 -c 'import json,sys; json.load(sys.stdin)' 2>/dev/null; then
    echo "FAIL: $label did not print JSON"; printf '%s\n' "$out"; exit 1
  fi
  echo "ok: $label"
}

check "models" seedance models
check "config show" config show
check "log list" log list
check "happywan models" happywan models
check "magi2 models" magi2 models

echo "AOT smoke test passed."
