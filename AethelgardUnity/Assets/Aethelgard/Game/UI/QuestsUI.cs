using System.Linq;
    using Aethelgard.Systems;
    using UnityEngine;
    using UnityEngine.UI;
    using Screens = Aethelgard.Systems.ScreenMode;

    namespace Aethelgard.UI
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
    /// Доска заданий и статистика забега (порт Render/QuestScreen.cs).
    /// </summary>
    public class QuestsUI
    {
        private readonly UIManager _ui;
        private readonly UITheme _t;
        private readonly GameController _game;

        public RectTransform Root = null!;
        private GameObject? _panel;
        private string _sig = "";
        private int? _accept;
        private int? _turnIn;
        private bool _close;

        public QuestsUI(UIManager ui)
        {
            _ui = ui;
            _t = ui.Theme;
            _game = ui.Game;
        }

        public void Build()
        {
            var go = UiKit.Node("Quests", null);
            Root = UiKit.Attach(go, _ui.Root);
            Root.gameObject.SetActive(false);
        }

        public void Draw()
        {
            var quests = _game.Quests;
            string sig = $"{quests.Available.Count}|{quests.Active.Count}|{quests.Completed.Count}" +
                $"|{_game.QuestSelected}|{quests.Contracts.Count}|{quests.Contracts.Sum(c => c.Accepted ? 1 : 0)}" +
                $"|{_game.DaysPlayed}";
            if (sig != _sig)
            {
                _sig = sig;
                Rebuild(quests);
            }
            if (_accept.HasValue) { _game.AcceptQuest(_accept.Value); _accept = null; _sig = ""; }
            if (_turnIn.HasValue) { _game.TurnInQuest(_turnIn.Value); _turnIn = null; _sig = ""; }
            if (_contractAccept.HasValue) { _game.AcceptContract(_contractAccept.Value); _contractAccept = null; _sig = ""; }
            if (_contractTurnIn.HasValue) { _game.TurnInContract(_contractTurnIn.Value); _contractTurnIn = null; _sig = ""; }
            if (_close) { _close = false; _game.ScreenMode = Screens.Game; _sig = ""; }
        }

        private int? _contractAccept;
        private int? _contractTurnIn;

        /// <summary>Секция контрактов ремесленника (C2 #9): офферы и принятые
        /// с дедлайном в абсолютных игровых днях (срок — 2 дня).</summary>
        private void DrawContracts(QuestLog quests, Transform parent, int y)
        {
            var contracts = quests.Contracts;
            if (contracts.Count == 0 || y > 740) return; // панель 840 — защита от переполнения
            UiKit.Section(parent, 40, y, 1020, "КОНТРАКТЫ РЕМЕСЛЕННИКА",
                _t.SmallSize, _t);
            y += 34;
            var offers = contracts.Where(c => !c.Accepted).ToList();
            var accepted = contracts.Where(c => c.Accepted).ToList();
            foreach (var (list, isOffer) in new[] { (offers, true), (accepted, false) })
            {
                foreach (var c in list)
                {
                    int idx = contracts.IndexOf(c);
                    string action;
                    System.Action? onClick = null;
                    Color stateColor;
                    string desc = c.Desc;
                    if (isOffer)
                    {
                        action = "[ПРИНЯТЬ]";
                        stateColor = _t.QuestStateTake;
                        onClick = () => _contractAccept = idx;
                    }
                    else
                    {
                        int progress = quests.ContractProgress(c, _game.Player!.Inventory);
                        bool ready = progress >= c.Count;
                        bool overdue = _game.DaysPlayed > c.DeadlineDay;
                        action = overdue ? "[ПРОСРОЧЕН]"
                            : ready ? "[СДАТЬ]" : $"[{progress}/{c.Count}]";
                        stateColor = overdue ? _t.HpCrit : ready ? _t.QuestStateDone : _t.QuestStateActive;
                        if (ready && !overdue) onClick = () => _contractTurnIn = idx;
                        desc = $"Осталось дней: {Math.Max(0, c.DaysLeft(_game.DaysPlayed))}. {desc}";
                    }
                    DrawQuest(parent, y, c.Name, desc,
                        $"+{c.Gold} з. +{c.Xp} XP", action, onClick, false, stateColor);
                    y += 70;
                }
            }
        }

        private void Rebuild(QuestLog quests)
        {
            if (_panel != null) UnityEngine.Object.Destroy(_panel);
            UiKit.ScrimOnce(Root, _t);
            _panel = UiKit.Panel(Root, 410, 120, 1100, 840, _t, "QuestPanel");
            var parent = _panel.transform;
            // Фирменные угловые «заклёпки» главного окна
            UiKit.CornerStuds((RectTransform)_panel.transform, _t);

            UiKit.PanelHeader(parent, 0, 0, 1100, "ДОСКА ЗАДАНИЙ", _t);
            UiKit.CloseButton(parent, 1100 - 10, 3, () => _close = true, _t);

            int y = 70;
            var available = quests.Available.ToList();
            if (available.Count > 0)
            {
                UiKit.Section(parent, 40, y, 1020, "ДОСТУПНЫЕ", _t.SmallSize, _t);
                y += 30;
                for (int i = 0; i < available.Count; i++)
                {
                    var state = QuestData.Get(available[i]);
                    if (state == null) continue;
                    DrawQuest(parent, y, state.Name, state.Desc,
                        $"+{state.RewardGold} з.  +{state.RewardXp} XP",
                        "[ВЗЯТЬ]", () => _accept = i, available[i] == QuestSelectedName(),
                        _t.QuestStateTake);
                    y += 70;
                }
            }

            if (quests.Active.Count > 0)
            {
                UiKit.Section(parent, 40, y, 1020, "АКТИВНЫЕ", _t.SmallSize, _t);
                y += 30;
                foreach (var kv in quests.Active)
                {
                    var def = QuestData.Get(kv.Key);
                    if (def == null) continue;
                    string prog = def.Type == "reach" ? "" : $"[{kv.Value.Progress}/{kv.Value.Count}]";
                    DrawQuest(parent, y, def.Name, $"{prog} {def.Desc}", "",
                        "[АКТИВЕН]", null, false, _t.QuestStateActive);
                    y += 70;
                }
            }

            var completed = quests.Completed.ToList();
            if (completed.Count > 0)
            {
                UiKit.Section(parent, 40, y, 1020, "ВЫПОЛНЕННЫЕ — СДАТЬ ДЛЯ НАГРАДЫ",
                    _t.SmallSize, _t);
                y += 30;
                for (int i = 0; i < completed.Count; i++)
                {
                    var def = QuestData.Get(completed[i]);
                    if (def == null) continue;
                    int idx = available.Count + i;
                    DrawQuest(parent, y, def.Name, def.Desc,
                        $"+{def.RewardGold} з.  +{def.RewardXp} XP",
                        "[СДАТЬ]", () => _turnIn = idx, idx == _game.QuestSelected,
                        _t.QuestStateDone);
                    y += 70;
                }
            }

            // Контракты ремесленника: 3 оффера + принятые (срок 2 дня)
            DrawContracts(quests, parent, y + 8);
        }

        private string QuestSelectedName()
        {
            var avail = _game.Quests.Available.ToList();
            if (_game.QuestSelected < avail.Count) return avail[_game.QuestSelected];
            return "";
        }

        private int _rowIdx;

        private void DrawQuest(Transform parent, int y, string name, string desc,
            string reward, string action, System.Action? onClick, bool selected,
            Color stateColor)
        {
            _rowIdx = 0;
            var row = UiKit.Panel(parent, 40, y, 1020, 60, _t, "QuestRow" + _rowIdx++);
            // Карточки python-final: синие панели (единственные холодные в UI)
            var card = row.GetComponent<Image>();
            card.color = selected ? _t.QuestCardSelFill : _t.QuestCardFill;
            for (int i = 0; i < row.transform.childCount; i++)
            {
                var img = row.transform.GetChild(i).GetComponent<Image>();
                if (img != null) img.color = selected ? _t.Gold : _t.QuestCardBorder;
            }
            UiKit.Label(row.transform, 20, 4, 500, 20, name, _t.BodySize,
                selected ? _t.Gold : _t.Text, _t, TextAnchor.UpperLeft, "N");
            UiKit.Label(row.transform, 20, 27, 700, 28, desc, _t.TinySize, _t.TextDim,
                _t, TextAnchor.UpperLeft, "D");
            if (!string.IsNullOrEmpty(reward))
                UiKit.Label(row.transform, 500, 6, 310, 20, reward, _t.SmallSize,
                    _t.QuestReward, _t, TextAnchor.UpperRight, "R");
            if (!string.IsNullOrEmpty(action))
            {
                // Бейдж состояния квеста: рамка и текст цвета состояния
                // (QuestStateTake/Active/Done, просрочка — HpCrit)
                var st = UiKit.Panel(row.transform, 830, 13, 170, 32, _t, "StateBadge");
                st.GetComponent<Image>().color = UITheme.Shade(stateColor, 0.22f);
                for (int i = 0; i < st.transform.childCount; i++)
                {
                    var im = st.transform.GetChild(i).GetComponent<Image>();
                    if (im != null) im.color = stateColor;
                }
                UiKit.Label(st.transform, 0, 0, 170, 32, action, _t.SmallSize,
                    stateColor, _t, TextAnchor.MiddleCenter, "StateT");
            }
            if (onClick != null)
            {
                // Клик по всей карточке берёт/сдаёт квест
                var btn = row.AddComponent<Button>();
                btn.targetGraphic = card;
                btn.onClick.AddListener(() => onClick());
            }
        }

        /// <summary>Статистика забега (Tab) — parity python draw_run_stats.</summary>
        public void DrawRunStats()
        {
            var p = _game.Player;
            string sig = $"run|{_game.KillsTotal}|{p?.Level}";
            if (sig != _sig)
            {
                _sig = sig;
                RebuildRunStats();
            }
            if (_close) { _close = false; _game.ScreenMode = Screens.Game; _sig = ""; }
        }

        private void RebuildRunStats()
        {
            if (_panel != null) UnityEngine.Object.Destroy(_panel);
            UiKit.ScrimOnce(Root, _t);
            _panel = UiKit.Panel(Root, 360, 130, 1200, 820, _t, "RunStatsPanel");
            var parent = _panel.transform;
            UiKit.CornerStuds((RectTransform)_panel.transform, _t);

            UiKit.PanelHeader(parent, 0, 0, 1200, "СТАТИСТИКА ЗАБЕГА", _t);
            UiKit.CloseButton(parent, 1200 - 10, 3, () => _close = true, _t);

            var ts = DateTime.Now - _game.RunStart;
            int mins = (int)ts.TotalSeconds / 60, secs = (int)ts.TotalSeconds % 60;
            var p = _game.Player!;

            (string, string)[] left =
            {
                ("Время", $"{mins}:{secs:D2}"),
                ("Убито мобов", _game.KillsTotal.ToString()),
                ("Боссов", _game.BossKills.ToString()),
                ("Элит убито", _game.EliteKilled.ToString()),
                ("Чемпионов", _game.ChampionKilled.ToString()),
                ("Смертей", _game.Deaths.ToString()),
                ("Уровень", p.Level.ToString()),
                ("Глубина", _game.Depth.ToString()),
                ("Дней прожито", _game.DaysPlayed.ToString()),
                ("Пройдено шагов", p.StepCounter.ToString()),
                ("Золото сейчас", p.Gold.ToString()),
                ("Золото добыто", _game.GoldEarned.ToString()),
                ("Зелий", _game.PotionsUsed.ToString()),
                ("Крафтов", _game.ItemsCrafted.ToString()),
                ("Предметов поднято", _game.ItemsLooted.ToString()),
                ("Квестов сдано", _game.QuestsDone.ToString()),
            };
            int y = 110;
            foreach (var (name, val) in left)
            {
                UiKit.Label(parent, 80, y, 300, 24, name, _t.BodySize, _t.InkDim, _t,
                    TextAnchor.UpperLeft, "L" + y);
                UiKit.Label(parent, 380, y, 200, 24, val, _t.BodySize, _t.Ink, _t,
                    TextAnchor.UpperRight, "V" + y);
                y += 32;
            }

            UiKit.Section(parent, 700, 110, 420, "УБИТО ПО ТИПАМ",
                _t.SmallSize, _t);
            int ry = 146;
            foreach (var kv in _game.KillsByCh.OrderByDescending(kv => kv.Value))
            {
                if (kv.Value == 0) continue;
                UiKit.Label(parent, 700, ry, 300, 22, kv.Key, _t.BodySize, _t.InkDim,
                    _t, TextAnchor.UpperLeft, "K" + ry);
                UiKit.Label(parent, 1000, ry, 120, 22, kv.Value.ToString(), _t.BodySize,
                    _t.Ink, _t, TextAnchor.UpperRight, "Kv" + ry);
                ry += 28;
                if (ry > 700) break;
            }

        }
    }
}
