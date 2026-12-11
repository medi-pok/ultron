#!/usr/bin/env bash
set -euo pipefail

GODOT_VERSION="4.8-stable"
ARCHIVE_NAME="Godot_v4.8-stable_mono_linux_x86_64.zip"
ARCHIVE_SHA256="f470bda737ca82c46049b8a94886f56242652b3d65e3dae40606a34a53d60324"
DOWNLOAD_URL="https://github.com/godotengine/godot-builds/releases/download/4.8-stable/${ARCHIVE_NAME}"
CACHE_DIR="${HOME}/.cache/ultron-godot/${GODOT_VERSION}"
ARCHIVE_PATH="${CACHE_DIR}/${ARCHIVE_NAME}"
GODOT_BIN="${CACHE_DIR}/Godot_v4.8-stable_mono_linux.x86_64"
PROJECT_DIR="src/Ultron.Desktop"

mkdir -p "${CACHE_DIR}" artifacts

if [[ ! -x "${GODOT_BIN}" ]]; then
  echo "Downloading official Godot ${GODOT_VERSION} .NET editor..."
  curl --fail --location --silent --show-error --retry 3 "${DOWNLOAD_URL}" --output "${ARCHIVE_PATH}"
  echo "${ARCHIVE_SHA256}  ${ARCHIVE_PATH}" | sha256sum --check -
  unzip -q -o "${ARCHIVE_PATH}" -d "${CACHE_DIR}"
  chmod +x "${GODOT_BIN}"
fi

"${GODOT_BIN}" --version

echo "Building the complete .NET solution..."
dotnet build ULTRON.sln --configuration Release --no-restore

echo "Importing the Godot project and building its C# solution..."
"${GODOT_BIN}" --headless --audio-driver Dummy --editor --path "${PROJECT_DIR}" --build-solutions --quit --log-file "${PWD}/artifacts/godot-editor-build.log"

echo "Starting the desktop scene headlessly for a short smoke test..."
"${GODOT_BIN}" --headless --audio-driver Dummy --path "${PROJECT_DIR}" --quit-after 120 --log-file "${PWD}/artifacts/godot-runtime-smoke.log"

echo "Godot desktop build and headless startup smoke test passed."
