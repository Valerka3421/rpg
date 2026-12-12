using System.Linq;
    using Aethelgard.Systems;
    using UnityEngine;
    using UnityEngine.UI;
    using XnaMouse = Microsoft.Xna.Framework.Input.MouseState;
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
    /// <summary>
    /// Характеристики (порт Render/StatsScreen): 6 статов с «+»,
    /// производные статы, перки, навыки ремёсел.
    /// </summary>
    public class StatsUI
    {
        private readonly UIManager _ui;
        private readonly UITheme _t;
        private readonly GameController _game;

        public RectTransform Root = null!;
        private GameObject? _panel;
        private string _sig = "";
        private int? _allocate;

        public StatsUI(UIManager ui)
        {
            _ui = ui;
            _t = ui.Theme;
            _game = ui.Game;
        }

        public void Build()
        {
            var go = UiKit.Node("Stats", null);
            Root = UiKit.Attach(go, _ui.Root);
            Root.gameObject.SetActive(false);
        }

        public void Draw(XnaMouse mouse, XnaMouse prevMouse)
        {
            var p = _game.Player;
            if (p == null) return;
            string sig = $"{p.FreePoints}|{p.Level}|{_game.KillsTotal}|{_game.Deaths}";
            if (sig != _sig)
            {
                _sig = sig;
                Rebuild(p);
            }
            if (_allocate != null)
            {
                _game.AllocateStat(_allocate.Value);
                _allocate = null;
                _sig = "";
            }
        }

        private void Rebuild(Player p)
        {
            if (_panel != null) UnityEngine.Object.Destroy(_panel);
            // Окно по макету 05: слева атрибуты с полосами и «+», справа —
            // производные в ячейках, особенность класса и статистика забега
            UiKit.ScrimOnce(Root, _t);
            _panel = UiKit.Panel(Root, 240, 68, 1440, 952, _t, "StatsPanel");
            // Фирменные угловые «заклёпки» главного модального окна
            UiKit.CornerStuds((RectTransform)_panel.transform, _t);
            var parent = _panel.transform;
            const int pw = 1440, ph = 952;

            // Шапка окна: полоса 40px с титулом + крестик
            UiKit.PanelHeader(parent, 0, 0, pw, "ХАРАКТЕРИСТИКИ", _t);
            UiKit.CloseButton(parent, pw - 6, 3,
                () => _game.ScreenMode = Screens.Game, _t);
            // Подзаголовок (класс/уровень) и бейдж свободных очков
            UiKit.Label(parent, 24, 52, 600, 26,
                $"{p.ClassName} · Ур. {p.Level}",
                _t.BodySize, _t.TitleLight, _t, TextAnchor.UpperLeft, "Subtitle");
            UiKit.Badge(parent, pw - 24 - 190, 50, 190, 30,
                $"Очков: {p.FreePoints}", _t.SmallSize, _t);
            UiKit.Separator(parent, 24, 86, pw - 48, _t);

            var stats = Player.ComputeStats(p.Str, p.Agi, p.Vit, p.Luk,
                p.DfStat, p.IntStat, p.Level, p.Weapon, p.Armor, p.Head,
                p.Legs, p.Boots, ClassData.Data(p.ClassKey).Effects);

            // ── Атрибуты: номер, имя, полоса цвета атрибута, значение, «+» ──
            (string Label, int Value, int Idx, Color C)[] attrs =
            {
                ("Сила (STR)", p.Str, 0, _t.BarStr),
                ("Ловкость (AGI)", p.Agi, 1, _t.BarAgi),
                ("Стойкость (VIT)", p.Vit, 2, _t.BarVit),
                ("Удача (LUK)", p.Luk, 3, _t.BarLuk),
                ("Защита (DEF)", p.DfStat, 4, _t.BarDef),
                ("Интеллект (INT)", p.IntStat, 5, _t.BarInt),
            };
            const int ax = 40;
            int y = 108;
            foreach (var (label, value, idx, color) in attrs)
            {
                var row = UiKit.Panel(parent, ax, y, 660, 44, _t, "Attr_" + idx);
                var rt = row.transform;
                UiKit.Label(rt, 14, 0, 250, 44, $"{idx + 1}. {label}", _t.SmallSize,
                    _t.Text, _t, TextAnchor.UpperLeft, "L").raycastTarget = false;
                const int bw = 250;
                var (bar, fill, overlay) = UiKit.Bar(rt, 268, 14, bw, 18, _t, color);
                // шкала — до 12 (максимум макета); выше — полоса целиком
                float frac = Mathf.Clamp01(value / 12f);
                fill.rectTransform.offsetMax = new Vector2(1 + (bw - 2) * frac, -1);
                overlay.text = value.ToString();
                overlay.fontSize = _t.TinySize;
                overlay.raycastTarget = false;
                overlay.color = _t.Text;
                if (p.FreePoints > 0)
                {
                    var plus = UiKit.WidgetButton(rt, 606, 4, 40, 36, "+", _t.H2Size, _t);
                    plus.GetComponent<Image>().color = UITheme.Shade(_t.BtnSelTop, 1f);
                    int captured = idx;
                    plus.onClick.AddListener(() => _allocate = captured);
                }
                y += 54;
            }
            UiKit.Label(parent, ax, y + 4, 660, 22,
                "«+» — добавить очко:  STR/VIT — урон и здоровье,  DEF — защита,  LUK — крит и удача",
                _t.TinySize, _t.TextMuted, _t, TextAnchor.UpperLeft, "AttrNote").raycastTarget = false;

            // ── Ремёсла: уровень и опыт ветки ──
            int sy = y + 46;
            UiKit.Section(parent, ax, sy, 660, "РЕМЁСЛА", _t.SmallSize, _t);
            int cy = sy + 34;
            foreach (var branch in RecipeData.CraftTabs)
            {
                if (branch.Key == "all") continue; // «Все крафты» — не ремесло
                int lvl = p.CraftLevels.GetValueOrDefault(branch.Key, 1);
                int xp = p.CraftXp.GetValueOrDefault(branch.Key, 0);
                UiKit.Label(parent, ax, cy, 400, 22, branch.Name, _t.TinySize + 1,
                    _t.TextDim, _t, TextAnchor.UpperLeft, "C" + cy).raycastTarget = false;
                UiKit.Label(parent, ax + 400, cy, 260, 22, $"ур. {lvl}   ·   {xp} XP", _t.TinySize + 1,
                    _t.Gold, _t, TextAnchor.UpperRight, "Cl" + cy).raycastTarget = false;
                cy += 28;
            }

            // ── Производные: ячейки 3×5 ──
            const int dx = 760;
            UiKit.Section(parent, dx, 92, 656, "ПРОИЗВОДНЫЕ", _t.SmallSize, _t);
            (string, string)[] derived =
            {
                ("Здоровье", $"{p.Hp}/{stats.MaxHp}"),
                ("Мана", $"{p.Mana}/{stats.MaxMana}"),
                ("Атака", stats.Atk.ToString()),
                ("Защита", stats.Df.ToString()),
                ("Уклонение", $"{Mathf.RoundToInt(stats.Dodge * 100)}%"),
                ("Крит. удар", $"{Mathf.RoundToInt(stats.Crit * 100)}%"),
                ("Золото", p.Gold.ToString()),
                ("Опыт", $"{p.Xp}/{p.XpNext}"),
                ("Трофеи", p.Trophies.ToString()), // одной строкой: боссы + рейд + «Эхо руин»
            };
            int cellW = (656 - 16) / 3;
            for (int i = 0; i < derived.Length; i++)
            {
                int cx = dx + i % 3 * (cellW + 8), cyy = 126 + i / 3 * 54;
                var cell = UiKit.Panel(parent, cx, cyy, cellW, 46, _t, "Cell" + i);
                UiKit.Label(cell.transform, 12, 0, cellW - 24, 46, derived[i].Item1, _t.TinySize,
                    _t.TextDim, _t, TextAnchor.MiddleLeft, "N").raycastTarget = false;
                UiKit.Label(cell.transform, 12, 0, cellW - 24, 46, derived[i].Item2, _t.SmallSize,
                    _t.Gold, _t, TextAnchor.MiddleRight, "V").raycastTarget = false;
            }

            // ── Особенность класса ──
            int ky = 126 + 3 * 54 + 18;
            UiKit.Section(parent, dx, ky, 656, "ОСОБЕННОСТИ КЛАССА", _t.SmallSize, _t);
            UiKit.Label(parent, dx, ky + 30, 656, 48, ClassData.Get(p.ClassKey)?.Perk ?? "",
                _t.SmallSize, _t.Text, _t, TextAnchor.UpperLeft, "Perk").raycastTarget = false;

            // ── Статистика забега ──
            (string, string)[] run =
            {
                ("Убито монстров", _game.KillsTotal.ToString()),
                ("Смертей", _game.Deaths.ToString()),
                ("Элит убито", _game.EliteKilled.ToString()),
                ("Поднято предметов", _game.ItemsLooted.ToString()),
                ("Дней прожито", _game.DaysPlayed.ToString()),
            };
            int ry = ky + 96;
            UiKit.Section(parent, dx, ry, 656, "СТАТИСТИКА ЗАБЕГА", _t.SmallSize, _t);
            ry += 32;
            for (int i = 0; i < run.Length; i++)
            {
                int cx = dx + i / 3 * 336, cyy = ry + i % 3 * 28;
                UiKit.Label(parent, cx, cyy, 220, 24, run[i].Item1, _t.TinySize + 1,
                    _t.TextDim, _t, TextAnchor.UpperLeft, "R" + i).raycastTarget = false;
                UiKit.Label(parent, cx + 220, cyy, 100, 24, run[i].Item2, _t.TinySize + 1,
                    _t.Text, _t, TextAnchor.UpperRight, "Rv" + i).raycastTarget = false;
            }

            // ── Строка подсказок ──
            UiKit.Separator(parent, 24, ph - 46, pw - 48, _t);
            UiKit.KeyHints(parent, 24, ph - 34, 22, new[]
            {
                ("C", "закрыть"), ("ЛКМ «+»", "добавить очко атрибута"),
            }, _t);
        }
    }
}
