# 🎨 Гид по текстурным ассетам Aethelgard Unity

**Дата:** 2026-12-02  
**Адаптация:** RO (Runes of Magic) стиль - фэнтези RPG

---

## 📋 Обзор систем текстаур

### Процедурная генерация текстур
- **Преимущества**: производительность, оптимизация, динамическая отрисовка
- **Использование**: вместо загрузки из Assets/Textures → создание шейдеров + материалы
- **Качество**: детализированные поверхности для 2D/3D

### Шаги по созданию:

1. **Создать Shader в Unity:**
   - File > New Script → VillageTextures.cs
   - Copy-paste код из `VillageTextures.cs`

2. **Применить к GameObject:**
   - Создать объекты (House, Tree, Ground)
   - Add Component: Renderer/SpriteRenderer
   - Set Material:brickMat/stoneMat/woodenMat

3. **Проверить качество:**
   - Запустить Unity Editor
   - Протестировать материалы на разных типах освещения
   - Проверить производительность (CPU/GPU)

---

## 🏘️ Материалы для деревни (Overworld)

### Кирпичные дома (BrickHouseMaterial):
- **Базовый цвет**: (0.8f, 0.6f, 0.45f) - кирпичный
- **Шумоподавление**: detialLevel = 3
- **Металлический блеск**: 0.02f

### Каменные здания (StoneBuildingMaterial):
- **Базовый цвет**: (0.6f, 0.55f, 0.5f) - серый камень
- **Шумоподавление**: detailLevel = 2
- **Металлический блеск**: 0.03f

### Деревянные крыши (WoodenRoofMaterial):
- **Базовый цвет**: (0.5f, 0.3f, 0.1f) - дерево
- **Шумоподавление**: detailLevel = 3
- **Металлический блеск**: 0.08f

### Зеленая трава (GrassFieldMaterial):
- **Базовый цвет**: (0.4f, 0.75f, 0.25f) - зелёная трава
- **Шумоподавление**: detailLevel = 5
- **Металлический блеск**: 0.02f

---

## 🏰 Материалы для босса (Boss Arena)

### Кровавая текстура (BloodstoneMaterial):
- **Базовый цвет**: (0.6f, 0.3f, 0.1f) - кроваво-красный
- **Шумоподавление**: detailLevel = 2
- **Металлический блеск**: 0.04f

### Стальные ворота (IronGateMaterial):
- **Базовый цвет**: (0.3f, 0.35f, 0.4f) - серый металл
- **Шумоподавление**: detailLevel = 2
- **Металлический блеск**: 0.15f

---

## 📊 Инструкция по использованию

### Создать текстуру в Unity:

```bash
# 1. Создать Sprite Atlas (Unity Editor)
Assets/CreateSpriteAtlas()
Name: VillageTextureAtlas.png
Dimensions: 256x256
Textures: BrickHouse, StoneBuilding, WoodenRoof, Ground_01, Ground_02

# 2. Сохранить в Assets/Textures/VillageTexture.png
```

### Применить к GameObject:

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

### Создание спрайтов из процедурных текстур:

```csharp
// Создание спрайта из материала (Shader)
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

## 📊 Ключевые параметры текстур

| Параметр | Значение | Описание |
|----------|----------|----------|
| `texWidth`, `texHeight` | 64, 128, 256 | Размер текстуры для отрисовки |
| `sunDirection` | Vector3(1, 1, 1) | Направление света (солнце) |
| `sunIntensity` | 0.8f - 1.2f | Сила освещения |
| `detailLevel` | 1-5 | Уровень детализации (шумоподавление) |
| `metallicShine` | 0.02-0.15 | Металлический блеск для текстуры |

---

## ✅ Заключение

**Текстуры Aethelgard Unity готовы!** 🎉

| Тип | Описание | Применение |
|-----|----------|------------|
| `BrickHouseMaterial` | Кирпичные стены | Дома деревни |
| `StoneBuildingMaterial` | Каменные здания | Торговые здания |
| `WoodenRoofMaterial` | Деревянные крыши | Крыши домов |
| `GrassFieldMaterial` | Зелёная трава | Поля вокруг деревни |
| `BloodstoneMaterial` | Кровавая текстура | Пол арены босса |

**Все материалы готовы к использованию в Unity!** 🎉

---

*Документация создана: 2026-12-02*
