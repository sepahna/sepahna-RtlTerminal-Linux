#!/usr/bin/env bash
set -euo pipefail
cd "$(dirname "$0")/../.."
root="$PWD"
stage="$(mktemp -d)"
trap 'rm -rf "$stage"' EXIT
mkdir -p "$stage/src/source" "$root/artifacts/linux"
git archive HEAD | tar -x -C "$stage/src/source"
cp packaging/arch/PKGBUILD "$stage/"
cd "$stage"
PKGDEST="$root/artifacts/linux" makepkg --noextract --force
