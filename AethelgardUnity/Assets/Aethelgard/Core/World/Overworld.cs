using System;
    using System.Collections.Generic;

    namespace Aethelgard.World
    {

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
    using Aethelgard.Audio;
    /// <summary>
    /// Overworld layout constants — biomes, village, goblin village, city
    /// ruins, roads, dungeon entrance.
    /// Ported from Python core/overworld.py (1:1).
    /// </summary>
    public static class Overworld
    {
        // ── Исторический размер мира. Слева от этой границы — прежние 8 биомов,
        // справа — Дикие земли гоблинов (core/overworld.py LEGACY_MAP_W/H) ──
        public const int LegacyMapW = 100;
        public const int LegacyMapH = 70;

        // ── Grid 3×3 for biome regions ──
        public static readonly int[] RegionX = { 0, 33, 66, 100 };
        public static readonly int[] RegionY = { 0, 23, 46, 70 };

        // ── Village ──
        public static readonly (int, int) VillageCenter = (50, 35);
        public static readonly (int X, int Y, int W, int H) VillageRect =
            (34, 24, 32, 21);

        // ── City wall gate ──
        public const int CityGateWidth = 3;

        // ── Живая деревня: декор и горожане (python overworld.py, 1:1) ──

        /// <summary>Дома города — сплошные стены-крыши (декорации, не интерьеры).</summary>
        public static readonly (int X, int Y, int W, int H)[] VillageHouses =
        {
            (36, 25, 5, 4), (43, 25, 6, 4), (53, 25, 6, 4), (61, 25, 4, 4),
            (36, 40, 5, 4), (44, 40, 6, 4), (54, 40, 6, 4), (61, 40, 4, 4),
        };

        public static readonly (int X, int Y) WellPos = (VillageCenter.Item1, VillageCenter.Item2 - 3);
        public static readonly (int X, int Y) ElderPos = (VillageCenter.Item1 + 2, VillageCenter.Item2);

        /// <summary>Рыночные прилавки, статуи героев и факельные столбы.</summary>
        public static readonly (int X, int Y)[] VillageStalls = { (40, 30), (58, 30) };
        public static readonly (int X, int Y)[] VillageStatues = { (46, 30) };
        public static readonly (int X, int Y)[] VillageTorches = { (42, 33), (57, 33) };

        /// <summary>Посты стражников — в самих воротах; южный — «главный».</summary>
        public static readonly (int X, int Y) GuardPos = (50, 44);
        public static readonly Dictionary<string, (int X, int Y)> CityNpcPos = new()
        {
            ["guard"] = GuardPos,
            ["blacksmith"] = (40, 32),
            ["alchemist"] = (60, 32),
            ["innkeeper"] = (48, 31),
        };

        /// <summary>Доска поручений в деревне.</summary>
        public static readonly (int X, int Y) QuestBoardVillagePos = (48, 37);

        // ── Dungeon entrance ──
        public static readonly (int, int) DungeonPos = (83, 10);
        public const int DungeonRuinsRadius = 10;   // расширенная археозона
        public const int DungeonClearingRadius = 6; // зона, где лес не сеется

        /// <summary>Сломанные колонны по периметру входа в подземелье.</summary>
        public static readonly (int X, int Y)[] RuinsPillars =
        {
            (75, 6), (91, 6), (75, 14), (91, 14),
            (73, 10), (93, 10),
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

        // ── Деревня гоблинов (восточное расширение карты) ──
        public static readonly (int X, int Y) GoblinVillageCenter = (120, 35);
        public static readonly (int X, int Y, int W, int H) GoblinVillageRect =
            (106, 24, 28, 21);
        public const string GoblinVillageTitle = "Деревня гоблинов";
        public const string GoblinWildsTitle = "Дикие земли гоблинов";

        /// <summary>
        /// Гоблинские хижины, тотемы и общий костёр. Как и дома людей, это
        /// непроходимые декорации-крыши, а не интерьеры.
        /// </summary>
        public static readonly (int X, int Y, int W, int H)[] GoblinHouses =
        {
            (108, 25, 5, 4), (116, 25, 6, 4), (126, 25, 5, 4),
            (108, 41, 5, 4), (116, 41, 6, 4), (126, 41, 5, 4),
        };
        public static readonly (int X, int Y)[] GoblinTotems = { (111, 32), (129, 32) };
        public static readonly (int X, int Y) GoblinCampfire = (120, 31);

        // ── Road segments: (x0, y0, x1, y1) ──
        public static readonly (int, int, int, int)[] RoadSegments = {
            // West: village to left edge
            (33, 35, 0, 35),
            // East: village to right edge of legacy map
            (65, 35, 99, 35),
            // North: village to top edge
            (50, 23, 50, 0),
            // South: village to bottom edge
            (50, 45, 50, 69),
            // Road to dungeon entrance
            (65, 30, 83, 30),
            (83, 30, 83, 10),
        };

        // ── Cardinal gates on map edges ──
        public static readonly Dictionary<string, (int, int)> GatePositions = new()
        {
            { "north", (50, 0) },
            { "south", (50, 69) },
            { "west", (0, 35) },
            { "east", (99, 35) },
        };

        // ── Руины древнего города в биоме 'dead' (юго-восток) ──
        // С 25% шансом при генерации мира здесь появляется сундук с базовыми
        // ресурсами. Здания — разрушенные стены, статуи — целые декорации.
        public static readonly (int X, int Y, int W, int H) CityRuinsRect =
            (75, 50, 20, 15);                       // в координатах карты
        public static readonly (int X, int Y, int W, int H)[] CityRuinsBuildings =
        {
            (77, 52, 4, 3), (82, 52, 5, 3), (88, 52, 4, 3),
            (77, 57, 5, 3), (83, 57, 6, 3),
            (78, 62, 4, 2), (84, 62, 5, 2),
        };
        public static readonly (int X, int Y)[] CityRuinsStatues = { (80, 56), (87, 56), (80, 60) };
        public static readonly (int, int, int, int)[] CityRuinsRoads =
        {
            (76, 56, 94, 56),                       // главная дорога через руины — горизонталь
            (82, 51, 82, 64),                       // вертикальная дорога
        };
        public const double CityRuinsChestChance = 0.25;
        public static readonly string[] CityRuinsBaseResources =
        {
            "wood", "stone", "ore", "hide", "berry", "mushroom",
        };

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
        /// City wall cells — ring around village with gates.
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
                    cells.Add((x, vy));
                    cells.Add((x, vy + vh - 1));
                }
            }
            for (int y = vy; y < vy + vh; y++)
            {
                if (Math.Abs(y - cy) > half)
                {
                    cells.Add((vx, y));
                    cells.Add((vx + vw - 1, y));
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
            if ((x - cx) * (x - cx) + (y - (cy - 1)) * (y - (cy - 1)) <= 16)
                return "goblin_plaza";
            if (y == 34 || y == 35 || y == 36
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
                // Полоса воды на западном краю пляжа, дальше — прибрежные кусты.
                return x < 4 ? "water" : "beach_tree";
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
