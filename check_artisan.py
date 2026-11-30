#!/usr/bin/env python3
import sys

try:
    with open('AethelgardUnity/Assets/Aethelgard/Core/Systems/SkillTree.cs', 'r', encoding='utf-8') as f:
        content = f.read()
except Exception as e:
    print(f"Error reading file: {e}")
    sys.exit(1)

# Check for magic_engineering
if '"magic_engineering"' not in content:
    print("ERROR: 'magic_engineering' string not found")
    print("Trying different quote style...")
    # Try alternative marker
    if 'Key="magic_engineering",' not in content:
        print("Could not find magic_engineering at all")
        sys.exit(1)

# Check for artisan
if '"artisan"' not in content:
    print("Artisan NOT found - will add it now")
else:
    print("Artisan ALREADY FOUND")
    
# If artisan not found, let's check the file size
file_size = len(content)
print(f"File size: {file_size} bytes")
expected_min = 30000  # Minimum expected for full CraftBranches

if file_size < expected_min:
    print("WARNING: File seems too small - may be corrupted or incomplete")
else:
    print("File appears to have correct size")
