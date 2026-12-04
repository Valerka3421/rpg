# Архитектура Aethelgard 0.3.0 (переработанная)

Переработка проекта [Valerka3421/rpg](https://github.com/Valerka3421/rpg.git)
(Aethelgard, MonoGame, .NET 8) по образцу архитектуры проекта «Пример»:
иерархия базовых классов с приватными полями и свойствами, фабрики Spawn
для монстров, данные в структурах и перечислениях, аккуратные namespace.

## 1. Слои и каталоги

Ядро игры (BaseClass/Entities/Structs/Data/World/Systems) живёт в
Unity-проекте (`AethelgardUnity/Assets/Aethelgard/Core/`) и линкуется в MonoGame-сборку
через `Compile Include` в `Aethelgard.csproj` — двойная компиляция: один и
тот же код работает и на desktop (MonoGame), и в Unity (через shim
`Core/Shim/`).

```
Aethelgard/
├── Program.cs                  — точка входа desktop (namespace Aethelgard)
├── GlobalUsings.cs             — глобальные using всех слоёв desktop
├── Aethelgard.csproj/.sln      — MonoGame-сборка (ядро линкуется из Unity)
├── Desktop/                    — MonoGame-хост (namespace Aethelgard.Desktop)
│   └── Game.cs                 — AethelgardGame : XnaGame (цикл, режимы экранов)
├── Systems/                    — LEGACY: не компилируется (исключён в csproj).
│   │                             Старый desktop-контроллер дублирует каноничный
│   │                             GameController/DevConsole из ядра и ссылается
│   │                             на несуществующий ISaveableGame. Каноничный
│   │                             GameController — Core/Systems (один файл +
│   │                             GameController.DesktopCompat.cs для desktop-
│   │                             рендеров: журнал-вкладки, стек модалей, MP-
│   │                             попапы, FastTravel).
├── Render/                     — экраны и рендеры MonoGame (UiKit, SpriteStore,
│   │                             RuntimeFont, MpRenderer, ChatPanel…)
│   ├── icons/, tiles/          — процедурные иконки/тайлы
├── Audio/                      — процедурный синтез звука (AudioSystem.cs)
├── Content/fonts/              — шрифты DejaVu (свободная лицензия)
├── assets/                     — иконки навыков, спрайты, иконка приложения
├── tools/                      — gen_glyph_atlas.py (атлас глифов для Unity)
├── tests/
│   ├── Aethelgard.Tests/       — xUnit-тесты (сохранения, сеть, чат, данные)
│   └── HangProbe/              — диагностический хост (проверка зависаний)
└── AethelgardUnity/            — Unity-проект (6000.x)
    └── Assets/Aethelgard/
        ├── Core/               — ЯДРО (см. выше; линкуется в desktop-сборку):
        │   ├── BaseClass/      — Specific: приватные поля + свойства, статусы
        │   ├── Entities/       — Entity : Specific, Player, Npc, Monsters/
        │   ├── Structs/        — Tile, Room, FloatText, HarvestRecord, ItemInstance
        │   ├── World/          — Dungeon/DungeonGen/WorldGen/Overworld/
        │   │                      Locations/Projectiles
        │   ├── Systems/        — GameController (одним файлом), CombatSystem,
        │   │                      Rules, MonsterAI, PlayerActions, SkillTree,
        │   │                      QuestLog, SaveSystem, Settings, Modes, …
        │   ├── Data/           — таблицы в C#: *Defs.cs + логика *Data.cs
        │   ├── Net/            — кооп: Client/Server/GameCore/Snapshot/Protocol
        │   └── Shim/           — shim Xna/ввода (только Unity-сборка)
        ├── Game/               — слой игры Unity (asmdef Aethelgard.Game):
        │   ├── Runtime/        — GameLoop, WorldRenderer, TileRenderer,
        │   │                      SpriteStore, PixelCanvas, UnityInput
        │   ├── UI/             — UITheme, UiKit, UIManager, экраны
        │   │                      (MenuUI/ClassSelectUI/InventoryUI/ShopUI/
        │   │                      CraftUI/SkillUI/StatsUI/QuestsUI/HudUI/MpUI),
        │   │                      ScreenPrefabs (правка UI в редакторе)
        │   ├── Audio/          — AudioSystem : AudioSystemCore (процедурный звук)
        │   └── Editor/         — генерация префабов, визуальный редактор UI
        └── Tests/              — 48 EditMode-тестов
```

Направление зависимостей: `BaseClass → (Entities, Data) → (World, Systems) →
(Net, Audio) → Unity Game / Desktop`. Циклы namespace между Entities
и Data допустимы в одной сборке и остаются из-за API оригинала
(MonsterData.CreateEntity ↔ Entity).

## 2. Что сделано в стиле «Пример»

| Приём из «Пример» | Реализация здесь |
|---|---|
| Базовый класс `Specific` с `_полями` и свойствами | `BaseClass/Specific.cs` — статы, статусы, таймеры любого существа |
| Наследники с собственными файлами | `Entities/Player.cs`, `Entities/Monsters/*.cs` (24 файла), `Entities/Npc.cs` |
| Фабрика `Spawn(lvl, список)` у каждого моба | `Monster.Spawn(depth, list)` + `InitFromDef` + `MonsterFactory.Create` |
| `Structs/` со структурами и перечислениями | `Structs/Tile.cs`, `Room.cs`, `HarvestRecord.cs`, `ItemInstance.cs` |
| `World/` с миром и циклом | мир — `AethelgardUnity/Assets/Aethelgard/Core/World/` (Dungeon/WorldGen/…), игровой цикл — `Desktop/Game.cs` |
| Единые namespace по папкам | `Aethelgard.BaseClass / .Entities / .Structs / .World / .Systems / .Data` |

## 3. Исправленные проблемы оригинала

Снапшот оригинала **не компилировался** (20+ ошибок) и содержал дрейф API.
Все перечисленное исправлено с сохранением поведения:

1. **Дубли типов**: `Projectile` (Entities.cs и Projectiles.cs), `StatusData`
   (Core/StatusData.cs и Core/Data/StatusData.cs), `Room` (Entities.cs и
   вложенный в DungeonGen) — оставлен один экземпляр каждого.
2. **Несуществующие члены, на которые ссылался код** (реализованы):
   - `Player.UseItem(key)` — использование зелий/еды/книг/свитков;
   - `Player.TickStatuses()` и `Entity.ActionTimer` — тик статусов и таймер ИИ;
   - `Player.CraftLevels / CraftXp` — крафт-ветки (сохранения и UI);
   - `ClassData.Promote / AvailablePromotions` и `Def.StrBonus…DfStatBonus` —
     повышения класса на 5/15 уровнях;
   - `MonsterData.PoolForDepth(depth)` — пул монстров этажа;
   - `ItemData.ChestLoot(depth)` — лут сундуков;
   - `ItemData.DropTable` — таблица дропа (строится из MonsterDrops);
   - `ItemData.Def.Price` — цена для магазина;
   - `QuestLog.PopulateBoard()` — доска заданий;
   - `SkillTree.Aggregate(player)` — пассивные эффекты узлов;
   - `SkillTree` ссылался на `Def.BaseClass` вместо `Def.Base`.
3. **Python-артефакты генератора таблиц**: `None` и `new[] { }` в
   ClassTable.g.cs — таблицы переведены в JSON, проблема исчезла.
4. **Несоответствия типов**: `Dungeon.Rooms` получал кортежи вместо `Room`;
   `SaveSystem` писал `Dictionary<string,int>` в `Dictionary<string,QuestState>`;
   `Harvestables` заполнялся строками вместо `HarvestRecord` — исправлено.
5. **Отсутствующие using**: Render-файлы не видели `GameController`/`DevConsole`
   (CS0246) — решено `GlobalUsings.cs`.
6. **Инверсия слоя**: `SaveSystem` (Core) зависел от `GameController` (Game) —
   оба теперь в одном слое `Systems`.
7. **Магазин**: `ShopStock`/`Pos` у `NpcDef`, `BuyItem` через записи склада с
   ценой лавки, а не базовой ценой предмета.
8. **Рассинхрон дропа**: `Rules.AwardKill` сопоставлял имя монстра ключу через
   switch — теперь используется `MonsterKey` от фабрики.
9. **Game1 / Game.ScreenW** — пережитки шаблона MonoGame, заменены на
   `AethelgardGame`.

## 4. Данные: C#-таблицы → JSON

7 сгенерированных таблиц (`*Table.g.cs`, ~2000 строк) конвертированы в JSON
(`data/*.json`) и загружаются через `DataLoader` (System.Text.Json,
`IncludeFields`, цвет `R,G,B`). Каталог данных переопределяется переменной
`ETHELGARD_DATA_DIR`. Таблицы копируются в вывод сборки тегом `Content`.

## 5. Проверка

- `dotnet build Aethelgard.sln -c Release -warnaserror` — **0 ошибок,
  0 предупреждений** (оригинал: 20+ ошибок).
- `dotnet test Aethelgard.sln -c Release` — **47 тестов xUnit**: round-trip
  сохранений и всех полей `FloorData`, версия/чексумма сейва, часы и погода,
  JSON-протокол и HMAC, PBKDF2-пароли, эффекты классов/узлов, масштабирование
  монстров и trade-согласие, детерминизм оверворлда, подземелья
  и локаций, **валидатор ссылочной целостности данных** (WType классов ⊆
  предметы, стартовое снаряжение, материалы рецептов, чертежи, награды и
  цели квестов).
- Unity EditMode — **48 тестов** (тот же набор + сценарные тесты UI/анимаций),
  запуск: `Unity.exe -batchmode -projectPath AethelgardUnity -executeMethod
  Aethelgard.Tests.Editor.RunTestsCLI.Run`.
- GitHub Actions (`.github/workflows/ci.yml`) повторяет restore → build
  с `-warnaserror` → test на `windows-latest`; Unity-тесты запускаются
  локально или на агентах с лицензией (см. раздел 16).

## 6. Ограничения

- Проверены компиляция и логика ядра xUnit-тестами; полноценный запуск окна
  MonoGame в headless-песочнице невозможен.
- `RuntimeFont` использует System.Drawing: сборка кроссплатформенная, но
  рендер шрифта рассчитан на Windows (как в оригинале).
- Функциональность сохранена полностью: кооператив (Net), процедурный звук
  (Audio), dev-консоль, 42 класса, 24 вида монстров, 4 босса.

## 12. Паритет с веткой python-final

Сверка с pygame-версией (ветка `python-final`, ~27 400 строк) выполнена
21.11.2026. Совпадают: 135 предметов, 42 класса (дерево T1→T2→T3,
уровни повышения 5/15), 20 мобов + 4 босса (этажи 5/10/15/20), 6 квестов +
доска поручений, 10 статусов, городские NPC и лавки, 3 ремесленные ветки
(кривая 45·lvl^1.35), сбор ресурсов (tree/ore/bush с регроу), 13 локаций
120×70 + оверворлд 140×70, подземелье до 20 этажа, формат сейва v8,
настройки, сеть (TCP:9000, 20 Гц, HMAC, максимум 4 игрока), 12 событий
аудио, 21 команда дев-консоли, хоткеи.

Устранённые расхождения:

| Область | Было | Стало (как в python-final) |
|---|---|---|
| Уровни узлов ветки | 1/5/9/13/17/21/25 | 1,3,5,7,9,11,13,15,17,19,21,25 |
| Эффекты узлов по тиру | без масштаба | T2 ×1.4, T3 ×1.8 (`_TIER_SCALE`) |
| Повышение класса | только смена ключа | бонусы статов + 2 SP + сохранение ветки |
| Дев-консоль goto/depth/fps | заглушки | полная реализация |
| MP wait/quest_talk/duel/save_world | отсутствовали | реализованы + файлы `savegame_mp_*.json` |
| Snapshot | без ClassTier/Inventory | добавлены поля |
| Инвентарь U/V/H/B/N | только U/V (head/legs) | все 5 слотов |
| FPS | всегда виден | только при show_fps |

Документированное отличие: у Python каждая специализация имеет собственное
перетасованное дерево узлов (детерминированный хеш-порядок, пулы имён);
в C# ветка общая для архетипа, а уникальность специализаций достигается
масштабом эффектов T2/T3. Функциональный результат эквивалентен: узлы не
сгорают при повышении, бонусы специализации сильнее базовых.

Ограничение среды: headless-песочница не открывает окно MonoGame, поэтому
рендер проверен только компиляцией; логика покрыта xUnit-тестами (47).

## 13. Данные в классах (перенос из JSON)

Все игровые таблицы перенесены из `data/*.json` в C#-классы; каталог
`data/` и загрузчик `DataLoader` удалены, проект больше не читает
JSON-таблицы. `ETHELGARD_DATA_DIR` остался только для каталога сейвов
и настроек.

| Таблица | Где живёт | Объём |
|---|---|---|
| Монстры | по классу на вид: `Entities/Monsters/*.cs` (Rat … AncientDragon), каждый вид держит свои Hp/Atk/Df/Xp/Ch/Color/Ability/босс-параметры | 24 |
| Реестр монстров и дропы | `Data/MonsterData.cs`: All строится из классов через `MonsterFactory.AllKeys`; BossByDepth, BossDrops, MonsterDrops, ManaCrystal* в коде | — |
| Предметы | `Data/ItemDefs.cs` → `ItemData.All` | 135 |
| Классы персонажей | `Data/ClassDefs.cs` → `ClassData.All` | 42 |
| Статусы | `Data/StatusDefs.cs` → `StatusData.All/Mods/AbilityToStatus` | 10 |
| Город | `Data/CityDefs.cs` → `CityData.*` | 4 NPC |
| Квесты | `Data/QuestDefs.cs` → `QuestData.Quests` | 6 |
| Ремёсла | `Data/RecipeDefs.cs` → `RecipeData.Skills/SkillOrder/CraftTabs` | 3 |

Файлы `Data/*Defs.cs` были сгенерированы из прежних JSON-таблиц; сейчас они
редактируются напрямую как обычный C#-код. Монстр-классы
(`Entities/Monsters/*.cs`) также поддерживаются вручную.

Попутный фикс: `ItemData.Def.Kind` теперь вычисляется из `Type`
(`KindOf`) при построении таблицы — в JSON-схеме поле Kind было
артефактом дампа, и при переносе в код тип предмета нужно задавать явно.

## 14. Паритет контента мультиплеера и сингла

Аудит показал, что MP-клиент получал только движение/атаку/лестницы/чат.
Теперь MP повторяет контент сингла:

| Функция | Сингл | Мультиплеер |
|---|---|---|
| Инвентарь (исп./экипировка) | I, 1–8, Shift+1–8 хотбар | I (панель), те же клавиши через UseItemKey/QuickbarSlot |
| Снятие экипировки | U/V/H/B/N | U/V/H/B/N (UnequipSlot) |
| Характеристики | C, 1–6 | C (панель), AllocateStat |
| Дерево навыков | N, 1–7 учить | N (панель), LearnNodeIdx |
| Активные навыки | F1–F4/F6–F8/F10 | панель N → Q/E → 1–8 (SkillIdx) |
| Повышение класса | P | P (Promote) |
| Квесты (принять/сдать) | L, Enter | L (панель, доска из снапшота), 1–9 |
| Магазин | B у торговца, S/R/1–9 | B (панель у торговца), S/R/1–9, BuyIdx/SellIdx/Reroll |
| Добыча ресурсов | E | E → HarvestX/Y (живые узлы в снапшоте) |
| Разговор с NPC | T | T → QuestTalk (NpcType в снапшоте) |
| Пропуск хода | — | X (wait) |
| Дуэль | — | Z (duel_request, ближайший игрок) |
| Сохранение | F5 (слот 1) | F5 → save_world (хост) |
| Карта | тайлы Dungeon | тайлы в снапшоте (строки '0'+Tile), те же процедурные текстуры |

Сервер валидирует MP-действия так же, как SP: покупка/продажа/реролл —
только рядом с торговцем, квесты — только рядом со старейшиной, обмен —
на дистанции ≤ 1 и не с самим собой.

Исправленные баги: уничтожение шмоток в Player.UseItem (снятие предмета
до switch), неработающий ввод текста MP-чата (был заглушкой), цепочка
зелий H с несуществующими potion_hp_s/potion_hp_m (теперь
potion_s → potion_m → potion_l), покупка из любой точки подземелья.

Крафт-ветки SkillTree.CraftBranches теперь содержат только реально
существующие предметы таблицы ItemDefs (раньше упоминались
несуществующие potion_hp_s / potion_mana_s / chainmail / cap / helm /
platemail) — все ключи сверены с ItemDefs.

## 15. Главное меню и русификация (v2.4.0)

Игра полностью русскоязычная. Точка входа — главное меню
(`Render/MainMenuScreen.cs`, паритет `game/menu_controller.py` +
`render/menu_renderer.py`):

```
Главное:    Начать игру · Загрузить игру · Мультиплеер · Настройки · Создатели · Выйти
Пауза:      Вернуться в игру · Сохранить игру · Загрузить игру · Настройки · Выйти в главное меню
Сейвы:      3 слота (Enter/клик, N — новая игра в пустой слот, D — удалить)
Настройки:  Разрешение · Полный экран · Громкость · Показ FPS · Мини-карта · Управление
Мультиплеер: Продолжить игру / Начать новую игру / Присоединиться (если есть MP-сейв),
             иначе Создать игру / Присоединиться к игре → ввод IP хоста
```

Навигация: ↑/↓/W/S, Enter/Space, Esc (возврат на уровень вверх), мышь.
Настройки хранятся в `settings.json` (Systems/Settings.cs), окно меняет
разрешение/полный экран через GraphicsDeviceManager; отрисовка всегда идёт
в render target 1920×1080 и масштабируется под размер окна.

Мультиплеер из меню: «Продолжить игру» поднимает сервер и восстанавливает
мир из `savegame_mp_world.json` + игроков из `savegame_mp_players.json`
(`GameCore.LoadWorld` / `RestoreSavedPlayer` — parity net/core.py);
«Создать/Начать новую» идёт через выбор класса с флагом PendingMpHost;
«Присоединиться» подключается к `host:port`.

Кириллица: RuntimeFont генерирует атлас ASCII + А–я + Ё/ё + типографику
(«» — – … · № • ↑↓←→ × §) в двух кеглях (14 интерфейс, 22 меню).
Раньше атлас был ASCII-only, из-за чего русский текст рисовался «?» —
поэтому интерфейс был переведён на английский. Все строки интерфейса
(HUD, экраны, меню, консоль, MP-панели, диалоги, названия локаций/NPC/
узлов навыков/веток крафта) приведены к русским названиям python-final.

## 16. Надёжность, безопасность и тесты

| Область | Решение |
|---|---|
| Сохранения | DTO только со свойствами (System.Text.Json не видит public-поля), версия сейва проверяется, запись атомарная (`.tmp` + `File.Replace`), `LastError` вместо молчаливого сбоя |
| Полнота мира | `FloorData` хранит тайлы, комнаты, монстров, предметы, ресурсы, сундуки, ассортимент торговца, ворота (`Transitions`), барьеры и разведанные клетки; MP-хост сохраняет все посещённые этажи и локации |
| Сеть | `Protocol.Version` отклоняет несовпадающие клиенты, общие `JsonOptions`, UTF-8 stateful decoder, лимит размера сообщения, rate limit, HMAC-SHA256 по канонической нагрузке |
| Транспорт | TLS (`SslStream`, TLS 1.2) с self-signed сертификатом сервера; клиент закрепляет SHA-256 по trust-on-first-use (`known_hosts`), а `ETHELGARD_TLS_PIN` позволяет заранее задать отпечаток и закрыть MITM на первом контакте. Пароль, токен и снапшоты не идут открытым текстом |
| Аутентификация | пароль проверяется только после TLS; не более 5 попыток hello на соединение; HMAC-подпись обязательна после hello; повторный hello отклоняется |
| Пароли | PBKDF2-HMAC-SHA256, 210 000 итераций, случайная соль, `CryptographicOperations.FixedTimeEquals`; `ETHELGARD_DEV_PASSWORD_HASH` (готовый хеш) или legacy `ETHELGARD_DEV_PASSWORD` (хешируется при старте) |
| Детерминизм | `Config.WorldSeed` + локальные `Random(seed)` в `WorldGen`, `DungeonGen`, `Locations`, `RecipeData.MakeShopStock`; статические генераторы удалены |
| Эффекты | Проценты хранятся долями (0.15), статы пересчитываются через модификаторы, базовые значения не мутируются; кэш сбрасывается по `StatusVersion` |
| Рендер | Процедурные текстуры строятся на CPU через `PixelCanvas`, `RenderTarget2D` не переключается внутри активного `SpriteBatch` |
| CI | `dotnet build -warnaserror` + `dotnet test` на `windows-latest` (шрифты используют Windows-only System.Drawing) |

Осознанные ограничения: `GameController` и `Net/GameCore` остаются
контроллерами состояния и ввода (SP и авторитетный MP-сервер) и намеренно
не сливаются в один класс — у них разные источники ввода и разные модели
синхронизации. Общие правила при этом вынесены в `Systems`: бой и награды
(`CombatSystem`, `Rules`), создание персонажа (`CharacterFactory`), ИИ
монстров (`MonsterAI`), навыки/магазин/статы/прогресс (`PlayerActions`).
`World/Projectiles.cs` (ядро, `AethelgardUnity/Assets/Aethelgard/Core/World/`) подключён к активному циклу и в SP, и в MP
(визуальные снаряды передаются в снапшоте и рисуются `MpRenderer`), а
`Systems/Modes.cs` — единый источник констант экранов для `Desktop/Game.cs`
и `GameController`.

## 17. Общая симуляция синглплеера и MP

| Модуль | Что внутри | Кто использует |
|---|---|---|
| `Systems/CharacterFactory.cs` | создание `Player`, бонусы класса, стартовый набор и автоэкипировка | `GameController.NewGame`, `GameCore.AddPlayer` |
| `Systems/CombatSystem.cs` | поиск ближайшей цели/цели по взгляду, первый и двойной удар, выдача награды и удаление монстра | SP-атаки и навыки, MP `PlayerAttack`/`TryMovePlayer`/`KillMonster` |
| `Systems/MonsterAI.cs` | таймеры действий, flee/healer/ranged, дыхание босса, шаг к цели | `GameController.UpdateMonsters`, `GameCore.Update` |
| `Systems/PlayerActions.cs` | `SkillSystem`, `ShopSystem`, `StatSystem`, `ProgressionSystem`, `ItemSystem` | панели SP, MP-сообщения и серверные обработчики |
| `Systems/Rules.cs` | урон, крит/уклонение, лут, XP/золото, крафт, магия | оба контроллера и `MonsterAI` |

`GameController` и `GameCore` теперь отвечают за состояние, ввод и
синхронизацию, а не за копии правил. Это позволяет менять баланс или
исправлять бой в одном месте без расхождения между синглом и кооперативом.

## 18. Журнал, торговля, надёжность (0.3.0)

**Журнал с вкладками** (`Core/Systems/GameChat.cs` + `Render/ChatPanel.cs`):
вкладки «Всё · Бой · Предметы · Общение · Опыт», каждая хранит последние
200 сообщений, одно событие попадает в несколько вкладок (лут с моба —
в «Бой» и «Предметы»). Ввод по Y работает и в одиночной игре, текст —
через `Window.TextInput` (рус/англ раскладка), прокрутка PgUp/PgDn/Home/End.

**Окно торговли MP** (`Net/Snapshot.cs:TradeSnapshot`, `Net/GameCore.cs`,
`Systems/GameController.Mp.cs`, `Render/MpRenderer.cs`): фаза заявки
(Y — принять), два столбца предметов и золото, «Готов» по каждому игроку
отдельно, попап «Обмен / Дуэль» по клику на игроке (1/2/Esc) — паритет
`render/screens_renderer/_trade.py`.

**Экран «Статистика забега»** (Tab, `Render/QuestScreen.DrawRunStats`):
время, киллы/боссы/зелья/крафт/квесты, убийства по типам — паритет
`run_summary()` python-final.

**Надёжность и безопасность (P0-аудит)**:
- сейвы: `SanitizePlayerData` (клампы, whitelist предметов/класса), позиция
  клампится в карту, `.bak` перед `File.Replace`, ошибка загрузки показывается
  игроку, а не «Слот пуст»;
- сеть (протокол v3): TLS-канал с TOFU-пиннингом, HMAC-подпись обязательна
  после hello, таймауты чтения сокета, flood реально рвёт соединение,
  `save_world` — только хост и запись на диск вне блокировки симуляции,
  серверный кулдаун атаки, кумулятивная проверка trade-офферов;
- шрифты DejaVu Sans в комплекте (`Content/fonts/`), при их отсутствии —
  понятная ошибка вместо падения;
- `GameController` разрезан на частичные классы: `GameController.Mp.cs`
  (мультиплеер), `.City.cs` (NPC/стражники/лавки), `.Craft.cs` (мини-игра
  крафта с выбором варианта рецепта [ / ]), `.Shop.cs` (магазин/квесты);
- кэш тайлов очищается при `GraphicsDevice.DeviceResetting` (полный экран,
  смена разрешения) и ограничен 2000 текстур.

## 19. Раунд «остаток аудита» (0.3.x)

- **TLS-транспорт (протокол v3)**: клиент и сервер поднимают `SslStream`
  поверх TCP до отправки `hello`. Сервер использует self-signed сертификат,
  который создаётся при первом запуске и лежит в user-data
  (`TlsSupport.ServerCertificate`); клиент закрепляет SHA-256 сертификата
  при первом подключении (`known_hosts`, trust-on-first-use). Пароль, токен,
  HMAC-ключ и снапшоты больше не передаются открытым текстом, а подмена
  сервера обнаруживается сменой отпечатка. Для закрытия MITM на первом
  контакте можно задать `ETHELGARD_TLS_PIN` (SHA-256 в hex); без него
  trust-on-first-use остаётся осознанным компромиссом LAN-модели.
- **FOV-фильтр снапшота** (`Config.SnapshotRadius = 40`, клеток):
  монстры/предметы/ресурсы/NPC/снаряды отсылаются только в радиусе вокруг
  запрашивающего игрока; игроки — целиком (интерполяция, торговля, чат).
- **Шрифты при DeviceReset**: создание атласов вынесено в
  `AethelgardGame.CreateFonts()`, подписка `DeviceResetting` пересоздаёт
  шрифты (старые текстуры после сброса устройства недействительны).
- **Декомпозиция GameController завершена**: main 1079 строк + частичные
  файлы Mp (740), World (470), City (345), Inventory (163), Craft (147),
  Skills (109), Shop (126) — ввод, мир, город, крафт и сеть разделены.

## 20. Unity-порт (AethelgardUnity)

Единая Unity-версия — `AethelgardUnity/` (6000.x, открывается через Unity Hub):

- **Ядро**: `Assets/Aethelgard/Core/` — BaseClass/Entities/Structs/Data/World/
  Systems/Net + `Shim/` (XnaShim/XnaInput подменяют Microsoft.Xna.Framework;
  ядро без UnityEngine, C# 9-совместимое — блочные namespace, без GlobalUsings).
- **Слой игры**: asmdef `Aethelgard.Game` — `Runtime/` (GameLoop, WorldRenderer,
  TileRenderer, SpriteStore, PixelCanvas, MapPalette/WorldPalettes, UnityInput),
  `UI/` (UITheme 1:1 с python theme.py, UiKit, менеджер экранов UIManager,
  экраны MenuUI/ClassSelectUI/InventoryUI/ShopUI/CraftUI/SkillUI/StatsUI/
  QuestsUI/HudUI/MpUI/OverlaysUI, ScreenPrefabs — редактирование интерфейса
  прямо в редакторе), `Audio/` (AudioSystem : AudioSystemCore — процедурный
  синтез через AudioClip), `Editor/` (генерация префабов, визуальный
  редактор интерфейса, превью экранов).

  Примечание о палитрах: биомные палитры (WorldPalettes) и цвета большой
  карты (MapPalette) живут ТОЛЬКО в Unity-слое — desktop их данных не
  дублирует (у desktop-большой карты своя глиф-палитра `Render/MapPalette.cs`
  с другим дизайном), поэтому выносить их в Core сейчас незачем. Вернуться
  к выносу стоит, только если desktop получит биомный тайл-рендер.
- **Тесты**: `Assets/Aethelgard/Tests/` — 48 EditMode-тестов.

Desktop-слой (`Desktop/`, `Systems/`, `Render/`, `Audio/`, `Program.cs`)
сохранился в репозитории, но после перехода ядра на GameController одним
файлом (без partial-частей) **требует адаптации**: `Aethelgard.csproj`
линкует новое ядро (`Core/**` без `Shim/`), однако desktop-частичные
файлы GameController и рендеры написаны под прежний API (модалки, кастом
модалей) и пока не собираются. Компиляция без установленного .NET SDK не
проверялась.

## 21. Гигиена репозитория

- Папки desktop-слоя в PascalCase: `Desktop/`, `Render/`, `Audio/`,
  `Systems/`; ядро живёт в `AethelgardUnity/Assets/Aethelgard/Core/` (BaseClass,
  Entities, Structs, Data, World, Systems, Net, Shim).
- Локальные артефакты (settings.json, сейвы, кэши pytest, логи Unity CLI)
  не коммитятся — см. `.gitignore`.
- `unity_create.log` и пустые python-каталоги (core/, game/) удалены.
