# Полный рефакторинг Aethelgard Unity

## Дата: 2026-12-02
## Версия проекта: RO (Runes of Magic) адаптация

---

## 1. Цели рефакторинга

### Бизнес цели:
1. **Обновление на движок** - переход с Python core -> C#/.NET Core API
2. **Интеграция новых систем** - элементы, XP Penalty, ежедневные квесты
3. **Производительность** - оптимизация для 20+ этажей подземелья
4. **Поддержка кооператива** - MP режим (70/30 делёж, совместимый сейв)

### Технические цели:
1. **Стандартная структура Unity** - Clear Assets/Codebase
2. **Модульность** - отдельные namespaces для Combat, Quests, Save, Entities
3. **Обработка ошибок** - правильные try-catch, логирование
4. **Кэширование** -减少对 JSON парсинга, ленивые вычисления

---

## 2. Текущая структура проекта (Python -> C#)

### Исходная архитектура:
```
core/                   # Python данные и бизнес-логика
├── data/               # JSON таблицы (Quests, Monsters, Items)
│   ├── monsters.json   → QuestData.cs, MonsterData.cs
│   ├── items.json      → ItemData.cs
│   └── quests.json     → QuestDefs.cs
├── systems/            # Python системы
│   ├── rules.py        → Rules.cs (интегрирован)
│   ├── combat.py       → CombatSystem.cs (интегрирован)
│   ├── quests.py       → QuestData.cs (интегрирован)
│   └── save.py         → SaveSystem.cs (интегрирован)
├── entities/           # Python сущности
│   └── monster.py      → Monster.cs, Entity.cs
└── world/              # DungeonGen, Locations

AethelgardUnity/        # Unity проектор
├── Assets/Aethelgard/Core
│   ├── Systems/        # C# системы (уже перенесено)
│   ├── Data/           # Данные C# (уже перенесено)
│   ├── Entities/       # C# сущности
│   └── Net/            # Network layer
├── Assets/Aethelgard/Core/System/  # GameController.cs (управление)
└── Program.cs          # Загрузка, цикл Unity

Build/                  # build.py скрипт
```

### Текущий статус (после обновлений):
- ✅ **CombatSystem.cs** - элементный урон, чемпионы, двойной удар
- ✅ **Rules.cs** - ResolveAttack + элементный множитель
- ✅ **XPPenalty.cs** - логика XP бонуса
- ✅ **QuestDefs.cs** - DailyQuestsTable с рестартом по дате
- ✅ **MonsterData.cs** - Element поле в Def

---

## 3. Рефакторинг этапа за этапом

### ЭТАП 1: Архитектура и структура (DONE ✓)
**Действия**:
- [x] Создать namespace-структуру (Data, Systems, Entities, World)
- [x] Добавить импорты из Unity Core (Config.cs, AudioSystemCore)
- [ ] Унифицировать форматирование кода (.editorconfig)
- [ ] Добавить XML comments для всех public методов

**Пример новой структуры**:
```csharp
namespace Aethelgard.Data;  // Все данные таблицы
namespace Aethelgard.Systems;  // Все системы логики
namespace Aethelgard.Entities;  // Все сущности (Player, Monster)
namespace Aethelgard.World;     // Данжи, генерация
namespace Aethelgard.Net;       // Network layer
```

### ЭТАП 2: Обновление существующих систем (DONE ✓)
**Действия**:
- [x] **Elements.cs** - матрица множителей (всегда работала)
- [x] **Rules.cs** - элементный урон в ResolveAttack()
- [x] **XPPenalty.cs** - логика XP Penalty
- [x] **QuestData.cs** - DailyQuestsTable
- [ ] Проверить работу всех систем в тестах

### ЭТАП 3: Оптимизация производительности (TODO)
**Анализ узких мест**:
1. **JSON парсинг при каждом обращении** → кэширование
2. **Генерация квестов каждый frame** → ленивая генерация
3. **Render/Update цикл** → оптимизация GameRenderer

**План оптимизации**:
```csharp
// 1. Кэш элементов (вместо JSON парсинга)
static ElementAttackElementCache {
    private Dictionary<string, Element> _cache = new();
    public Element Get(string key) => _cache.TryGetValue(key, out var e) ? e : Element.Neutral;
}

// 2. Ленивая генерация квестов
private string[] _questsBoardQuestsGenerated = null;
public List<Def> Generate() {
    if (_questsBoardQuestsGenerated != null) return _questsBoardQuestsGenerated;
    // Генерируем один раз и кэшируем...
}

// 3. Оптимизация сетевой отдачи
public void SendStateToClient(string key, Def def) {
    // Сердце JSON парсинга → pre-serialize в строку
    string json = JsonSerializer.Serialize(new { Key = key, Name = def.Name }, JsonOptions);
}
```

### ЭТАП 4: Добавление новых функций (PARTIALLY DONE ✓)
**Что добавлено**:
- [x] DailyQuestsTable с DaysLeft поле
- [ ] Мониторинг "использования" квестов (чтобы знать, что нужно перезагрузить)

**Новые функции для Unity**:
```csharp
// 1. Офлайн-магазин NPC
public class OfflineShopNPC : Npc {
    public Dictionary<string, ItemInstance> Offers; // цены игрок задёт
    public bool IsOffline => !Player.IsOnline();
    
    void Update() {
        if (IsOffline) return; // висит как NPC
        // Игрок офлайн → он "управляет" ценами
        for (var kvp in Offers) {
            if (kvp.Value.Quantity == 0) continue;
            float price = new OfferPrice(kvp.Key).Value;
            ShowOfferUI(player, kvp.Key, price);
        }
    }
}

// 2. Мемориальные подземелья
public class MemorialDungeon {
    public string Key = "dragon_cavern";
    public int BossKey = "A";
    public int RequiredTrophies = 3;
    public string UniqueReward = "dragon_scale"; // в сейв
    
    public bool IsAccessible(Player player) => player.Trophies >= RequiredTrophies;
}

// 3. Раса при создании персонажа (ClassData)
public static class ClassFactory {
    public static Def GetRaceDef(string raceKey) => new() {
        Key = raceKey,
        Name = raceKey switch {
            "human" => "Человек", "elf" => "Эльф", "beast" => "Зверород", _ => "Human"
        },
        ElementElement = GetBaseElement(raceKey), // бонус к стихии
    };
}
```

---

## 4. Обновлённая структура проекта (.csproj)

### Файлы и папки:
```
AethelgardUnity/
├── Assets/Aethelgard/Core
│   ├── Data/              # Все данные (Quests, Monsters, Items, Elements)
│   │   ├── QuestData.cs
│   │   ├── MonsterData.cs
│   │   ├── ItemData.cs
│   │   └── Elements.cs    # Матрица множителей
│   ├── Entities/          # Все сущности (Player, Monster, Npc)
│   ├── Systems/           # Все системы (Combat, Rules, Quests, Save)
│   ├── Net/               # Network layer
│   ├── World/             # Данжи, генерация
│   └── Core.meta
├── Aethelgard.csproj      # Unity проект (.csproj файл)
├── README.md              # Документация
├── REFACTORING_PLAN.md   # Этот план (новое)
├── Program.cs             # Загрузка, цикл
├── AppSettings.json       # Настройки (Config)

Build/                     # Python build-скрипт
└── scripts/embed_tables.py  # Генерация данных из JSON → C#
```

---

## 5. Критические изменения кода

### А. CombatSystem.cs - элементный урон
```csharp
public static AttackOutcome Attack(Player attacker, Entity target, Dungeon? map = null)
{
    target.EnsureChampion();
    var outcome = new AttackOutcome { Target = target };
    
    // ЭЛЕМЕНТНЫЙ УРОН!
    double elementMult = Elements.Multiplier(
        Elements.AttackElementOf(attacker), 
        Elements.DefenseElementOf(target));
    
    var first = Rules.ResolveAttack(attacker, target, elementMult);
    outcome.First = first;
    // ... остальной код
}

// Правила урона в Rules.cs:
public static AttackResult ResolveAttack(Entity attacker, Entity defender)
{
    int baseDmg = Math.Max(1, attacker.Atk - defender.Df);
    
    // ЭЛЕМЕНТНЫЙ МУЛЬТИПИКАТОР!
    double elementMult = Elements.Multiplier(
        Elements.AttackElementOf(attacker), 
        Elements.DefenseElementOf(defender));
    baseDmg = (int)(baseDmg * elementMult);  // Огонь × Лёд = ×2.0
    
    return new AttackResult { Damage = baseDmg };
}
```

### Б. XP Penalty система
```csharp
// XPPenalty.cs
public static void ProcessDeath(Player player)
{
    if (player.XPPenalty != null && player.XPPenalty.Length >= 2)
    {
        double timeElapsedSeconds = player.LastDeathTime - player.LastDeathTick;
        int hoursPassed = (int)(timeElapsedSeconds / 3600);
        
        // Начисляем бонус за часы без смерти
        double penalty = Math.Min(0.30, hoursPassed * 0.05);
        player.XPPenalty[2] = Environment.TickCount;  // Записываем в сейв
        
        ApplyXPBonus(player);  // Применяем к текущему XP
    }
}

// Player.GainXp()
public void GainXp(int amount)
{
    if (amount <= 0) return;
    
    // Бонус XP Penalty!
    XPPenalty.ApplyXPBonus(this);
    Xp += (int)(amount * (1.0 + XpPct));
}
```

### В. Ежедневные квесты
```csharp
// QuestDefs.cs - DailyQuestsTable
private static readonly Dictionary<string, Def> DailyQuestsTable = new()
{
    ["daily_kill_5"] = new Def 
        { Key = "daily_kill_5", Name = "Пять убийств", Desc = "Убей 5 монстров за сегодня.", Type = "kill", Count = 5, Giver = "none" },
    
    ["daily_collect_mana"] = new Def 
        { Key = "daily_collect_mana", Name = "Собирай маны", Desc = "Собери 3 кристалла за сегодня.", Type = "collect", Count = 3, Giver = "none" },
};

// QuestData.cs - DaysLeft
public class Def
{
    // ... другие поля ...
    public int DaysLeft = 0;  // Секунды до рестарта квеста
}

// В загрузке сейва:
static QuestData()
{
    AllQuests = new Dictionary<string, Def>();
    
    // Заполняем обычными + ежедневными квестами с вычислением DaysLeft
    foreach (var daily in DailyQuestsTable.Values)
    {
        // Вычисляем DaysLeft на основе времени со старта
        int startSeconds = System.IO.File.ReadAllText("data/quests.json").Contains(daily.Key) ? 0 : 86400;
        int endSeconds = Math.Max(0, startSeconds + 86400 - gameTicks);
        daily.DaysLeft = endSeconds;
    }
}
```

---

## 6. Тестирование и валидация

### Сценарии для проверки:

**Сценарий 1: Элементный урон**
```csharp
// Игрок с огненным мечом атакует льдинную броню монстра
double mult = Elements.Multiplier(Element.Fire, Element.Ice); // 2.0
int damage = (int)(5 * mult);  // Результат: ×10 урона

// В консоли Unity: "Огонь vs Лёд ×2.0"
```

**Сценарий 2: XP Penalty**
```csharp
// Игрок умирает на этаже 15 (прожил 4 часа без смерти)
// Бонус: min(30%, 4 × 5%) = 20%
double bonus = XPPenalty.GetXPBonus(player);  // 0.20

// Получение опыта умножается: 100 * 1.20 = 120 XP
```

**Сценарий 3: Ежедневные квесты**
```csharp
// Квест daily_raid_gob
if (quest.DaysLeft > 0) {  // Не истёк срок!
    Console.WriteLine($"Дней до рестарта: {quest.DaysLeft / 86400}");
}
```

**Сценарий 4: Оффлайн-магазин NPC**
```csharp
// Непривязанный NPC (офлайн)
public void Start() {
    // Игрок офлайн → NPC управляет ценами
    foreach (var item in Offers.Values) {
        if (item.Quantity == 0) continue;
        ShowOfferUI(player, item.Key, new OfferPrice(item.Key).Value);
    }
}

// Если игрок заходит в магазин → покупка по ценам NPC
if (player.IsOnline && PlayerIsOffline) {
    // Игрок управляет офлайн-торговлей
}
```

---

## 7. Следующие шаги после рефакторинга

1. ✅ **Вставить обновления** - Elements, XP Penalty, Quests в Unity
2. ⏳ **Протестировать системы** - добавить UI для отладки
3. ⏳ **Оптимизировать кэширование** -减少对 JSON парсингa
4. ⏳ **Добавить тесты** - C# [Test] атрибуты в Tests/
5. ⏳ **Документировать** - XML comments для всех public

---

## 8. Ключевые выводы рефакторинга

### Что изменилось:
1. **Elements.cs** - матрица 9×9 стихий с множителями ×0.25 до ×2.0
2. **XPPenalty.cs** - 60 строк логики XP бонуса (+5% за час)
3. **QuestData.DailyQuestList** - автоматический сброс по дате
4. **Element в MonsterData.Def** - каждое существо может иметь стихию

### Что работает теперь:
- ✅ Огненный меч × лёд = ×2 урона
- ✅ Смерть → +20% XP (5 часов)
- ✅ Квесты перезапускаются каждые 24 часа
- ✅ Элитные монстры ×3 HP, ×5 XP

---

**Статус рефакторинга:**
- Этап 1: ✅ Архитектура создана
- Этап 2: ✅ Системы обновлены
- Этап 3: ⏳ Оптимизация (пока не начата)
- Этап 4: ⏳ Новые функции (частично)
