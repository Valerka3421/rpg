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

namespace Aethelgard.World
{

    /// <summary>
    /// Overworld layout constants — biomes, village, goblin village, city
    /// ruins, roads, dungeon entrance.
    /// Ported from Python core/overworld.py (1:1).
    /// </summary>
    public static class Overworld
    {
        // ── Исторический размер мира. Слева от этой границы — прежние 8 биомов,
        // справа — Дикие земли гоблинов (core/overworld.py LEGACY_MAP_W/H).
        // Мир ×1.5: 150×105 (был 100×70), высота масштабируется тоже ──
        public const int LegacyMapW = 150;
        public const int LegacyMapH = 105;

        // ── Grid 3×3 for biome regions (масштаб ×1.5 вместе с картой) ──
        public static readonly int[] RegionX = { 0, 50, 99, 150 };
        public static readonly int[] RegionY = { 0, 35, 69, 105 };

        // ── Village ──
        public static readonly (int, int) VillageCenter = (75, 53);
        // Город увеличен (был (51,36,48,32)): стены x41..108, y30..75 —
        // больше места под кварталы и горожан; здания и маршруты NPC
        // по-прежнему внутри. Ворота в стене открывает CityWallCells
        // (центральные оси + любые пересечения с дорогами).
        public static readonly (int X, int Y, int W, int H) VillageRect =
            (41, 30, 68, 46);

        // ── City wall gate ──
        public const int CityGateWidth = 3;

        // ── Живая деревня: декор и горожане (python overworld.py, 1:1) ──

        /// <summary>Дома города — сплошные стены-крыши (декорации, не интерьеры).
        /// Координаты ×1.5 вместе с картой.
        /// УСТАРЕЛО: заменено таблицей CityDefs.CityBuildings — дома с
        /// дверями, интерьерами и мебелью (кузня, таверна, лаборатория...).
        /// Строят их Locations.BuildCityBuildings / WorldGen.BuildVillage.
        /// Таблица оставлена для истории координат.</summary>
        public static readonly (int X, int Y, int W, int H)[] VillageHouses =
        {
            (54, 38, 8, 6), (65, 38, 9, 6), (80, 38, 9, 6), (92, 38, 6, 6),
            (54, 60, 8, 6), (66, 60, 9, 6), (81, 60, 9, 6), (92, 60, 6, 6),
        };

        public static readonly (int X, int Y) WellPos = (VillageCenter.Item1, VillageCenter.Item2 - 5);
        public static readonly (int X, int Y) ElderPos = (VillageCenter.Item1 + 3, VillageCenter.Item2);

        /// <summary>Рыночные прилавки, статуи героев и факельные столбы.</summary>
        public static readonly (int X, int Y)[] VillageStalls = { (60, 45), (87, 45) };
        public static readonly (int X, int Y)[] VillageStatues = { (69, 45) };
        public static readonly (int X, int Y)[] VillageTorches = { (63, 50), (86, 50) };

        /// <summary>Посты стражников — в самих воротах; южный — «главный».</summary>
        public static readonly (int X, int Y) GuardPos = (75, 66);

        /// <summary>Дома и посты горожан: ростер «живого города» (23 NPC —
        /// торговцы, стража, члены семей) живёт в CityDefs.NpcPositions;
        /// здесь — синоним, чтобы таблицы не расходились.</summary>
        public static Dictionary<string, (int X, int Y)> CityNpcPos =>
            CityData.NpcPositions;

        /// <summary>Доска поручений в деревне.</summary>
        public static readonly (int X, int Y) QuestBoardVillagePos = (72, 56);

        // ── Dungeon entrance ──
        public static readonly (int, int) DungeonPos = (125, 15);
        public const int DungeonRuinsRadius = 15;   // расширенная археозона
        public const int DungeonClearingRadius = 9; // зона, где лес не сеется

        /// <summary>Сломанные колонны по периметру входа в подземелье.</summary>
        public static readonly (int X, int Y)[] RuinsPillars =
        {
            (113, 9), (137, 9), (113, 21), (137, 21),
            (110, 15), (140, 15),
        };

        // ── Road width (half) ──
        public const int RoadHalfWidth = 1;

        // ── Biome names by grid cell ──
        // Восемь внешних регионов, по часовой стрелке от северо-западного.
        // (0, 2) — 'beach' (Морской пляж) на западе юга, parity python-final.
        public static readonly Dictionary<(int, int), string> BiomeNames = new()
        {
            { (0, 0), "pine" },
            { (1, 0), "birch" },
            { (2, 0), "rock" },
            { (0, 1), "autumn" },
            { (2, 1), "swamp" },
            { (0, 2), "beach" },
            { (1, 2), "meadow" },
            { (2, 2), "dead" },
        };

        // ── Деревня гоблинов (восточное расширение карты, ×1.5) ──
        public static readonly (int X, int Y) GoblinVillageCenter = (180, 53);
        public static readonly (int X, int Y, int W, int H) GoblinVillageRect =
            (159, 36, 42, 32);
        public const string GoblinVillageTitle = "Деревня гоблинов";
        public const string GoblinWildsTitle = "Дикие земли гоблинов";

        /// <summary>
        /// Гоблинские хижины, тотемы и общий костёр. Как и дома людей, это
        /// непроходимые декорации-крыши, а не интерьеры.
        /// </summary>
        public static readonly (int X, int Y, int W, int H)[] GoblinHouses =
        {
            (162, 38, 8, 6), (174, 38, 9, 6), (189, 38, 8, 6),
            (162, 62, 8, 6), (174, 62, 9, 6), (189, 62, 8, 6),
        };
        public static readonly (int X, int Y)[] GoblinTotems = { (167, 48), (194, 48) };
        public static readonly (int X, int Y) GoblinCampfire = (180, 47);

        // ── Road segments: (x0, y0, x1, y1) — ×1.5 вместе с картой ──
        public static readonly (int, int, int, int)[] RoadSegments = {
            // West: village to left edge
            (50, 53, 0, 53),
            // East: village to right edge of legacy map
            (98, 53, 149, 53),
            // North: village to top edge
            (75, 35, 75, 0),
            // South: village to bottom edge
            (75, 68, 75, 104),
            // Road to dungeon entrance
            (98, 45, 125, 45),
            (125, 45, 125, 15),
        };

        // ── Cardinal gates on map edges ──
        public static readonly Dictionary<string, (int, int)> GatePositions = new()
        {
            { "north", (75, 0) },
            { "south", (75, 104) },
            { "west", (0, 53) },
            { "east", (149, 53) },
        };

        // ── Руины древнего города в биоме 'dead' (юго-восток) ──
        // С 25% шансом при генерации мира здесь появляется сундук с базовыми
        // ресурсами. Здания — разрушенные стены, статуи — целые декорации.
        public static readonly (int X, int Y, int W, int H) CityRuinsRect =
            (113, 75, 30, 23);                      // в координатах карты
        public static readonly (int X, int Y, int W, int H)[] CityRuinsBuildings =
        {
            (116, 78, 6, 5), (123, 78, 8, 5), (132, 78, 6, 5),
            (116, 86, 8, 5), (125, 86, 9, 5),
            (117, 93, 6, 3), (126, 93, 8, 3),
        };
        public static readonly (int X, int Y)[] CityRuinsStatues = { (120, 84), (131, 84), (120, 90) };
        public static readonly (int, int, int, int)[] CityRuinsRoads =
        {
            (114, 84, 141, 84),                     // главная дорога через руины — горизонталь
            (123, 77, 123, 96),                     // вертикальная дорога
        };
        public const double CityRuinsChestChance = 0.25;
        public static readonly string[] CityRuinsBaseResources =
        {
            "wood", "stone", "ore", "hide", "berry", "mushroom",
        };

        // ── POI: точки интереса оверворлда (не дороги/деревни/гоблины/руины).
        // Построение — WorldGen.BuildPois (после BuildCityRuins, до врат). ──

        /// <summary>Разрушенная башня 6×6 в Мёртвом лесу (x 144..149, y 76..81):
        /// стены по периметру, вход-проём с юга, внутри сундук с редким лутом.
        /// Рядом — три скелета-стража (вместо урона-ловушки: GameController
        /// вне зоны правок).</summary>
        public static readonly (int X, int Y, int W, int H) PoiTowerRect =
            (144, 76, 6, 6);
        public static readonly (int X, int Y) PoiTowerGate = (146, 81);
        public static readonly (int X, int Y) PoiTowerChest = (146, 78);
        public static readonly (int X, int Y)[] PoiTowerGuards =
            { (143, 77), (143, 80), (146, 84) };

        /// <summary>Обелиски древнего города (осенний и сосновый края):
        /// стела-декор (Wall) + три записки lore_note_4 рядом.</summary>
        public static readonly (int X, int Y)[] PoiObelisks =
            { (58, 20), (30, 12) };
        public static readonly (int X, int Y)[] PoiObeliskNoteOffsets =
            { (-2, -1), (-2, 1), (2, -1) };

        /// <summary>Скрытые тайники: 5 предметов treasure_cache по кругу
        /// от точки (болото и поляна).</summary>
        public static readonly (int X, int Y)[] PoiCaches = { (105, 62), (88, 90) };
        public static readonly (int X, int Y)[] PoiCacheOffsets =
            { (0, -2), (2, -1), (2, 1), (0, 2), (-2, 0) };

        /// <summary>Алтарь в Осеннем лесу: стела с угловыми столбами 3×3,
        /// два сундука рядом и три гоблина-стража.</summary>
        public static readonly (int X, int Y) PoiAltar = (25, 44);
        public static readonly (int X, int Y)[] PoiAltarChests =
            { (23, 42), (27, 42) };
        public static readonly (int X, int Y)[] PoiAltarGuards =
            { (22, 46), (28, 46), (25, 40) };

        /// <summary>
        /// Check if (x,y) is within the village rectangle.
        /// </summary>
        public static bool InVillage(int x, int y)
        {
            var (vx, vy, vw, vh) = VillageRect;
            return x >= vx && x < vx + vw && y >= vy && y < vy + vh;
        }

        /// <summary>
        /// Клетка внутри Деревни гоблинов (core/overworld.py:in_goblin_village).
        /// </summary>
        public static bool InGoblinVillage(int x, int y)
        {
            var (vx, vy, vw, vh) = GoblinVillageRect;
            return x >= vx && x < vx + vw && y >= vy && y < vy + vh;
        }

        /// <summary>
        /// Клетка внутри городских стен или в margin клетках от них
        /// (core/overworld.py:in_city_safe) — мобы здесь не спавнятся.
        /// </summary>
        public static bool InCitySafe(int x, int y, int margin = 0)
        {
            var (vx, vy, vw, vh) = VillageRect;
            return vx - margin <= x && x <= vx + vw - 1 + margin
                && vy - margin <= y && y <= vy + vh - 1 + margin;
        }

        /// <summary>
        /// Клетка внутри Руин древнего города (core/overworld.py:in_city_ruins).
        /// </summary>
        public static bool InCityRuins(int x, int y)
        {
            var (rx, ry, rw, rh) = CityRuinsRect;
            return x >= rx && x < rx + rw && y >= ry && y < ry + rh;
        }

        public static bool IsCityRuinsStatue(int x, int y)
        {
            foreach (var (sx, sy) in CityRuinsStatues)
                if (sx == x && sy == y) return true;
            return false;
        }

        public static bool IsGoblinTotem(int x, int y)
        {
            foreach (var (tx, ty) in GoblinTotems)
                if (tx == x && ty == y) return true;
            return false;
        }

        public static bool IsGoblinCampfire(int x, int y) =>
            x == GoblinCampfire.X && y == GoblinCampfire.Y;

        public static bool IsRuinsPillar(int x, int y)
        {
            foreach (var (px, py) in RuinsPillars)
                if (px == x && py == y) return true;
            return false;
        }

        /// <summary>
        /// Клетка в зоне, где лес не сеется вокруг входа в подземелье
        /// (core/overworld.py:in_dungeon_clearing).
        /// </summary>
        public static bool InDungeonClearing(int x, int y)
        {
            var (dx, dy) = DungeonPos;
            return (x - dx) * (x - dx) + (y - dy) * (y - dy)
                <= DungeonClearingRadius * DungeonClearingRadius;
        }

        /// <summary>
        /// Вся расчищенная археозона вокруг входа (шире, чем зона без леса)
        /// (core/overworld.py:in_dungeon_ruins).
        /// </summary>
        public static bool InDungeonRuins(int x, int y)
        {
            var (dx, dy) = DungeonPos;
            return (x - dx) * (x - dx) + (y - dy) * (y - dy)
                <= DungeonRuinsRadius * DungeonRuinsRadius;
        }

        /// <summary>
        /// Check if (x,y) is on any road segment (including half-width).
        /// </summary>
        public static bool IsRoad(int x, int y)
        {
            foreach (var (x0, y0, x1, y1) in RoadSegments)
            {
                if (y0 == y1)
                {
                    if (Math.Min(x0, x1) <= x && x <= Math.Max(x0, x1)
                        && Math.Abs(y - y0) <= RoadHalfWidth)
                        return true;
                }
                else if (x0 == x1)
                {
                    if (Math.Min(y0, y1) <= y && y <= Math.Max(y0, y1)
                        && Math.Abs(x - x0) <= RoadHalfWidth)
                        return true;
                }
            }
            return false;
        }

        /// <summary>
        /// Biome name at (x,y), or null for village center and the goblin
        /// wilds east of the legacy map (core/overworld.py:biome_at).
        /// </summary>
        public static string? BiomeAt(int x, int y)
        {
            if (x >= LegacyMapW) return null;
            int rx = -1, ry = -1;
            for (int i = 0; i < 3; i++)
            {
                if (x >= RegionX[i] && x < RegionX[i + 1]) rx = i;
                if (y >= RegionY[i] && y < RegionY[i + 1]) ry = i;
            }
            if (rx < 0 || ry < 0) return null;
            if (rx == 1 && ry == 1) return null; // village center
            return BiomeNames.GetValueOrDefault((rx, ry));
        }

        /// <summary>
        /// City wall cells — ring around village with gates. Проём становится
        /// там, где стену пересекает дорога (включая дорогу к входу в
        /// подземелье), поэтому «большой город» остаётся проходимым.
        /// </summary>
        public static HashSet<(int, int)> CityWallCells()
        {
            var (vx, vy, vw, vh) = VillageRect;
            var (cx, cy) = VillageCenter;
            int half = CityGateWidth / 2;
            var cells = new HashSet<(int, int)>();

            for (int x = vx; x < vx + vw; x++)
            {
                if (Math.Abs(x - cx) > half)
                {
                    if (!IsRoad(x, vy)) cells.Add((x, vy));
                    if (!IsRoad(x, vy + vh - 1)) cells.Add((x, vy + vh - 1));
                }
            }
            for (int y = vy; y < vy + vh; y++)
            {
                if (Math.Abs(y - cy) > half)
                {
                    if (!IsRoad(vx, y)) cells.Add((vx, y));
                    if (!IsRoad(vx + vw - 1, y)) cells.Add((vx + vw - 1, y));
                }
            }
            return cells;
        }

        /// <summary>
        /// Вид земли в Деревне гоблинов: площадь, тропы или трава
        /// (core/overworld.py:goblin_ground_kind).
        /// </summary>
        private static string GoblinGroundKind(int x, int y)
        {
            var (cx, cy) = GoblinVillageCenter;
            // Площадь и тропы — относительно центра деревни (масштабируются
            // сами); радиус площади 6 тайлов (было 4 при карте ×1)
            if ((x - cx) * (x - cx) + (y - (cy - 1)) * (y - (cy - 1)) <= 36)
                return "goblin_plaza";
            if (y == cy - 1 || y == cy || y == cy + 1
                || x == cx - 1 || x == cx || x == cx + 1)
                return "goblin_path";
            return "goblin_grass";
        }

        /// <summary>
        /// Determine wall kind at (x,y) for rendering — parity
        /// core/overworld.py:wall_kind. Единственное отступление: город
        /// рисуется общей стеной "wall" (py различает city_wall/city_house/…,
        /// но отдельных текстур для них в C#-рендерере нет).
        /// </summary>
        public static string WallKind(int x, int y)
        {
            if (InGoblinVillage(x, y))
            {
                if (IsGoblinCampfire(x, y)) return "goblin_campfire";
                if (IsGoblinTotem(x, y)) return "goblin_totem";
                return "goblin_hut";
            }
            if (InVillage(x, y)) return "wall";
            if (InCityRuins(x, y))
            {
                if (IsCityRuinsStatue(x, y)) return "city_ruins_statue";
                return "city_ruins_wall";
            }
            if (x >= LegacyMapW) return "tree_dark";   // дикие земли гоблинов
            if (IsRuinsPillar(x, y)) return "ruins_pillar";
            string biome = BiomeAt(x, y) ?? "pine";
            if (biome == "beach")
            {
                // Полоса воды на западном краю пляжа (6 тайлов при карте ×1.5,
                // было 4), дальше — прибрежные кусты.
                return x < 6 ? "water" : "beach_tree";
            }
            return biome == "rock" ? "rock" : $"tree_{biome}";
        }

        /// <summary>
        /// Ground kind at (x,y) for rendering — parity
        /// core/overworld.py:ground_kind. Единственное отступление: город
        /// рисуется "village_floor" (py: city_plaza/city_path/city_grass —
        /// отдельных текстур в C#-рендерере нет).
        /// </summary>
        public static string GroundKind(int x, int y)
        {
            if (InGoblinVillage(x, y)) return GoblinGroundKind(x, y);
            if (InVillage(x, y)) return "village_floor";
            if (InDungeonRuins(x, y)) return "dungeon_ruins";      // «рунический пол»
            if (IsRoad(x, y)) return "road";
            if (InCityRuins(x, y)) return "city_ruins_floor";      // плиты разрушенного города
            if (x >= LegacyMapW) return "grass_dark";              // сумрачные земли гоблинов
            string? biome = BiomeAt(x, y);
            if (biome == "beach")
            {
                // Пляж: песок, у западного края — вода (стены с kind='water').
                return "beach_sand";
            }
            return biome != null ? $"grass_{biome}" : "grass_pine";
        }
    }
}
