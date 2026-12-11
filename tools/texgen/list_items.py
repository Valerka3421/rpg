import json
from pathlib import Path
j = json.loads(Path("tools/texgen/jobs_items.json").read_text(encoding="utf-8"))
for i, r in enumerate(j):
    print(f"{i+1:3d} {r['output']}")
