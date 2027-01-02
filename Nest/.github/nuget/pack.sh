#!/usr/bin/env bash
# Builds the two packages of database files: pack.sh <folder for the result>
# The databases are built fresh, in an empty place of their own.
set -euo pipefail
out=$(mkdir -p "$1" && cd "$1" && { pwd -W 2>/dev/null || pwd; })
version=$(sed -n 's/.*<Version>\(.*\)<\/Version>.*/\1/p' Directory.Build.props)
[ -n "$version" ] || { echo "no version found" >&2; exit 1; }
work=$(mktemp -d)
work=$(cd "$work" && { pwd -W 2>/dev/null || pwd; })
export SCOWL_NEST_HOME="$work/home"

for pair in Sqlite:sqlite DuckDb:duckdb; do
  engine=${pair%:*} extension=${pair#*:}
  mkdir -p "$work/$extension"
  for dataset in gaps names chinook northwind sakila contoso; do
    ./scowl-nest prepare "$extension/$dataset"
    ./scowl-nest verify "$extension/$dataset"
    cp "$SCOWL_NEST_HOME/prepared/$dataset"-*."$extension" "$work/$extension/$dataset.$extension"
  done
  dotnet pack .github/nuget/Data.csproj --configuration Release --output "$out" \
    -p:Engine="$engine" -p:Extension="$extension" -p:DataFolder="$work/$extension" -p:Version="$version"
done
ls -l "$out"
