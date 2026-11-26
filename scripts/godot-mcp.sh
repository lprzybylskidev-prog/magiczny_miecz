#!/usr/bin/env bash
set -euo pipefail

project_root="$(cd -- "$(dirname -- "${BASH_SOURCE[0]}")/.." && pwd)"
server=/opt/magiczny-miecz/mcp/node_modules/.bin/godot-mcp

if [[ -x "$server" ]]; then
    exec "$server" --project "$project_root/game" --mode compact
fi

cd "$project_root"
exec docker compose exec -T dev "$server" --project /workspace/game --mode compact
