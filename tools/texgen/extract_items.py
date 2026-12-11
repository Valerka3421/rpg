import io
import re
import json
from pathlib import Path

src = Path(r"C:\Users\Dodik\Desktop\С#\AethelgardUnity\Assets\Aethelgard\Core\Data\ItemDefs.cs")
t = io.open(src, encoding="utf-8").read()
rows = re.findall(r'Key\s*=\s*"([^"]+)"(.*?)Type\s*=\s*"([^"]+)"', t)
out = [{"key": k, "type": ty} for k, _, ty in rows]
Path("tools/texgen/items_list.json").write_text(json.dumps(out, ensure_ascii=False, indent=1), encoding="utf-8")
print(len(out))
for r in out:
    print(r["key"], r["type"])
