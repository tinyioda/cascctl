#!/usr/bin/env bash
# Publishes self-contained, single-file cascctl binaries for all supported platforms.
set -euo pipefail
root="$(cd "$(dirname "${BASH_SOURCE[0]}")" && pwd)"
proj="$root/src/cascctl/cascctl.csproj"
out="$root/publish"

for rid in win-x64 osx-x64 osx-arm64 linux-x64; do
    echo "Publishing $rid..."
    dotnet publish "$proj" -c Release -r "$rid" --self-contained true \
        -p:PublishSingleFile=true -p:IncludeNativeLibrariesForSelfExtract=true \
        -o "$out/$rid"
done

echo "Done. Binaries are under $out/<rid>/"
