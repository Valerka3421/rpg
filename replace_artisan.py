#!/usr/bin/env python3
import re

# Read file
with open('AethelgardUnity/Assets/Aethelgard/Core/Systems/SkillTree.cs', 'r', encoding='utf-8') as f:
    content = f.read()

# Artisan block - must match exactly with the encoding
artisan_block = '''            ["artisan"] = new() { Key="artisan", Name="Ремесло", Desc="Крафт предметов.", Level=1, Xp=0, XpNext=100, Nodes=new[]{new CraftNode{Name="Исх. ковка",Level=1},new CraftNode{Name="Простые зелья",Level=3},new CraftNode{Name="Железо и кожа",Level=6,Eff("craft_quality",1)},new CraftNode{Name="Сталь",Level=10},new CraftNode{Name="Майстер-ремесло",Level=14,Eff("craft_quality",1)},new CraftNode{Name="Драконья техника",Level=22,Eff("craft_quality",1)}}, };

'''

# Find and replace - using the exact pattern from file
# The pattern must match exactly as in file
if 'Key="magic_engineering",' not in content:
    print(f"ERROR: magic_engineering Key not found")
    exit(1)

# Look for position after magic_engineering block
marker = '"magic_engineering", Name="Магическая инженерия",'
start_pos = content.find(marker)
if start_pos == -1:
    print(f"ERROR: {marker} not found")
    exit(1)

# Find end of magic_engineering block (the }; after it closes all braces)
end_pos = content.find('};', start_pos + 400)  # Look 400 chars ahead
if end_pos == -1:
    print(f"ERROR: Could not find closing brace at position {start_pos}")
    exit(1)

# Insert artisan block before the final }; of CraftBranches
# Need to check if it's already present
if '"artisan"' in content and start_pos > 0:
    # Find artisan position relative to magic_engineering
    art_pos = content.find('Key="artisan", Name="Ремесло"', start_pos)
    if art_pos == -1 or art_pos >= end_pos:
        print("ERROR: artisan not found in expected location")
        exit(1)

print(f"Artisan already exists at position {art_pos}, magic_engineering at {start_pos}")
print(f"CraftBranches closing at position {end_pos}")
