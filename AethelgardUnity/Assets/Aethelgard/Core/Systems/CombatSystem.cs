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
        }
    
        /// <summary>Ближайший живой монстр в радиусе <paramref name="range"/>.</summary>
        public static Entity? FindNearestMonster(Player player, Dungeon map, int range = 1)
        {
            Entity? target = null;
            int bestDist = int.MaxValue;
            foreach (var m in map.Monsters)
            {
                if (!m.Alive || m.IsNpc) continue;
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
                if (m != null && m.Alive && !m.IsNpc) return m;
            }
            return null;
        }
    
        /// <summary>
        /// Один ход ближнего боя: первый удар + возможный двойной удар.
        /// Сообщения, звук и награда остаются за вызывающим кодом.
        /// </summary>
        public static AttackOutcome Attack(Player attacker, Entity target)
        {
            var outcome = new AttackOutcome { Target = target };
            var first = Rules.ResolveAttack(attacker, target);
            outcome.First = first;
    
            if (!first.Dodged && target.Alive && attacker.Alive)
                outcome.Second = Rules.TryDoubleStrike(attacker, target);
    
            outcome.Killed = !target.Alive;
            return outcome;
        }
    
        /// <summary>Атаковать ближайшего монстра в радиусе; null — цели нет.</summary>
        public static AttackOutcome? AttackNearest(Player attacker, Dungeon map, int range = 1)
        {
            var target = FindNearestMonster(attacker, map, range);
            return target == null ? null : Attack(attacker, target);
        }
    
        /// <summary>
        /// Начислить награду за убитого монстра и убрать его с карты.
        /// В MP передаётся весь отряд — XP делится 70/30 (см. <see cref="Rules"/>).
        /// После базовой награды Rules здесь же живут контентные хуки:
        /// золото элитки, гарантированный панцирь, трофеи/титулы и
        /// репутация гоблинов (Rules.cs не трогаем — его правила не меняем).
        /// </summary>
        public static void AwardKill(Player killer, Dungeon map, Entity target, int depth,
            IReadOnlyCollection<Player>? party = null)
        {
            Rules.AwardKill(killer, target, Math.Max(1, depth), party?.ToList());
            map.Monsters.Remove(target);
            AwardEliteBonus(killer, target, Math.Max(1, depth));
            AwardTrophiesAndRep(killer, target, map);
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

        private static readonly Random Rng = new();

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
