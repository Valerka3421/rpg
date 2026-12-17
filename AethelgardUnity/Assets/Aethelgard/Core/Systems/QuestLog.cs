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

namespace Aethelgard.Systems
{

    /// <summary>Quest progress state.</summary>
    public class QuestState
    {
        public int Progress;
        public int Count = 1;
        public bool Generated;
        public string Type = "";
        public string Target = "";
        public string Name = "";
        public string Desc = "";
        public int RewardGold;
        public int RewardXp;
    }

    /// <summary>
    /// Контракт ремесленника: доставить N шт. предмета за золото+XP.
    /// Дедлайн — АБСОЛЮТНЫЙ игровой день (GameController.DaysPlayed — сутки
    /// из Config.TimeOfDay): контракт принимается на день D со сроком 2 дня
    /// (DeadlineDay = D + 2) и проваливается, когда DaysPlayed &gt; DeadlineDay.
    /// Пул доски — 3 контракта; ротация при сдаче/просрочке.
    /// </summary>
    public class ContractState
    {
        public string Item = "";
        public int Count = 3;
        public int Gold;
        public int Xp;
        /// <summary>Абсолютный день сдачи (D+2); −1 — ещё не принят (оффер).</summary>
        public int DeadlineDay = -1;
        public bool Accepted;
        /// <summary>Номер генерации — уникальность для ротации/сейва.</summary>
        public int Seq;

        public string Name => $"Контракт: {ItemData.DisplayName(Item)} ×{Count}";
        public string Desc => $"Ремесленнику нужно {Count} × {ItemData.DisplayName(Item)}. " +
            "Сдай у доски заказов до конца срока.";
        public int DaysLeft(int currentDay) => DeadlineDay - currentDay + 1;
    }

    /// <summary>Сериализуемый контракт (SaveSystem.QuestDataSave.Contracts).</summary>
    public sealed class ContractSave
    {
        public string Item { get; set; } = "";
        public int Count { get; set; }
        public int Gold { get; set; }
        public int Xp { get; set; }
        public int DeadlineDay { get; set; } = -1;
        public bool Accepted { get; set; }
        public int Seq { get; set; }
    }
    
    /// <summary>
    /// Quest log — full parity with Python core/quests.py.
    /// </summary>
    public class QuestLog
    {
        public HashSet<string> Available = new();
        public Dictionary<string, QuestState> Active = new();
        public HashSet<string> Completed = new();
        public HashSet<string> TurnedIn = new();
    
        /// <summary>Сгенерированные квесты доски (генератор доски: до 3 активных).</summary>
        public List<QuestData.Def> GeneratedBoard = new();

        // ── Контракты ремесленника (доска заказов): 3 в пуле, ротация ──
        public List<ContractState> Contracts = new();
        private static readonly SafeRandom ContractRng = new();
        private int _contractSeq = Environment.TickCount;

        // Дата (UTC), на которую выданы ежедневные квесты.
        private DateTime _dailyDate = DateTime.MinValue;
        public DateTime DailyDate { get => _dailyDate; set => _dailyDate = value; }

        /// <summary>Достроить пул до 3 офферов (глубина влияет на награду).</summary>
        public void EnsureContracts(int depth)
        {
            while (Contracts.Count < 3)
                Contracts.Add(RollContract(depth));
        }

        /// <summary>Новый случайный контракт (предмет из QuestData.ContractItems,
        /// 3–6 шт.; зелья/кристаллы — не больше 4).</summary>
        public ContractState RollContract(int depth)
        {
            depth = Math.Max(0, depth);
            string item = QuestData.ContractItems[
                ContractRng.Next(QuestData.ContractItems.Length)];
            var def = ItemData.Get(item);
            bool consumable = def is { Kind: ItemData.ItemType.Heal or ItemData.ItemType.Mana };
            int count = Math.Min(ContractRng.Next(3, 7), consumable ? 4 : 6);
            return new ContractState
            {
                Item = item,
                Count = count,
                Gold = 30 + count * 10 + depth * 4,
                Xp = 25 + count * 6 + depth * 2 + QuestData.DepthXpBonus(depth),
                Seq = _contractSeq++,
            };
        }

        /// <summary>Прогресс контракта по инвентарю (collect-семантика).</summary>
        public int ContractProgress(ContractState c, IReadOnlyDictionary<string, int> inv) =>
            Math.Min(inv.GetValueOrDefault(c.Item), c.Count);

        /// <summary>Принять оффер: срок 2 игровых дня (DeadlineDay = D + 2).</summary>
        public bool AcceptContract(ContractState c, int currentDay)
        {
            if (c.Accepted) return false;
            c.Accepted = true;
            c.DeadlineDay = currentDay + 2;
            return true;
        }

        /// <summary>Сдать контракт: списывает предметы, выдаёт золото+XP.
        /// Шанс чертежа (10%) начисляет GameController.</summary>
        public bool TurnInContract(ContractState c, Player player)
        {
            if (!c.Accepted) return false;
            if (player.ItemCount(c.Item) < c.Count) return false;
            player.RemoveItem(c.Item, c.Count);
            player.Gold += c.Gold;
            player.GainXp(c.Xp);
            return true;
        }

        /// <summary>Заменить контракт новым оффером (ротация сдачи/просрочки).</summary>
        public void RotateContract(ContractState c, int depth)
        {
            int idx = Contracts.IndexOf(c);
            if (idx >= 0) Contracts[idx] = RollContract(depth);
            else Contracts.Remove(c);
        }

        /// <summary>Просроченные принятые контракты (DaysElapsed &gt; DeadlineDay).</summary>
        public List<ContractState> OverdueContracts(int currentDay) =>
            Contracts.Where(c => c.Accepted && currentDay > c.DeadlineDay).ToList();
    
        public void AddAvailable(IEnumerable<string> keys)
        {
            foreach (var k in keys)
                if (!TurnedIn.Contains(k) && !Active.ContainsKey(k) && !Completed.Contains(k))
                    Available.Add(k);
        }
    
        /// <summary>
        /// Заполнить доску заданий доступными квестами из таблицы QuestData.
        /// В оригинале вызывалось GameController'ом, но метод не существовал.
        /// </summary>
        public void PopulateBoard()
        {
            RefreshDailies(DateTime.UtcNow);
            AddAvailable(QuestData.Quests.Keys);
        }

        /// <summary>Сбросить ежедневные квесты при смене реальных суток.</summary>
        public void RefreshDailies(DateTime now)
        {
            var today = now.Date;
            if (_dailyDate == today) return;
            _dailyDate = today;
            foreach (var key in QuestData.DailyQuestKeys)
            {
                Active.Remove(key);
                Completed.Remove(key);
                TurnedIn.Remove(key);
                Available.Remove(key);
            }
            AddAvailable(QuestData.DailyQuestKeys);
        }

        /// <summary>Подходит ли цель квеста под убитого монстра.
        /// Поддерживает "any_monster" и перечисление через "|" (по Ch).</summary>
        private static bool KillTargetMatches(string target, string monsterKey, char monsterCh)
        {
            if (string.IsNullOrEmpty(target)) return false;
            if (target == "any_monster") return true;
            foreach (var part in target.Split('|', StringSplitOptions.RemoveEmptyEntries))
            {
                // Новый формат: ключ монстра ("goblin"); старый — один глиф.
                if (!string.IsNullOrEmpty(monsterKey)
                    && string.Equals(part, monsterKey, StringComparison.OrdinalIgnoreCase))
                    return true;
                if (part.Length == 1 && part[0] == monsterCh)
                    return true;
                // Старые daily-цели хранят имя вида "goblin": берём его глиф
                // из данных монстра, а не первый символ строки.
                var def = MonsterData.Get(part);
                if (def != null && !string.IsNullOrEmpty(def.Ch)
                    && char.ToLowerInvariant(def.Ch[0]) ==
                       char.ToLowerInvariant(monsterCh))
                    return true;
            }
            return false;
        }
    
        public bool Accept(string questKey, int count, IReadOnlyDictionary<string, int>? inventory = null)
        {
            if (!Available.Contains(questKey)) return false;
            Available.Remove(questKey);
            Active[questKey] = new QuestState { Progress = 0, Count = count };
            if (inventory != null)
            {
                var q = QuestData.Get(questKey);
                if (q?.Type == "collect")
                {
                    // MultiTargets: прогресс = число РАЗНЫХ предметов из списка,
                    // уже лежащих в инвентаре (по одному каждого).
                    int have = q.MultiTargets.Length > 0
                        ? q.MultiTargets.Count(t => inventory.GetValueOrDefault(t) > 0)
                        : inventory.GetValueOrDefault(q.Target);
                    Active[questKey].Progress = Math.Min(have, count);
                    if (have >= count) Complete(questKey);
                }
            }
            return true;
        }
    
        public void UpdateKill(char monsterCh) => UpdateKill("", monsterCh);

        public void UpdateKill(string monsterKey, char monsterCh)
        {
            foreach (var qKey in Active.Keys.ToList())
            {
                var q = QuestData.Get(qKey) ?? (Active[qKey].Generated ? GeneratedDef(Active[qKey]) : null);
                if (q == null || q.Type != "kill") continue;
                if (!KillTargetMatches(q.Target, monsterKey, monsterCh)) continue;
                var state = Active[qKey];
                state.Progress++;
                if (state.Progress >= state.Count) Complete(qKey);
            }
        }
    
        public void UpdateCollect(string itemKey, IReadOnlyDictionary<string, int> playerInv)
        {
            foreach (var qKey in Active.Keys.ToList())
            {
                var q = QuestData.Get(qKey) ?? (Active[qKey].Generated ? GeneratedDef(Active[qKey]) : null);
                if (q == null || q.Type != "collect") continue;
                // MultiTargets: подбор любого предмета из списка пересчитывает
                // прогресс по числу собранных РАЗНЫХ предметов (записки).
                if (q.MultiTargets.Length > 0)
                {
                    if (!q.MultiTargets.Contains(itemKey)) continue;
                    var multiState = Active[qKey];
                    multiState.Progress = Math.Min(
                        q.MultiTargets.Count(t => playerInv.GetValueOrDefault(t) > 0),
                        multiState.Count);
                    if (multiState.Progress >= multiState.Count) Complete(qKey);
                    continue;
                }
                if (q.Target != itemKey) continue;
                var state = Active[qKey];
                state.Progress = Math.Min(playerInv.GetValueOrDefault(itemKey), state.Count);
                if (state.Progress >= state.Count) Complete(qKey);
            }
        }
    
        public void UpdateReach(int depth)
        {
            foreach (var qKey in Active.Keys.ToList())
            {
                var q = QuestData.Get(qKey) ?? (Active[qKey].Generated ? GeneratedDef(Active[qKey]) : null);
                if (q == null || q.Type != "reach") continue;
                if (int.TryParse(q.Target, out int target) && depth >= target) Complete(qKey);
            }
        }
    
        public void UpdateCraft(string itemKey)
        {
            foreach (var qKey in Active.Keys.ToList())
            {
                var q = QuestData.Get(qKey) ?? (Active[qKey].Generated ? GeneratedDef(Active[qKey]) : null);
                if (q == null || q.Type != "craft") continue;
                if (q.Target != itemKey) continue;
                var state = Active[qKey];
                state.Progress++;
                if (state.Progress >= state.Count) Complete(qKey);
            }
        }
    
        private void Complete(string qKey)
        {
            if (!Active.TryGetValue(qKey, out var state)) return;
            Active.Remove(qKey);
            if (!state.Generated) Completed.Add(qKey);
        }
    
        private static QuestData.Def GeneratedDef(QuestState s) => new()
        {
            Key = "", Type = s.Type, Target = s.Target, Count = s.Count,
            Name = s.Name, Desc = s.Desc, RewardGold = s.RewardGold,
            RewardXp = s.RewardXp, Generated = true,
        };
    
        /// <summary>
        /// Бонусы к наградам делятся между ветками:
        /// трекер (ищейка) усиливает награды за сбор ресурсов,
        /// охотник за головами — за доски поручений и убийства.
        /// Лор/достижение глубины/ремесло остаются без множителя.
        /// </summary>
        private static bool QuestBonusApplies(Player player, string type, bool generated) =>
            player.ClassKey switch
            {
                "tracker" => type == "collect",
                "bounty_hunter" => type == "kill" || generated,
                _ => false,
            };

        /// <summary>Turn in a completed static quest.</summary>
        public bool TurnIn(string qKey, Player player, Action<int>? onLevelUp = null)
        {
            if (!Completed.Contains(qKey)) return false;
            var q = QuestData.Get(qKey);
            if (q == null) return false;
            if (q.Type == "collect")
            {
                if (q.MultiTargets.Length > 0)
                {
                    // MultiTargets: сдаём по одному каждому предмету из списка.
                    foreach (var t in q.MultiTargets)
                    {
                        if (player.ItemCount(t) < 1) return false;
                    }
                    foreach (var t in q.MultiTargets)
                        player.RemoveItem(t, 1);
                }
                else
                {
                    if (player.ItemCount(q.Target) < q.Count) return false;
                    player.RemoveItem(q.Target, q.Count);
                }
            }
            bool bonus = QuestBonusApplies(player, q.Type, generated: false);
            int gold = (int)Math.Round(q.RewardGold *
                (bonus ? 1.0 + player.QuestGoldPct : 1.0));
            player.Gold += gold;
            foreach (var (item, cnt) in q.RewardItems)
            {
                var rdef = ItemData.Get(item);
                // Чертёж, который уже изучен или лежит в инвентаре, не дублируем.
                if (rdef?.Kind == ItemData.ItemType.Blueprint
                    && (player.Blueprints.Contains(GameController.BlueprintTeaches(rdef))
                        || player.ItemCount(item) > 0))
                    continue;
                player.AddItem(item, cnt);
            }
            int before = player.Level;
            player.GainXp((int)Math.Round(q.RewardXp *
                (bonus ? 1.0 + player.QuestXpPct : 1.0)));
            for (int lvl = before + 1; lvl <= player.Level; lvl++) onLevelUp?.Invoke(lvl);
            Completed.Remove(qKey);
            TurnedIn.Add(qKey);
            return true;
        }
    
        public bool AcceptGenerated(QuestData.Def quest)
        {
            if (Active.ContainsKey(quest.Key) || TurnedIn.Contains(quest.Key)) return false;
            Active[quest.Key] = new QuestState
            {
                Progress = 0, Count = quest.Count, Generated = true,
                Type = quest.Type, Target = quest.Target,
                Name = quest.Name, Desc = quest.Desc,
                RewardGold = quest.RewardGold, RewardXp = quest.RewardXp,
            };
            return true;
        }
    
        public bool TurnInGenerated(string key, Player player, Action<int>? onLevelUp = null)
        {
            if (!Active.TryGetValue(key, out var data) || !data.Generated) return false;
            if (data.Progress < data.Count) return false;
            if (data.Type == "collect")
            {
                if (player.ItemCount(data.Target) < data.Count) return false;
                player.RemoveItem(data.Target, data.Count);
            }
            // Сгенерированные задания приходят с доски поручений: охотник
            // за головами получает за них бонус, трекер — только за сбор.
            bool bonus = QuestBonusApplies(player, data.Type, generated: true);
            player.Gold += (int)Math.Round(data.RewardGold *
                (bonus ? 1.0 + player.QuestGoldPct : 1.0));
            int before = player.Level;
            player.GainXp((int)Math.Round(data.RewardXp *
                (bonus ? 1.0 + player.QuestXpPct : 1.0)));
            for (int lvl = before + 1; lvl <= player.Level; lvl++) onLevelUp?.Invoke(lvl);
            Active.Remove(key);
            TurnedIn.Add(key);
            return true;
        }
    
        public Dictionary<string, object?> ToDict() => new()
        {
            ["available"] = Available.OrderBy(x => x, StringComparer.Ordinal).ToList(),
            ["active"] = Active.ToDictionary(kv => kv.Key, kv => (object?)new Dictionary<string, object?>
            {
                ["progress"] = kv.Value.Progress,
                ["count"] = kv.Value.Count,
                ["generated"] = kv.Value.Generated,
                ["type"] = kv.Value.Type,
                ["target"] = kv.Value.Target,
                ["name"] = kv.Value.Name,
                ["desc"] = kv.Value.Desc,
                ["reward_gold"] = kv.Value.RewardGold,
                ["reward_xp"] = kv.Value.RewardXp,
            }),
            ["completed"] = Completed.OrderBy(x => x, StringComparer.Ordinal).ToList(),
            ["turned_in"] = TurnedIn.OrderBy(x => x, StringComparer.Ordinal).ToList(),
            ["daily_date"] = _dailyDate.ToString("yyyy-MM-dd"),
        };
    
        public static QuestLog FromDict(System.Text.Json.JsonElement d)
        {
            var ql = new QuestLog();
            if (d.TryGetProperty("available", out var av) && av.ValueKind == System.Text.Json.JsonValueKind.Array)
                foreach (var v in av.EnumerateArray()) ql.Available.Add(v.GetString() ?? "");
            if (d.TryGetProperty("active", out var act) && act.ValueKind == System.Text.Json.JsonValueKind.Object)
            {
                foreach (var p in act.EnumerateObject())
                {
                    var s = new QuestState();
                    if (p.Value.TryGetProperty("progress", out var pr)) s.Progress = pr.GetInt32();
                    if (p.Value.TryGetProperty("count", out var c)) s.Count = c.GetInt32();
                    if (p.Value.TryGetProperty("generated", out var g)) s.Generated = g.GetBoolean();
                    if (p.Value.TryGetProperty("type", out var t)) s.Type = t.GetString() ?? "";
                    if (p.Value.TryGetProperty("target", out var tg)) s.Target = tg.GetString() ?? "";
                    if (p.Value.TryGetProperty("name", out var n)) s.Name = n.GetString() ?? "";
                    if (p.Value.TryGetProperty("desc", out var ds)) s.Desc = ds.GetString() ?? "";
                    if (p.Value.TryGetProperty("reward_gold", out var rg)) s.RewardGold = rg.GetInt32();
                    if (p.Value.TryGetProperty("reward_xp", out var rx)) s.RewardXp = rx.GetInt32();
                    ql.Active[p.Name] = s;
                }
            }
            if (d.TryGetProperty("completed", out var co) && co.ValueKind == System.Text.Json.JsonValueKind.Array)
                foreach (var v in co.EnumerateArray()) ql.Completed.Add(v.GetString() ?? "");
            if (d.TryGetProperty("turned_in", out var ti) && ti.ValueKind == System.Text.Json.JsonValueKind.Array)
                foreach (var v in ti.EnumerateArray()) ql.TurnedIn.Add(v.GetString() ?? "");
            if (d.TryGetProperty("daily_date", out var dd) && dd.ValueKind == System.Text.Json.JsonValueKind.String &&
                DateTime.TryParse(dd.GetString(), out var dailyDate))
                ql._dailyDate = dailyDate.Date;
            return ql;
        }
    }
}
