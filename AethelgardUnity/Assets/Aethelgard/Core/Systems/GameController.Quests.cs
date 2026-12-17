using System;
using System.Collections.Generic;
using System.Linq;
using Aethelgard.Data;
using Aethelgard.Entities;
using Aethelgard.Structs;

namespace Aethelgard.Systems
{

    public partial class GameController
    {
        // ── Quests ──

        /// <summary>
        /// Accept quest from the board by index (статические + сгенерированные).
        /// </summary>
        public void AcceptQuest(int index)
        {
            var available = Quests.Available.ToList();
            // Сначала статические, затем сгенерированные
            if (index < available.Count)
            {
                string key = available[index];
                var def = QuestData.Get(key);
                if (Quests.Accept(key, def?.Count ?? 1, Player.Inventory))
                    ShowMessage($"Принято задание: {def?.Name}");
                return;
            }

            int genIdx = index - available.Count;
            var generated = Quests.GeneratedBoard;
            if (genIdx < 0 || genIdx >= generated.Count) return;

            var q = generated[genIdx];
            if (Quests.AcceptGenerated(q))
            {
                generated.RemoveAt(genIdx);
                QuestsDone++;
                ShowMessage($"Принято задание: {q.Name}");
            }
        }

        /// <summary>
        /// Turn in a completed quest by index (статические + сгенерированные).
        /// </summary>
        public void TurnInQuest(int index)
        {
            var completed = Quests.Completed.ToList();
            if (index < completed.Count)
            {
                string key = completed[index];
                if (Quests.TurnIn(key, Player))
                {
                    var def = QuestData.Get(key);
                    QuestsDone++;
                    // «Эхо руин»: +1 трофей за лор-квест (золото/чертёж/XP —
                    // внутри QuestLog.TurnIn, трофеи живут только на Player).
                    if (key == "ruins_echo")
                    {
                        Player.Trophies++;
                        ShowMessage("Старейшина: «Эхо руин умолкло. Ты — часть новой истории города».");
                    }
                    ShowMessage($"Задание выполнено: {def?.Name}! (+{def?.RewardGold} золота, +{def?.RewardXp} опыта)");
                }
                return;
            }

            int genIdx = index - completed.Count;
            if (genIdx >= 0)
            {
                // Сдать завершённый сгенерированный квест (по ключу активного)
                var genActive = Quests.Active.Where(kv => kv.Value.Generated).ToList();
                var done = genActive.Where(kv => kv.Value.Progress >= kv.Value.Count).ToList();
                if (genIdx < done.Count)
                {
                    var kv = done[genIdx];
                    if (Quests.TurnInGenerated(kv.Key, Player))
                    {
                        QuestsDone++;
                        ShowMessage($"Задание выполнено: {kv.Value.Name}! (+{kv.Value.RewardGold} золота, +{kv.Value.RewardXp} опыта)");
                    }
                }
            }
        }

        // ── Контракты ремесленника (C2 #9) ──

        /// <summary>Тик контрактов: достроить пул и провалить просроченные
        /// (DaysPlayed &gt; DeadlineDay) с ротацией на новый оффер.</summary>
        public void TickContracts()
        {
            int depth = Math.Max(0, Depth);
            Quests.EnsureContracts(depth);
            foreach (var c in Quests.OverdueContracts(DaysPlayed))
            {
                ShowMessage($"Контракт просрочен: {ItemData.DisplayName(c.Item)} ×{c.Count}.");
                Quests.RotateContract(c, depth);
            }
        }

        /// <summary>Принять контракт по индексу в Quests.Contracts. Срок — 2 дня.</summary>
        public void AcceptContract(int index)
        {
            int depth = Math.Max(0, Depth);
            Quests.EnsureContracts(depth);
            if (index < 0 || index >= Quests.Contracts.Count) return;
            var c = Quests.Contracts[index];
            if (c.Accepted) return;
            if (Quests.AcceptContract(c, DaysPlayed))
                ShowMessage($"Контракт принят: {c.Name}. Срок: 2 дня.");
        }

        /// <summary>Сдать контракт по индексу в Quests.Contracts: списывает
        /// предметы, золото+XP, 10% шанс чертежа; ротация на новый оффер.</summary>
        public void TurnInContract(int index)
        {
            if (index < 0 || index >= Quests.Contracts.Count) return;
            var c = Quests.Contracts[index];
            if (!c.Accepted) return;
            if (!Quests.TurnInContract(c, Player))
            {
                ShowMessage($"Нужно сдать: {ItemData.DisplayName(c.Item)} ×{c.Count}.");
                return;
            }
            QuestsDone++;
            if (TrophyRng.NextDouble() < 0.10)
            {
                var unlearned = ItemData.All.Values
                    .Where(d => d.Kind == ItemData.ItemType.Blueprint)
                    .Where(d => !Player.Blueprints.Contains(BlueprintTeaches(d)))
                    .Where(d => Player.ItemCount(d.Key) <= 0)
                    .ToList();
                if (unlearned.Count > 0)
                {
                    var bp = unlearned[TrophyRng.Next(unlearned.Count)];
                    Player.AddItem(bp.Key, 1);
                    ItemsLooted++;
                    ShowMessage($"Ремесленник отдал чертёж: {bp.Name}!");
                }
            }
            int rewardGold = c.Gold, rewardXp = c.Xp;
            Quests.RotateContract(c, Math.Max(0, Depth));
            ShowMessage($"Контракт сдан: +{rewardGold} золота, +{rewardXp} опыта.");
        }
    }
}
