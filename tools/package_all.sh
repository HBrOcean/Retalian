#!/usr/bin/env bash
set -euo pipefail
cd "$(dirname "$0")/.."
for rid in win-x64 win-arm64 linux-x64 linux-arm64 osx-x64 osx-arm64; do
  echo "[publish] $rid"
  dotnet publish -c Release -r "$rid" --self-contained true \
    -p:PublishSingleFile=true \
    -p:IncludeNativeLibrariesForSelfExtract=true \
    -p:EnableCompressionInSingleFile=true \
    -o "publish/$rid"
  echo "[package] $rid"
  python3 tools/package.py "$rid" "publish/$rid" publish/out --installers
done
echo "Done: publish/out"
