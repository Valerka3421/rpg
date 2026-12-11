#!/usr/bin/env python3
"""Add artisan block to CraftBranches in SkillTree.cs"""
import sys

filepath = 'AethelgardUnity/Assets/Aethelgard/Core/Systems/SkillTree.cs'

try:
    with open(filepath, 'r', encoding='utf-8') as f:
        content = f.read()
except Exception as e:
    print(f"Error reading {filepath}: {e}")
    sys.exit(1)

# Check if artisan block exists - using ASCII-safe checks
if '"artisan"] = new()' in content and 'Name="Ремесло"' in content:
    print("Artisan block already exists")
else:
    print("ERROR: Artisan block NOT found, adding it now")
    
    # Find magic_engineering marker position
    if '"magic_engineering", Name="Магическая инженерия"' not in content:
        print("ERROR: Could not find magic_engineering marker")
        sys.exit(1)
    
    start_idx = content.find('"magic_engineering", Name="Магическая инженерия"') + 400
    
    # Find the closing of CraftBranches (}); after magic_engineering)
    end_idx = content.find('};', start_idx)
    if end_idx == -1 or end_idx < start_idx:
        print("ERROR: Could not find CraftBranches closing brace")
        sys.exit(1)
    
    # Create artisan block
    artisan_block = '            ["artisan"] = new() { Key="artisan", Name="Ремесло", Desc="Крафт предметов.", Level=1, Xp=0, XpNext=100, Nodes=new[]{new CraftNode{Name="Исх. ковка",Level=1},new CraftNode{Name="Простые зелья",Level=3},new CraftNode{Name="Железо и кожа",Level=6,Eff("craft_quality",1)},new CraftNode{Name="Сталь",Level=10},new CraftNode{Name="Майстер-ремесло",Level=14,Eff("craft_quality",1)},new CraftNode{Name="Драконья техника",Level=22,Eff("craft_quality",1)}}, };'
    
    # Insert before the final }; of CraftBranches
    new_content = content[:end_idx] + artisan_block + content[end_idx:]
    
    try:
        with open(filepath, 'w', encoding='utf-8') as f:
            f.write(new_content)
        print("Artisan block added successfully")
    except Exception as e:
        print(f"Error writing file: {e}")
        sys.exit(1)

# Final verification - using ASCII-safe string checks
content = open(filepath).read()
if '"artisan"] = new()' in content and 'Name="Ремесло"' in content:
    print("VERIFIED: Artisan block exists")
else:
    print("VERIFICATION FAILED")
    sys.exit(1)
