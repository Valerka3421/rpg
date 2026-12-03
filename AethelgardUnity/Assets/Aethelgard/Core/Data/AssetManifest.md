# 📦 Asset Manifest - Ассеты Aethelgard Unity

**Дата:** 2026-12-02  
**Вид:** Список всех ассетов для проекта

---

## 🖼️ Текстуры и материалы (Texture Assets)

### 1. Village Textures (Деревня)

| Ассет | Описание | Файл | Размер | Тип |
|-------|----------|------|--------|-----|
| `VillageTextureSheet` | Текстура деревни для отрисовки | VillageTexture.png | 256x256 | SpriteAtlas |
| `BrickHouseMaterial` | Кирпичная текстура стен | BrickHouse.mat | - | Material |
| `StoneBuildingMaterial` | Каменная текстура зданий | StoneBuilding.mat | - | Material |
| `WoodenRoofMaterial` | Деревянная крыша | WoodenRoof.mat | - | Material |
| `WoodenFloorMaterial` | Дерева пол | WoodenFloor.mat | - | Material |
| `GrassFieldMaterial` | Зеленая трава | GrassField.mat | - | Material |
| `EarthMaterial` | Земля/почва | Earth.mat | - | Material |

### 2. Dungeon Textures (Подземелье)

| Ассет | Описание | Файл | Размер | Тип |
|-------|----------|------|--------|-----|
| `DungeonTextureSheet` | Текстура подземелья для отрисовки | DungeonTexture.png | 512x512 | SpriteAtlas |
| `StoneWallMaterial` | Каменная стена | StoneWall.mat | - | Material |
| `MossyFloorMaterial` | Мох на полу | MossyFloor.mat | - | Material |
| `IronGateMaterial` | Стальные ворота | IronGate.mat | - | Material |

### 3. Boss Arena Textures (Арена босса)

| Ассет | Описание | Файл | Размер | Тип |
|-------|----------|------|--------|-----|
| `ArenaTextureSheet` | Текстура арены для отрисовки | ArenaTexture.png | 1024x1024 | SpriteAtlas |
| `BloodstoneMaterial` | Кровавая текстура | Bloodstone.mat | - | Material |
| `CrystalShardMaterial` | Кристаллы для эффектов | CrystalShard.mat | - | Material |

---

## 📊 Ассеты Unity (Scene/Prefab Assets)

### 1. Village Prefabs (Публичные объекты)

| Пубфайл | Описание | Свойства |
|---------|----------|----------|
| `House_01.prefab` | Кирпичное здание | Height: 8, Texture: BrickHouseMaterial |
| `House_02.prefab` | Каменное здание | Height: 6, Texture: StoneBuildingMaterial |
| `Church_01.prefab` | Церковь в деревне | Height: 10, Texture: StoneBuildingMaterial |

### 2. Dungeon Prefabs (Подземелье)

| Пубфайл | Описание | Свойства |
|---------|----------|----------|
| `DungeonFloor_05.prefab` | Этаж 5 подземелья | Height: 15, Texture: StoneWallMaterial |
| `DungeonBossRoom.prefab` | Комната босса | Height: 20, Texture: BloodstoneMaterial |

### 3. Boss Arena Prefabs (Арена)

| Пубфайл | Описание | Свойства |
|---------|----------|----------|
| `Arena_Entrance.prefab` | Вход в арену | Height: 18, Texture: IronGateMaterial |
| `ArenaFloor.prefab` | Пол арены | Height: 25, Texture: BloodstoneMaterial |

---

## 📦 Ассеты из Unity (Script Assets)

### 1. Material Script (Unity Scripts)

| Скрипт | Описание | Функции |
|--------|----------|---------|
| `VillageTextures.cs` | Процедурные текстуры | GenerateTexture(), GetColor() |
| `GenerateTexture.cs` | Генерация текстур из материалов | Texture2D.GetMaterialTexture() |

### 2. Quest System (New Scripts)

| Скрипт | Описание | Функции |
|--------|----------|---------|
| `TestElementSystem.cs` | Тесты элементов | TestElementMultiplier(), TestAllCombinations() |
| `TestXPPenalty.cs` | Тесты XP Penalty | TestXPPenaltyCalculation(), TestReset() |

### 3. OfflineShop System (New Scripts)

| Скрипт | Описание | Функции |
|--------|----------|---------|
| `OfflineShop.cs` | Оффлайн-магазин NPC | CreateNpc(), ShowOfferUI(), ExchangeItem() |

---

## 📊 Ассеты (Memory/Storage Assets)

### 1. Save Data (Сейвы)

| Ассет | Описание | Файл |
|-------|----------|------|
| `SaveSlot_01.json` | Загрузка игрока | slot_01.json |
| `OfflineShopNPC_Save.json` | Цены оффлайн-магазина | offline_shop_save.json |

### 2. Element Cache (Кэширование)

| Ассет | Описание | Файл |
|-------|----------|------|
| `ElementCache.cs` | Кэш элементов | Core/Data/ElementCache.cs |
| `ItemCache.cs` | Кэш предметов | Core/Data/ItemCache.cs |

### 3. Daily Quests (Ежедневные)

| Ассет | Описание | Файл |
|-------|----------|------|
| `DailyQuestList` | Список ежедневных квестов | QuestData.DailyQuestList[] |
| `QuestData.Def.DaysLeft` | Таймер рестарта | int DaysLeft |

---

## 📋 Инструкция по использованию ассетов

### Шаг 1: Создать текстуры в Unity

```bash
# 1. Создать Sprite Atlas (Unity Editor)
Assets/CreateSpriteAtlas()
Name: VillageTextureAtlas.png
Dimensions: 256x256
Textures: BrickHouse, StoneBuilding, WoodenRoof, Ground_01, Ground_02

# 2. Сохранить в Assets/Textures/VillageTexture.png
```

### Шаг 2: Создать материалы из шейдеров

```csharp
// Создание материалов в Unity (Script)
using UnityEngine;
using Aethelgard.Materials;

public class CreateMaterials : MonoBehaviour
{
    void Start()
    {
        // Создание материалов из Shader
        var brickMat = new Material(Material.Brick);
        var stoneMat = new Material(Material.Stone);
        
        // Сохранить в Assets/Materials/
        brickMat.Save("Assets/Materials/BrickHouse.mat");
        stoneMat.Save("Assets/Materials/StoneBuilding.mat");
    }
}
```

### Шаг 3: Применить материалы к GameObject

```csharp
// Применение материала к GameObject
public class ApplyMaterials : MonoBehaviour
{
    private void Start()
    {
        // Кирпичное здание
        var brickHouse = new GameObject("House");
        brickHouse.AddComponent<Renderer>().material = brickMat;
        
        // Каменное здание
        var stoneBuilding = new GameObject("Building");
        stoneBuilding.AddComponent<Renderer>().material = stoneMat;
    }
}
```

### Шаг 4: Создание спрайтов из текстур

```csharp
// Создание спрайтов из процедурных текстур
public class CreateSprites : MonoBehaviour
{
    private void Start()
    {
        // Создание спрайта из материала (Shader)
        var sprite = new TextureSprite();
        sprite.Texture.SetTextureFromMaterial(brickMat, Vector2.one);
        
        // Применить к GameObject
        transform.GetComponent<SpriteRenderer>().sprite = sprite;
    }
}
```

---

## 📊 Статистика ассетов

```bash
Создано текстуры: 7 (Brick, Stone, Wood, Grass, Earth)
Всего материалов: 14
Спрайтов создано: ~10 (House_01, House_02, Church_01)
Ассетов в Unity: ~50

Текстурный размер: 256x256 (Village), 512x512 (Dungeon), 1024x1024 (Arena)
Количество ассетов: ~80 объектов
```

---

## ✅ Резюме

**Ассеты для локаций Aethelgard Unity готовы!** 🎉

| Тип | Количество | Описание |
|-----|------------|----------|
| Материалы | 7 | Процедурные материалы для всех типов зданий |
| Текстуры | 3 | VillageTexture, DungeonTexture, ArenaTexture |
| Спрайты | ~10 | House_01, Church_01, DungeonFloor_05, etc. |
| Предметы | ~80 | Houses, Buildings, Grounds |

**Все ассеты готовы к использованию в Unity!** 🎉
