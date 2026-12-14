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

    /// <summary>
    /// Quests and the quest board — full parity with
    /// Python core/data/quests.py. Данные перенесены из data/quests.json
    /// в QuestDefs.cs.
    /// </summary>
    public static partial class QuestData
    {
        public static readonly Dictionary<string, Def> Quests = new(QuestDefs.Quests);

        // ── Ежедневные квесты ──
        // Обновляются раз в реальные сутки (QuestLog.RefreshDailies). Ключи
        // стабильные, поэтому прогресс/награда сбрасываются сменой даты.
        public static readonly Dictionary<string, Def> DailyQuests = new()
        {
            ["daily_kill_5"] = new Def
            {
                Key = "daily_kill_5", Name = "Пять убийств",
                Desc = "Убей 5 любых монстров за сегодня.",
                Type = "kill", Target = "any_monster", Count = 5,
                RewardGold = 50, RewardXp = 40, Giver = "none",
            },
            ["daily_collect_mana"] = new Def
            {
                Key = "daily_collect_mana", Name = "Собирай ману",
                Desc = "Собери 3 кристалла маны за сегодня.",
                Type = "collect", Target = "mana_crystal", Count = 3,
                RewardGold = 60, RewardXp = 50, Giver = "none",
            },
            ["daily_raid_gob"] = new Def
            {
                Key = "daily_raid_gob", Name = "Рейд на гоблинов",
                Desc = "Убей 20 гоблинов, аркеров или шаманов.",
                Type = "kill", Target = "goblin|archer|shaman", Count = 20,
                RewardGold = 80, RewardXp = 60, Giver = "elder",
            },
        };

        /// <summary>Ключи ежедневных квестов (для сброса/выдачи на доске).</summary>
        public static readonly string[] DailyQuestKeys =
            { "daily_kill_5", "daily_collect_mana", "daily_raid_gob" };

        static QuestData()
        {
            foreach (var kv in DailyQuests) Quests[kv.Key] = kv.Value;
        }
    
        public class Def
        {
            public string Key = "";
            public string Name = "";
            public string Desc = "";
            public string Type = "";       // kill / collect / reach / craft
            public string Target = "";
            /// <summary>
            /// Collect-цель из НЕСКОЛЬКИХ разных предметов (квест «Эхо руин»:
            /// три записки). Пусто — обычный collect по Target. Заполняется
            /// только у статических квестов; Generated не использует.
            /// </summary>
            public string[] MultiTargets = Array.Empty<string>();
            public int Count = 1;
            public int RewardGold;
            public int RewardXp;
            public Dictionary<string, int> RewardItems = new();
            public string? Giver;
            public int DepthMin;
            public int DepthMax;
            public bool Generated;
        }
    
        public static readonly Dictionary<int, string> BoardBossFloors = new()
        {
            [5] = "G", [10] = "L", [15] = "V", [20] = "A",
        };

        // ── Контракты ремесленника (доска заказов, тип contract) ──
        // Пул предметов доставки: ингредиенты и материалы ремёсел.
        public static readonly string[] ContractItems =
            { "steel_ingot", "hide", "potion_m", "mana_crystal", "wood" };
    
        public static Def? Get(string? key) =>
            string.IsNullOrEmpty(key) ? null : Quests.GetValueOrDefault(key);
    
        public static List<string> QuestsByGiver(string giver) =>
            Quests.Where(kv => kv.Value.Giver == giver).Select(kv => kv.Key).ToList();
    
        private static List<string> BoardMonstersFor(int dmin, int dmax)
        {
            // Боссы — только через ветку «Охота» (своя награда). Иначе на
            // глубоких этажах fallback-пул возвращал боссов как обычных
            // мобов и доска предлагала «убить лича» за копейки.
            var res = MonsterData.All
                .Where(kv => !kv.Value.Boss && !kv.Value.OverworldOnly
                             && kv.Value.MinDepth >= dmin && kv.Value.MinDepth <= dmax)
                .Select(kv => kv.Key).ToList();
            if (res.Count == 0 && dmax > 0)
                res = MonsterData.All
                    .Where(kv => !kv.Value.Boss && !kv.Value.OverworldOnly
                                 && kv.Value.MinDepth <= dmax)
                    .Select(kv => kv.Key).ToList();
            return res;
        }
    
        private static List<string> BoardCollectTargets(int dmin, int dmax)
        {
            var chars = new HashSet<string>();
            foreach (var k in BoardMonstersFor(dmin, dmax))
                if (MonsterData.All.TryGetValue(k, out var m)) chars.Add(m.Ch);
            var targets = new HashSet<string>();
            foreach (var ch in chars)
            {
                if (!MonsterData.MonsterDrops.TryGetValue(ch, out var drops)) continue;
                foreach (var (itemKey, _) in drops)
                {
                    var (baseKey, _) = ItemData.ParseItemKey(itemKey);
                    if (ItemData.Get(baseKey)?.Type == "material" && baseKey != null)
                        targets.Add(baseKey);
                }
            }
            return targets.OrderBy(x => x, StringComparer.Ordinal).ToList();
        }
    
        /// <summary>Первый этаж-босс ≥ depth (5, 10, 15, 20, 25…).</summary>
        private static int BossFloorAtOrAfter(int depth)
        {
            int bd = ((Math.Max(0, depth) + 4) / 5) * 5;
            return Math.Max(5, bd);
        }

        /// <summary>
        /// Доплата XP за контракты глубже сюжетного подземелья. Базовая
        /// формула растёт линейно от dmin и к 30–45 этажу давала лишь
        /// несколько процентов уровня; +60 XP за этаж держит награду
        /// осмысленной. Этажи 1..20 не меняются (бонус = 0).
        /// </summary>
        public static int DepthXpBonus(int depth)
        {
            int d = Math.Max(0, depth);
            return d <= Config.MaxDepth ? 0 : (d - Config.MaxDepth) * Config.DeepQuestXpPerFloor;
        }

        private static Def MakeBoardQuest(int dmin, int dmax, int seed)
        {
            var r = new Random(seed);
    
            // Боссы на 5/10/15/20 и дальше по ротации «Глубин» (25/30/35…).
            // BossKeyForDepth сам знает сюжетные этажи и ротацию, поэтому
            // доска не привязана к жёсткому списку 5/10/15/20.
            for (int bd = BossFloorAtOrAfter(dmin); bd <= dmax; bd += 5)
            {
                var bossKey = MonsterData.BossKeyForDepth(bd);
                if (bossKey == null) continue;
                if (r.NextDouble() >= 0.30) continue;

                var boss = MonsterData.Get(bossKey);
                string bossName = boss?.Name ?? "Босс";
                string bossCh = boss?.Ch ?? "?";
                return new Def
                {
                    Key = $"gen_boss_{bossCh}_{bd}_{seed}", Type = "kill", Target = bossCh, Count = 1,
                    DepthMin = dmin, DepthMax = dmax,
                    Name = $"Охота: {bossName}",
                    Desc = $"Победить {bossName} (глубина {bd}).",
                    RewardGold = 150 + bd * 12,
                    RewardXp = 100 + bd * 10 + DepthXpBonus(bd), Generated = true,
                };
            }
    
            var monsters = BoardMonstersFor(dmin, dmax);
            double roll = r.NextDouble();
    
            if (roll < 0.55 && monsters.Count > 0)
            {
                string tgt = monsters[r.Next(monsters.Count)];
                var m = MonsterData.All[tgt];
                int count = r.Next(3, 8);
                return new Def
                {
                    Key = $"gen_kill_{tgt}_{dmin}_{seed}", Type = "kill", Target = m.Ch, Count = count,
                    DepthMin = dmin, DepthMax = dmax,
                    Name = $"Уничтожить: {m.Name}",
                    Desc = $"Убить {count} × {m.Name}.",
                    RewardGold = 25 + count * 6 + dmin * 3,
                    RewardXp = 15 + count * 4 + dmin * 2 + DepthXpBonus(dmin), Generated = true,
                };
            }
    
            if (roll < 0.80)
            {
                var targets = BoardCollectTargets(dmin, dmax);
                if (targets.Count > 0)
                {
                    string tgt = targets[r.Next(targets.Count)];
                    var it = ItemData.Get(tgt);
                    string itemName = it?.Name ?? tgt;
                    int count = r.Next(2, 6);
                    return new Def
                    {
                        Key = $"gen_collect_{tgt}_{dmin}_{seed}", Type = "collect", Target = tgt, Count = count,
                        DepthMin = dmin, DepthMax = dmax,
                        Name = $"Принести: {itemName}",
                        Desc = $"Собрать {count} × {itemName}.",
                        RewardGold = 30 + count * 8 + dmin * 3,
                        RewardXp = 20 + count * 5 + dmin * 2 + DepthXpBonus(dmin), Generated = true,
                    };
                }
            }
    
            int targetDepth = Math.Max(dmax, dmin + 1);
            return new Def
            {
                Key = $"gen_reach_{targetDepth}_{dmin}_{seed}", Type = "reach",
                Target = targetDepth.ToString(), Count = 1,
                DepthMin = dmin, DepthMax = dmax,
                Name = "Спуститься в глубину",
                Desc = $"Достичь глубины {targetDepth}.",
                RewardGold = 40 + targetDepth * 6,
                RewardXp = 30 + targetDepth * 5 + DepthXpBonus(targetDepth), Generated = true,
            };
        }
    
        public static List<Def> GenerateBoardQuests(int dmin, int dmax, int count = 3, int baseSeed = 0)
        {
            dmin = Math.Max(0, dmin);
            // Потолок 20 снят: доска работает и в «Глубинах» (21+).
            dmax = Math.Max(dmin, dmax);
            var output = new List<Def>();
            var seen = new HashSet<string>();
            for (int i = 0; i < count * 4; i++)
            {
                if (output.Count >= count) break;
                var q = MakeBoardQuest(dmin, dmax, baseSeed + i * 7919);
                if (!seen.Add(q.Key)) continue;
                output.Add(q);
            }
            return output;
        }
    }
}
