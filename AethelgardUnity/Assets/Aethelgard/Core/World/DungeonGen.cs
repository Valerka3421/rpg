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
    /// Dungeon floor generator: rooms connected by corridors.
    /// Ported from Python core/world.py:generate_dungeon.
    ///
    /// Algorithm:
    /// 1. Place random rooms (non-overlapping)
    /// 2. Connect rooms with L-corridors
    /// 3. Place stairs down (deepest room) and up (entry)
    /// 4. Spawn monsters scaled by depth
    /// 5. Place chests with loot
    /// 6. On boss floors (5, 10, 15, 20): add boss arena + locked door
    /// </summary>
    public static class DungeonGen
    {
        /// <summary>Отдельный генератор для дропа — не влияет на карту.</summary>
        private static readonly SafeRandom DropRng = new();
    
        /// <summary>
        /// Generate a dungeon floor.
        /// </summary>
        /// <param name="depth">Floor depth (1…∞; выше 20 — «Глубины» #13,
        /// масштабирование мобов/лута продолжается). Higher = more monsters, better loot.</param>
        /// <param name="seed">Зерно. null — стабильное зерно от глубины, поэтому
        /// один и тот же этаж воспроизводим.</param>
        /// <param name="avgPlayerLevel">Средний уровень группы на карте (0 —
        /// только этаж). Подмешивается к уровню монстров, см.
        /// MonsterData.EffectiveLevel.</param>
        public static Dungeon Generate(int depth, int? seed = null, int avgPlayerLevel = 0)
        {
            var rng = new Random(seed ?? (Config.WorldSeed + depth * 7919));
            // Use full 140×70 map (was 60×40 — right half was empty).
            // Подземелья не масштабируются вместе с миром (ТЗ: «подземелья
            // НЕ трогать»): собственный размер 140×70, оверворлд ×1.5 живёт
            // в Config.MapW/MapH.
            int w = Config.DungeonMapW, h = Config.DungeonMapH;
            var d = new Dungeon(w, h) { Depth = depth };
    
            // 1. Fill with walls
            for (int y = 0; y < h; y++)
                for (int x = 0; x < w; x++)
                    d.Tiles[y][x] = Tile.Wall;
    
            // 2. Place rooms: 14-24, wider (up to 12×9)
            var rooms = new List<Room>();
            int maxRooms = rng.Next(14, 25);
            int attempts = 0;
    
            while (rooms.Count < maxRooms && attempts < 900)
            {
                attempts++;
                int rw = rng.Next(5, 13);
                int rh = rng.Next(4, 10);
                int rx = rng.Next(4, w - rw - 4);
                int ry = rng.Next(4, h - rh - 4);
    
                var room = new Room(rx, ry, rw, rh);
                if (rooms.Any(r => r.Intersects(room)))
                    continue;
    
                rooms.Add(room);
    
                // Carve room floor
                for (int y = ry; y < ry + rh; y++)
                    for (int x = rx; x < rx + rw; x++)
                        d.Tiles[y][x] = Tile.Floor;
    
                // Connect with previous room using 2-cell-wide L-corridor
                if (rooms.Count > 1)
                    CarveCorridor2Wide(d, rooms[^2], rooms[^1], rng);
            }
    
            // Store rooms for boss arena logic
            d.Rooms = rooms; // Structs.Room — единый тип комнат
    
            // (Corridors already carved during room placement via CarveCorridor2Wide)
    
            // 4. Find entry and deepest room for stairs
            var entryRoom = rooms[0];
            var deepestRoom = rooms[^1];
    
            // Stairs down (to next floor)
            d.Tiles[deepestRoom.CY][deepestRoom.CX] = Tile.Stairs;
            d.StairsPos = (deepestRoom.CX, deepestRoom.CY);
    
            // Stairs up (to previous floor) — at entry
            if (depth > 1)
            {
                d.Tiles[entryRoom.CY][entryRoom.CX] = Tile.UpStairs;
            }
            else
            {
                // Floor 1: exit to overworld
                d.Tiles[entryRoom.CY][entryRoom.CX] = Tile.Exit;
            }
    
            // 5. Boss floor: boss arena + treasury (5×5) behind a locked door.
            // Treasury contains a chest and the stairs down (parity with
            // core/world.py generate_dungeon boss complex).
            // Глубины (#13): BossKeyForDepth покрывает и ротацию боссов
            // на этажах 25/30/35/… после сюжетных 5/10/15/20.
            if (MonsterData.BossKeyForDepth(depth) != null)
            {
                PlaceBossComplex(d, deepestRoom, depth, rooms, avgPlayerLevel);
            }

            // 5b. Merchant on every 3rd floor (3, 6, 9, … including Depths 21+)
            if (Config.IsMerchantFloor(depth))
            {
                PlaceMerchant(d, rooms[0], depth);
            }

            // 5c. Quest board on boss floors (dmin=depth, dmax=depth+4)
            if (MonsterData.BossKeyForDepth(depth) != null)
            {
                PlaceQuestBoard(d, entryRoom);
            }
    
            // 6. Spawn monsters
            SpawnDungeonMonsters(d, depth, rooms, rng, avgPlayerLevel);

            // 7. Place chests
            PlaceChests(d, depth, rooms, rng);

            // 8. Кооп-механика «двойной рычаг» (#14): на этажах ≥5 с шансом
            //    25% — бонусная комната-сокровищница за запертой дверью
            //    (Tile.LockedDoor); два рычага в обычных комнатах, оба нажаты
            //    (наступить) → сервер открывает дверь и ставит 2 сундука.
            //    Боссовые этажи пропускаем: там уже есть сокровищница за
            //    дверью босса (PlaceBossComplex) — вторая запертая дверь
            //    путала бы, что открывают рычаги.
            if (depth >= 5 && MonsterData.BossKeyForDepth(depth) == null
                && rng.NextDouble() < CoopVaultChance)
            {
                PlaceCoopVault(d, depth, rooms, rng);
            }

            return d;
        }

        /// <summary>Шанс бонусной сокровищницы с двумя рычагами на этаже ≥5 (#14).</summary>
        public const double CoopVaultChance = 0.25;
    
        /// <summary>
        /// Carve a 2-cell-wide L-corridor between two rooms.
        /// Ported from Python _connect_l_corridor (2-wide version).
        /// </summary>
        private static void CarveCorridor2Wide(Dungeon d, Room a, Room b, Random rng)
        {
            int ax = a.CX, ay = a.CY;
            int bx = b.CX, by = b.CY;
            bool hFirst = rng.Next(2) == 0;
    
            if (hFirst)
            {
                CarveH2(d, ax, bx, ay);
                CarveV2(d, ay, by, bx);
            }
            else
            {
                CarveV2(d, ay, by, ax);
                CarveH2(d, ax, bx, by);
            }
        }
    
        private static void CarveH2(Dungeon d, int x0, int x1, int y)
        {
            int xmin = Math.Min(x0, x1), xmax = Math.Max(x0, x1);
            for (int x = xmin; x <= xmax; x++)
            {
                for (int dy = 0; dy <= 1; dy++)
                {
                    int yy = y + dy;
                    if (x >= 0 && x < d.W && yy >= 0 && yy < d.H)
                        d.Tiles[yy][x] = Tile.Floor;
                }
            }
        }
    
        private static void CarveV2(Dungeon d, int y0, int y1, int x)
        {
            int ymin = Math.Min(y0, y1), ymax = Math.Max(y0, y1);
            for (int y = ymin; y <= ymax; y++)
            {
                for (int dx = 0; dx <= 1; dx++)
                {
                    int xx = x + dx;
                    if (xx >= 0 && xx < d.W && y >= 0 && y < d.H)
                        d.Tiles[y][xx] = Tile.Floor;
                }
            }
        }
    
        private static void PlaceBossComplex(Dungeon d, Room arenaRoom, int depth,
            List<Room> rooms, int avgPlayerLevel = 0)
        {
            // Expand the deepest room into an arena
            int ax = Math.Max(0, arenaRoom.X - 3);
            int ay = Math.Max(0, arenaRoom.Y - 3);
            int aw = Math.Min(d.W, arenaRoom.X + arenaRoom.W + 3) - ax;
            int ah = Math.Min(d.H, arenaRoom.Y + arenaRoom.H + 3) - ay;
    
            for (int y = ay; y < ay + ah; y++)
                for (int x = ax; x < ax + aw; x++)
                    if (d.Tiles[y][x] == Tile.Wall)
                        d.Tiles[y][x] = Tile.Floor;
    
            // Treasury 5×5 to the right of the arena
            int tx = Math.Min(d.W - 7, ax + aw + 2);
            int ty = Math.Max(1, Math.Min(d.H - 7, arenaRoom.Y));
            const int tsz = 5; // TREASURY_SIZE
            for (int y = ty; y < ty + tsz; y++)
                for (int x = tx; x < tx + tsz; x++)
                    d.Tiles[y][x] = Tile.Floor;
    
            // Corridor from arena to treasury + single locked door
            int corridorY = ty + tsz / 2;
            for (int x = ax + aw; x < tx; x++)
            {
                d.Tiles[corridorY][x] = Tile.Floor;
                if (x > ax + aw) d.Tiles[corridorY + 1][x] = Tile.Floor;
            }
            int doorX = tx - 1;
            if (doorX > ax + aw && doorX < d.W)
            {
                d.Tiles[corridorY][doorX] = Tile.LockedDoor;
                d.BossDoorCells.Add((doorX, corridorY));
            }
    
            // Chest with boss loot inside the treasury
            int chestX = tx + 1, chestY = ty + 1;
            d.Tiles[chestY][chestX] = Tile.Chest;
            d.TreasuryPos = (chestX, chestY);
            var loot = new Dictionary<string, int>();
            foreach (var item in ItemData.ChestLoot(depth).Take(3))
            {
                // Сокровищница босса: снаряжение может быть аффиксно-редким
                // (шансы босса ×2: мастерский 4%, редкий 16%, в сумме 20%).
                // Ключ с «#r|m» сохраняется в сейве и не переролливается.
                string key = item;
                var def = ItemData.Get(item);
                if (def != null && ItemData.IsEquipment(def))
                {
                    int rarity = ItemData.RollAffixRarity(boss: true);
                    if (rarity > 0)
                        key = ItemData.MakeAffixKey(item, ItemData.RollRarity(), rarity);
                }
                loot[key] = loot.GetValueOrDefault(key) + 1;
            }
            loot["gold_large"] = loot.GetValueOrDefault("gold_large") + 1;
            d.ChestLoot[(chestX, chestY)] = loot;
    
            // Stairs down inside the treasury (the way onward is locked)
            int stairsX = tx + 3, stairsY = ty + 3;
            d.Tiles[stairsY][stairsX] = Tile.Stairs;
            d.StairsPos = (stairsX, stairsY);
    
            // Spawn boss in arena center (?? — страховка: сюда зовут только
            // после проверки BossKeyForDepth(depth) != null в Generate).
            string bossKey = MonsterData.BossKeyForDepth(depth) ?? "boss_g_5";
            var boss = MonsterData.CreateEntity(bossKey, depth, false, avgPlayerLevel);
            boss.X = arenaRoom.CX;
            boss.Y = arenaRoom.CY;
            d.Monsters.Add(boss);
        }
    
        private static void PlaceMerchant(Dungeon d, Room room, int depth)
        {
            // Merchant in a corner of the first room
            int mx = room.X + 1, my = room.Y + 1;
            if (d.Tiles[my][mx] != Tile.Floor) { mx = room.CX; my = room.CY; }
            var merchant = new Entity(mx, my, 10, 10, 0, 0, "Merchant", 'M',
                Config.ColMerch, 0)
            { IsNpc = true, IsMerchant = true, NpcType = "merchant" };
            d.Monsters.Add(merchant);
            // Random stock for this floor (учитывает номер реролла этажа)
            d.MerchantStock = RecipeData.MakeShopStock(depth, null, d.MerchantReroll);
        }
    
        private static void PlaceQuestBoard(Dungeon d, Room room)
        {
            int bx = room.X + room.W - 2, by = room.Y + 1;
            if (d.Tiles[by][bx] != Tile.Floor) { bx = room.X + 1; by = room.Y + 1; }
            var board = new Entity(bx, by, 1, 1, 0, 0, "Quest Board", 'B',
                new Microsoft.Xna.Framework.Color(206, 170, 96), 0)
            { IsNpc = true, NpcType = "quest_board" };
            d.Monsters.Add(board);
        }
    
        /// <summary>Шанс элитной черепахи на этаже (DungeonGen): 0.06 ≈ редкий
        /// «вау-момент» (~1 бой из 17 спавнов), источник черепашьего панциря
        /// для панцирной кирасы. Начиная с глубины 2 — на 1 этаже игрок слишком
        /// слаб для двойных статов элитки.</summary>
        public const double EliteTurtleChance = 0.06;

        private static void SpawnDungeonMonsters(Dungeon d, int depth, List<Room> rooms,
            Random rng, int avgPlayerLevel = 0)
        {
            var pool = MonsterData.PoolForDepth(depth);
            int monsterCount = Math.Min(15, 4 + depth);

            var floorCells = new List<(int, int)>();
            foreach (var room in rooms.Skip(1)) // skip entry room
            {
                for (int y = room.Y; y < room.Y + room.H; y++)
                    for (int x = room.X; x < room.X + room.W; x++)
                        if (d.Tiles[y][x] == Tile.Floor && d.MonsterAt(x, y) == null)
                            floorCells.Add((x, y));
            }

            // Shuffle and pick
            for (int i = floorCells.Count - 1; i > 0; i--)
            {
                int j = rng.Next(i + 1);
                (floorCells[i], floorCells[j]) = (floorCells[j], floorCells[i]);
            }

            int spawned = 0;
            foreach (var (x, y) in floorCells)
            {
                if (spawned >= monsterCount) break;
                var m = SpawnDungeonOrEliteTurtle(d, depth, pool, rng, x, y, avgPlayerLevel);
                if (m == null) continue; // клетку заняла элитка (не расходует слот)
                d.Monsters.Add(m);
                spawned++;
            }

            Rules.InitActionTimers(d.Monsters);
        }

        /// <summary>
        /// Монстр этажа: с шансом EliteTurtleChance (глубина ≥ 2) вместо
        /// обычного спавнится элитная черепаха (черепаха OverworldOnly и в
        /// пул этажа не попадает — поэтому отдельный ролл поверх пула).
        /// </summary>
        private static Entity? SpawnDungeonOrEliteTurtle(Dungeon d, int depth,
            string[] pool, Random rng, int x, int y, int avgPlayerLevel = 0)
        {
            if (depth >= 2 && rng.NextDouble() < EliteTurtleChance)
            {
                var elite = MonsterData.CreateEntity("turtle", depth, elite: true,
                                                     avgPlayerLevel: avgPlayerLevel);
                elite.X = x; elite.Y = y;
                d.Monsters.Add(elite);
                return null; // клетка занята элиткой — обычного моба сюда не сажаем
            }
            string key = pool[rng.Next(pool.Length)];
            return MonsterData.CreateEntity(key, depth, false, avgPlayerLevel);
        }
    
        private static void PlaceChests(Dungeon d, int depth, List<Room> rooms, Random rng)
        {
            int chestCount = Math.Min(3, 1 + depth / 5);
            var lootTable = ItemData.ChestLoot(depth);
    
            var floorCells = new List<(int, int)>();
            foreach (var room in rooms.Skip(1))
            {
                for (int y = room.Y; y < room.Y + room.H; y++)
                    for (int x = room.X; x < room.X + room.W; x++)
                        if (d.Tiles[y][x] == Tile.Floor
                            && d.MonsterAt(x, y) == null
                            && d.Tiles[y][x] != Tile.Stairs
                            && d.Tiles[y][x] != Tile.Chest)
                            floorCells.Add((x, y));
            }
    
            for (int i = floorCells.Count - 1; i > 0; i--)
            {
                int j = rng.Next(i + 1);
                (floorCells[i], floorCells[j]) = (floorCells[j], floorCells[i]);
            }
    
            for (int i = 0; i < Math.Min(chestCount, floorCells.Count); i++)
            {
                var (x, y) = floorCells[i];
                d.Tiles[y][x] = Tile.Chest;
                // Pre-generate loot
                string lootKey = lootTable[rng.Next(lootTable.Length)];
                d.Items[(x, y)] = lootKey;
            }
        }
    
        /// <summary>
        /// Бонусная сокровищница «двойной рычаг» (#14, MP): комната 5×5 за
        /// запертой дверью (Tile.LockedDoor) в свободной зоне стен, короткий
        /// коридор к ближайшему полу, два рычага в РАЗНЫХ обычных комнатах
        /// этажа. Клетки рычагов остаются Floor — активация по факту
        /// наступания (сервер, GameCore.TryMovePlayer); когда нажаты оба,
        /// сервер открывает дверь и ставит 2 сундука (VaultChests) со
        /// стандартным лутом ItemData.ChestLoot(depth) + золото.
        /// Все проверки (зона из стен, коридор, два кандидата-рычага) — до
        /// любых изменений тайлов: не собрали механику — этаж без сокровищницы.
        /// </summary>
        private static void PlaceCoopVault(Dungeon d, int depth, List<Room> rooms, Random rng)
        {
            // Кандидаты под рычаги: свободные клетки пола обычных комнат
            // (лестницы/сундуки/ресурсы/мобы/предметы исключены).
            var candidates = new List<(int RoomIdx, int X, int Y)>();
            int roomIdx = 0;
            foreach (var room in rooms.Skip(1))
            {
                for (int y = room.Y; y < room.Y + room.H; y++)
                    for (int x = room.X; x < room.X + room.W; x++)
                    {
                        if (d.Tiles[y][x] != Tile.Floor) continue;
                        if (d.MonsterAt(x, y) != null) continue;
                        if (d.Items.ContainsKey((x, y))) continue;
                        if (d.Harvestables.ContainsKey((x, y))) continue;
                        if (d.StairsPos is { } sp && sp == (x, y)) continue;
                        candidates.Add((roomIdx, x, y));
                    }
                roomIdx++;
            }

            // Перемешиваем — рычаги разбросаны по этажу.
            for (int i = candidates.Count - 1; i > 0; i--)
            {
                int j = rng.Next(i + 1);
                (candidates[i], candidates[j]) = (candidates[j], candidates[i]);
            }

            // Два рычага в РАЗНЫХ комнатах (кооперация двух игроков);
            // при нехватке — любые свободные клетки.
            var levers = new List<(int, int)>();
            var usedRooms = new HashSet<int>();
            foreach (var (ri, lx, ly) in candidates)
            {
                if (usedRooms.Contains(ri)) continue;
                levers.Add((lx, ly));
                usedRooms.Add(ri);
                if (levers.Count == 2) break;
            }
            if (levers.Count < 2)
                foreach (var (ri, lx, ly) in candidates)
                {
                    if (levers.Contains((lx, ly))) continue;
                    levers.Add((lx, ly));
                    if (levers.Count == 2) break;
                }
            if (levers.Count < 2) return;

            for (int attempt = 0; attempt < 200; attempt++)
            {
                // Зона 9×7 из чистых стен: комната 5×5 + подход под дверь.
                int vx = rng.Next(2, d.W - 9);
                int vy = rng.Next(2, d.H - 8);
                bool free = true;
                for (int y = vy - 1; y <= vy + 5 && free; y++)
                    for (int x = vx - 1; x <= vx + 6 && free; x++)
                        if (d.Tiles[y][x] != Tile.Wall) free = false;
                if (!free) continue;

                // Дверь — в средней клетке западной стены комнаты; коридор
                // на уровне двери идёт на запад до первой не-стены (≤30).
                int doorX = vx - 1, doorY = vy + 2;
                int reach = -1;
                for (int x = doorX - 1; x >= Math.Max(1, doorX - 30); x--)
                    if (d.Tiles[doorY][x] != Tile.Wall) { reach = x; break; }
                if (reach < 0) continue;

                // Комната-сокровищница 5×5 + коридор + запертая дверь.
                for (int y = vy; y < vy + 5; y++)
                    for (int x = vx; x < vx + 5; x++)
                        d.Tiles[y][x] = Tile.Floor;
                for (int x = reach + 1; x < doorX; x++)
                    d.Tiles[doorY][x] = Tile.Floor;
                d.Tiles[doorY][doorX] = Tile.LockedDoor;
                d.VaultDoor = (doorX, doorY);

                // Сундуки ставит сервер при открытии двери (обе рычага).
                d.VaultChests.Add((vx + 1, vy + 1));
                d.VaultChests.Add((vx + 3, vy + 3));

                d.Levers.AddRange(levers);
                return;
            }
            // Свободной зоны не нашлось — этаж без бонусной сокровищницы.
        }

        /// <summary>
        /// Roll loot drops when a monster is killed.
        /// Таблица MONSTER_DROPS по глифу; у босса — BOSS_DROPS + boss_key
        /// + гарантированный предмет снаряжения. Обычные «разумные» виды
        /// (Def.Gold) могут уронить снаряжение с шансом от глубины
        /// (<see cref="MonsterData.GearDropChance"/>); элита/чемпион
        /// повышают этот шанс. Хотя бы один материал падает всегда — сухой
        /// ролл по таблице больше не оставляет игрока без добычи.
        /// </summary>
        public static List<string> RollDrops(string monsterKey, char monsterCh, int depth,
            double dropBonus = 0, bool elite = false, bool champion = false)
        {
            var drops = new List<string>();
            dropBonus = Math.Max(0, dropBonus);
            int safeDepth = Math.Max(1, depth);
    
            var def = MonsterData.Get(monsterKey) ?? MonsterData.ByCh(monsterCh.ToString());
            if (def != null)
            {
                if (def.Boss && MonsterData.BossDrops.TryGetValue(def.Ch, out var bossTable))
                {
                    // BOSS_DROPS — гарантированные списки с количеством.
                    drops.AddRange(bossTable);
                    drops.Add("boss_key"); // ключ — 100% дроп с босса
                    // Босс всегда оставляет предмет экипировки (качество +1):
                    // до этого с боссов падали только материалы, и «награда
                    // за этаж» уступала нескольким сундукам.
                    if (MonsterData.RollGear(safeDepth, boss: true) is { } bossGear)
                        drops.Add(bossGear);
                    return drops;
                }

                if (MonsterData.MonsterDrops.TryGetValue(def.Ch, out var table))
                {
                    // Глубже сюжетного подземелья материалы падают чуть чаще:
                    // +0.5% за этаж (максимум +10%). До d20 поведение прежнее.
                    double depthBonus = Math.Min(Config.MonsterDepthDropBonusCap,
                        Math.Max(0, safeDepth - Config.MaxDepth)
                        * Config.MonsterDepthDropBonusPerFloor);
                    double chanceBonus = dropBonus + depthBonus;

                    foreach (var (item, chance) in table)
                        if (DropRng.NextDouble() < Math.Min(1.0, chance + chanceBonus))
                            drops.Add(item);

                    // Гарантированный материал: три строки с шансами 0.2–0.6
                    // дают «пустое» убийство в ~15–25% случаев. Один самый
                    // вероятный трофей убирает это раздражение, не раздувая
                    // экономику (дешёвые hide/bone/venison).
                    if (drops.Count == 0 && table.Length > 0)
                        drops.Add(table.OrderByDescending(t => t.Chance).First().Item);
                }
                else if (ItemData.DropTable.TryGetValue(monsterKey, out var fallback))
                {
                    foreach (var (item, chance) in fallback)
                        if (DropRng.NextDouble() < Math.Min(1.0, chance + dropBonus))
                            drops.Add(item);
                }

                // Снаряжение: только виды, которые «носят вещи» (Def.Gold).
                // Звери, слизь и нежить без сокровищ остаются источником
                // материалов; люди/гоблины/скелеты могут уронить экипировку.
                if (def.Gold
                    && DropRng.NextDouble() < MonsterData.GearDropChance(
                        safeDepth, elite, champion, dropBonus)
                    && MonsterData.RollGear(safeDepth, elite: elite) is { } gear)
                    drops.Add(gear);

                return drops;
            }
    
            // Fallback: старая таблица по ключу
            if (ItemData.DropTable.TryGetValue(monsterKey, out var oldTable))
            {
                foreach (var (item, chance) in oldTable)
                    if (DropRng.NextDouble() < Math.Min(1.0, chance + dropBonus))
                        drops.Add(item);
            }
            return drops;
        }
    }
}
