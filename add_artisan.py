import re

# Read the original file
with open('AethelgardUnity/Assets/Aethelgard/Core/Systems/SkillTree.cs', 'r', encoding='utf-8') as f:
    content = f.read()

# Artisan block to insert before the final }; of CraftBranches
artisan_block = '''            ["artisan"] = new() { Key="artisan", Name="Ремесло", Desc="Крафт предметов.", Level=1, Xp=0, XpNext=100, Nodes=new[]{new CraftNode{Name="Исх. ковка",Level=1},new CraftNode{Name="Простые зелья",Level=3},new CraftNode{Name="Железо и кожа",Level=6,Eff("craft_quality",1)},new CraftNode{Name="Сталь",Level=10},new CraftNode{Name="Майстер-ремесло",Level=14,Eff("craft_quality",1)},new CraftNode{Name="Драконья техника",Level=22,Eff("craft_quality",1)}}, };

'''

# Find magic_engineering block and add artisan before final };
marker = '"magic_engineering"\] = new()'
if marker not in content:
    print(f"ERROR: {marker} not found")
    exit(1)

start_idx = content.find(marker) + len(marker)
end_idx = content.find('};', start_idx)

if end_idx == -1 or end_idx < start_idx:
    print("ERROR: Could not find closing braces")
    exit(1)

# Insert artisan block before the final };
new_content = content[:end_idx] + artisan_block + content[end_idx:]

# Write back
with open('AethelgardUnity/Assets/Aethelgard/Core/Systems/SkillTree.cs', 'w', encoding='utf-8') as f:
    f.write(new_content)

print("SUCCESS: Artisan block added to CraftBranches")
