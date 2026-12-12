// ═══════════════════════════════════════════════════════════════════
    // АВТОГЕНЕРАЦИЯ: scripts/embed_tables.py (перенос data/city.json в код).
    // Данные живут в классах; правьте здесь, а не в JSON.
    // «Живой город»: помимо базовых таблиц ниже — ростер горожан с семьями,
    // дома/особые постройки (CityBuildings), расписания (NpcSchedules) и
    // реплики (NpcDialogs). Логика движения — Core/Systems/NpcSchedule.cs.
    // ═══════════════════════════════════════════════════════════════════

using Microsoft.Xna.Framework;
using System;
using System.Collections.Generic;
using System.Linq;
using Aethelgard.BaseClass;
using Aethelgard.Entities;
using Aethelgard.Entities.Monsters;
using Aethelgard.Structs;
using Aethelgard.World;
using Aethelgard.Systems;
using Aethelgard.Data;
using Aethelgard.Net;

namespace Aethelgard.Data
{

    /// <summary>Данные города (перенесены из data/city.json). public: CityData
    /// (public) выставляет наружу его вложенные типы BuildingDef/NpcFamilyDef —
    /// internal-контейнер ломал сборку с CS0052.</summary>
    public static class CityDefs
    {
        // ── РОСТЕР ГОРОЖАН («живой город») ──
        // Ключ NPC = NpcType сущности. Торговцы (IsShop) открывают лавки,
        // стража (IsGuard) бессмертна и патрулирует между постами, члены
        // семей говорят 1–2 реплики (NpcDialogs). SP-спавн — GameController
        // .SpawnCityNpcs (Npc.Spawn), MP — GameCore.SpawnWorldNpcsOn (тот же
        // словарь, тот же def.Pos), расписания — CityDefs.NpcSchedules.
        public static readonly Dictionary<string, CityData.NpcDef> Npcs = new()
        {
            // Торговцы (лавки)
            ["blacksmith"] = new CityData.NpcDef { Key = "blacksmith", Name = "Хольгер Железнорукий", Ch = "K", Color = new Color(206,152,88), IsGuard = false, IsShop = true },
            ["alchemist"] = new CityData.NpcDef { Key = "alchemist", Name = "Селена Травница", Ch = "A", Color = new Color(156,126,224), IsGuard = false, IsShop = true },
            ["innkeeper"] = new CityData.NpcDef { Key = "innkeeper", Name = "Гуннар Хмель", Ch = "I", Color = new Color(214,172,112), IsGuard = false, IsShop = true },
            ["trader"] = new CityData.NpcDef { Key = "trader", Name = "Одо Ярмарочный", Ch = "O", Color = new Color(222,180,90), IsGuard = false, IsShop = true },
            // Стража: капитан Дагмар + 4 стражника (казарма, посты у врат)
            ["captain"] = new CityData.NpcDef { Key = "captain", Name = "Дагмар Страж", Ch = "G", Color = new Color(225,228,240), IsGuard = true, IsShop = false },
            ["guard_brann"] = new CityData.NpcDef { Key = "guard_brann", Name = "Стражник Бранн", Ch = "G", Color = new Color(188,192,212), IsGuard = true, IsShop = false },
            ["guard_ketel"] = new CityData.NpcDef { Key = "guard_ketel", Name = "Стражник Кетель", Ch = "G", Color = new Color(200,204,224), IsGuard = true, IsShop = false },
            ["guard_olav"] = new CityData.NpcDef { Key = "guard_olav", Name = "Стражник Олав", Ch = "G", Color = new Color(194,198,218), IsGuard = true, IsShop = false },
            ["guard_mirt"] = new CityData.NpcDef { Key = "guard_mirt", Name = "Стражник Мирт", Ch = "G", Color = new Color(198,202,222), IsGuard = true, IsShop = false },
            // Семья Железноруких (кузня)
            ["ingrid"] = new CityData.NpcDef { Key = "ingrid", Name = "Ингрид Железнорукая", Ch = "h", Color = new Color(186,150,110), IsGuard = false, IsShop = false },
            ["bjorn"] = new CityData.NpcDef { Key = "bjorn", Name = "Бьорн Железнорукий", Ch = "b", Color = new Color(200,160,100), IsGuard = false, IsShop = false },
            // Семья Травниц (лаборатория)
            ["dorian"] = new CityData.NpcDef { Key = "dorian", Name = "Дорьян Травник", Ch = "d", Color = new Color(140,180,160), IsGuard = false, IsShop = false },
            ["lika"] = new CityData.NpcDef { Key = "lika", Name = "Лика Травница", Ch = "l", Color = new Color(180,150,220), IsGuard = false, IsShop = false },
            // Семья Хмель (таверна)
            ["astrid"] = new CityData.NpcDef { Key = "astrid", Name = "Астрид Хмель", Ch = "a", Color = new Color(210,180,130), IsGuard = false, IsShop = false },
            ["gerda"] = new CityData.NpcDef { Key = "gerda", Name = "Герда Хмель", Ch = "g", Color = new Color(200,190,140), IsGuard = false, IsShop = false },
            // Семья Ярмарочных (лавка + дом на юге)
            ["pia"] = new CityData.NpcDef { Key = "pia", Name = "Пия Ярмарочная", Ch = "p", Color = new Color(220,170,120), IsGuard = false, IsShop = false },
            // Старейшина Алдос — особый NPC (квесты, ElderPos), внучка Мирра:
            ["mirra"] = new CityData.NpcDef { Key = "mirra", Name = "Мирра Мудрая", Ch = "m", Color = new Color(200,170,150), IsGuard = false, IsShop = false },
            // Ферма Борозд на южной окраине
            ["farmer"] = new CityData.NpcDef { Key = "farmer", Name = "Хендрик Борозда", Ch = "F", Color = new Color(170,150,100), IsGuard = false, IsShop = false },
            ["gretchen"] = new CityData.NpcDef { Key = "gretchen", Name = "Гретхен Борозда", Ch = "v", Color = new Color(170,190,120), IsGuard = false, IsShop = false },
            ["yan"] = new CityData.NpcDef { Key = "yan", Name = "Ян Борозда", Ch = "y", Color = new Color(150,200,140), IsGuard = false, IsShop = false },
            ["tim"] = new CityData.NpcDef { Key = "tim", Name = "Тим Борозда", Ch = "t", Color = new Color(160,190,150), IsGuard = false, IsShop = false },
            // Одиночки: прачка у колодца и рыбак у северной стены
            ["washerwoman"] = new CityData.NpcDef { Key = "washerwoman", Name = "Марта Вешалка", Ch = "M", Color = new Color(150,180,220), IsGuard = false, IsShop = false },
            ["fisherman"] = new CityData.NpcDef { Key = "fisherman", Name = "Стен Удочка", Ch = "S", Color = new Color(110,160,210), IsGuard = false, IsShop = false },
            // Восточный квартал (город расширен: x41..108, y30..75) —
            // 8 новых жителей, итого 32 горожана с расписаниями
            ["baker"] = new CityData.NpcDef { Key = "baker", Name = "Ильза Пекарь", Ch = "P", Color = new Color(224,190,130), IsGuard = false, IsShop = false },
            ["bard"] = new CityData.NpcDef { Key = "bard", Name = "Освальд Бард", Ch = "B", Color = new Color(200,140,200), IsGuard = false, IsShop = false },
            ["sage"] = new CityData.NpcDef { Key = "sage", Name = "Каспар Мудрец", Ch = "W", Color = new Color(140,160,220), IsGuard = false, IsShop = false },
            ["hunter"] = new CityData.NpcDef { Key = "hunter", Name = "Рольф Охотник", Ch = "R", Color = new Color(150,130,90), IsGuard = false, IsShop = false },
            ["carpenter"] = new CityData.NpcDef { Key = "carpenter", Name = "Ганс Плотник", Ch = "C", Color = new Color(180,150,100), IsGuard = false, IsShop = false },
            ["maid"] = new CityData.NpcDef { Key = "maid", Name = "Эльза Служанка", Ch = "e", Color = new Color(190,180,160), IsGuard = false, IsShop = false },
            ["guard_falk"] = new CityData.NpcDef { Key = "guard_falk", Name = "Стражник Фальк", Ch = "G", Color = new Color(192,196,216), IsGuard = true, IsShop = false },
            ["child_jorg"] = new CityData.NpcDef { Key = "child_jorg", Name = "Йорг", Ch = "j", Color = new Color(160,200,170), IsGuard = false, IsShop = false },
        };

        // Дома и посты горожан — стартовая позиция NPC (×1.5 вместе с картой).
        // Оверворлд-синоним — Overworld.CityNpcPos (то же значение).
        // Дома: кузня (53..63,38..43), лаборатория (91..97,38..43),
        // таверна (78..89,38..43), дом Ярмарочных (66..73,60..65),
        // ратуша (77..85,55..59), ферма (54..61,60..65), дом у колодца
        // (77..81,44..47), дом рыбака (65..69,38..43) — см. CityBuildings.
        public static readonly Dictionary<string, (int X, int Y)> NpcPositions = new()
        {
            ["blacksmith"] = (58, 40),   // кузня, у наковальни
            ["alchemist"] = (94, 40),    // лаборатория, у котлов
            ["innkeeper"] = (83, 40),    // таверна, за баром
            ["trader"] = (69, 62),       // дом семьи Ярмарочных
            ["captain"] = (74, 53),      // патруль: площадь
            ["guard_brann"] = (96, 53),  // пост у восточных врат
            ["guard_ketel"] = (51, 53),  // пост у западных врат
            ["guard_olav"] = (74, 36),   // пост у северных врат
            ["guard_mirt"] = (75, 66),   // пост у южных врат
            ["ingrid"] = (58, 41),
            ["bjorn"] = (58, 42),
            ["dorian"] = (94, 39),
            ["lika"] = (94, 41),
            ["astrid"] = (81, 40),
            ["gerda"] = (83, 41),
            ["pia"] = (69, 63),
            ["mirra"] = (80, 58),        // ратуша
            ["farmer"] = (58, 62),
            ["gretchen"] = (59, 62),
            ["yan"] = (58, 63),
            ["tim"] = (60, 63),
            ["washerwoman"] = (79, 46),  // дом у колодца
            ["fisherman"] = (67, 40),    // дом у северной стены
            // Восточный квартал
            ["baker"] = (100, 40),
            ["bard"] = (102, 48),
            ["sage"] = (104, 50),
            ["hunter"] = (100, 58),
            ["carpenter"] = (100, 66),
            ["maid"] = (104, 36),
            ["guard_falk"] = (104, 56),
            ["child_jorg"] = (102, 44),
        };

        public static readonly Dictionary<string, (string Key, int Price)[]> CityShopStock = new()
        {
            ["blacksmith"] = new[]
            {
                ("iron_ingot", 12), ("steel_ingot", 22), ("mithril_ingot", 40), ("ore", 10), ("wood", 4), ("stone", 3),
                // Стартовое снаряжение: раньше кузнец торговал только сырьём.
                ("dagger", 9), ("knife", 7), ("shortsword", 12), ("wooden_club", 6), ("wooden_shield", 10),
                ("padded", 12), ("leather", 11), ("leather_cap", 10), ("cloth_pants", 8), ("leather_boots", 12),
            },
            ["alchemist"] = new[] { ("potion_s", 8), ("potion_m", 16), ("potion_l", 30), ("mana_s", 10), ("mana_m", 22), ("magic_powder", 18) },
            ["innkeeper"] = new[] { ("fried_mushrooms", 6), ("berry_compote", 8), ("roast_venison", 12), ("roast_boar", 16), ("roast_bear", 22) },
            // Лавка Одо у рыночных прилавок: лесные запасы и припасы
            ["trader"] = new[] { ("berry", 5), ("mushroom", 5), ("wood", 4), ("stone", 3), ("hide", 12) },
        };

        // Имена/глифы/цвета выводятся из ростера — таблицы не расходятся.
        public static readonly Dictionary<string, string> NpcNames =
            Npcs.ToDictionary(p => p.Key, p => p.Value.Name);

        public static readonly Dictionary<string, (string Ch, Color Color)> NpcGlyphs =
            Npcs.ToDictionary(p => p.Key, p => (p.Value.Ch, p.Value.Color));

        public static readonly Dictionary<string, string> NpcShops =
            Npcs.Values.Where(n => n.IsShop)
                .ToDictionary(n => n.Key, n => n.Name);

        // ── Реплики горожан (клавиша T): 1–2 строки на NPC ──
        // Старейшина и торговцы подземелья/гоблинов обрабатываются отдельно
        // (TalkToNpc), здесь — городские НПС и члены семей.
        public static readonly Dictionary<string, string[]> NpcDialogs = new()
        {
            ["blacksmith"] = new[]
            {
                "Хольгер Железнорукий: «Сталь крепка, пока кузнец не спит. Заходи в кузницу — выберешь, что нужно».",
                "Хольгер Железнорукий: «Бьорн подаёт мне молот. Вырастет мастером — руки те же».",
            },
            ["alchemist"] = new[]
            {
                "Селена Травница: «Зелья варю на травах из берёзовой рощи. Что тебе нужно?»",
                "Селена Травница: «Лика, не трогай котёл — он ещё кипит!»",
            },
            ["innkeeper"] = new[]
            {
                "Гуннар Хмель: «Эль у меня славится на весь Этельгард. Вечером заходи — байки послушаешь».",
                "Гуннар Хмель: «Герда, накрой стол для гостей!»",
            },
            ["trader"] = new[]
            {
                "Одо Ярмарочный: «Свежий товар с ярмарки: ягоды, грибы, лесные запасы. Дёшево отдам!»",
                "Одо Ярмарочный: «Пия дома обед варит, а я до закатку торгую».",
            },
            ["captain"] = new[]
            {
                "Капитан Дагмар: «Я Дагмар, капитан стражи. В городе порядок: стража на постах, врата крепки».",
                "Капитан Дагмар: «Держись дорог, путник. За стенами неспокойно».",
            },
            ["guard_brann"] = new[] { "Бранн: «Охраняю врата. Проходи, но глаз с тебя не сведу»." },
            ["guard_ketel"] = new[] { "Кетель: «Спокойный нынче день. Слава стенам Этельгарда»." },
            ["guard_olav"] = new[] { "Олав: «Северные врата подо мной. Волки носом их чуют — и уходят»." },
            ["guard_mirt"] = new[] { "Мирт: «Южная дорога чиста. Ежели что — зови стражу»." },
            ["ingrid"] = new[] { "Ингрид Железнорукая: «Хольгер с утра до ночи у горна. Уголь только успеваю носить»." },
            ["bjorn"] = new[] { "Бьорн Железнорукий: «Я стану кузнецом, как отец! Вот только молот для меня ещё тяжёл»." },
            ["dorian"] = new[] { "Дорьян Травник: «Селена варит лучшие зелья в округе, а я ей травы собираю»." },
            ["lika"] = new[] { "Лика Травница: «Мама сказала не трогать котлы. А так хочется посмотреть, что внутри!»" },
            ["astrid"] = new[] { "Астрид Хмель: «Гуннар наливает, я готовлю. В таверне всегда тепло»." },
            ["gerda"] = new[] { "Герда Хмель: «Папа обещал взять меня на ярмарку в соседний город!»" },
            ["pia"] = new[] { "Пия Ярмарочная: «Одо торгует у прилавков, а я держу дом. Заходи в гости»." },
            ["mirra"] = new[] { "Мирра Мудрая: «Дедушка — старейшина. Он знает про город всё-всё»." },
            ["farmer"] = new[]
            {
                "Хендрик Борозда: «Ян и Тим — сорванцы, а земля кормит. Расти, борозда, шире».",
                "Хендрик Борозда: «За южной стеной — поля до самого горизонта».",
            },
            ["gretchen"] = new[] { "Гретхен Борозда: «Куры опять перелезли через забор. Хендрик его чинит по вторнику»." },
            ["yan"] = new[] { "Ян Борозда: «Мы с Тимом гоняем мяч по окраине до заката!»" },
            ["tim"] = new[] { "Тим Борозда: «Ян сказал, что за южной стеной поля до самого горизонта»." },
            ["washerwoman"] = new[] { "Марта Вешалка: «Бельё стираю у колодца — вода здесь самая чистая в городе»." },
            ["fisherman"] = new[] { "Стен Удочка: «Хожу к ручью у северной стены. Улов — на рынок, остаток — себе»." },
            ["baker"] = new[] { "Ильза Пекарь: «Хлеб горячий, как горн Хольгера! Заходи к восточным воротам».", "Ильза Пекарь: «Тесто подходит, а город растёт — вот и печь придётся расширять»." },
            ["bard"] = new[] { "Освальд Бард: «Сложу песню о твоих подвигах — когда подвигов наберётся».", "Освальд Бард: «В таверне любят баллады, а у ворот — частушки»." },
            ["sage"] = new[] { "Каспар Мудрец: «Глубины под старым кладбищем не имеют дна. Проверено... почти».", "Каспар Мудрец: «Знание — единственное сокровище, которое не отнимут крысы»." },
            ["hunter"] = new[] { "Рольф Охотник: «В сосновом бору волки жиреют. Шкуры меняю на зелья Селены».", "Рольф Охотник: «Мини-боссов по лесам развелось — поосторожнее там»." },
            ["carpenter"] = new[] { "Ганс Плотник: «Город вырос — заборы тяну хоть всю неделю».", "Ганс Плотник: «Доски строгаю, двери чиню. Стучите к восточным воротам»." },
            ["maid"] = new[] { "Эльза Служанка: «Бельё сушу, полы тру. В таверне Гуннар платит честно».", "Эльза Служанка: «Ветер с востока сегодня — бельё высохнет к полудню»." },
            ["guard_falk"] = new[] { "Фальк: «Восточные врата теперь мои. Стена длиннее — патруль дольше»." },
            ["child_jorg"] = new[] { "Йорг: «Я найду клад в шахте! Вот только мама не пускает».", "Йорг: «Освальд обещал написать про меня песню!»" },
        };

        // ── СЕМЬИ ГОРОДА ──
        // Одна фамилия — один дом (HouseKey → CityBuildings). Глава семьи
        // первый в списке; «elder» — особый NPC (квесты), не входящий в
        // Npcs, но живёт в ратуше с внучкой.
        public class NpcFamilyDef
        {
            public string Surname = "";
            public string HouseKey = "";                       // ключ в CityBuildings
            public string[] Members = Array.Empty<string>();   // ключи NPC
        }

        public static readonly NpcFamilyDef[] Families =
        {
            new() { Surname = "Железнорукие", HouseKey = "forge", Members = new[] { "blacksmith", "ingrid", "bjorn" } },
            new() { Surname = "Травницы", HouseKey = "laboratory", Members = new[] { "alchemist", "dorian", "lika" } },
            new() { Surname = "Хмель", HouseKey = "tavern", Members = new[] { "innkeeper", "astrid", "gerda" } },
            new() { Surname = "Ярмарочные", HouseKey = "southhome2", Members = new[] { "trader", "pia" } },
            new() { Surname = "Мудрые", HouseKey = "townhall", Members = new[] { "elder", "mirra" } },
            new() { Surname = "Стража", HouseKey = "barracks", Members = new[] { "captain", "guard_brann", "guard_ketel", "guard_olav", "guard_mirt" } },
            new() { Surname = "Борозда", HouseKey = "farm", Members = new[] { "farmer", "gretchen", "yan", "tim" } },
            new() { Surname = "Вешалка", HouseKey = "washer", Members = new[] { "washerwoman" } },
            new() { Surname = "Удочка", HouseKey = "fisher", Members = new[] { "fisherman" } },
        };

        // ── ПОСТЫ СТРАЖИ ──
        // У четырёх врат (карта ×1.5: были (50,24),(64,35),(34,35),(50,44)
        // при 100×70). Пятая точка — казарма (86,62); маршруты патрулей —
        // в NpcSchedules ("captain", "guard_*").
        public static readonly (int X, int Y)[] GuardPosts =
        {
            (74, 36), (96, 53), (51, 53), (75, 66),
        };

        // ── ПОСТРОЙКИ ГОРОДА («живой город») ──
        // Стены по периметру Rect, пол внутри, Door — проём-пол наружу,
        // Furniture — стены-мебель внутри (наковальня, котлы, бар,
        // прилавки...). Строятся Locations.BuildCityBuildings: и на карте
        // локации (GenerateVillage), и на оверворлде (WorldGen.BuildVillage),
        // поэтому города совпадают 1:1. Координаты не пересекают дороги
        // (x74..76 и y52..54) и колодец (75,48); двери выводят на улицу.
        public class BuildingDef
        {
            public string Key = "";
            public string Sign = "";        // «табличка» на доме
            public string Kind = "house";   // house|forge|laboratory|tavern|shop|townhall|barracks
            public (int X, int Y, int W, int H) Rect;
            public (int X, int Y) Door;
            public (int X, int Y)[] Furniture = Array.Empty<(int, int)>();
        }

        public static readonly BuildingDef[] CityBuildings =
        {
            // Северный ряд (у северной стены)
            new() { Key = "forge", Sign = "Кузница Железнорукого", Kind = "forge", Rect = (53, 38, 11, 6), Door = (58, 43), Furniture = new[] { (55, 39), (56, 40) } },
            new() { Key = "fisher", Sign = "Дом Стена Удочки", Kind = "house", Rect = (65, 38, 5, 6), Door = (67, 43), Furniture = new[] { (66, 39) } },
            new() { Key = "tavern", Sign = "Таверна «Пьяный грифон»", Kind = "tavern", Rect = (78, 38, 12, 6), Door = (83, 43), Furniture = new[] { (80, 39), (81, 39), (85, 41) } },
            new() { Key = "laboratory", Sign = "Лаборатория Травницы", Kind = "laboratory", Rect = (91, 38, 7, 6), Door = (94, 43), Furniture = new[] { (93, 39), (95, 39), (92, 41) } },
            // Рыночный ряд (колодец 75,48 — восточнее дома Марты)
            new() { Key = "washer", Sign = "Дом Марты Вешалки", Kind = "house", Rect = (77, 44, 5, 4), Door = (79, 47), Furniture = new[] { (78, 45) } },
            new() { Key = "shop", Sign = "Лавка «Ярмарочный товар»", Kind = "shop", Rect = (89, 44, 4, 4), Door = (91, 47), Furniture = new[] { (90, 45), (90, 46) } },
            // Квартал у главной дороги (юг от неё)
            new() { Key = "westhome1", Sign = "Дом семьи Хольтов", Kind = "house", Rect = (52, 55, 7, 5), Door = (55, 55), Furniture = new[] { (53, 56) } },
            new() { Key = "westhome2", Sign = "Дом семьи Луговых", Kind = "house", Rect = (63, 55, 6, 5), Door = (65, 55), Furniture = new[] { (67, 58) } },
            new() { Key = "townhall", Sign = "Ратуша Этельгарда", Kind = "townhall", Rect = (77, 55, 9, 5), Door = (80, 55), Furniture = new[] { (82, 57) } },
            new() { Key = "easthome", Sign = "Дом семьи Речников", Kind = "house", Rect = (91, 55, 6, 3), Door = (93, 55), Furniture = new[] { (95, 56) } },
            // Южный ряд (старая застройка — дома с дверями)
            new() { Key = "farm", Sign = "Дом Борозд", Kind = "house", Rect = (54, 60, 8, 6), Door = (59, 60), Furniture = new[] { (55, 61) } },
            new() { Key = "southhome2", Sign = "Дом семьи Ярмарочных", Kind = "house", Rect = (66, 60, 8, 6), Door = (69, 60), Furniture = new[] { (67, 61) } },
            new() { Key = "barracks", Sign = "Казарма стражи", Kind = "barracks", Rect = (81, 60, 9, 6), Door = (86, 60), Furniture = new[] { (83, 61), (84, 61) } },
            new() { Key = "southhome4", Sign = "Дом семьи Ветровых", Kind = "house", Rect = (92, 60, 6, 6), Door = (94, 60), Furniture = new[] { (96, 61) } },
        };

        // ── РАСПИСАНИЯ ГОРОЖАН (путь + действия) ──
        // Маршрут — цикл по вэйпоинтам: движение «по одной оси за шаг»
        // (шаг каждые 0.5 с — ~2 клетки/сек), пауза Wait на точке, текст
        // Action рисуется рядом с именем, когда игрок в ≤3 клетках.
        // Двигает статический хелпер NpcSchedule.UpdateNpcSchedule (SP —
        // GameController.UpdateCitySchedules; MP-агент вызовет то же самое
        // из GameCore). СОГЛАСОВАНО С CityBuildings: соседние точки маршрута
        // всегда на одной оси, отрезки не пересекают стены/мебель/колодец —
        // «жадный» шаг по оси никогда не застревает. Менять координаты
        // построек и маршрутов только парой.
        public static readonly Dictionary<string, NpcWaypoint[]> NpcSchedules = new()
        {
            // Кузнец: кузня → прилавки → таверна → кузня
            ["blacksmith"] = new[]
            {
                new NpcWaypoint(58, 40, 30, "куёт мечи"),
                new NpcWaypoint(58, 47, 1, "выходит к прилавкам"),
                new NpcWaypoint(60, 47, 20, "продаёт оружие"),
                new NpcWaypoint(60, 49, 1, "идёт в таверну"),
                new NpcWaypoint(83, 49, 1, "идёт в таверну"),
                new NpcWaypoint(83, 41, 18, "пьёт эль в таверне"),
                new NpcWaypoint(83, 49, 1, "возвращается в кузницу"),
                new NpcWaypoint(60, 49, 1, "возвращается в кузницу"),
                new NpcWaypoint(60, 47, 1, "возвращается в кузницу"),
                new NpcWaypoint(58, 47, 1, "возвращается в кузницу"),
            },
            // Алхимик: лаборатория → прилавки → таверна → лаборатория
            ["alchemist"] = new[]
            {
                new NpcWaypoint(94, 40, 30, "варит зелье"),
                new NpcWaypoint(94, 48, 1, "выходит к прилавкам"),
                new NpcWaypoint(90, 48, 25, "торгует зельями"),
                new NpcWaypoint(94, 48, 1, "идёт в таверну"),
                new NpcWaypoint(83, 48, 1, "идёт в таверну"),
                new NpcWaypoint(83, 41, 15, "дегустирует эль"),
                new NpcWaypoint(83, 47, 1, "возвращается в лабораторию"),
                new NpcWaypoint(83, 48, 1, "возвращается в лабораторию"),
                new NpcWaypoint(94, 48, 1, "возвращается в лабораторию"),
            },
            // Трактирщик: бар таверны → площадь → колодец → бар
            ["innkeeper"] = new[]
            {
                new NpcWaypoint(83, 40, 35, "разливает эль за баром"),
                new NpcWaypoint(83, 49, 1, "выходит на площадь"),
                new NpcWaypoint(72, 49, 20, "зазывает гостей"),
                new NpcWaypoint(75, 49, 15, "болтает у колодца"),
                new NpcWaypoint(83, 49, 1, "возвращается в таверну"),
            },
            // Торговец: дом (юг) → дорога → лавка → прилавки → дом
            ["trader"] = new[]
            {
                new NpcWaypoint(69, 62, 8, "собирает товар в доме"),
                new NpcWaypoint(69, 54, 1, "идёт в лавку"),
                new NpcWaypoint(91, 54, 1, "идёт в лавку"),
                new NpcWaypoint(91, 46, 40, "торгует в лавке"),
                new NpcWaypoint(91, 48, 1, "вышел к прилавкам"),
                new NpcWaypoint(87, 48, 12, "зазывает покупателей"),
                new NpcWaypoint(83, 48, 1, "возвращается домой"),
                new NpcWaypoint(83, 49, 1, "возвращается домой"),
                new NpcWaypoint(69, 49, 1, "возвращается домой"),
                new NpcWaypoint(69, 47, 1, "возвращается домой"),
            },
            // Стража: патрули между постами, «охраняет ворота»
            ["captain"] = new[]
            {
                new NpcWaypoint(74, 36, 12, "охраняет северные ворота"),
                new NpcWaypoint(74, 53, 8, "обходит площадь"),
                new NpcWaypoint(74, 66, 12, "охраняет южные ворота"),
                new NpcWaypoint(76, 66, 1, "обходит площадь"),
                new NpcWaypoint(76, 53, 8, "обходит площадь"),
                new NpcWaypoint(76, 36, 1, "обходит площадь"),
                new NpcWaypoint(74, 36, 1, "обходит площадь"),
            },
            ["guard_brann"] = new[]
            {
                new NpcWaypoint(96, 53, 15, "охраняет восточные ворота"),
                new NpcWaypoint(77, 53, 8, "патрулирует площадь"),
                new NpcWaypoint(77, 49, 10, "проверяет рыночные ряды"),
                new NpcWaypoint(82, 49, 1, "патрулирует рынок"),
                new NpcWaypoint(82, 53, 1, "патрулирует площадь"),
                new NpcWaypoint(96, 53, 1, "возвращается на пост"),
            },
            ["guard_ketel"] = new[]
            {
                new NpcWaypoint(51, 53, 15, "охраняет западные ворота"),
                new NpcWaypoint(74, 53, 8, "патрулирует площадь"),
                new NpcWaypoint(74, 49, 10, "проверяет рыночные ряды"),
                new NpcWaypoint(69, 49, 1, "патрулирует рынок"),
                new NpcWaypoint(69, 53, 1, "патрулирует площадь"),
                new NpcWaypoint(51, 53, 1, "возвращается на пост"),
            },
            ["guard_olav"] = new[]
            {
                new NpcWaypoint(74, 36, 12, "охраняет северные ворота"),
                new NpcWaypoint(74, 53, 1, "обходит посты"),
                new NpcWaypoint(90, 53, 1, "обходит посты"),
                new NpcWaypoint(90, 59, 1, "идёт в казарму"),
                new NpcWaypoint(86, 59, 1, "идёт в казарму"),
                new NpcWaypoint(86, 62, 20, "отдыхает в казарме"),
                new NpcWaypoint(86, 59, 1, "возвращается на пост"),
                new NpcWaypoint(90, 59, 1, "возвращается на пост"),
                new NpcWaypoint(90, 53, 1, "возвращается на пост"),
                new NpcWaypoint(74, 53, 1, "возвращается на пост"),
            },
            ["guard_mirt"] = new[]
            {
                new NpcWaypoint(75, 66, 12, "охраняет южные ворота"),
                new NpcWaypoint(90, 66, 1, "обходит посты"),
                new NpcWaypoint(90, 53, 1, "обходит посты"),
                new NpcWaypoint(96, 53, 12, "охраняет восточные ворота"),
                new NpcWaypoint(90, 53, 1, "возвращается на пост"),
                new NpcWaypoint(90, 66, 1, "возвращается на пост"),
            },
            // Старейшина Алдос (особый NPC, CityData.ElderPos): ратуша →
            // площадь → доска заданий → ратуша
            ["elder"] = new[]
            {
                new NpcWaypoint(80, 57, 25, "заседает в ратуше"),
                new NpcWaypoint(80, 53, 1, "выходит к горожанам"),
                new NpcWaypoint(78, 53, 30, "советует путникам"),
                new NpcWaypoint(72, 53, 1, "идёт к доске заданий"),
                new NpcWaypoint(72, 55, 15, "проверяет доску заданий"),
                new NpcWaypoint(72, 53, 1, "возвращается в ратушу"),
                new NpcWaypoint(80, 53, 1, "возвращается в ратушу"),
            },
            // Семья Железноруких
            ["ingrid"] = new[]
            {
                new NpcWaypoint(58, 41, 25, "хозяйничает в кузнице"),
                new NpcWaypoint(58, 47, 1, "выходит к прилавкам"),
                new NpcWaypoint(75, 47, 20, "болтает у колодца"),
                new NpcWaypoint(58, 47, 1, "возвращается в кузницу"),
            },
            ["bjorn"] = new[]
            {
                new NpcWaypoint(58, 42, 12, "возит уголь к горну"),
                new NpcWaypoint(58, 47, 1, "выбегает на площадь"),
                new NpcWaypoint(63, 47, 15, "играет у факела"),
                new NpcWaypoint(58, 47, 1, "возвращается в кузницу"),
            },
            // Семья Травниц
            ["dorian"] = new[]
            {
                new NpcWaypoint(94, 39, 20, "моет котлы"),
                new NpcWaypoint(94, 48, 1, "выходит к прилавкам"),
                new NpcWaypoint(90, 48, 18, "сушит травы"),
                new NpcWaypoint(94, 48, 1, "возвращается в лабораторию"),
            },
            ["lika"] = new[]
            {
                new NpcWaypoint(94, 41, 18, "читает свитки"),
                new NpcWaypoint(94, 49, 1, "выбегает на площадь"),
                new NpcWaypoint(72, 49, 20, "играет на площади"),
                new NpcWaypoint(94, 49, 1, "возвращается в лабораторию"),
            },
            // Семья Хмель
            ["astrid"] = new[]
            {
                new NpcWaypoint(81, 40, 25, "готовит еду"),
                new NpcWaypoint(83, 40, 1, "выходит в зал"),
                new NpcWaypoint(83, 49, 1, "выходит на площадь"),
                new NpcWaypoint(60, 49, 20, "раздаёт еду у прилавков"),
                new NpcWaypoint(83, 49, 1, "возвращается в таверну"),
                new NpcWaypoint(83, 40, 1, "возвращается в таверну"),
            },
            ["gerda"] = new[]
            {
                new NpcWaypoint(83, 41, 20, "протирает столы"),
                new NpcWaypoint(83, 49, 1, "выбегает на площадь"),
                new NpcWaypoint(72, 49, 15, "играет у площади"),
                new NpcWaypoint(83, 49, 1, "возвращается в таверну"),
            },
            // Семья Ярмарочных
            ["pia"] = new[]
            {
                new NpcWaypoint(69, 62, 25, "готовит обед"),
                new NpcWaypoint(69, 54, 1, "идёт к колодцу"),
                new NpcWaypoint(76, 54, 1, "идёт к колодцу"),
                new NpcWaypoint(76, 49, 1, "идёт к колодцу"),
                new NpcWaypoint(74, 49, 20, "берёт воду у колодца"),
                new NpcWaypoint(76, 49, 1, "возвращается домой"),
                new NpcWaypoint(76, 54, 1, "возвращается домой"),
                new NpcWaypoint(69, 54, 1, "возвращается домой"),
            },
            // Ратуша: Мирра
            ["mirra"] = new[]
            {
                new NpcWaypoint(80, 58, 20, "помогает деду"),
                new NpcWaypoint(80, 53, 1, "выходит на площадь"),
                new NpcWaypoint(76, 53, 1, "гуляет к колодцу"),
                new NpcWaypoint(76, 50, 1, "гуляет к колодцу"),
                new NpcWaypoint(74, 50, 1, "гуляет к колодцу"),
                new NpcWaypoint(74, 49, 15, "играет у колодца"),
                new NpcWaypoint(74, 50, 1, "возвращается в ратушу"),
                new NpcWaypoint(76, 50, 1, "возвращается в ратушу"),
                new NpcWaypoint(76, 53, 1, "возвращается в ратушу"),
                new NpcWaypoint(80, 53, 1, "возвращается в ратушу"),
            },
            // Ферма Борозд (южная окраина)
            ["farmer"] = new[]
            {
                new NpcWaypoint(58, 62, 20, "пашет огород"),
                new NpcWaypoint(59, 62, 1, "выходит со двора"),
                new NpcWaypoint(59, 54, 1, "выходит со двора"),
                new NpcWaypoint(62, 54, 1, "идёт на окраину"),
                new NpcWaypoint(62, 66, 1, "идёт на окраину"),
                new NpcWaypoint(58, 66, 18, "чинит забор на окраине"),
                new NpcWaypoint(62, 66, 1, "возвращается домой"),
                new NpcWaypoint(62, 54, 1, "возвращается домой"),
                new NpcWaypoint(59, 54, 1, "возвращается домой"),
                new NpcWaypoint(59, 62, 1, "возвращается домой"),
            },
            ["gretchen"] = new[]
            {
                new NpcWaypoint(59, 62, 25, "кормит кур"),
                new NpcWaypoint(59, 54, 1, "идёт к колодцу"),
                new NpcWaypoint(76, 54, 1, "идёт к колодцу"),
                new NpcWaypoint(76, 49, 1, "идёт к колодцу"),
                new NpcWaypoint(74, 49, 20, "берёт воду у колодца"),
                new NpcWaypoint(76, 49, 1, "возвращается домой"),
                new NpcWaypoint(76, 54, 1, "возвращается домой"),
                new NpcWaypoint(59, 54, 1, "возвращается домой"),
            },
            ["yan"] = new[]
            {
                new NpcWaypoint(58, 63, 20, "колет дрова"),
                new NpcWaypoint(59, 63, 1, "выбегает со двора"),
                new NpcWaypoint(59, 54, 1, "выбегает со двора"),
                new NpcWaypoint(62, 54, 1, "бежит на окраину"),
                new NpcWaypoint(62, 66, 1, "бежит на окраину"),
                new NpcWaypoint(58, 66, 15, "гуляет по окраине"),
                new NpcWaypoint(62, 66, 1, "возвращается домой"),
                new NpcWaypoint(62, 54, 1, "возвращается домой"),
                new NpcWaypoint(59, 54, 1, "возвращается домой"),
                new NpcWaypoint(59, 63, 1, "возвращается домой"),
            },
            ["tim"] = new[]
            {
                new NpcWaypoint(60, 63, 15, "играет с Яном"),
                new NpcWaypoint(59, 63, 1, "выбегает со двора"),
                new NpcWaypoint(59, 54, 1, "выбегает со двора"),
                new NpcWaypoint(62, 54, 1, "бежит к воротам"),
                new NpcWaypoint(62, 66, 1, "бежит к воротам"),
                new NpcWaypoint(75, 66, 20, "бегает у южных ворот"),
                new NpcWaypoint(62, 66, 1, "возвращается домой"),
                new NpcWaypoint(62, 54, 1, "возвращается домой"),
                new NpcWaypoint(59, 54, 1, "возвращается домой"),
                new NpcWaypoint(59, 63, 1, "возвращается домой"),
            },
            // Одиночки
            ["washerwoman"] = new[]
            {
                new NpcWaypoint(79, 46, 30, "стирает бельё"),
                new NpcWaypoint(79, 48, 1, "выходит к колодцу"),
                new NpcWaypoint(76, 48, 1, "идёт на площадь"),
                new NpcWaypoint(76, 49, 20, "развешивает бельё"),
                new NpcWaypoint(79, 49, 1, "возвращается домой"),
            },
            ["fisherman"] = new[]
            {
                new NpcWaypoint(67, 40, 25, "чинит сети"),
                new NpcWaypoint(67, 47, 1, "идёт к прилавкам"),
                new NpcWaypoint(60, 47, 20, "продаёт улов"),
                new NpcWaypoint(59, 47, 1, "идёт к стене"),
                new NpcWaypoint(59, 44, 1, "идёт к стене"),
                new NpcWaypoint(52, 44, 1, "идёт к стене"),
                new NpcWaypoint(52, 37, 1, "идёт к стене"),
                new NpcWaypoint(65, 37, 20, "гуляет у северной стены"),
                new NpcWaypoint(52, 37, 1, "возвращается домой"),
                new NpcWaypoint(52, 44, 1, "возвращается домой"),
                new NpcWaypoint(59, 44, 1, "возвращается домой"),
                new NpcWaypoint(59, 47, 1, "возвращается домой"),
                new NpcWaypoint(67, 47, 1, "возвращается домой"),
            },
            // ── Восточный квартал (маршруты только внутри открытой
            // застройки x99..107 — стены и мебель не пересекают) ──
            ["baker"] = new[]
            {
                new NpcWaypoint(100, 40, 30, "печёт хлеб"),
                new NpcWaypoint(100, 44, 1, "выходит к воротам"),
                new NpcWaypoint(102, 44, 1, "выходит к воротам"),
                new NpcWaypoint(102, 48, 20, "продаёт хлеб у ворот"),
                new NpcWaypoint(102, 44, 1, "возвращается"),
                new NpcWaypoint(100, 44, 1, "возвращается"),
            },
            ["bard"] = new[]
            {
                new NpcWaypoint(102, 48, 25, "играет на лютне"),
                new NpcWaypoint(102, 52, 1, "идёт к воротам"),
                new NpcWaypoint(104, 52, 1, "идёт к воротам"),
                new NpcWaypoint(104, 56, 20, "поёт у восточных ворот"),
                new NpcWaypoint(104, 52, 1, "возвращается"),
                new NpcWaypoint(102, 52, 1, "возвращается"),
            },
            ["sage"] = new[]
            {
                new NpcWaypoint(104, 50, 30, "изучает свитки"),
                new NpcWaypoint(104, 46, 1, "гуляет у стены"),
                new NpcWaypoint(102, 46, 1, "гуляет у стены"),
                new NpcWaypoint(102, 44, 15, "размышляет у дороги"),
                new NpcWaypoint(102, 46, 1, "возвращается"),
                new NpcWaypoint(104, 46, 1, "возвращается"),
            },
            ["hunter"] = new[]
            {
                new NpcWaypoint(100, 58, 25, "чистит трофеи"),
                new NpcWaypoint(100, 62, 1, "идёт во двор"),
                new NpcWaypoint(102, 62, 1, "идёт во двор"),
                new NpcWaypoint(102, 66, 20, "сушит шкуры"),
                new NpcWaypoint(102, 62, 1, "возвращается"),
                new NpcWaypoint(100, 62, 1, "возвращается"),
            },
            ["carpenter"] = new[]
            {
                new NpcWaypoint(100, 66, 25, "строгает доски"),
                new NpcWaypoint(100, 70, 1, "идёт к забору"),
                new NpcWaypoint(102, 70, 1, "идёт к забору"),
                new NpcWaypoint(102, 66, 18, "чинит забор"),
                new NpcWaypoint(102, 70, 1, "возвращается"),
                new NpcWaypoint(100, 70, 1, "возвращается"),
            },
            ["maid"] = new[]
            {
                new NpcWaypoint(104, 36, 25, "сушит бельё"),
                new NpcWaypoint(104, 40, 1, "идёт по двору"),
                new NpcWaypoint(102, 40, 1, "идёт по двору"),
                new NpcWaypoint(102, 36, 18, "вешает бельё"),
                new NpcWaypoint(102, 40, 1, "возвращается"),
                new NpcWaypoint(104, 40, 1, "возвращается"),
            },
            ["guard_falk"] = new[]
            {
                new NpcWaypoint(104, 56, 15, "охраняет восточные врата"),
                new NpcWaypoint(104, 60, 1, "патрулирует квартал"),
                new NpcWaypoint(102, 60, 1, "патрулирует квартал"),
                new NpcWaypoint(102, 56, 10, "проверяет двор"),
                new NpcWaypoint(102, 60, 1, "возвращается на пост"),
                new NpcWaypoint(104, 60, 1, "возвращается на пост"),
            },
            ["child_jorg"] = new[]
            {
                new NpcWaypoint(102, 44, 12, "играет в мяч"),
                new NpcWaypoint(102, 48, 1, "бегает по кварталу"),
                new NpcWaypoint(100, 48, 1, "бегает по кварталу"),
                new NpcWaypoint(100, 44, 12, "бегает по кварталу"),
                new NpcWaypoint(100, 48, 1, "возвращается"),
                new NpcWaypoint(102, 48, 1, "возвращается"),
            },
        };

        // Доска поручений и старейшина — ×1.5 (были (48,37)/(52,35))
        public static readonly (int X, int Y) QuestBoardPos = (72, 56);
        public static readonly (int X, int Y) ElderPos = (78, 53);
    }
}
