#!/usr/bin/env bash
# Builds the three NuGet packages: pack.sh <folder for the result>
set -euo pipefail
version=$(sed -n 's/.*const string Version = "\(.*\)";.*/\1/p' CommandLine/Cli/ScOWL.Cli.UnitLibrary/ScOWLCli.cs)
[ -n "$version" ] || { echo "no version found" >&2; exit 1; }
for project in Hosts/ScOWL/ScOWL.Console Hosts/Mcp/ScOWL.Mcp Hosts/Api/ScOWL.Api; do
  dotnet pack "$project" --configuration Release --output "$1" -p:Version="$version" -p:ContinuousIntegrationBuild=true -p:BundledProjectReferencesPrivateAssets=all
done
ls -l "$1"
