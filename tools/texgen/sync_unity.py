"""Copy generated entity sprites into Unity's StreamingAssets/Sprites folder.

Unity (Game/Runtime/SpriteStore.cs) loads PNG by flat key:
  Assets/StreamingAssets/Sprites/{key}.png
Item icons already live in Assets/Aethelgard/Resources/ItemIcons/{key}.png.
"""
import shutil
from pathlib import Path

ROOT = Path(__file__).resolve().parents[2]
SRC = ROOT / "assets" / "sprites"
DST = ROOT / "AethelgardUnity" / "Assets" / "StreamingAssets" / "Sprites"

copied = 0
for category in ("player", "npc", "monsters", "bosses"):
    src_dir = SRC / category
    if not src_dir.is_dir():
        continue
    for png in sorted(src_dir.glob("*.png")):
        DST.mkdir(parents=True, exist_ok=True)
        shutil.copy2(png, DST / png.name)
        copied += 1

print(f"copied {copied} sprites -> {DST}")
