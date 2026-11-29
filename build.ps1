#!/usr/bin/env pwsh
# Publishes self-contained, single-file cascctl binaries for all supported platforms.
$ErrorActionPreference = "Stop"
$root = $PSScriptRoot
$proj = Join-Path $root "src/cascctl/cascctl.csproj"
$out = Join-Path $root "publish"

$rids = "win-x64", "osx-x64", "osx-arm64", "linux-x64"

foreach ($rid in $rids) {
    Write-Host "Publishing $rid..."
    dotnet publish $proj -c Release -r $rid --self-contained true `
        -p:PublishSingleFile=true -p:IncludeNativeLibrariesForSelfExtract=true `
        -o (Join-Path $out $rid)
}

Write-Host "Done. Binaries are under $out/<rid>/"
