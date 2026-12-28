#!/usr/bin/env bash
# Builds the download for one kind of computer: pack.sh <runtime> <folder for the result>
# The programs contain .NET, so whoever downloads them needs to install nothing.
set -euo pipefail
runtime=$1
out=$2
version=$(sed -n 's/.*const string Version = "\(.*\)";.*/\1/p' CommandLine/Cli/ScOWL.Cli.UnitLibrary/ScOWLCli.cs)
[ -n "$version" ] || { echo "no version found" >&2; exit 1; }
name=scowl-$version-$runtime
folder=$out/$name
mkdir -p "$folder/Samples" "$folder/dotnet"

for project in Hosts/ScOWL/ScOWL.Console Hosts/Mcp/ScOWL.Mcp; do
  dotnet publish "$project" --configuration Release --runtime "$runtime" --self-contained \
    --output "$out/publish" -p:PublishSingleFile=true -p:Version="$version" -p:DebugType=none -p:GenerateDocumentationFile=false
done
ls -l "$out/publish"
suffix=; case $runtime in win-*) suffix=.exe ;; esac
cp "$out/publish/scowl$suffix" "$out/publish/scowl-mcp$suffix" "$folder/"

cp LICENSE.txt "$folder/"
cp -R Samples/AdventureWorks "$folder/Samples/"
sed "s/@VERSION@/$version/" .github/download/START-HERE.txt > "$folder/START-HERE.txt"
packages=$(dotnet nuget locals global-packages --list | sed 's/^global-packages: //' | tr '\\' '/')
runtime_pack=$(ls -d "${packages%/}/microsoft.netcore.app.runtime.$runtime"/*/ | tail -1)
find "$runtime_pack" -maxdepth 1 -iname 'LICENSE*' -exec cp {} "$folder/dotnet/" \;
find "$runtime_pack" -maxdepth 1 -iname 'THIRD-PARTY-NOTICES*' -exec cp {} "$folder/dotnet/" \;
[ "$(ls "$folder/dotnet" | wc -l)" -ge 2 ] || { echo "the licenses of .NET are missing" >&2; exit 1; }

cd "$out"
case $runtime in
  win-*) 7z a -bso0 "$name.zip" "$name" ;;
  *) tar czf "$name.tar.gz" "$name" ;;
esac
rm -rf "$name" publish
ls -l
