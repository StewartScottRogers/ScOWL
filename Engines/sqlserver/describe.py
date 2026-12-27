"""Turns the output of describe.sql into a dataset's tables.json. Docs/Adding.md says how to run it."""
import json
import sys

# sqlcmd breaks the one long line every 2033 characters. A line end inside a value is written as \\n, so these are all its own.
tables = json.loads(sys.stdin.read().replace("\r", "").replace("\n", ""))
written = []
for table in tables:
    links = {}
    for part in table.pop("foreignKeys", []):
        link = links.setdefault(part["link"], {"columns": [], "table": part["table"], "references": []})
        link["columns"].append(part["column"])
        link["references"].append(part["references"])
    lines = [f'    "name": {json.dumps(table["name"], ensure_ascii=False)}', f'    "rows": {table["rows"]}']
    lines.append('    "columns": [\n' + ",\n".join(f"      {json.dumps(c, ensure_ascii=False)}" for c in table["columns"]) + "\n    ]")
    lines.append(f'    "primaryKey": {json.dumps([k["name"] for k in table.get("primaryKey", [])], ensure_ascii=False)}')
    if links:
        lines.append('    "foreignKeys": [\n' + ",\n".join(f"      {json.dumps(l, ensure_ascii=False)}" for l in links.values()) + "\n    ]")
    written.append("  {\n" + ",\n".join(lines) + "\n  }")
sys.stdout.reconfigure(encoding="utf-8", newline="\n")
print("[\n" + ",\n".join(written) + "\n]")
