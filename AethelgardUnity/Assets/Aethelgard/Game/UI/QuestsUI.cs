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
        private string _sel = "";                     // квест в карточке справа

        /// <summary>Карточка квеста в списке (левой колонке): имя, описание,
        /// награда и бейдж состояния; клик — действие, если оно есть, иначе
        /// просто показывает квест в панели «КВЕСТ».</summary>
        private void DrawQuest(Transform parent, int y, string name, string desc,
            string reward, string action, System.Action? onClick, bool selected,
            Color stateColor, string id)
        {
            const int x = 24, w = 700;
            var row = UiKit.Panel(parent, x, y, w, 54, _t, "QuestRow");
            // Карточки python-final: синие панели (единственные холодные в UI)
            var card = row.GetComponent<Image>();
            card.color = selected ? _t.QuestCardSelFill : _t.QuestCardFill;
            for (int i = 0; i < row.transform.childCount; i++)
            {
                var img = row.transform.GetChild(i).GetComponent<Image>();
                if (img != null) img.color = selected ? _t.Gold : _t.QuestCardBorder;
            }
            bool badge = !string.IsNullOrEmpty(action);
            int tw = badge ? w - 190 : w - 40;
            UiKit.Label(row.transform, 20, 6, tw, 22, name, _t.SmallSize,
                selected ? _t.Gold : _t.Text, _t, TextAnchor.UpperLeft, "N").raycastTarget = false;
            UiKit.Label(row.transform, 20, 29, tw, 20, desc, _t.TinySize, _t.TextDim,
                _t, TextAnchor.UpperLeft, "D").raycastTarget = false;
            if (!string.IsNullOrEmpty(reward))
                UiKit.Label(row.transform, w - 200, 6, 180, 20, reward, _t.TinySize,
                    _t.QuestReward, _t, TextAnchor.UpperRight, "R").raycastTarget = false;
            if (badge)
            {
                // Бейдж состояния квеста: рамка и текст цвета состояния
                // (QuestStateTake/Active/Done, просрочка — HpCrit)
                var st = UiKit.Panel(row.transform, w - 150, 11, 130, 32, _t, "StateBadge");
                st.GetComponent<Image>().color = UITheme.Shade(stateColor, 0.22f);
                for (int i = 0; i < st.transform.childCount; i++)
                {
                    var im = st.transform.GetChild(i).GetComponent<Image>();
                    if (im != null) im.color = stateColor;
                }
                UiKit.Label(st.transform, 0, 0, 130, 32, action, _t.TinySize + 1,
                    stateColor, _t, TextAnchor.MiddleCenter, "StateT").raycastTarget = false;
            }
            // Клик по карточке: берёт/сдаёт квест и показывает его справа
            var btn = row.AddComponent<Button>();
            btn.targetGraphic = card;
            btn.onClick.AddListener(() => { _sel = id; _sig = ""; onClick?.Invoke(); });
        }

        private (string Name, string Desc, string Reward, string Prog, string Action,
            System.Action? Click, Color C)? _detail;

        private void Rebuild(QuestLog quests)
        {
            if (_panel != null) UnityEngine.Object.Destroy(_panel);
            // Окно по макету 07: слева — секции квестов, справа — карточка
            // выбранного квеста с наградой и статистика забега
            UiKit.ScrimOnce(Root, _t);
            _panel = UiKit.Panel(Root, 240, 68, 1440, 952, _t, "QuestPanel");
            var parent = _panel.transform;
            const int pw = 1440, ph = 952;
            // Фирменные угловые «заклёпки» главного модального окна
            UiKit.CornerStuds((RectTransform)_panel.transform, _t);

            UiKit.PanelHeader(parent, 0, 0, pw, "ДОСКА ЗАДАНИЙ", _t);
            UiKit.CloseButton(parent, pw - 6, 3, () => _close = true, _t);

            _detail = null;
            // изначально выбран первый доступный квест
            var first = quests.Available.ToList();
            if (_sel == "" && first.Count > 0) _sel = "avail:0";
            int y = 100;
            const int lw = 700;
            void Section(string title)
            {
                UiKit.Section(parent, 24, y, lw, title, _t.SmallSize, _t);
                y += 32;
            }
            void Pick(string id, string name, string desc, string reward, string prog, string action,
                System.Action? click, Color c)
            {
                if (_sel == id) _detail = (name, desc, reward, prog, action, click, c);
            }

            var available = first;
            if (available.Count > 0)
            {
                Section("ДОСТУПНЫЕ");
                for (int i = 0; i < available.Count && y < 560; i++)
                {
                    var state = QuestData.Get(available[i]);
                    if (state == null) continue;
                    string reward = $"{state.RewardGold} з.  +{state.RewardXp} XP";
                    DrawQuest(parent, y, state.Name, state.Desc, reward, "[ВЗЯТЬ]",
                        () => _accept = i, available[i] == QuestSelectedName(), _t.QuestStateTake, "avail:" + i);
                    Pick("avail:" + i, state.Name, state.Desc, reward, "", "ВЗЯТЬ КВЕСТ", () => _accept = i, _t.QuestStateTake);
                    y += 60;
                }
            }

            if (quests.Active.Count > 0)
            {
                Section("АКТИВНЫЕ");
                foreach (var kv in quests.Active)
                {
                    if (y > 600) break;
                    var def = QuestData.Get(kv.Key);
                    if (def == null) continue;
                    string prog = $"{kv.Value.Progress}/{kv.Value.Count}";
                    DrawQuest(parent, y, def.Name, def.Desc, "", "[" + prog + "]", null, false, _t.QuestStateActive,
                        "active:" + kv.Key);
                    Pick("active:" + kv.Key, def.Name, def.Desc, $"{def.RewardGold} з.  +{def.RewardXp} XP", prog, "",
                        null, _t.QuestStateActive);
                    y += 60;
                }
            }

            var completed = quests.Completed.ToList();
            if (completed.Count > 0)
            {
                Section("ВЫПОЛНЕННЫЕ — СДАТЬ ДЛЯ НАГРАДЫ");
                for (int i = 0; i < completed.Count && y < 640; i++)
                {
                    var def = QuestData.Get(completed[i]);
                    if (def == null) continue;
                    int idx = available.Count + i;
                    string reward = $"{def.RewardGold} з.  +{def.RewardXp} XP";
                    DrawQuest(parent, y, def.Name, def.Desc, reward, "[СДАТЬ]",
                        () => _turnIn = idx, idx == _game.QuestSelected, _t.QuestStateDone, "done:" + i);
                    Pick("done:" + i, def.Name, def.Desc, reward, "", "СДАТЬ КВЕСТ", () => _turnIn = idx, _t.QuestStateDone);
                    y += 60;
                }
            }

            // Контракты ремесленника: 3 оффера + принятые (срок 2 дня)
            DrawContracts(quests, parent, ref y, Pick);

            // ── Карточка выбранного квеста ──
            const int qx = 750, qw = 666;
            UiKit.Label(parent, qx, 50, qw, 24, "КВЕСТ", _t.SmallSize, _t.Section, _t,
                TextAnchor.UpperLeft, "QuestTitle");
            var card = UiKit.Panel(parent, qx, 100, qw, 330, _t, "QuestCard");
            var ct = card.transform;
            var d = _detail ?? ("Квест не выбран", "Выберите квест в списке слева.", "", "", "", null, _t.TextMuted);
            var head = UiKit.Panel(ct, 16, 16, qw - 32, 44, _t, "Head");
            head.GetComponent<Image>().color = UITheme.Shade(_t.PanelDark, 0.4f);
            UiKit.Label(head.transform, 14, 0, qw - 32 - 120, 44, d.Name, _t.BodySize,
                _t.Text, _t, TextAnchor.MiddleLeft, "Name").raycastTarget = false;
            if (d.Reward != "")
            {
                var rb = UiKit.Panel(ct, qw - 16 - 130, 22, 114, 32, _t, "RewardBadge");
                rb.GetComponent<Image>().color = UITheme.Shade(_t.Heal, 0.2f);
                for (int i = 0; i < rb.transform.childCount; i++)
                {
                    var im = rb.transform.GetChild(i).GetComponent<Image>();
                    if (im != null) im.color = _t.Heal;
                }
                UiKit.Label(rb.transform, 0, 0, 114, 32, d.Reward.Replace("  ", " "), _t.TinySize,
                    _t.Heal, _t, TextAnchor.MiddleCenter, "RewardT").raycastTarget = false;
            }
            UiKit.Label(ct, 20, 74, qw - 40, 64, d.Desc, _t.SmallSize, _t.Text, _t,
                TextAnchor.UpperLeft, "Desc").raycastTarget = false;
            if (d.Prog != "")
            {
                var parts = d.Prog.Split('/');
                float frac = parts.Length == 2 && int.Parse(parts[1]) > 0
                    ? Mathf.Clamp01(int.Parse(parts[0]) / (float)int.Parse(parts[1])) : 0f;
                const int bw = qw - 40;
                var (bar, fill, overlay) = UiKit.Bar(ct, 20, 146, bw, 18, _t, _t.Xp);
                fill.rectTransform.offsetMax = new Vector2(1 + (bw - 2) * frac, -1);
                overlay.text = "Прогресс: " + d.Prog;
                overlay.fontSize = _t.TinySize;
                overlay.raycastTarget = false;
            }
            UiKit.Label(ct, 20, 180, qw - 40, 22, "НАГРАДЫ", _t.TinySize, _t.Section, _t,
                TextAnchor.UpperLeft, "Rewards").raycastTarget = false;
            if (d.Reward != "")
                UiKit.Label(ct, 20, 204, qw - 40, 24, d.Reward, _t.SmallSize, _t.Gold, _t,
                    TextAnchor.UpperLeft, "RewardLine").raycastTarget = false;
            if (d.Action != "" && d.Click != null)
            {
                var act = UiKit.WidgetButton(ct, 20, 268, qw - 40, 44, d.Action + "  (ENTER)", _t.SmallSize + 1, _t);
                var actImg = act.GetComponent<Image>();
                if (actImg != null) actImg.color = UITheme.Shade(_t.BtnSelTop, 1f);
                var click = d.Click;
                act.onClick.AddListener(() => click());
            }

            // ── Статистика забега (карточка под квестом) ──
            UiKit.Label(parent, qx, 456, qw, 24, "СТАТИСТИКА ЗАБЕГА", _t.SmallSize, _t.Section, _t,
                TextAnchor.UpperLeft, "RunTitle");
            var run = UiKit.Panel(parent, qx, 488, qw, 250, _t, "RunCard");
            var p = _game.Player!;
            var ts = DateTime.Now - _game.RunStart;
            (string, string)[] stats =
            {
                ("Убито мобов", _game.KillsTotal.ToString()), ("Боссов", _game.BossKills.ToString()),
                ("Элит убито", _game.EliteKilled.ToString()), ("Смертей", _game.Deaths.ToString()),
                ("Уровень", p.Level.ToString()), ("Глубина", _game.Depth.ToString()),
                ("Дней прожито", _game.DaysPlayed.ToString()), ("Шагов", p.StepCounter.ToString()),
                ("Золото добыто", _game.GoldEarned.ToString()), ("Крафтов", _game.ItemsCrafted.ToString()),
                ("Предметов поднято", _game.ItemsLooted.ToString()), ("Квестов сдано", _game.QuestsDone.ToString()),
                ("Время", $"{(int)ts.TotalSeconds / 60}:{(int)ts.TotalSeconds % 60:D2}"),
                ("Зелий", _game.PotionsUsed.ToString()),
            };
            for (int i = 0; i < stats.Length; i++)
            {
                int cx = 20 + i / 7 * 320, cy = 14 + i % 7 * 30;
                UiKit.Label(run.transform, cx, cy, 230, 24, stats[i].Item1, _t.TinySize + 1,
                    _t.TextDim, _t, TextAnchor.UpperLeft, "R" + i).raycastTarget = false;
                UiKit.Label(run.transform, cx + 200, cy, 110, 24, stats[i].Item2, _t.TinySize + 1,
                    _t.Text, _t, TextAnchor.UpperRight, "Rv" + i).raycastTarget = false;
            }

            // ── Строка подсказок ──
            UiKit.Separator(parent, 24, ph - 46, pw - 48, _t);
            UiKit.KeyHints(parent, 24, ph - 34, 22, new[]
            {
                ("L", "закрыть"), ("ЛКМ", "взять / сдать квест"), ("Tab", "статистика забега"),
            }, _t);
        }

        /// <summary>Секция контрактов ремесленника (C2 #9): офферы и принятые
        /// с дедлайном в абсолютных игровых днях (срок — 2 дня).</summary>
        private void DrawContracts(QuestLog quests, Transform parent, ref int y,
            System.Action<string, string, string, string, string, string, System.Action?, Color> pick)
        {
            var contracts = quests.Contracts;
            if (contracts.Count == 0 || y > 760) return; // защита от переполнения колонки
            UiKit.Section(parent, 24, y, 700, "КОНТРАКТЫ РЕМЕСЛЕННИКА", _t.SmallSize, _t);
            y += 32;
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
                    string doLabel = "";
                    if (isOffer)
                    {
                        action = "[ПРИНЯТЬ]";
                        stateColor = _t.QuestStateTake;
                        doLabel = "ПРИНЯТЬ КОНТРАКТ";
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
                        if (ready && !overdue) { onClick = () => _contractTurnIn = idx; doLabel = "СДАТЬ КОНТРАКТ"; }
                        desc = $"Осталось дней: {Math.Max(0, c.DaysLeft(_game.DaysPlayed))}. {desc}";
                    }
                    string reward = $"+{c.Gold} з. +{c.Xp} XP";
                    DrawQuest(parent, y, c.Name, desc, reward, action, onClick, false, stateColor, "contract:" + idx);
                    pick("contract:" + idx, c.Name, desc, reward, "", doLabel, onClick, stateColor);
                    y += 60;
                }
            }
        }

        private string QuestSelectedName()
        {
            var avail = _game.Quests.Available.ToList();
            if (_game.QuestSelected < avail.Count) return avail[_game.QuestSelected];
            return "";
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
