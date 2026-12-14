#!/usr/bin/env bash
set -euo pipefail
scope="$(git rev-parse --show-toplevel)/scripts/android-ci-scope.sh"
mkdir -p artifacts
tmp="$(mktemp -d artifacts/scope.XXXXXX)"
cd "$tmp"
git init -q
git config user.name Check
git config user.email check@example.invalid
mkdir -p Android Web Core
echo source > Android/App.cs
commit() { git add . && git commit -qm test; }
commit
base=$(git rev-parse HEAD)
[[ $(bash "$scope" "$base") == required=true ]]
echo text > Web/readme.md
commit
[[ $(bash "$scope" "$base") == required=false ]]
echo data > Core/model
commit
[[ $(bash "$scope" "$base") == required=true ]]
base=$(git rev-parse HEAD)
git mv Android/App.cs Web/App.cs
commit
[[ $(bash "$scope" "$base") == required=true ]]
[[ $(bash "$scope" invalid) == required=true ]]
