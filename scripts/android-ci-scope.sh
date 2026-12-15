#!/usr/bin/env bash
set -euo pipefail

base="${1:-}"
changed="$(mktemp)"
trap 'rm -f -- "$changed"' EXIT

# These are independent of the Android build. Treat renamed paths as a
# deletion plus an addition, and build when the diff cannot be determined.
required=true
if [[ "$base" =~ ^[0-9a-f]{40}$ ]] &&
  git diff --name-only --no-renames -z "$base" HEAD -- > "$changed" &&
  [[ -s "$changed" ]]; then
  required=false
  while IFS= read -r -d '' path; do
    case "$path" in
      README.md|README.es.md|llms.txt|docs/*.md|Sdk/*|Examples/README.md|Examples/README.es.md|Skills/README.md|Skills/README.es.md) ;;
      *) required=true; break ;;
    esac
  done < "$changed"
fi

printf 'required=%s\n' "$required"
