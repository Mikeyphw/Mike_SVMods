#!/usr/bin/env bash
# Preserve the existing entry point; the portable verifier owns source checks.
set -euo pipefail
SCRIPT_DIR="$(cd "$(dirname "${BASH_SOURCE[0]}")" && pwd)"
exec python3 "$SCRIPT_DIR/verify_r2.py" "$@"
