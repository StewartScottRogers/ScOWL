"""Unpacks a download as a person would, and makes sure that its two programs work.

smoke-test.py <file> [<database kind> <connection information> <a name that the database must have>]...
"""
import json
import os
import pathlib
import re
import shutil
import sqlite3
import subprocess
import sys
import tempfile

ONTOLOGY = """
@prefix rr: <http://www.w3.org/ns/r2rml#> . @prefix ex: <http://example.com/> .
ex:M rr:logicalTable [ rr:tableName "%s" ] ; rr:subjectMap [ rr:template "http://example.com/{%s}" ; rr:class ex:Thing ] ;
    rr:predicateObjectMap [ rr:predicate ex:name ; rr:objectMap [ rr:column "%s" ] ] .
"""
QUESTION = "PREFIX ex: <http://example.com/> SELECT ?name WHERE { ?thing ex:name ?name }"

# Each database has a list of names of its own that is always there.
LISTS = {
    "sqlite": ("sqlite_master", "name"),
    "postgresql": ("pg_catalog.pg_database", "datname"),
    "mysql": ("user", "User"),
    "mariadb": ("user", "User"),
    "firebird": ("RDB$CHARACTER_SETS", "RDB$CHARACTER_SET_NAME"),
    "sqlserver": ("sys.databases", "name"),
}


def run(folder, program, *arguments, text=None):
    # As if .NET were not installed.
    environment = {name: value for name, value in os.environ.items() if not name.startswith("DOTNET")}
    suffix = ".exe" if os.name == "nt" else ""
    result = subprocess.run([str(folder / (program + suffix)), *arguments], cwd=folder, env=environment, input=text, capture_output=True, encoding="utf-8", timeout=60)
    if result.returncode != 0:
        sys.exit(f"{program} {arguments[:1]} gave {result.returncode}: {result.stdout}{result.stderr}")
    return result.stdout


def main():
    archive = pathlib.Path(sys.argv[1]).resolve()
    place = pathlib.Path(tempfile.mkdtemp())
    shutil.unpack_archive(archive, place)
    [folder] = place.iterdir()
    version = re.fullmatch(r"scowl-(.+)-(?:win|linux|osx)-\w+", folder.name)[1]

    assert run(folder, "scowl", "--version").strip() == f"scowl {version}"
    assert "In the database: Sales.Customer" in run(folder, "scowl", "describe", "Customer", "--ontology", "Samples/AdventureWorks")

    file = str(place / "test.db")
    with sqlite3.connect(file) as database:
        database.execute("CREATE TABLE Käse (Id INTEGER)")
    for kind, connection, expected in [("sqlite", file, "Käse"), *zip(*[iter(sys.argv[2:])] * 3)]:
        table, column = LISTS[kind]
        ontology = place / f"{kind}.ttl"
        ontology.write_text(ONTOLOGY % (table, column, column), encoding="utf-8")
        options = ["--ontology", str(ontology), "--database", kind, "--connection", connection]
        answers = run(folder, "scowl", "ask", *options, "--query", QUESTION).split()
        assert expected in answers, answers

        call = {"jsonrpc": "2.0", "id": 1, "method": "tools/call", "params": {"name": "ask", "arguments": {"query": QUESTION}}}
        result = json.loads(run(folder, "scowl-mcp", *options, text=json.dumps(call) + "\n"))["result"]
        assert not result["isError"] and expected in result["content"][0]["text"], result
        print(f"{kind}: scowl and scowl-mcp answer")

    print(f"{archive.name} works")


main()
