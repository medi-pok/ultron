#!/usr/bin/env bash
set -Eeuo pipefail

# Kaggle/Linux fallback validation. Run from the repository root.
ROOT="$(git rev-parse --show-toplevel 2>/dev/null || pwd)"
cd "$ROOT"

if ! command -v dotnet >/dev/null 2>&1; then
  echo "ERROR: .NET SDK 10 is required."
  exit 2
fi
DOTNET_MAJOR="$(dotnet --version | cut -d. -f1)"
if [[ "$DOTNET_MAJOR" != "10" ]]; then
  echo "ERROR: Expected .NET SDK 10; found $(dotnet --version)."
  exit 2
fi

mkdir -p artifacts/kaggle-validation
echo "== .NET SDK =="
dotnet --info

echo "== Restore Core tests =="
dotnet restore tests/Ultron.Core.Tests/Ultron.Core.Tests.csproj

echo "== Run Core tests =="
dotnet test tests/Ultron.Core.Tests/Ultron.Core.Tests.csproj \
  --configuration Release --no-restore \
  --logger "trx;LogFileName=ultron-core-tests.trx" \
  --results-directory artifacts/kaggle-validation/test-results

echo "== Install Godot runtime dependencies =="
if command -v apt-get >/dev/null 2>&1 && [[ "$(id -u)" == "0" ]]; then
  apt-get update
  apt-get install -y --no-install-recommends ca-certificates curl unzip \
    libfontconfig1 libx11-6 libxcursor1 libxinerama1 libxrandr2 libxi6 \
    libpulse0 libudev1 libxkbcommon0 libwayland-client0 libgl1
  if ! apt-get install -y --no-install-recommends libasound2t64; then
    apt-get install -y --no-install-recommends libasound2
  fi
else
  echo "NOTE: Skipping apt dependency installation; this environment must already provide Godot runtime libraries."
fi

echo "== Prepare Godot 4.8 Mono =="
GODOT_BIN="${GODOT_BIN:-}"
if [[ -z "$GODOT_BIN" ]]; then
  mkdir -p "$HOME/godot"
  curl --fail --show-error --location --retry 3 --retry-all-errors \
    "https://downloads.godotengine.org/?version=4.8&flavor=mono_linux_x86_64.zip&platform=linux.64" \
    -o "$HOME/godot-mono.zip"
  test -s "$HOME/godot-mono.zip"
  unzip -q -o "$HOME/godot-mono.zip" -d "$HOME/godot"
  GODOT_BIN="$(find "$HOME/godot" -maxdepth 4 -type f -name 'Godot*linux*' -perm -u+x -print -quit)"
fi
if [[ -z "$GODOT_BIN" || ! -x "$GODOT_BIN" ]]; then
  echo "ERROR: Godot 4.8 Mono executable not found. Set GODOT_BIN to its executable path."
  exit 3
fi
"$GODOT_BIN" --version

echo "== Restore desktop project =="
dotnet restore src/Ultron.Desktop/Ultron.Desktop.csproj --verbosity minimal

echo "== Build Godot C# solution =="
"$GODOT_BIN" --headless --editor --path src/Ultron.Desktop --build-solutions --quit --verbose

echo "== Build desktop project =="
dotnet build src/Ultron.Desktop/Ultron.Desktop.csproj \
  --configuration Release --no-restore --verbosity minimal

echo "VALIDATION_RESULT=PASSED"
echo "NOTE: This Linux validation does not perform the Windows x64 export or Windows startup smoke test."
