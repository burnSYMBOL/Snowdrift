#!/bin/bash
# Builds the downloads into dist/. Everything:  ./build.sh      Some of it:  ./build.sh windows linux mac
# Windows and Linux build on any computer with the .NET 10 SDK and Python 3. The Mac apps need a Mac with Xcode's command line tools.
# Test first with ./check.sh
set -e
cd "$(dirname "$0")"
mkdir -p dist
want=${*:-windows linux $([ "$(uname)" = Darwin ] && echo mac)}
one() { # one <kind> <runtime> <name> <options>
  kind=$1 rid=$2 name=$3; shift 3
  rm -rf "dist/$rid"
  # Each has its own artifacts folder, so they can all build at the same time.
  dotnet publish src/Snowdrift -c Release -r "$rid" --self-contained true --artifacts-path ".artifacts/$rid" -p:DebugType=none "$@" -o "dist/$rid" -v q -nologo -clp:ErrorsOnly
  python3 tools/package.py "$kind" "$rid" "$name"
  echo "$kind $name done"
}
pids=()
for w in $want; do case $w in
  windows) for a in "win-x64 x64" "win-arm64 ARM64"; do one windows $a -p:PublishSingleFile=true -p:IncludeNativeLibrariesForSelfExtract=true -p:EnableCompressionInSingleFile=true & pids+=($!); done;;
  linux) for a in "linux-x64 amd64" "linux-arm64 arm64"; do one linux $a -p:PublishSingleFile=true -p:EnableCompressionInSingleFile=true & pids+=($!); done;;
  mac) for a in "osx-arm64 Apple-Silicon" "osx-x64 Intel"; do one mac $a -p:PublishAot=true -p:StripSymbols=true & pids+=($!); done;;
  *) echo "Unknown: $w"; exit 1;;
esac; done
for p in "${pids[@]}"; do wait "$p"; done
cd dist; if command -v sha256sum >/dev/null; then sha256sum Snowdrift-*; else shasum -a 256 Snowdrift-*; fi > SHA256SUMS.txt
