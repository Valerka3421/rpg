# Реестр текстур/спрайтов Aethelgard (для художника)

Движок рисует всё процедурно (MonoGame desktop + Unity uGUI); статические PNG — только иконки навыков и шрифты.
Дизайн-разрешение: **1920×1080**, тайл **64×64** (`Config.TileSize`).
Все размеры PNG в репо проверены фактически: ровно два стандарта — **48×48** и **256×256**.

---

## 1. Статические PNG (все файлы изображений в репозитории)

| Название/ключ | Размер (px) | Тип | Где используется | Назначение |
|---|---|---|---|---|
| `assets/skills/class/<архетип>_<0..11>.png` — 42 архетипа × 12 = **504 файла** (warrior, knight, paladin, mage, fire_mage, water_mage, air_mage, earth_mage, lightning_mage, dark, light, elements, nature, necromancer, rogue, assassin, thief, ninja, archer, hunter, ranger, tracker, bounty_hunter, mercenary, merc_captain, artisan, blacksmith, alchemist, herbalist, potionmaker, magic_engineer, druid, cleric, barbarian, berserker, fighter, squire, swordmaster, killer, pickpocket, apprentice, default) | **48×48** RGBA | статик PNG | десктоп `Render/Ui.cs:66-84`; Unity `Resources.Load("SkillIcons/Class/{name}")` (`Game/UI/SkillUI.cs:329`) | иконки узлов древа навыков (десктоп 90×90, Unity 60×60) и иконки классов в эволюции (36×36) |
| `assets/skills/craft/{alchemy,blacksmith,magic_engineering}_<0..7>.png` — **24 файла** | **48×48** RGBA | статик PNG | десктоп `Render/SkillScreen.cs:290-294` (рисуется 52×52) | иконки веток ремёсел; уровень ветки → индекс 0–7 |
| `assets/icon.png` | **256×256** RGBA | статик PNG | в коде не подключён | иконка приложения (заготовка) |
| `assets/icon.ico` | ICO, 7 кадров 16→256 | статик ICO | не подключён | иконка .exe (заготовка) |
| Unity-копии: `AethelgardUnity/Assets/Aethelgard/Icons/Class/*.png` (504), `Icons/Craft/*.png` (24), `Resources/SkillIcons/Class/*.png` (504), `Resources/SkillIcons/Craft/*.png` (24) | **48×48** | статик PNG | читается только `Resources/SkillIcons/Class` | дубликаты `assets/` для Unity |
| `assets/sprites/structure.txt` | — | спека PNG-спрайтов | `Render/SpriteStore.cs:10`, `Game/Runtime/SpriteStore.cs:68-84` | план набора: player 64×64 по классам, 12 монстров 64×64, 4 босса 64×64, NPC, предметы, tiles. **Ни одного PNG из плана пока нет** |

Шрифты-источники: `Content/fonts/DejaVuSans.ttf`, `DejaVuSans-Bold.ttf`.

## 2. Тайлы (процедурные, 64×64)

Кэш: ключ `kind_variant_band` (band = 20 уровней света 0.3–1.0). Варианты: Unity `(x*7+y*13)%4` → 4 на тайл (`Game/Runtime/WorldRenderer.cs:95`); десктоп: wall 3, floor 12, grass 8, road 4, village_floor 4 (`Render/GameRenderer.cs:648-660`).

| Kind | Размер | Назначение |
|---|---|---|
| `wall`, `wall_moss`, `wall_torch` | 64×64 | кирпичная кладка (4 ряда по 16px), пятно факела 16×16/8×8 |
| `floor` | 64×64 | плитка 16×16 с затиркой, 12 вариантов |
| `grass_pine/birch/rock/autumn/swamp/dark/meadow/dead/goblin/beach` | 64×64 | трава биомов (48 штрихов 1×2px); палитры `Game/Runtime/WorldPalettes.cs:61-84` |
| `road` | 64×64 | грунтовка (крап 2×2 + 4 камушка 3×2) |
| `village_floor` | 64×64 | мощёная площадь (плиты 19×19) |
| `stairs`, `exit`, `gate` | 64×64 | лестница (5 ступеней 40→20px), полосы света, врата |

**Kinds, которые выдаёт мир (`Core/World/Overworld.cs:351-398`), но арта НЕТ** — в `Game/Runtime/TileRenderer.cs:45-59` рисуются полом:

| Kind | Откуда | Размер по плану |
|---|---|---|
| `tree_pine/birch/autumn/swamp/meadow/dead/dark` | леса | 64×64 |
| `rock` | шахта/руины | 64×64 |
| `water`, `beach_tree`, `beach_sand` | пляж | 64×64 (палитры Water/Sand готовы) |
| `goblin_hut`, `goblin_totem`, `goblin_campfire` | деревня гоблинов | 64×64 (палитры огня готовы) |
| `city_ruins_wall`, `city_ruins_statue`, `city_ruins_floor`, `ruins_pillar`, `dungeon_ruins` | руины города | 64×64 |
| `goblin_plaza`, `goblin_path`, `goblin_grass` | деревня гоблинов | 64×64 |

## 3. Спрайты сущностей (64×64)

Генерация по формам (`Render/SpriteStore.cs:100-246`; Unity `Game/Runtime/SpriteStore.cs:86-143` + пост-обработка «Stoneshard»: десатурация 0.35, множитель 244,232,210, контур INK 11,8,6):

| Форма | Ключи | Размер |
|---|---|---|
| Humanoid | player (42 архетипа), npc | 64×64 |
| Beast | rat (+wolf, boar, murloc) | 64×64 |
| Brute | goblin, archer, orc, shaman, goblin_king | 64×64 |
| Undead | skeleton, wraith, vampire, lich, vampire_lord | 64×64 |
| Floater | dragonling, demon | 64×64 |
| Colossus | troll, golem, dragon | 64×64 |
| NPC-ключи | merchant, elder, guard, blacksmith, alchemist, innkeeper, quest_board, default | 64×64 |

Вывод на карте: монстр 46×46 (босс 58×58 + красная обводка r=30, HP-бар 24×3/40×3), игрок 50×52, NPC 52×54 (`Render/GameRenderer.cs:156-228`).
PNG-фолбэк: десктоп `assets/sprites/{category}/{key}.png`, Unity `StreamingAssets/Sprites/{key}.png` — художнику достаточно положить PNG по этим путям.

| Мелкие сущности | Размер | Где |
|---|---|---|
| Предметы на земле | круг r=8 | `GameRenderer.cs:199-211` |
| Снаряды arrow/frost/heal | 6×6 | `GameRenderer.cs:119-129` |
| Снаряды fireball/lightning | 10×10 | там же |
| Иконки предметов (десктоп) | **32×32** (в слоте 56 → иконка 40) | `Render/ItemRenderer.cs:22,80-203`: 9 категорий (weapon/armor/helmet/potion/food/resource/book/key/unknown) |
| Иконки предметов (Unity) | процедурно 32×32 → масштаб под слот (хотбар 32, инвентарь 56, магазин 32); PNG-арт — **64×64** | `Game/UI/ItemIcons.cs`: фолбэк-порт ItemRenderer + PNG `Resources/ItemIcons/{itemKey}.png` (см. «3.1») |
| Маркер предмета на тайле (Unity) | **14×14** | `Game/Runtime/WorldRenderer.cs:118,211-221` |
| Тьма вокруг игрока (Unity) | 256×256 радиальный градиент, растягивается до 640 | `WorldRenderer.cs:154-166` |
| Портрет класса (десктоп) | 140–180 px фигурка | `Render/ClassSelectScreen.cs:204-233,424-447` |
| Портрет класса (Unity) | спрайт 160×160 в рамке 180×180 | `Game/UI/ClassSelectUI.cs:149-158` |
| MP-токены | круги r=5–10 | `Render/MpRenderer.cs:236-313` |

### 3.1. Иконки предметов (Unity) — путь и правило именования

| Параметр | Значение |
|---|---|
| Путь PNG | `AethelgardUnity/Assets/Aethelgard/Resources/ItemIcons/{itemKey}.png` |
| Рекомендуемый размер | **64×64** RGBA, прозрачный фон (в UI рисуется с даунскейлом: хотбар 32, слот инвентаря 56, магазин 32) |
| Именование | `{itemKey}` — базовый ключ предмета из `ItemData.All` (`Core/Data/ItemDefs.cs`, **128 предметов** — полный список брать там, здесь не перечисляется). **Без суффиксов**: редкость `+N` и стек `#N` отсекаются — одна иконка на все редкости предмета |
| Категории в имени файла | **Не участвуют**: PNG перекрывает процедурный фолбэк просто по имени файла; категория формы выбирается кодом по `Def.Kind` |

Процедурный фолбэк (если PNG нет) — 9 форм, 1:1 с десктопным `Render/ItemRenderer.cs`, привязка к `Def.Type`:

| Форма | Type предмета |
|---|---|
| weapon | `weapon` |
| armor | `armor` |
| helmet | `head` |
| potion | `heal` |
| food | `food` (особые формы: mushroom, berry) |
| resource | `resource` (особые: wood, ore, gold_ore) |
| book | `book` |
| key | `key` |
| unknown (круг с «?») | остальные Kind: legs, boots, mana, buff, poison, scroll, rune, material, blueprint, gold |

Цвет фигур — `Def.Color` из `ItemDefs.cs`.

## 4. UI-спрайты

### Unity (uGUI)

| Спрайт | Размер | Назначение |
|---|---|---|
| `BtnGradient` | **4×64** (верх ×1.0 → низ ×0.545) | градиент кнопок; кнопки меню 400×56, HUD 164×48 |
| `RadialGradient(size, pow)` | 256×256 (pow 1.6/1.7) | виньетка меню, тьма мира |
| `Hex(r=46, border=3)` | 104×104 (holder 128×128) | узлы дерева навыков (learned/avail/locked) |
| Панель/рамка/слот/бар | rect-производные | HP 180×18, MP 180×12, XP 180×10; хотбар-слот 44; слоты инвентаря |
| Крестик модалки | 34×34 (текст «✕») | `Config.ModalCloseSize` |
| Ландшафт фона меню | **320×180** → растягивается на 1920×1080 | вода/песок/трава/леса/дорога/руины, сид 20241114 |
| Вертикальное затухание меню | 4×64 (α 35→120) | поверх ландшафта |
| Угольки меню | 3×3 × 44 шт. | анимированные искры |
| Миникарта HUD | текстура 44×32 в поле 88×64 (2px/тайл), рамка 96×72 | `Game/UI/HudUI.cs:148-157,273-296` |
| Большая карта (Unity) | текстура = размер карты (210×105 / 150×105 / 180×105 / 140×70), вывод 1200×800 | 1px = 1 тайл, Point |
| Скрим | 1920×1080 (ModalDim α165) | фон модалок |

### Десктоп (MonoGame)

Весь UI рисуется растяжкой белого пикселя **1×1** (`_blank`) — спрайтов UI на десктопе нет. Слоты 56×56 (иконка 40), вкладки 106×34, гекс навыка r=56 (полигональный, иконка внутри 90×90), хотбар 8×48, миникарта 3px/тайл (окно до 390×260), фон меню: terrain 2440×1480 + vignette 1920×1080 + 44 уголька (клетка 48px).

## 5. Шрифты / атласы глифов

| Название | Размер | Примечание |
|---|---|---|
| Десктоп RuntimeFont (5 атласов) | 16×11 клеток, клетка (fontSize+6)×(fontSize+12); H1=40bold **736×572**, H2=22bold **448×374**, Body=18 **384×330**, Small=14 **320×286**, Tiny=12 **288×264**; 176 глифов (ASCII + Ё/ё + А-Я/а-я + « » — – … · № • ↑ ↓ ← → × § ’) | `Render/RuntimeFont.cs:88-217` |
| Unity-шрифт | OS **Consolas** 40/22/18/14/12 | TTF в проект не упакован — стоит добавить свой TTF |
| Атлас глифов сущностей (`tools/gen_glyph_atlas.py`) | клетка 64, кегль 44, 111 глифов → **1024×448** | устарел: выход указывает на несуществующий `Unity/`, кодом не подгружается |

## 6. Служебные размеры

| Параметр | Значение |
|---|---|
| `Config.TileSize` | 64 |
| `Config.ScreenW/H` | 1920×1080 |
| `Config.ViewW/ViewH` | 20×8 тайлов (1280×512 окно мира) |
| `Config.HudHeight` | 170 |
| `Config.MinimapScale` | 3 (десктоп) / 2px (Unity) |
| `Config.FovRadius` | 9 (дыра света 640px) |
| Карты | оверворлд 210×105, город 150×105, биомные локации 180×105, подземелья 140×70 |
| Слоты | инвентарь 10×10, хотбар 10×48px (десктоп 8×48) |

---

## Приоритеты для художника

1. **Спрайты сущностей 64×64** — сейчас это 10–15 прямоугольников на фигурку. Нужны: 42 класса игрока, 12 монстров, 4 босса, NPC (спека `assets/sprites/structure.txt`; PNG кладётся в `assets/sprites/{category}/{key}.png` и подхватывается автоматически).
2. **Тайлы оверворлда 64×64** — дерева/воды/гоблинских построек/руин сейчас вообще нет (рисуются полом): `tree_*` ×7, `rock`, `water`, `beach_tree`, `beach_sand`, `goblin_hut/totem/campfire`, `city_ruins_*`, `ruins_pillar`, `dungeon_ruins`, `goblin_plaza/path`.
3. **Доработка тайлов-примитивов 64×64** (есть кейс, рисуются 4–6 прямоугольниками): `wall/wall_torch`, `floor`, `grass_*`, `road`, `village_floor`, `stairs`, `exit`, `gate`.
4. **Иконки предметов 64×64** — процедурные иконки подключены в Unity (инвентарь/магазин/хотбар, фолбэк из `Game/UI/ItemIcons.cs`); для нормального арта класть PNG в `AethelgardUnity/Assets/Aethelgard/Resources/ItemIcons/{itemKey}.png` (правила — раздел 3.1). Нужны: зелья ×3, оружие ×9, броня ×9, шлемы, ресурсы, материалы ×10, свитки ×3, книги ×11, gold, ключи.
5. **Портреты классов** (десктоп — фигурка из прямоугольников).
6. **UI-фактура**: нормальный фон меню ≥1920×1080 (сейчас 320×180 растянут), атлас рамок/углов панелей в «Stoneshard»-стиль, заливка слотов/кнопок.
7. Иконки классов/ремёсел уже есть (48×48), но при желании — перерисовка в том же формате (пути/имена сохранять).

## Каверзы для программиста (не для художника)

- `Render/TileRenderer.cs` ссылается на несуществующий `TileArt` — desktop-ветка тайлов не соберётся без порта из Unity-версии.
- `assets/icon.png`/`icon.ico` в коде не подключены.
- Unity-копии `Icons/Class` и `Resources/SkillIcons/Craft` кодом не читаются (используется только `Resources/SkillIcons/Class`).
- Unity грузит PNG сущностей из `StreamingAssets/Sprites/` — папки в репо нет, создать при поставке арта.
