using System;
using System.Collections.Generic;
using System.Linq;
using Aethelgard.Data;
using Aethelgard.Entities;
using Aethelgard.World;
using Microsoft.Xna.Framework;

namespace Aethelgard.Systems
{
    /// <summary>
    /// Спутники классов (эффект summon): дух друида, слуга-нежить некроманта,
    /// орёл/волк охотника. Это настоящие сущности на карте: они двигаются,
    /// атакуют врагов, а дух дополнительно бафает игрока. Живут в
    /// <see cref="Dungeon.Companions"/>, поэтому ИИ монстров и поиск цели
    /// игрока не принимают их за врагов.
    /// </summary>
    public static class CompanionSystem
    {
        /// <summary>Интервал действий спутника (сек).</summary>
        public const float ActionInterval = 1.0f;

        private static readonly Random Rng = new();

        /// <summary>Спавн/обновление спутников на текущей карте.</summary>
        public static void Update(Player player, Dungeon map, float dt, int depth,
            Action<Entity>? onKill = null)
        {
            if (player == null || map == null) return;
            if (!player.HasCompanion)
            {
                map.Companions.Clear();
                return;
            }

            Ensure(player, map);

            foreach (var c in map.Companions.ToList())
            {
                if (!c.Alive)
                {
                    map.Companions.Remove(c);
                    continue;
                }

                c.ActionTimer -= dt;
                if (c.ActionTimer > 0) continue;
                c.ActionTimer = ActionInterval * (0.9f + (float)Rng.NextDouble() * 0.2f);

                // Дух друида: периодически бафает хозяина.
                if (c.CompanionKind == "spirit" && Rng.NextDouble() < 0.25)
                {
                    player.AddStatus("strength");
                    player.Recalc(); // +3 ATK от статуса
                }

                var target = FindTarget(map, c, 8);
                if (target == null)
                {
                    Follow(player, map, c);
                    continue;
                }

                int dist = Math.Max(Math.Abs(target.X - c.X), Math.Abs(target.Y - c.Y));
                int range = c.CompanionKind switch
                {
                    "beast" => 4,
                    "spirit" => 3,
                    _ => 1,
                };

                if (dist <= range)
                {
                    Rules.ResolveAttack(c, target, ranged: dist > 1);
                    if (!target.Alive)
                    {
                        CombatSystem.AwardKill(player, map, target, Math.Max(1, depth));
                        onKill?.Invoke(target);
                    }
                }
                else
                {
                    StepToward(map, c, target);
                }
            }
        }

        /// <summary>Некромант: не более стольких поднятых слуг одновременно.</summary>
        public const int RaiseCap = 3;

        /// <summary>
        /// Поднять убитого врага как слугу-нежить (некромант). Вызывается
        /// после AwardKill (объект цели ещё жив в памяти, но Hp ≤ 0).
        /// </summary>
        public static bool TryRaise(Player player, Dungeon map, Entity corpse)
        {
            if (player == null || map == null || corpse == null) return false;
            if (player.ClassKey != "necromancer") return false;
            if (corpse.Boss || corpse.IsNpc) return false;
            if (map.Companions.Count(c => c.Alive && c.CompanionKind == "raised") >= RaiseCap)
                return false;

            int hp = Math.Max(6, corpse.MaxHp / 2);
            int atk = Math.Max(2, corpse.Atk / 2);
            int df = Math.Max(0, corpse.Df / 2);
            var (sx, sy) = SpawnTile(map, player);

            var raised = new Entity(sx, sy, hp, hp, atk, df,
                "Восставший " + corpse.Name, corpse.Ch, corpse.Color)
            {
                IsCompanion = true,
                CompanionKind = "raised",
                MonsterKey = "companion_raised",
            };
            map.Companions.Add(raised);
            return true;
        }

        /// <summary>Создать спутника, если на карте нет живого.</summary>
        public static void Ensure(Player player, Dungeon map)
        {
            if (map.Companions.Any(c => c.Alive)) return;

            var (kind, name, ch, color) = KindFor(player);
            int hp = Math.Max(12, player.MaxHp / 2);
            int atk = Math.Max(2, player.Atk / 2 + 1);
            int df = Math.Max(0, player.Df / 2);

            var (sx, sy) = SpawnTile(map, player);
            var companion = new Entity(sx, sy, hp, hp, atk, df, name, ch, color)
            {
                IsCompanion = true,
                CompanionKind = kind,
                MonsterKey = "companion_" + kind,
            };
            map.Companions.Add(companion);
        }

        private static (string Kind, string Name, char Ch, Color Color) KindFor(Player player)
        {
            switch (player.ClassKey)
            {
                case "druid":
                case "nature":
                    return ("spirit", "Дух-спутник", 's', new Color(150, 230, 150));

                case "necromancer":
                case "dark":
                    return ("undead", "Слуга-нежить", 'z', new Color(180, 140, 230));

                case "hunter":
                {
                    bool eagle = player.Luk >= player.Agi;
                    return eagle
                        ? ("beast", "Орёл-спутник", 'e', new Color(225, 205, 140))
                        : ("beast", "Волк-спутник", 'w', new Color(175, 165, 145));
                }

                default:
                    return ("spirit", "Дух-спутник", 's', new Color(150, 230, 150));
            }
        }

        private static (int X, int Y) SpawnTile(Dungeon map, Player player)
        {
            for (int dy = -1; dy <= 1; dy++)
                for (int dx = -1; dx <= 1; dx++)
                {
                    if (dx == 0 && dy == 0) continue;
                    int x = player.X + dx, y = player.Y + dy;
                    if (!map.IsWalkable(x, y)) continue;
                    if (map.MonsterAt(x, y) != null) continue;
                    if (map.Companions.Any(c => c.Alive && c.X == x && c.Y == y)) continue;
                    return (x, y);
                }
            return (player.X, player.Y);
        }

        private static Entity? FindTarget(Dungeon map, Entity companion, int range)
        {
            Entity? best = null;
            int bestDist = int.MaxValue;
            foreach (var m in map.Monsters)
            {
                if (!m.Alive || m.IsNpc) continue;
                int dist = Math.Max(Math.Abs(m.X - companion.X), Math.Abs(m.Y - companion.Y));
                if (dist <= range && dist < bestDist)
                {
                    bestDist = dist;
                    best = m;
                }
            }
            return best;
        }

        private static void Follow(Player player, Dungeon map, Entity companion)
        {
            int dist = Math.Max(Math.Abs(player.X - companion.X), Math.Abs(player.Y - companion.Y));
            if (dist <= 2) return;

            // Отстал слишком далеко — телепортируется рядом с хозяином.
            if (dist > 12)
            {
                var (x, y) = SpawnTile(map, player);
                companion.X = x;
                companion.Y = y;
                return;
            }
            StepToward(map, companion, player);
        }

        private static void StepToward(Dungeon map, Entity mover, Entity target)
        {
            int dx = Math.Sign(target.X - mover.X);
            int dy = Math.Sign(target.Y - mover.Y);
            if (dx == 0 && dy == 0) return;

            if (TryMove(map, mover, dx, dy)) return;
            if (dx != 0 && TryMove(map, mover, dx, 0)) return;
            if (dy != 0) TryMove(map, mover, 0, dy);
        }

        private static bool TryMove(Dungeon map, Entity mover, int dx, int dy)
        {
            if (dx == 0 && dy == 0) return false;
            int nx = mover.X + dx, ny = mover.Y + dy;
            if (!map.IsWalkable(nx, ny)) return false;
            if (map.MonsterAt(nx, ny) != null) return false;
            if (map.Companions.Any(c => c != mover && c.Alive && c.X == nx && c.Y == ny))
                return false;

            mover.X = nx;
            mover.Y = ny;
            return true;
        }
    }
}
