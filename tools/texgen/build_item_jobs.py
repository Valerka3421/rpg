import json
from pathlib import Path

items = json.loads(Path("tools/texgen/items_list.json").read_text(encoding="utf-8"))
outdir = "AethelgardUnity/Assets/Aethelgard/Resources/ItemIcons"

special = {
    "potion_s": "a small red healing potion in a round glass flask",
    "potion_m": "a medium red healing potion in a tall glass flask",
    "potion_l": "a large red healing potion in an ornate glass flask",
    "mana_s": "a small blue mana potion in a round glass flask",
    "mana_m": "a medium blue mana potion in a tall glass flask",
    "grand_elixir": "a radiant golden grand elixir in an ornate flask",
    "elixir_life": "a glowing emerald life elixir in a crystal vial",
    "poison_vial": "a bubbling green poison vial with a skull stopper",
    "gold_small": "a small pile of gold coins",
    "gold_medium": "a medium pile of gold coins",
    "gold_large": "a large treasure pile of gold coins",
    "mushroom": "a cluster of brown forest mushrooms",
    "berry": "a cluster of red wild berries",
    "wood": "a bundle of cut wooden logs",
    "stone": "a pile of grey stone chunks",
    "ore": "a chunk of raw ore with mineral veins",
    "hide": "a folded animal hide",
    "bone": "a bundle of dry animal bones",
    "boss_key": "an ornate ancient boss key with a skull motif",
    "lore_note_1": "a rolled parchment lore note",
    "lore_note_2": "a rolled parchment lore note",
    "lore_note_3": "a rolled parchment lore note",
    "lore_note_4": "a rolled parchment lore note",
}

def desc(key, typ):
    if key in special:
        return special[key]
    words = key.replace("_", " ")
    if typ == "weapon":
        return f"a {words} weapon, game item"
    if typ == "armor":
        return f"a {words} chest armor, game item"
    if typ == "head":
        return f"a {words} helmet, game item"
    if typ == "legs":
        return f"a pair of {words} leg armor, game item"
    if typ == "boots":
        return f"a pair of {words} boots, game item"
    if typ in ("heal", "mana", "buff", "poison"):
        return f"a {words} potion bottle, game item"
    if typ == "food":
        return f"a plate of {words}, food item"
    if typ == "resource":
        return f"a {words} resource, crafting material, game item"
    if typ == "material":
        return f"a {words} crafting material, game item"
    if typ == "book":
        return f"a magical spellbook titled {words}, game item"
    if typ == "key":
        return f"a {words} key, game item"
    if typ == "lore":
        return f"a {words} parchment page, game item"
    if typ == "scroll":
        return f"a {words} magic scroll, game item"
    if typ == "rune":
        return f"a glowing {words} rune stone, game item"
    if typ == "blueprint":
        return f"a {words} blueprint scroll, game item"
    if typ == "gold":
        return "a pile of gold coins, game item"
    return f"a {words}, game item"

jobs = []
for i, it in enumerate(items):
    key, typ = it["key"], it["type"]
    jobs.append({
        "output": f"{outdir}/{key}.png",
        "prompt": desc(key, typ) + ", dark low-fantasy RPG, muted earthy palette, bold readable icon silhouette",
        "mode": "icon",
        "size": 64,
        "palette": "db32",
        "seed": 5000 + i,
    })
Path("tools/texgen/jobs_items.json").write_text(json.dumps(jobs, ensure_ascii=False, indent=1), encoding="utf-8")
print("items:", len(jobs))
