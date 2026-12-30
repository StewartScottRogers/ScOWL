#!/usr/bin/env bash
# Installs a package in a new program, as a user would, and reads Chinook from it: try.sh <folder of packages> <Sqlite|DuckDb> [framework]
set -euo pipefail
packages=$(cd "$1" && { pwd -W 2>/dev/null || pwd; })
engine=$2 framework=${3:-net10.0}
version=$(sed -n 's/.*<Version>\(.*\)<\/Version>.*/\1/p' Directory.Build.props)
work=$(mktemp -d)
export NUGET_PACKAGES="$work/cache"
cd "$work"
# The native library of SQLite is found on .NET Framework only when the program names its processor.
target=; case $framework in net4*) target='<PlatformTarget>x64</PlatformTarget>' ;; esac
cat > NuGet.config <<CONFIG
<configuration><packageSources><clear /><add key="local" value="$packages" /><add key="nuget" value="https://api.nuget.org/v3/index.json" /></packageSources></configuration>
CONFIG
cat > try.csproj <<PROJECT
<Project Sdk="Microsoft.NET.Sdk">
  <PropertyGroup><OutputType>Exe</OutputType><TargetFramework>$framework</TargetFramework><LangVersion>latest</LangVersion>$target</PropertyGroup>
  <ItemGroup><PackageReference Include="ScOWLy.Nest.$engine" Version="$version" /></ItemGroup>
</Project>
PROJECT
if [ "$engine" = Sqlite ]; then
  connection='new Microsoft.Data.Sqlite.SqliteConnection("Data Source=" + file + ";Mode=ReadOnly")'
  extension=sqlite list="select name from sqlite_master where type = 'table' and name not like 'sqlite_%'"
else
  connection='new DuckDB.NET.Data.DuckDBConnection("Data Source=" + file + ";ACCESS_MODE=READ_ONLY")'
  extension=duckdb list="select table_name from information_schema.tables"
fi
cat > Program.cs <<PROGRAM
using System;
using System.Collections.Generic;
using System.IO;

class Program
{
    static int Main()
    {
        string file = Path.Combine(AppContext.BaseDirectory, "nest-databases", "chinook.$extension");
        using var connection = $connection;
        connection.Open();
        using var command = connection.CreateCommand();
        var tables = new List<string>();
        command.CommandText = "$list";
        using (var reader = command.ExecuteReader())
        {
            while (reader.Read()) tables.Add(reader.GetString(0));
        }

        long rows = 0;
        foreach (string table in tables)
        {
            command.CommandText = "select count(*) from \\"" + table + "\\"";
            rows += Convert.ToInt64(command.ExecuteScalar());
        }

        Console.WriteLine(tables.Count + " tables, " + rows + " rows");
        return tables.Count == 11 && rows == 15607 ? 0 : 1;
    }
}
PROGRAM
dotnet run --configuration Release
