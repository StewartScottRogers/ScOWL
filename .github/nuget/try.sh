#!/usr/bin/env bash
# Installs the three packages from a folder as a person would, and uses each one: try.sh <folder with the packages>
set -euo pipefail
version=$(sed -n 's/.*const string Version = "\(.*\)";.*/\1/p' CommandLine/Cli/ScOWL.Cli.UnitLibrary/ScOWLCli.cs)
packages=$(cd "$1" && { pwd -W 2>/dev/null || pwd; })
ontology=$({ pwd -W 2>/dev/null || pwd; })/Samples/AdventureWorks
place=$(mktemp -d)
# A cache of its own, so that no older package of the same version is used.
export NUGET_PACKAGES=$place/cache
cd "$place"

# Only this folder is a source: a package that needs another package fails here.
cat > nuget.config <<XML
<configuration><packageSources><clear /><add key="built" value="$packages" /></packageSources></configuration>
XML

for id in ScOWLy.ScOWL ScOWLy.ScOWL.Mcp; do
  dotnet tool install "$id" --version "$version" --tool-path tools --configfile nuget.config
done
[ "$(tools/scowl --version | tr -d '\r')" = "scowl $version" ]
tools/scowl describe Customer --ontology "$ontology" | grep 'Sales.Customer'
echo '{"jsonrpc":"2.0","id":1,"method":"tools/list"}' | tools/scowl-mcp --ontology "$ontology" --database sqlite --connection none.db | grep '"ask"' > /dev/null
echo "scowl and scowl-mcp work"

mkdir program
cat > program/program.csproj <<XML
<Project Sdk="Microsoft.NET.Sdk">
  <PropertyGroup><OutputType>Exe</OutputType><TargetFramework>net10.0</TargetFramework><ImplicitUsings>enable</ImplicitUsings></PropertyGroup>
  <ItemGroup><PackageReference Include="ScOWLy.ScOWL.Api" Version="$version" /></ItemGroup>
</Project>
XML
cat > program/Program.cs <<'CSHARP'
using ScOWL.Api;
ScOWLResult result = await ScOWLClients.CreateDefault().RunAsync(["describe", "Customer", "--ontology", args[0]]);
Console.Write(result.StandardOutput + result.StandardError);
CSHARP
cp nuget.config program/
dotnet run --project program -- "$ontology" | grep 'Sales.Customer'
echo "ScOWL.Api works"
