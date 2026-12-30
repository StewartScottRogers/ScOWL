#!/usr/bin/env bash
# Builds the download for one kind of computer: pack.sh <runtime> <folder for the result>
# The program contains .NET, so whoever downloads it needs to install nothing but Docker, for a server.
set -euo pipefail
runtime=$1
out=$2
version=$(sed -n 's/.*<Version>\(.*\)<\/Version>.*/\1/p' Directory.Build.props)
[ -n "$version" ] || { echo "no version found" >&2; exit 1; }
name=scowl-nest-$version-$runtime
folder=$out/$name
mkdir -p "$folder"

dotnet publish Tool/ScOWL.Nest.Console --configuration Release --runtime "$runtime" --self-contained \
  --output "$folder" -p:PublishSingleFile=true -p:IncludeNativeLibrariesForSelfExtract=true -p:DebugType=none -p:GenerateDocumentationFile=false
rm -f "$folder"/*.xml
cp -R Datasets Engines LICENSE.txt README.md AGENTS.md "$folder/"

cd "$out"
case $runtime in
  win-*) 7z a -bso0 "$name.zip" "$name" ;;
  *) tar czf "$name.tar.gz" "$name" ;;
esac
rm -rf "$name"
ls -l
