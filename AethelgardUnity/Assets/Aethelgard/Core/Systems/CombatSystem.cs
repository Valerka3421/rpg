namespace Aethelgard.Systems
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
    /// Общие боевые действия SP и MP: поиск цели, серия ударов и награда за килл.
    ///
    /// <see cref="GameController"/> и <see cref="GameCore"/> раньше имели
    /// собственные копии выбора ближайшего монстра, обработки двойного удара
    /// и выдачи награды. Правила урона остаются в <see cref="Rules"/>, а здесь —
    /// сценарии, которые одинаковы для одиночной и сетевой игры.
    /// </summary>
    public static class CombatSystem
    {
        public sealed class AttackOutcome
        {
            public Entity? Target;
            /// <summary>Первый удар (null, если цели не было).</summary>
            public Rules.AttackResult? First;
            /// <summary>Второй удар от перка double_strike, если сработал.</summary>
            public Rules.AttackResult? Second;
            public bool Killed;
            public bool Dodged => First?.Dodged == true;
            /// <summary>Щитоносец: хотя бы один удар этой атаки заблокирован.</summary>
            public bool Blocked;
            /// <summary>Стая: сколько мобов позвано первым ударом.</summary>
            public int Summoned;
        }

        /// <summary>Ближайший живой монстр в радиусе <paramref name="range"/>.</summary>
        public static Entity? FindNearestMonster(Player player, Dungeon map, int range = 1)
        {
            Entity? target = null;
            int bestDist = int.MaxValue;
            foreach (var m in map.Monsters)
            {
                if (!m.Alive || m.IsNpc) continue;
                m.EnsureChampion(); // ленивое усиление чемпиона при первом контакте
                int dist = Math.Max(Math.Abs(m.X - player.X), Math.Abs(m.Y - player.Y));
                if (dist <= range && dist < bestDist)
                {
                    bestDist = dist;
                    target = m;
                }
            }
            return target;
        }

        /// <summary>Монстр в линии взгляда игрока (для дальних атак и навыков).</summary>
        public static Entity? FindInFacing(Player player, Dungeon map, int range)
        {
            var (fdx, fdy) = player.Facing;
            if (fdx == 0 && fdy == 0) fdy = 1;
            for (int step = 1; step <= range; step++)
            {
                int x = player.X + fdx * step, y = player.Y + fdy * step;
                if (x < 0 || x >= map.W || y < 0 || y >= map.H) break;
                if (map.Tiles[y][x] == Tile.Wall) break;
                var m = map.MonsterAt(x, y);
                if (m != null && m.Alive && !m.IsNpc)
                {
                    m.EnsureChampion(); // ленивое усиление чемпиона
                    return m;
                }
            }
            return null;
        }

        /// <summary>
        /// Один ход боя: первый удар + возможный двойной удар. Здесь же живут
        /// чемпионы-модификаторы защиты цели: Щитоносец (40% полного блока,
        /// включая «воскрешение» убивающего удара) и Стая (зов 2 таких же
        /// мобов при первом ударе; map — текущая карта, опционален для
        /// обратной совместимости вызовов).
        /// Сообщения, звук и награда остаются за вызывающим кодом.
        /// </summary>
        public static AttackOutcome Attack(Player attacker, Entity target, Dungeon? map = null,
            bool ranged = false)
        {
            target.EnsureChampion(); // усиление до первого удара
            var outcome = new AttackOutcome { Target = target };
            var first = Rules.ResolveAttack(attacker, target, ranged);
            outcome.First = first;
            TryChampionBlock(target, first, outcome);

            if (!first.Dodged && target.Alive && attacker.Alive)
            {
                outcome.Second = Rules.TryDoubleStrike(attacker, target, ranged);
                if (outcome.Second != null) TryChampionBlock(target, outcome.Second, outcome);
            }

            // Стая: чемпион пережил первый удар — зовёт подкрепление.
            if (target.Alive && map != null && !target.PackCalled)
                outcome.Summoned = TryPackCall(attacker, target, map);

            outcome.Killed = !target.Alive;
            return outcome;
        }
    
        /// <summary>Атаковать ближайшего монстра в радиусе; null — цели нет.</summary>
        public static AttackOutcome? AttackNearest(Player attacker, Dungeon map, int range = 1)
        {
            var target = FindNearestMonster(attacker, map, range);
            return target == null ? null : Attack(attacker, target, map);
        }
    
        /// <summary>
        /// Начислить награду за убитого монстра и убрать его с карты.
        /// В MP передаётся весь отряд — XP делится 70/30 (см. <see cref="Rules"/>).
        /// После базовой награды Rules здесь же живут контентные хуки:
        /// золото элитки, гарантированный панцирь, трофеи/титулы,
        /// репутация гоблинов и чемпионы (#7): XP ×2 (умножение XpValue
        /// локально ДО вызова Rules), золото ×2 (зеркал-ролл той же формулы)
        /// и взрыв Бурного при смерти (Rules.cs не трогаем).
        /// </summary>
        public static void AwardKill(Player killer, Dungeon map, Entity target, int depth,
            IReadOnlyCollection<Player>? party = null)
        {
            target.EnsureChampion(); // ленивое усиление до расчёта награды
            bool champion = target.Champion != 0;
            int savedXp = target.XpValue;
            if (champion) target.XpValue = savedXp * 2; // XP ×2 — локально
            Rules.AwardKill(killer, target, Math.Max(1, depth), party?.ToList());
            if (champion) target.XpValue = savedXp;

            map.Monsters.Remove(target);
            AwardEliteBonus(killer, target, Math.Max(1, depth));
            // Чемпион: золото ×2 — зеркал-ролл той же формулы, что в Rules
            // (parity AwardEliteBonus: чемпионы дают золото всегда, даже
            // видам без золота в таблице — это их различимая награда).
            if (champion)
                killer.Gold += Rng.Next(2, 6 + Math.Max(0, depth));
            ChampionDeathBlast(killer, target, party);
            AwardTrophiesAndRep(killer, target, map);
        }

        // ── Чемпионы-модификаторы (#7): щит / вампир / взрыв / стая ──

        /// <summary>Шанс Щитоносца полностью заблокировать любой удар.</summary>
        public const double ChampionBlockChance = 0.40;

        /// <summary>Радиус взрыва Бурного при смерти.</summary>
        public const int ChampionBlastRadius = 2;

        /// <summary>Урон взрыва — 15% MaxHp каждого игрока в радиусе.</summary>
        public const int ChampionBlastPct = 15;

        /// <summary>Сколько мобов зовёт Стая при первом ударе.</summary>
        public const int ChampionPackCount = 2;

        /// <summary>Лимит «зов бесполезен»: рядом (радиус 6) уже >8 мобов.</summary>
        public const int ChampionPackLimit = 8;
        public const int ChampionPackRadius = 6;

        /// <summary>
        /// Щитоносец: 40% шанс полного блока удара. Реализация — откат урона
        /// (Alive = Hp &gt; 0, поэтому блок «воскрешает» и убивающий удар),
        /// обнуление урона в результате и снятие статуса от способности.
        /// Урон/эффекты считаются в Rules (не трогаем) — компенсация здесь.
        /// </summary>
        private static void TryChampionBlock(Entity target, Rules.AttackResult? result,
            AttackOutcome outcome)
        {
            if (result == null || result.Dodged || result.Damage <= 0) return;
            if ((target.ChampionFlags & Entity.ChampionShield) == 0) return;
            if (Rng.NextDouble() >= ChampionBlockChance) return;

            target.Hp += result.Damage; // полный откат, включая смертельный удар
            result.Damage = 0;
            if (!string.IsNullOrEmpty(result.StatusApplied))
                target.Statuses.Remove(result.StatusApplied); // статус тоже заблокирован
            result.StatusApplied = null;
            outcome.Blocked = true;
            SpawnFloat(target.X, target.Y, "Блок!",
                new Microsoft.Xna.Framework.Color(190, 190, 255));
        }

        /// <summary>
        /// Стая: спавн 2 таких же мобов на свободных клетках рядом (клон
        /// стата-в-стат чемпиона — вожак уже промасштабирован этажом).
        /// Не зовёт, если в радиусе 6 уже &gt;8 мобов; карта — та, что
        /// передана в Attack (SP: GameController, MP: AttackNearest).
        /// </summary>
        private static int TryPackCall(Player attacker, Entity champion, Dungeon map)
        {
            champion.PackCalled = true; // зов — раз за жизнь (до перезагрузки)
            if ((champion.ChampionFlags & Entity.ChampionPack) == 0) return 0;

            string key = champion.MonsterKey;
            if (string.IsNullOrEmpty(key) || MonsterData.Get(key) == null) return 0;

            int nearby = map.Monsters.Count(m => m.Alive && Math.Max(
                Math.Abs(m.X - champion.X), Math.Abs(m.Y - champion.Y)) <= ChampionPackRadius);
            if (nearby > ChampionPackLimit) return 0;

            int summoned = 0;
            foreach (var (tx, ty) in FreeAdjacentTiles(map, champion, attacker))
            {
                if (summoned >= ChampionPackCount) break;
                var clone = MonsterData.CreateEntity(key, 1);
                if (clone == null) continue;
                // «Такие же»: статы как у вожака (тот же масштаб этажа).
                clone.MaxHp = Math.Max(1, champion.MaxHp);
                clone.Hp = clone.MaxHp;
                clone.BaseMaxHp = clone.MaxHp;
                clone.Atk = Math.Max(1, champion.Atk);
                clone.BaseAtk = clone.Atk;
                clone.Df = champion.Df;
                clone.XpValue = champion.XpValue;
                clone.Passive = champion.Passive;
                clone.Flees = champion.Flees;
                clone.Ranged = champion.Ranged;
                clone.Healer = champion.Healer;
                clone.X = tx;
                clone.Y = ty;
                map.Monsters.Add(clone);
                summoned++;
            }
            return summoned;
        }

        /// <summary>До 8 свободных соседних клеток (Chebyshev 1) для спавна стаи.</summary>
        private static List<(int X, int Y)> FreeAdjacentTiles(Dungeon map, Entity center, Player attacker)
        {
            var tiles = new List<(int X, int Y)>();
            for (int dy = -1; dy <= 1; dy++)
                for (int dx = -1; dx <= 1; dx++)
                {
                    if (dx == 0 && dy == 0) continue;
                    int tx = center.X + dx, ty = center.Y + dy;
                    if (!map.IsWalkable(tx, ty)) continue;
                    if (map.MonsterAt(tx, ty) != null) continue;
                    if (tx == attacker.X && ty == attacker.Y) continue;
                    tiles.Add((tx, ty));
                }
            return tiles;
        }

        /// <summary>
        /// Бурный: при смерти — взрыв, урон каждому игроку в радиусе 2
        /// клеток = 15% его MaxHp + оранжевый флоат «ВЗРЫВ» (и «−N» над
        /// пострадавшими). Флоаты рисуют GameRenderer (desktop) по списку
        /// <see cref="FloatTexts"/>; в Unity — нет шрифтовой заготовки.
        /// </summary>
        private static void ChampionDeathBlast(Player killer, Entity target,
            IReadOnlyCollection<Player>? party)
        {
            if ((target.ChampionFlags & Entity.ChampionBlast) == 0) return;
            SpawnFloat(target.X, target.Y, "ВЗРЫВ",
                new Microsoft.Xna.Framework.Color(255, 140, 40));

            var players = party != null && party.Count > 0
                ? party : new[] { killer };
            foreach (var p in players)
            {
                if (p == null || !p.Alive || p.GodModeStat) continue;
                int dist = Math.Max(Math.Abs(p.X - target.X), Math.Abs(p.Y - target.Y));
                if (dist > ChampionBlastRadius) continue;
                int dmg = Math.Max(1, p.MaxHp * ChampionBlastPct / 100);
                p.Hp -= dmg;
                SpawnFloat(p.X, p.Y, $"-{dmg}", Config.ColDmg);
            }
        }

        /// <summary>
        /// Хук урона монстра по игроку (SP: GameController.UpdateMonsters
        /// onMelee). Вампир: чемпиона-атакующего лечит на 50% нанесённого
        /// урона. Смерть игрока не проверяем — её обрабатывает вызывающий
        /// (HandlePlayerDeath), лечение вампира на это не влияет.
        /// </summary>
        public static void OnMonsterHitPlayer(Entity attacker, Player target,
            Rules.AttackResult? result)
        {
            if (attacker == null || !attacker.Alive || result == null) return;
            if (result.Dodged || result.Damage <= 0) return;
            if ((attacker.ChampionFlags & Entity.ChampionVampire) == 0) return;
            int heal = Math.Max(1, result.Damage / 2);
            int before = attacker.Hp;
            attacker.Hp = Math.Min(attacker.MaxHp, attacker.Hp + heal);
            if (attacker.Hp > before)
                SpawnFloat(attacker.X, attacker.Y, $"+{attacker.Hp - before}",
                    new Microsoft.Xna.Framework.Color(230, 90, 110));
        }

        // ── Всплывающие тексты чемпионов (Structs.FloatText без своей
        //    прорисовки в ядре — потребляются рендерами) ──

        /// <summary>Живые флоаты: (текст, TickCount рождения) — рендер старит и убирает.</summary>
        public static readonly List<(FloatText Text, int BornTicks)> FloatTexts = new();

        /// <summary>Флоат над клеткой (координаты — центры тайлов).</summary>
        public static void SpawnFloat(int tileX, int tileY, string text,
            Microsoft.Xna.Framework.Color color)
        {
            FloatTexts.Add((new FloatText
            {
                X = tileX + 0.5f,
                Y = tileY + 0.5f,
                Text = text,
                Color = color,
                Life = 0.9f,
            }, Environment.TickCount));
        }

        /// <summary>Множитель золота элитной особи (×3 к базовой формуле).</summary>
        public const int EliteGoldMultiplier = 3;

        /// <summary>
        /// Контентные бонусы элитки (хук вместо правки Rules.AwardKill):
        /// золото ×3 от той же формулы randint(2, 5+depth) — обычные крысы и
        /// черепахи вида не дают золота вовсе (Def.Gold=false), элита даёт
        /// всегда, это её главная награда; элитная черепаха гарантированно
        /// роняет turtle_shell — источник для панцирной кирасы (шанс дропа
        /// 100%: материал нужен 1 на крафт, а сама элитка редкая, 0.06).
        /// </summary>
        private static void AwardEliteBonus(Player killer, Entity target, int depth)
        {
            if (!target.Elite) return;
            int baseRoll = Rng.Next(2, 6 + Math.Max(0, depth)); // parity Rules.AwardKill
            killer.Gold += baseRoll * EliteGoldMultiplier;
            if (target.MonsterKey == "turtle")
                killer.AddItem("turtle_shell", 1);
        }

        // ── Трофеи, титулы и репутация гоблинов ──

        private static readonly SafeRandom Rng = new();

        /// <summary>Титулы за боссов подземелья (глубины 5/10/15/20).</summary>
        private static readonly Dictionary<string, string> BossTitles = new()
        {
            ["boss_g_5"] = "Гоблинодав",
            ["boss_l_10"] = "Повелитель пещер",
            ["boss_v_15"] = "Личеглаз",
            ["boss_a_20"] = "Драконоборец",
        };

        /// <summary>Титул за рейд-босса Деревни гоблинов.</summary>
        public const string RaidBossTitle = "Королевская кровь";

        /// <summary>Трофеи за рейд-босса (3 — рейд дороже данжевого босса ×3).</summary>
        public const int RaidBossTrophies = 3;

        /// <summary>Плоская награда золотом за рейд-босса (сверх золота босса
        /// в Rules: рейд — ивент для прокачанного игрока).</summary>
        public const int RaidBossGold = 100;

        /// <summary>
        /// Трофеи и титулы: за ПЕРВОГО убитого босса каждого вида (ключ в
        /// BossTrophies — защита от повторной награды) +1 трофей и титул;
        /// рейд-босс Деревни гоблинов (тот же класс GoblinKing, ключ
        /// boss_g_5, но убит в локации goblin_village) даёт 3 трофея и титул
        /// «Королевская кровь». Хук сознательно здесь, а не в Rules.
        /// </summary>
        private static void AwardTrophiesAndRep(Player killer, Entity target, Dungeon map)
        {
            // Репутация: +1 за убитого гоблина (goblin/archer/shaman) в
            // Деревне гоблинов — пороги 10/25/50 дают скидку скупщика.
            // Король не считается: он босс, его награда — трофеи.
            if (map.LocationKey == "goblin_village" && !target.IsNpc &&
                (target.MonsterKey == "goblin" || target.MonsterKey == "archer"
                 || target.MonsterKey == "shaman"))
                killer.GoblinRep++;

            if (!target.Boss) return;

            bool raid = target.MonsterKey == "boss_g_5"
                && map.LocationKey == "goblin_village";
            if (raid)
            {
                if (killer.BossTrophies.Add("raid_goblin_king"))
                {
                    killer.Trophies += RaidBossTrophies;
                    killer.Title = RaidBossTitle;
                    killer.Gold += RaidBossGold;
                    killer.AddItem("mithril_ingot", 2); // дроп рейда: 2 мифрила
                }
                return;
            }

            // Данжевый босс: трофей и титул — один раз на вид босса.
            string bossKey = !string.IsNullOrEmpty(target.MonsterKey)
                ? target.MonsterKey : "";
            if (bossKey.Length == 0 || !killer.BossTrophies.Add(bossKey)) return;
            killer.Trophies++;
            if (BossTitles.TryGetValue(bossKey, out var title))
                killer.Title = title;
        }
    
        /// <summary>Вид снаряда по способности монстра.</summary>
        public static string ProjectileKindFor(Entity monster) => monster.Ability switch
        {
            "fireball" or "burning" => "fireball",
            "frost" => "frost",
            "lightning" => "lightning",
            _ => "arrow",
        };
    
        /// <summary>Вид снаряда по активному навыку игрока.</summary>
        public static string ProjectileKindFor(ClassData.ActiveSkill skill) => skill.Key switch
        {
            "fireball" => "fireball",
            "frost_bolt" => "frost",
            _ => "arrow",
        };
    }
}
