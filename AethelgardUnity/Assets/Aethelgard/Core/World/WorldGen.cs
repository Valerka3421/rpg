using System;
using System.Collections.Generic;
using Microsoft.Xna.Framework;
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
    /// World generation: overworld with biomes, villages, roads, dungeon
    /// entrance. Ported from Python core/world.py:generate_overworld (1:1).
    /// </summary>
    public static class WorldGen
    {
        // ── Ресурсы поверхности (python OVERWORLD_RESOURCES) ──
        private static readonly string[] OverworldResources =
            { "mushroom", "wood", "stone", "ore" };

        // Ягоды больше не лежат предметом на земле: их собирают с кустов
        // (core.harvest). Константы для генерации.
        private const int ResourceCount = 96;       // ресурсов по всем краям
        private const int TreeHarvestCount = 70;    // деревьев для рубки
        private const int BushCountMin = 36;        // кустов ягод
        private const int MonsterLimit = 40;        // лимит лесных мобов
        private const int GoblinMonsterCount = 14;  // мобов в Деревне гоблинов
        private const int GoblinWildsClusters = 85; // рощ в диких землях гоблинов
        private const double ForestFillChance = 0.58; // плотность заполнения рощи
        private const double WildsFillChance = 0.52;  // плотность диких земель

        // В лесу могут встретиться только эти обитатели. Гоблины и скелеты
        // убраны из лесного спавна: гоблины живут в своей деревне, скелеты —
        // в подземелье (python FOREST_MONSTERS). Список — «белый список»
        // поверхности: звери, болотная/прибрежная живность и нежить пустошей.
        private static readonly string[] ForestMonsters =
        {
            "deer", "wolf", "bear", "slime", "boar", "rat",
            "fox", "hare", "badger", "frog", "snake", "spider", "raven",
            "hedgehog", "lynx", "crab", "murloc", "turtle", "zombie",
        };

        // Кто водится в каждом лесном краю (python BIOME_MONSTERS).
        private static readonly Dictionary<string, string[]> BiomeMonsters = new()
        {
            ["pine"] = new[] { "deer", "wolf", "rat", "fox", "spider", "lynx", "hedgehog" },
            ["birch"] = new[] { "deer", "slime", "rat", "fox", "hare", "badger", "hedgehog" },
            ["rock"] = new[] { "wolf", "bear", "badger", "lynx", "spider" },
            ["autumn"] = new[] { "deer", "boar", "wolf", "fox", "badger", "hare" },
            ["swamp"] = new[] { "slime", "rat", "boar", "frog", "snake" },
            ["dark"] = new[] { "wolf", "bear", "slime", "raven", "spider" },
            ["meadow"] = new[] { "deer", "boar", "rat", "hare", "fox", "snake", "hedgehog" },
            ["dead"] = new[] { "wolf", "bear", "rat", "raven", "zombie" },
            // Пляж: водяная живность и болотные гости.
            ["beach"] = new[] { "crab", "murloc", "turtle", "frog", "snake" },
        };

        // Спавн в Деревне гоблинов: все виды гоблинов, кабаны и волки
        // (python GOBLIN_VILLAGE_MONSTERS).
        private static readonly string[] GoblinVillageMonsters =
            { "goblin", "archer", "shaman", "boar", "wolf" };

        // Сколько рощ и какого размера сеять в каждом краю
        // (python BIOME_FORESTS). Внутри круга радиуса 1..maxRadius лес
        // заполняется с шансом ForestFillChance — кластеры, а не равномерная
        // заливка по плотности.
        private static readonly Dictionary<string, (int Count, int MaxRadius)> BiomeForests = new()
        {
            ["pine"] = (55, 3), ["birch"] = (42, 2), ["rock"] = (30, 3),
            ["autumn"] = (46, 3), ["swamp"] = (36, 2), ["dark"] = (66, 3),
            ["meadow"] = (20, 2), ["dead"] = (40, 2),
            // Пляж: редкие кусты, основная полоса — песок и вода.
            ["beach"] = (8, 1),
        };

        /// <summary>
        /// Generate the overworld map (210×105, ×1.5 к историческим 140×70):
        /// деревня в центре, 8 биомов, Деревня гоблинов на востоке и вход
        /// в подземелье.
        /// Steps:
        /// 1. Fill with Floor
        /// 2. Plant forest clusters (Wall tiles) in 8 biome regions + goblin wilds
        /// 3. Build villages (people in the center, goblins in the east)
        /// 4. Carve roads (Wall → Floor)
        /// 5. Clear dungeon entrance area + pillars + stairs
        /// 6. Resources, harvestables and monsters on reachable cells
        /// 7. City ruins in the 'dead' biome + cardinal gates
        /// 8. Clean roads (remove stray Wall tiles left by steps 2-7)
        /// </summary>
        /// <param name="seed">Зерно генерации. null — Config.WorldSeed.
        /// Явное зерно делает карту воспроизводимой (тесты, повторный запуск).</param>
        public static Dungeon GenerateOverworld(int? seed = null)
        {
            var rng = new Random(seed ?? Config.WorldSeed);
            var d = new Dungeon(Config.MapW, Config.MapH);

            // Конструктор Dungeon создаёт карту из стен (это правильно для
            // подземелий), поэтому оверворлд нужно явно залить полом — иначе
            // весь мир остаётся непроходимой стеной.
            for (int y = 0; y < d.H; y++)
                for (int x = 0; x < d.W; x++)
                    d.Tiles[y][x] = Tile.Floor;

            // 1. Леса по краям карты и в новых восточных землях
            PlantForests(d, rng);
            PlantGoblinWilds(d, rng);

            // 2. Деревни: люди в центре, гоблины на востоке
            BuildVillage(d);
            BuildGoblinVillage(d);

            // 3. Дороги — после леса, поэтому они всегда проходимы
            foreach (var (x0, y0, x1, y1) in Overworld.RoadSegments)
                CarveRoad(d, x0, y0, x1, y1);

            // 4. Каменистая поляна и вход в подземелье на северо-востоке
            ClearCircle(d, Overworld.DungeonPos, Overworld.DungeonRuinsRadius);
            foreach (var (px, py) in Overworld.RuinsPillars)
                if (px >= 0 && px < d.W && py >= 0 && py < d.H)
                    d.Tiles[py][px] = Tile.Wall;
            var (ex, ey) = Overworld.DungeonPos;
            d.Tiles[ey][ex] = Tile.Stairs;
            d.StairsPos = (ex, ey);

            // 5. Гарантировать достижимость входа из деревни
            var (sx, sy) = Overworld.VillageCenter;
            var reachable = FloodFillReachable(d, (sx, sy));
            if (!reachable.Contains(Overworld.DungeonPos))
            {
                CarveRoad(d, sx, sy, ex, sy);
                CarveRoad(d, ex, sy, ex, ey);
                reachable = FloodFillReachable(d, (sx, sy));
            }

            // 6. Ресурсы по всем краям, кроме деревень
            var spots = new List<(int X, int Y)>();
            foreach (var p in reachable)
                if (!Overworld.InVillage(p.X, p.Y)
                    && !Overworld.InGoblinVillage(p.X, p.Y)
                    && (p.X, p.Y) != (ex, ey))
                    spots.Add(p);
            Shuffle(spots, rng);
            for (int i = 0; i < spots.Count && i < ResourceCount; i++)
            {
                var (rx, ry) = spots[i];
                if (!d.Items.ContainsKey((rx, ry)))
                    d.Items[(rx, ry)] =
                        OverworldResources[rng.Next(OverworldResources.Length)];
            }

            // Кусты ягод и деревья для рубки.
            ScatterHarvestables(d, rng, reachable);

            // 7. Лесные мобы. Деревни остаются безопасными зонами.
            var monsterSpots = new List<(int X, int Y)>();
            foreach (var p in spots)
            {
                if (d.MonsterAt(p.X, p.Y) != null) continue;
                // Безопасная зона: не только сам город, но и полоса вокруг стен.
                if (Overworld.InCitySafe(p.X, p.Y, Config.CitySafeMargin)) continue;
                if ((p.X - ex) * (p.X - ex) + (p.Y - ey) * (p.Y - ey) <= 9) continue;
                monsterSpots.Add(p);
            }
            Shuffle(monsterSpots, rng);
            foreach (var (mx, my) in monsterSpots)
            {
                if (d.Monsters.Count >= MonsterLimit) break;
                string? biome = Overworld.BiomeAt(mx, my);
                SpawnForestMonster(d, rng, mx, my, biome);
            }

            // 8. Деревня гоблинов: все виды гоблинов, кабаны и волки.
            SpawnGoblinVillageMonsters(d, rng, reachable, ex, ey);

            // Комната появления = центр деревни (её использует и мультиплеер)
            d.Rooms = new List<Room> { new Room(sx - 1, sy - 1, 3, 3) };

            // 9. Руины древнего города в юго-восточном биоме 'dead'.
            BuildCityRuins(d, rng);

            // 9.5. Точки интереса (POI): разрушенная башня, обелиски,
            //      тайники и алтарь — после руин города, чтобы декорации
            //      не перекрывались; стражи POI спавнятся здесь же.
            BuildPois(d, rng);

            // 10. Cardinal gates + transitions to edge locations.
            // В py переход ведёт по стороне света ('north'/…), но C#-контроллер
            // (GameController.TravelThroughGate, вне скопа) ждёт ключ локации —
            // parity VILLAGE_GATES: north→birch, east→swamp, south→meadow,
            // west→autumn.
            var gateTargets = new Dictionary<string, string>
            {
                { "north", "birch" }, { "east", "swamp" },
                { "south", "meadow" }, { "west", "autumn" },
            };
            foreach (var (side, pos) in Overworld.GatePositions)
            {
                var (gx, gy) = pos;
                if (gx >= 0 && gx < d.W && gy >= 0 && gy < d.H)
                {
                    d.Tiles[gy][gx] = Tile.Gate;
                    if (gateTargets.TryGetValue(side, out var to))
                        d.Transitions[(gx, gy)] = (to, Overworld.VillageCenter);
                }
            }

            // 11. Гарантировать, что дороги свободны от WALL-тайлов и ресурсов.
            //     Лес может быть посажен до прорубания дорог, а некоторые
            //     декорации (руины, колонны) ставятся после — случайно оставляя
            //     WALL на дороге. Игрок не должен упираться в невидимые
            //     объекты на дороге.
            CleanRoads(d);

            Rules.InitActionTimers(d.Monsters);

            return d;
        }

        /// <summary>
        /// Насыпать рощи в восьми внешних регионах, не заходя в деревню
        /// (python _plant_forests): кластеры-круги радиуса 1..maxRadius,
        /// заполненные с шансом 58%.
        /// </summary>
        private static void PlantForests(Dungeon d, Random rng)
        {
            for (int rx = 0; rx < 3; rx++)
            {
                for (int ry = 0; ry < 3; ry++)
                {
                    string? biome = Overworld.BiomeNames.GetValueOrDefault((rx, ry));
                    if (biome == null) continue;                 // центр — деревня
                    var (clusterCount, maxRadius) = BiomeForests[biome];
                    int x0 = Overworld.RegionX[rx], x1 = Overworld.RegionX[rx + 1];
                    int y0 = Overworld.RegionY[ry], y1 = Overworld.RegionY[ry + 1];
                    for (int c = 0; c < clusterCount; c++)
                    {
                        int cx = rng.Next(x0 + 1, x1 - 1);       // randint(x0+1, x1-2)
                        int cy = rng.Next(y0 + 1, y1 - 1);       // randint(y0+1, y1-2)
                        int r = rng.Next(1, maxRadius + 1);      // randint(1, maxRadius)
                        for (int yy = cy - r; yy <= cy + r; yy++)
                        {
                            for (int xx = cx - r; xx <= cx + r; xx++)
                            {
                                if (xx < 0 || xx >= d.W || yy < 0 || yy >= d.H) continue;
                                if ((xx - cx) * (xx - cx) + (yy - cy) * (yy - cy) > r * r)
                                    continue;
                                if (Overworld.InVillage(xx, yy) || Overworld.IsRoad(xx, yy))
                                    continue;
                                if (Overworld.InDungeonClearing(xx, yy)) continue;
                                if (rng.NextDouble() < ForestFillChance)
                                    d.Tiles[yy][xx] = Tile.Wall;
                            }
                        }
                    }
                }
            }
        }

        /// <summary>
        /// Лес вокруг Деревни гоблинов — только восточная часть карты
        /// (python _plant_goblin_wilds).
        /// </summary>
        private static void PlantGoblinWilds(Dungeon d, Random rng)
        {
            for (int c = 0; c < GoblinWildsClusters; c++)
            {
                int cx = rng.Next(Overworld.LegacyMapW + 1, d.W - 1); // randint(151, W-2)
                int cy = rng.Next(1, d.H - 1);                        // randint(1, H-2)
                int r = rng.Next(1, 4);
                for (int yy = cy - r; yy <= cy + r; yy++)
                {
                    for (int xx = cx - r; xx <= cx + r; xx++)
                    {
                        if (xx < 0 || xx >= d.W || yy < 0 || yy >= d.H) continue;
                        if ((xx - cx) * (xx - cx) + (yy - cy) * (yy - cy) > r * r)
                            continue;
                        if (Overworld.InGoblinVillage(xx, yy) || Overworld.IsRoad(xx, yy))
                            continue;
                        if (rng.NextDouble() < WildsFillChance)
                            d.Tiles[yy][xx] = Tile.Wall;
                    }
                }
            }
        }

        /// <summary>
        /// Дома, городская стена, колодец и декор живой деревни
        /// (python _build_village).
        /// </summary>
        private static void BuildVillage(Dungeon d)
        {
            // Дома и особые постройки «живого города» (кузня, таверна,
            // лаборатория, лавка, ратуша, казарма, жилые дома) — те же
            // таблицы CityDefs.CityBuildings, что и у карты-локации
            // (Locations.GenerateVillage): единообразие 1:1.
            Locations.BuildCityBuildings(d);
            // Городская стена: кольцо с воротами на четырёх дорогах.
            foreach (var (wx, wy) in Overworld.CityWallCells())
                if (wx >= 0 && wx < d.W && wy >= 0 && wy < d.H)
                    d.Tiles[wy][wx] = Tile.Wall;
            var (wellX, wellY) = Overworld.WellPos;
            if (wellX >= 0 && wellX < d.W && wellY >= 0 && wellY < d.H)
                d.Tiles[wellY][wellX] = Tile.Wall;
            foreach (var (sx, sy) in Overworld.VillageStalls) d.Tiles[sy][sx] = Tile.Wall;
            foreach (var (sx, sy) in Overworld.VillageStatues) d.Tiles[sy][sx] = Tile.Wall;
            foreach (var (tx, ty) in Overworld.VillageTorches) d.Tiles[ty][tx] = Tile.Wall;
        }

        /// <summary>
        /// Хижины, тотемы и костёр гоблинов. Дороги прорубаются после
        /// (python _build_goblin_village).
        /// </summary>
        private static void BuildGoblinVillage(Dungeon d)
        {
            foreach (var (hx, hy, hw, hh) in Overworld.GoblinHouses)
                for (int yy = hy; yy < hy + hh; yy++)
                    for (int xx = hx; xx < hx + hw; xx++)
                        if (xx >= 0 && xx < d.W && yy >= 0 && yy < d.H)
                            d.Tiles[yy][xx] = Tile.Wall;
            var (cx, cy) = Overworld.GoblinCampfire;
            d.Tiles[cy][cx] = Tile.Wall;
            foreach (var (tx, ty) in Overworld.GoblinTotems)
                d.Tiles[ty][tx] = Tile.Wall;
        }

        /// <summary>
        /// Руины древнего города: разрушенные здания, статуи, заросшие дороги
        /// (python _build_city_ruins). С 25% шансом в центре руин появляется
        /// сундук (Tile.CHEST) с базовыми ресурсами — 3 вида по 3–8 штук.
        /// Сундук открывается по «E», как обычно.
        /// </summary>
        private static void BuildCityRuins(Dungeon d, Random rng)
        {
            foreach (var (bx, by, bw, bh) in Overworld.CityRuinsBuildings)
                for (int yy = by; yy < by + bh; yy++)
                    for (int xx = bx; xx < bx + bw; xx++)
                        if (xx >= 0 && xx < d.W && yy >= 0 && yy < d.H)
                            d.Tiles[yy][xx] = Tile.Wall;
            foreach (var (sx, sy) in Overworld.CityRuinsStatues)
                if (sx >= 0 && sx < d.W && sy >= 0 && sy < d.H)
                    d.Tiles[sy][sx] = Tile.Wall;
            foreach (var (x0, y0, x1, y1) in Overworld.CityRuinsRoads)
                CarveRoad(d, x0, y0, x1, y1);
            // 25% шанс сундука с базовыми ресурсами в центре руин.
            if (rng.NextDouble() < Overworld.CityRuinsChestChance)
            {
                var (rx, ry, rw, rh) = Overworld.CityRuinsRect;
                int cx = rx + rw / 2;
                int cy = ry + rh / 2;
                if (cx >= 0 && cx < d.W && cy >= 0 && cy < d.H
                    && d.Tiles[cy][cx] == Tile.Floor)
                {
                    d.Tiles[cy][cx] = Tile.Chest;
                    var loot = new Dictionary<string, int>();
                    for (int i = 0; i < 3; i++)
                    {
                        string key = Overworld.CityRuinsBaseResources[
                            rng.Next(Overworld.CityRuinsBaseResources.Length)];
                        loot[key] = rng.Next(3, 9); // randint(3, 8): вид выбирается заново
                    }
                    d.ChestLoot[(cx, cy)] = loot;
                }
            }
        }

        // ── POI: точки интереса оверворлда (константы — Overworld.Poi*) ──

        /// <summary>Лут сундука разрушенной башни: редкие находки
        /// (ключи есть в ItemData).</summary>
        private static readonly Dictionary<string, int> PoiTowerLoot = new()
        {
            ["gold_large"] = 1,
            ["mana_crystal_large"] = 1,
            ["magic_powder"] = 2,
        };

        /// <summary>Лут двух сундуках алтаря (первый/второй).</summary>
        private static readonly (string Item, int Count)[][] PoiAltarLoot =
        {
            new[] { ("gold_medium", 2), ("potion_l", 1) },
            new[] { ("iron_ingot", 2), ("berry", 4) },
        };

        /// <summary>
        /// Точки интереса: разрушенная башня (сундук + скелеты-стражи),
        /// обелиски с записками lore_note_4, тайники treasure_cache и
        /// алтарь с двумя сундуками и гоблинами-стражами. Позиции заданы
        /// константами Overworld.Poi* — вне дорог/деревень/гоблинов/руин;
        /// площадки вокруг чистятся, достижимость гарантируется дорогой
        /// (как для входа в подземелье).
        /// </summary>
        private static void BuildPois(Dungeon d, Random rng)
        {
            var poiCells = new HashSet<(int X, int Y)>();

            // Разрушенная башня: стены 6×6 с входом-проёмом с юга.
            var (tx, ty, tw, th) = Overworld.PoiTowerRect;
            ClearCircle(d, (tx + tw / 2, ty + th / 2), 6);
            for (int yy = ty; yy < ty + th; yy++)
                for (int xx = tx; xx < tx + tw; xx++)
                {
                    bool perimeter = xx == tx || xx == tx + tw - 1
                        || yy == ty || yy == ty + th - 1;
                    d.Tiles[yy][xx] = perimeter && (xx, yy) != Overworld.PoiTowerGate
                        ? Tile.Wall : Tile.Floor;
                }
            var (tcx, tcy) = Overworld.PoiTowerChest;
            d.Tiles[tcy][tcx] = Tile.Chest;
            d.ChestLoot[(tcx, tcy)] = new Dictionary<string, int>(PoiTowerLoot);
            poiCells.Add((tcx, tcy));
            poiCells.UnionWith(Overworld.PoiTowerGuards);

            // Обелиски древнего города: стела-декор + записки lore_note_4.
            foreach (var (ox, oy) in Overworld.PoiObelisks)
            {
                ClearCircle(d, (ox, oy), 3);
                d.Tiles[oy][ox] = Tile.Wall;
                poiCells.Add((ox, oy));
                foreach (var (ndx, ndy) in Overworld.PoiObeliskNoteOffsets)
                {
                    int nx = ox + ndx, ny = oy + ndy;
                    if (nx <= 0 || nx >= d.W || ny <= 0 || ny >= d.H) continue;
                    if (d.Tiles[ny][nx] != Tile.Floor) continue;
                    d.Items.Remove((nx, ny));
                    d.Harvestables.Remove((nx, ny));
                    d.Items[(nx, ny)] = "lore_note_4";
                }
            }

            // Тайники: 5 предметов treasure_cache по кругу от скрытой точки.
            foreach (var (cxp, cyp) in Overworld.PoiCaches)
            {
                ClearCircle(d, (cxp, cyp), 3);
                poiCells.Add((cxp, cyp));
                foreach (var (odx, ody) in Overworld.PoiCacheOffsets)
                {
                    int px = cxp + odx, py = cyp + ody;
                    if (px <= 0 || px >= d.W || py <= 0 || py >= d.H) continue;
                    if (d.Tiles[py][px] != Tile.Floor) continue;
                    d.Items.Remove((px, py));
                    d.Harvestables.Remove((px, py));
                    d.Items[(px, py)] = "treasure_cache";
                }
            }

            // Алтарь: стела с угловыми столбами 3×3, два сундука рядом.
            var (ax, ay) = Overworld.PoiAltar;
            ClearCircle(d, (ax, ay), 5);
            d.Tiles[ay][ax] = Tile.Wall;
            foreach (var (dxp, dyp) in new[] { (-1, -1), (1, -1), (-1, 1), (1, 1) })
                d.Tiles[ay + dyp][ax + dxp] = Tile.Wall;
            poiCells.Add((ax, ay));
            for (int i = 0; i < Overworld.PoiAltarChests.Length; i++)
            {
                var (chx, chy) = Overworld.PoiAltarChests[i];
                d.Tiles[chy][chx] = Tile.Chest;
                var loot = new Dictionary<string, int>();
                foreach (var (item, count) in PoiAltarLoot[i])
                    loot[item] = count;
                d.ChestLoot[(chx, chy)] = loot;
                poiCells.Add((chx, chy));
            }
            poiCells.UnionWith(Overworld.PoiAltarGuards);

            // Свободные клетки POI: убрать предметы/кусты и случайных лесных
            // мобов, чтобы не перекрывали декорации и стражей.
            foreach (var (px, py) in poiCells)
            {
                d.Items.Remove((px, py));
                d.Harvestables.Remove((px, py));
            }
            d.Monsters.RemoveAll(m => poiCells.Contains((m.X, m.Y)));

            // Стражи: три скелета у башни и три гоблина у алтаря.
            foreach (var (gx, gy) in Overworld.PoiTowerGuards)
                SpawnPoiGuard(d, gx, gy, "skeleton");
            foreach (var (gx, gy) in Overworld.PoiAltarGuards)
                SpawnPoiGuard(d, gx, gy, "goblin");

            // Гарантия достижимости POI из деревни (как для входа в подземелье).
            var (sx, sy) = Overworld.VillageCenter;
            var reachable = FloodFillReachable(d, (sx, sy));
            var anchors = new List<(int X, int Y)> { Overworld.PoiTowerGate };
            foreach (var (ox, oy) in Overworld.PoiObelisks) anchors.Add((ox, oy));
            foreach (var (cxp, cyp) in Overworld.PoiCaches) anchors.Add((cxp, cyp));
            anchors.Add(Overworld.PoiAltar);
            foreach (var (px, py) in anchors)
            {
                if (reachable.Contains((px, py))) continue;
                CarveRoad(d, sx, sy, px, py);
                reachable = FloodFillReachable(d, (sx, sy));
            }
        }

        /// <summary>Страж POI (скелет у башни, гоблин у алтаря): клетка
        /// очищается до пола, моб спавнится как обычный лесной.</summary>
        private static void SpawnPoiGuard(Dungeon d, int x, int y, string key)
        {
            if (x <= 0 || x >= d.W || y <= 0 || y >= d.H) return;
            if (!MonsterData.All.ContainsKey(key)) return;
            if (d.Tiles[y][x] == Tile.Wall) d.Tiles[y][x] = Tile.Floor;
            var m = MonsterData.CreateEntity(key, 1);
            m.X = x;
            m.Y = y;
            d.Monsters.Add(m);
        }

        /// <summary>
        /// Деревья для рубки и кусты ягод на поверхности
        /// (python _scatter_harvestables).
        /// </summary>
        private static void ScatterHarvestables(Dungeon d, Random rng,
            HashSet<(int X, int Y)> reachable)
        {
            // Деревья: выбираем существующие лесные стены, чтобы текстура и
            // проходимость остались прежними.
            var treeSpots = new List<(int X, int Y)>();
            foreach (var (x, y) in reachable)
            {
                foreach (var (nx, ny) in new[] { (x + 1, y), (x - 1, y), (x, y + 1), (x, y - 1) })
                {
                    if (nx < 0 || nx >= d.W || ny < 0 || ny >= d.H) continue;
                    if (d.Tiles[ny][nx] != Tile.Wall) continue;
                    string kind = Overworld.WallKind(nx, ny);
                    if (kind == "rock")
                        treeSpots.Add((nx, ny));
                    else if (kind.StartsWith("tree", StringComparison.Ordinal))
                        treeSpots.Add((nx, ny));
                }
            }
            Shuffle(treeSpots, rng);
            for (int i = 0; i < treeSpots.Count && i < TreeHarvestCount; i++)
            {
                var pos = treeSpots[i];
                if (!d.Harvestables.ContainsKey(pos))
                {
                    string wallKind = Overworld.WallKind(pos.X, pos.Y);
                    bool ore = Overworld.InDungeonRuins(pos.X, pos.Y) || wallKind == "rock";
                    d.Harvestables[pos] = HarvestSystem.MakeHarvestable(ore ? "ore" : "tree");
                }
            }

            // Кусты ягод — на открытой траве, подальше от деревень и дорог.
            var bushSpots = new List<(int X, int Y)>();
            foreach (var p in reachable)
            {
                if (d.Tiles[p.Y][p.X] != Tile.Floor) continue;
                if (Overworld.InVillage(p.X, p.Y) || Overworld.InGoblinVillage(p.X, p.Y))
                    continue;
                if (Overworld.IsRoad(p.X, p.Y) || Overworld.InDungeonRuins(p.X, p.Y))
                    continue;
                if (d.Items.ContainsKey(p) || d.Harvestables.ContainsKey(p)) continue;
                if ((p.X, p.Y) == Overworld.DungeonPos) continue;
                bushSpots.Add(p);
            }
            Shuffle(bushSpots, rng);
            for (int i = 0; i < bushSpots.Count && i < BushCountMin; i++)
                d.Harvestables[bushSpots[i]] = HarvestSystem.MakeHarvestable("bush");
        }

        /// <summary>
        /// Лесной моб вида key в клетке (x, y). Статы, имя, глиф, цвет и
        /// способности берутся из классов видов через фабрику
        /// MonsterData/MonsterFactory (parity MONSTERS[key] при depth = 1).
        /// elite=true — элитная особь (статы ×2, золото ×3).
        /// </summary>
        private static void SpawnMonster(Dungeon d, int x, int y, string key, bool elite = false)
        {
            if (!MonsterData.All.ContainsKey(key)) return;
            var m = MonsterData.CreateEntity(key, 1, elite);
            m.X = x;
            m.Y = y;
            d.Monsters.Add(m);
        }

        /// <summary>Шанс элитной крысы на оверворлде (0.06 — как в Locations.
        /// SpawnMonsters: редкий «вожак стаи» ради трофейного золота).</summary>
        private const double EliteRatChance = 0.06;

        /// <summary>
        /// Выбор вида лесного моба по биому (python: пул BIOME_MONSTERS,
        /// пересечённый с FOREST_MONSTERS; для диких земель — весь
        /// FOREST_MONSTERS). Крыса с шансом 0.06 спавнится элиткой.
        /// </summary>
        private static void SpawnForestMonster(Dungeon d, Random rng, int x, int y,
            string? biome)
        {
            string[] basePool = biome != null && BiomeMonsters.TryGetValue(biome, out var pool)
                ? pool : ForestMonsters;
            var candidates = basePool
                .Where(k => MonsterData.All.ContainsKey(k) && ForestMonsters.Contains(k))
                .ToArray();
            if (candidates.Length == 0)
                candidates = ForestMonsters
                    .Where(k => MonsterData.All.ContainsKey(k))
                    .ToArray();
            string key = candidates[rng.Next(candidates.Length)];
            bool elite = key == "rat" && rng.NextDouble() < EliteRatChance;
            SpawnMonster(d, x, y, key, elite);
        }

        /// <summary>
        /// Деревня гоблинов: сначала по одному гоблину каждого вида, дальше —
        /// случайные из пула GOBLIN_VILLAGE_MONSTERS (python, шаг 8).
        /// </summary>
        private static void SpawnGoblinVillageMonsters(Dungeon d, Random rng,
            HashSet<(int X, int Y)> reachable, int ex, int ey)
        {
            var (gx, gy) = Overworld.GoblinVillageCenter;
            var goblinSpots = new List<(int X, int Y)>();
            foreach (var p in reachable)
            {
                if (!Overworld.InGoblinVillage(p.X, p.Y)) continue;
                if ((p.X, p.Y) == (ex, ey)) continue;
                if (d.MonsterAt(p.X, p.Y) != null) continue;
                if ((p.X - gx) * (p.X - gx) + (p.Y - gy) * (p.Y - gy) <= 4) continue;
                if (Overworld.IsGoblinTotem(p.X, p.Y)
                    || Overworld.IsGoblinCampfire(p.X, p.Y)) continue;
                goblinSpots.Add(p);
            }
            Shuffle(goblinSpots, rng);
            // Сначала гарантируем по одному гоблину каждого вида.
            var guaranteed = new[] { "goblin", "archer", "shaman" }
                .Where(k => MonsterData.All.ContainsKey(k))
                .ToArray();
            var pool = GoblinVillageMonsters
                .Where(k => MonsterData.All.ContainsKey(k))
                .ToArray();
            for (int i = 0; i < goblinSpots.Count && i < GoblinMonsterCount; i++)
            {
                string key = i < guaranteed.Length
                    ? guaranteed[i]
                    : pool[rng.Next(pool.Length)];
                SpawnMonster(d, goblinSpots[i].X, goblinSpots[i].Y, key);
            }
        }

        /// <summary>
        /// Flood fill от точки появления по проходимым тайлам
        /// (python _flood_fill_reachable): стены и запертые двери блокируют.
        /// </summary>
        private static HashSet<(int X, int Y)> FloodFillReachable(Dungeon d,
            (int X, int Y) start)
        {
            var seen = new HashSet<(int X, int Y)> { start };
            var queue = new Queue<(int X, int Y)>();
            queue.Enqueue(start);
            while (queue.Count > 0)
            {
                var (cx, cy) = queue.Dequeue();
                foreach (var (dx, dy) in new[] { (1, 0), (-1, 0), (0, 1), (0, -1) })
                {
                    int nx = cx + dx, ny = cy + dy;
                    if (nx < 0 || nx >= d.W || ny < 0 || ny >= d.H) continue;
                    if (seen.Contains((nx, ny))) continue;
                    if (d.Tiles[ny][nx] == Tile.Wall
                        || d.Tiles[ny][nx] == Tile.LockedDoor) continue;
                    seen.Add((nx, ny));
                    queue.Enqueue((nx, ny));
                }
            }
            return seen;
        }

        /// <summary>Тасование Фишера—Йетса (parity random.shuffle).</summary>
        private static void Shuffle<T>(List<T> list, Random rng)
        {
            for (int i = list.Count - 1; i > 0; i--)
            {
                int j = rng.Next(i + 1);
                (list[i], list[j]) = (list[j], list[i]);
            }
        }

        /// <summary>
        /// Прорубить прямую дорогу в лесу (лес уже расставлен)
        /// (python _carve_road).
        /// </summary>
        private static void CarveRoad(Dungeon d, int x0, int y0, int x1, int y1)
        {
            int half = Overworld.RoadHalfWidth;
            if (y0 == y1)
            {
                int xmin = Math.Min(x0, x1), xmax = Math.Max(x0, x1);
                for (int x = xmin; x <= xmax; x++)
                    for (int y = y0 - half; y <= y0 + half; y++)
                        if (x >= 0 && x < d.W && y >= 0 && y < d.H)
                            d.Tiles[y][x] = Tile.Floor;
            }
            else if (x0 == x1)
            {
                int ymin = Math.Min(y0, y1), ymax = Math.Max(y0, y1);
                for (int y = ymin; y <= ymax; y++)
                    for (int x = x0 - half; x <= x0 + half; x++)
                        if (x >= 0 && x < d.W && y >= 0 && y < d.H)
                            d.Tiles[y][x] = Tile.Floor;
            }
        }

        /// <summary>Каменистая поляна вокруг центра (python _clear_circle).</summary>
        private static void ClearCircle(Dungeon d, (int, int) center, int radius)
        {
            var (cx, cy) = center;
            for (int y = Math.Max(0, cy - radius); y <= Math.Min(d.H - 1, cy + radius); y++)
            {
                for (int x = Math.Max(0, cx - radius); x <= Math.Min(d.W - 1, cx + radius); x++)
                {
                    if ((x - cx) * (x - cx) + (y - cy) * (y - cy) <= radius * radius)
                        d.Tiles[y][x] = Tile.Floor;
                }
            }
        }

        /// <summary>
        /// Remove stray Wall tiles and items from road cells
        /// (python generate_overworld, шаг 11).
        /// Fixes "invisible blockers on road" bug.
        /// </summary>
        private static void CleanRoads(Dungeon d)
        {
            foreach (var (x0, y0, x1, y1) in Overworld.RoadSegments)
            {
                if (y0 == y1)
                {
                    for (int x = Math.Min(x0, x1); x <= Math.Max(x0, x1); x++)
                        for (int y = y0 - Overworld.RoadHalfWidth;
                             y <= y0 + Overworld.RoadHalfWidth; y++)
                            CleanCell(d, x, y);
                }
                else if (x0 == x1)
                {
                    for (int y = Math.Min(y0, y1); y <= Math.Max(y0, y1); y++)
                        for (int x = x0 - Overworld.RoadHalfWidth;
                             x <= x0 + Overworld.RoadHalfWidth; x++)
                            CleanCell(d, x, y);
                }
            }
        }

        private static void CleanCell(Dungeon d, int x, int y)
        {
            if (x < 0 || x >= d.W || y < 0 || y >= d.H) return;
            if (d.Tiles[y][x] == Tile.Wall)
                d.Tiles[y][x] = Tile.Floor;
            d.Harvestables.Remove((x, y));
            d.Items.Remove((x, y));
        }

        /// <summary>
        /// Compute field of view from (px,py) with given radius.
        /// Simple shadowcasting — returns set of visible (x,y).
        /// </summary>
        public static HashSet<(int, int)> ComputeFov(Dungeon d, int px, int py, int radius)
        {
            var visible = new HashSet<(int, int)> { (px, py) };

            // Simple ray-cast FOV: 8 octants
            for (int angle = 0; angle < 360; angle += 3)
            {
                double rad = angle * Math.PI / 180.0;
                double dx = Math.Cos(rad), dy = Math.Sin(rad);
                double x = px, y = py;

                for (int step = 0; step < radius; step++)
                {
                    x += dx;
                    y += dy;
                    int ix = (int)Math.Round(x);
                    int iy = (int)Math.Round(y);

                    if (ix < 0 || ix >= d.W || iy < 0 || iy >= d.H) break;
                    visible.Add((ix, iy));

                    if (d.Tiles[iy][ix] == Tile.Wall) break;
                }
            }
            return visible;
        }
    }
}
