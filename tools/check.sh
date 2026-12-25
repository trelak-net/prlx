#!/usr/bin/env bash
# SPDX-License-Identifier: MIT
set -euo pipefail
cd "$(dirname "$0")/.."

dotnet build Prlx.slnx
dotnet test Prlx.slnx --no-build
dotnet run --no-build --project examples/Coast
dotnet run --no-build --project tools/Prlx.Replay -- reference/m1.json artifacts/m1.actual.json
python3 tools/verify.py --trace artifacts/m1.actual.json
