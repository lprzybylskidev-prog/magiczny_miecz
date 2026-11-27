#!/usr/bin/env bash
set -euo pipefail

project_root="$(cd -- "$(dirname -- "${BASH_SOURCE[0]}")/.." && pwd)"
(cd "$project_root" && PYTHONPATH=. python3 tests/check_mechanic_architecture.py)
scratch="$(mktemp -d)"
trap 'rm -r -- "$scratch"' EXIT

cp "$project_root/global.json" "$scratch/"
mkdir "$scratch/game"
tar --exclude=.godot --exclude=bin --exclude=obj -C "$project_root/game" -cf - . |
    tar -C "$scratch/game" -xf -
cd "$scratch"

dotnet restore game/MagicznyMiecz.sln --locked-mode
dotnet build game/MagicznyMiecz.sln --no-restore
godot --headless --path game --import 2>&1 | tee "$scratch/import.log"
godot --headless --path game --quit-after 5 2>&1 | tee "$scratch/run.log"
if rg -q '(^|[[:space:]])(ERROR|SCRIPT ERROR):' "$scratch/import.log" "$scratch/run.log"; then
    exit 1
fi
rg -xq 'BOOTSTRAP_READY' "$scratch/run.log"
