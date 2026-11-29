using Aethelgard.Runtime;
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
    using Aethelgard.Audio;
    /// <summary>
    /// Крафт (порт Render/CraftScreen из ModalScreens): табы ремёсел,
    /// список рецептов с доступностью, минигейм «молот» с 3 зонами качества.
    /// </summary>
    public class CraftUI
    {
        private readonly UIManager _ui;
        private readonly UITheme _t;
        private readonly GameController _game;

        public RectTransform Root = null!;
        private GameObject? _panel;
        private string _sig = "";
        private (int craftIdx, bool close)? _pending;

        // Секция «Ветки» — состояние только этого экрана (в GameController
        // не хранится): вкладка, выбранная ветка, узел к изучению.
        private bool _branchesMode;
        private int _branchSel;
        private string? _pendingLearn;   // «<ветка>:<индекс>» — узел к изучению

        public CraftUI(UIManager ui)
        {
            _ui = ui;
            _t = ui.Theme;
            _game = ui.Game;
        }

        public void Build()
        {
            var go = UiKit.Node("Craft", null);
            Root = UiKit.Attach(go, _ui.Root);
            Root.gameObject.SetActive(false);
        }

        public void Draw(float dt, XnaMouse mouse, XnaMouse prevMouse)
        {
            if (_game.Player == null) return;
            // Мини-игра важнее: при активном молоте показываем список рецептов
            if (_branchesMode && _game.MinigameActive)
            {
                _branchesMode = false;
                _sig = "";
            }

            var list = _game.CraftableList();
            string sig = $"{_game.CraftTab}|{_game.CraftPage}|{_game.CraftQty}|{list.Count}|{_game.MinigameActive}" +
                         $"|{_branchesMode}|{_branchSel}";
            if (_branchesMode)
            {
                // Живой прогресс ветки (Player.CraftLevels/CraftXp) и отметки узлов
                var craftTabs = RecipeData.CraftTabs;
                string bk = craftTabs[Math.Min(_branchSel, craftTabs.Length - 1)].Key;
                sig += $"|{_game.Player.CraftLevels.GetValueOrDefault(bk, 1)}" +
                       $"|{_game.Player.CraftXp.GetValueOrDefault(bk, 0)}" +
                       $"|{_game.Player.CraftNodes.Count}";
            }
            if (sig != _sig)
            {
                _sig = sig;
                Rebuild(list);
            }

            // Минигейм: полоса движется сама, Space — удар
            if (_game.MinigameActive)
            {
                _game.UpdateMinigame(dt);
                UpdateMinigameBar();
                var keys = InputState.Keys;
                var prevKeys = InputState.PrevKeys;
                bool space = keys.IsKeyDown(Microsoft.Xna.Framework.Input.Keys.Space) &&
                             !prevKeys.IsKeyDown(Microsoft.Xna.Framework.Input.Keys.Space);
                bool enter = keys.IsKeyDown(Microsoft.Xna.Framework.Input.Keys.Enter) &&
                             !prevKeys.IsKeyDown(Microsoft.Xna.Framework.Input.Keys.Enter);
                if (space || enter) _game.FinishMinigame();
            }

            if (_pendingLearn != null)
            {
                // Изучение узла ветки: SkillTree.CraftLearn проверяет уровень
                // ветки и отмечает узел; сообщение — как в py activate()
                string key = _pendingLearn;
                _pendingLearn = null;
                int colon = key.IndexOf(':');
                if (colon > 0 && int.TryParse(key[(colon + 1)..], out int idx))
                {
                    var (_, msg) = SkillTree.CraftLearn(_game.Player, key[..colon], idx);
                    _game.ShowMessage(msg);
                }
                _sig = "";
            }

            if (_pending != null)
            {
                var p = _pending.Value;
                _pending = null;
                if (p.craftIdx >= 0) _game.StartCraft(p.craftIdx);
                if (p.close) { _game.ScreenMode = Screens.Game; return; }
                _sig = "";
            }
        }

        private (GameObject root, Image fill, Text overlay)? _mgBar;
        private Text? _mgHint;

        private void Rebuild(System.Collections.Generic.List<(string Key, ItemData.Def Item)> list)
        {
            if (_panel != null) UnityEngine.Object.Destroy(_panel);
            UiKit.ScrimOnce(Root, _t);
            _panel = UiKit.Panel(Root, 360, 90, 1200, 900, _t, "CraftPanel");
            var parent = _panel.transform;

            UiKit.Label(parent, 0, 20, 1200, 44, "КУЗНИЦА И МАСТЕРСКАЯ",
                _t.H1Size, _t.Title, _t, TextAnchor.MiddleCenter, "Title");
            UiKit.CloseButton(parent, 1200 - 10, 10, () => _pending = (-1, true), _t);

            // Табы ремёсел (28px, активный с золотой рамкой — _craft.py)
            // + вкладка «ВЕТКИ» — секция узлов ремесленных веток
            var tabs = RecipeData.CraftTabs;
            int tx = 60;
            for (int i = 0; i < tabs.Length; i++)
            {
                int idx = i;
                bool active = !_branchesMode && _game.CraftTab == i;
                var tab = UiKit.Node("Tab" + i, null);
                UiKit.Place(tab, parent, tx, 84, 270, 28);
                UiKit.Img(tab, active ? UITheme.C(66, 54, 38) : _t.SlotFill);
                UiKit.Frame((RectTransform)tab.transform,
                    active ? _t.Gold : _t.PanelBorder, 1);
                var tabBtn = tab.AddComponent<Button>();
                tabBtn.targetGraphic = tab.GetComponent<Image>();
                tabBtn.onClick.AddListener(() =>
                {
                    _game.CraftTab = idx;
                    _game.CraftPage = 0;
                    _branchesMode = false;
                    _sig = "";
                });
                UiKit.Label(tab.transform, 0, 0, 270, 28, tabs[i].Name, _t.SmallSize,
                    active ? _t.Gold : _t.TextDim, _t, TextAnchor.MiddleCenter, "TabT");
                tx += 280;
            }

            // Вкладка «Ветки»: дерево узлов выбранной ремесленной ветки
            {
                var tab = UiKit.Node("TabBranches", null);
                UiKit.Place(tab, parent, tx, 84, 270, 28);
                UiKit.Img(tab, _branchesMode ? UITheme.C(66, 54, 38) : _t.SlotFill);
                UiKit.Frame((RectTransform)tab.transform,
                    _branchesMode ? _t.Gold : _t.PanelBorder, 1);
                var tabBtn = tab.AddComponent<Button>();
                tabBtn.targetGraphic = tab.GetComponent<Image>();
                tabBtn.onClick.AddListener(() => { _branchesMode = true; _sig = ""; });
                UiKit.Label(tab.transform, 0, 0, 270, 28, "ВЕТКИ", _t.SmallSize,
                    _branchesMode ? _t.Gold : _t.TextDim, _t,
                    TextAnchor.MiddleCenter, "TabT");
            }

            if (_branchesMode)
            {
                DrawBranches(parent);
                return;
            }

            // Рецепты — 5 строк
            int y = 150;
            int start = _game.CraftPage * 5;
            for (int i = 0; i < 5 && start + i < list.Count; i++)
            {
                var (key, def) = list[start + i];
                var row = UiKit.Panel(parent, 40, y, 1120, 92, _t, "Recipe" + i);
                UiKit.Solid(row.transform, 0, 0, 6, 92, _t.Gold, "Stripe");
                UiKit.Label(row.transform, 20, 8, 500, 26, def.Name,
                    _t.BodySize, _t.Text, _t, TextAnchor.UpperLeft, "Name");
                UiKit.Label(row.transform, 20, 38, 700, 44, def.Desc, _t.TinySize,
                    _t.TextDim, _t, TextAnchor.UpperLeft, "Desc");
                var craftBtn = UiKit.WidgetButton(row.transform, 840, 22, 240, 48,
                    "Крафт ×" + _game.CraftQty, _t.SmallSize, _t);
                int idx = start + i;
                craftBtn.onClick.AddListener(() => _pending = (idx, false));
                y += 100;
            }

            // Кнопки страниц «‹ ›»
            var prev = UiKit.WidgetButton(parent, 40, 680, 38, 28, "‹", _t.BodySize, _t);
            prev.onClick.AddListener(() => { _game.CraftPage--; _sig = ""; });
            UiKit.Label(parent, 90, 680, 120, 28,
                $"{_game.CraftPage + 1}", _t.BodySize, _t.Text, _t,
                TextAnchor.MiddleCenter, "Page");
            var next = UiKit.WidgetButton(parent, 220, 680, 38, 28, "›", _t.BodySize, _t);
            next.onClick.AddListener(() => { _game.CraftPage++; _sig = ""; });

            // ── Минигейм молота ──
            var mg = UiKit.Panel(parent, 240, 740, 720, 130, _t, "Minigame");
            UiKit.Label(mg.transform, 0, 8, 720, 24, "УДАР МОЛОТОМ — ПРОБЕЛ!",
                _t.BodySize, _t.Gold, _t, TextAnchor.MiddleCenter, "MgTitle");
            var bar = UiKit.Bar(mg.transform, 40, 44, 260, 12, _t, _t.ProgressCraft);
            _mgBar = bar;
            _mgHint = UiKit.Label(mg.transform, 0, 88, 720, 24, "", _t.TinySize,
                _t.TextDim, _t, TextAnchor.MiddleCenter, "MgHint");
            mg.gameObject.SetActive(_game.MinigameActive);
        }

        private void UpdateMinigameBar()
        {
            // Панель могла быть перестроена — Unity-null проверка уничтоженного бара
            if (_mgBar == null || !_mgBar.Value.root) return;
            // 3 зоны качества (_craft.py): 0.40–0.60 зелёная, 0.25–0.75 жёлтая
            _mgBar.Value.fill.rectTransform.anchorMax = new Vector2(_game.MinigamePos, 1f);
            _mgBar.Value.fill.color =
                _game.MinigamePos is > 0.40f and < 0.60f ? _t.Heal :
                _game.MinigamePos is > 0.25f and < 0.75f ? _t.Crit : _t.HpCrit;
            if (_mgHint != null)
                _mgHint.text = $"Точность позиции: {_game.MinigamePos:F2} — жми ПРОБЕЛ в зелёной зоне";
        }

        // ── Секция «Ветки»: узлы ремесленных веток (py CRAFT_TREES/_skills.py) ──

        private void DrawBranches(Transform parent)
        {
            var p = _game.Player;
            var tabs = RecipeData.CraftTabs;
            if (_branchSel >= tabs.Length) _branchSel = 0;
            string branchKey = tabs[_branchSel].Key;
            var br = SkillTree.CraftBranches.GetValueOrDefault(branchKey);
            if (br == null) return;
            // Уровень и XP ветки живут в Player.CraftLevels/CraftXp
            // (наполняется Rules.AddCraftXp), кривая — RecipeData.SkillXpToNext
            int lvl = p.CraftLevels.GetValueOrDefault(branchKey, 1);
            int xp = p.CraftXp.GetValueOrDefault(branchKey, 0);
            int xpNext = RecipeData.SkillXpToNext(lvl);

            // Суб-вкладки веток — тот же стиль, что у табов ремёсел
            int bx = 60;
            for (int i = 0; i < tabs.Length; i++)
            {
                int idx = i;
                bool active = _branchSel == i;
                var tab = UiKit.Node("BrTab" + i, null);
                UiKit.Place(tab, parent, bx, 140, 360, 30);
                UiKit.Img(tab, active ? UITheme.C(66, 54, 38) : _t.SlotFill);
                UiKit.Frame((RectTransform)tab.transform,
                    active ? _t.Gold : _t.PanelBorder, 1);
                var tabBtn = tab.AddComponent<Button>();
                tabBtn.targetGraphic = tab.GetComponent<Image>();
                tabBtn.onClick.AddListener(() => { _branchSel = idx; _sig = ""; });
                UiKit.Label(tab.transform, 0, 0, 360, 30, tabs[i].Name, _t.SmallSize,
                    active ? _t.Gold : _t.TextDim, _t, TextAnchor.MiddleCenter, "BrTabT");
                bx += 370;
            }

            // Шапка ветки: имя, описание, уровень, XP-прогресс, бонус качества
            UiKit.Label(parent, 60, 186, 1080, 30, br.Name.ToUpperInvariant(),
                _t.H2Size, _t.Title, _t, TextAnchor.UpperLeft, "BrName");
            int qBonus = SkillTree.CraftQualityBonus(p);
            UiKit.Label(parent, 60, 220, 1080, 22,
                $"{br.Desc}   ·   УР. {lvl} / 25 · {xp}/{xpNext} XP" +
                (qBonus > 0 ? $"   ·   качество +{qBonus}" : ""),
                _t.SmallSize, _t.TextDim, _t, TextAnchor.UpperLeft, "BrDesc");
            var xpBar = UiKit.Bar(parent, 60, 250, 1080, 20, _t, _t.ProgressCraft);
            xpBar.fill.rectTransform.anchorMax =
                new Vector2(Mathf.Clamp01((float)xp / Math.Max(1, xpNext)), 1f);
            xpBar.overlay.text = $"{xp}/{xpNext} XP";

            // Узлы ветки: уровень требования, эффект, «Изучить» или галка
            var nodes = SkillTree.CraftTreeFor(p, branchKey);
            int y = 292;
            for (int i = 0; i < nodes.Count; i++)
            {
                var (node, key, unlocked, learned) = nodes[i];
                var row = UiKit.Panel(parent, 40, y, 1120, 66, _t, "CNode" + i);
                UiKit.Solid(row.transform, 0, 0, 6, 66,
                    learned ? _t.Heal : unlocked ? _t.Gold : _t.PanelBorderDark,
                    "Stripe");
                UiKit.Label(row.transform, 20, 6, 600, 24, node.Name, _t.BodySize,
                    learned ? _t.Heal : unlocked ? _t.Text : _t.TextMuted, _t,
                    TextAnchor.UpperLeft, "CNodeName" + i);
                string eff = node.Effects.Count > 0
                    ? SkillTree.DescribeEffects(node.Effects)
                    : "Новый уровень ветки.";
                UiKit.Label(row.transform, 20, 34, 800, 22, eff, _t.TinySize,
                    _t.TextDim, _t, TextAnchor.UpperLeft, "CNodeEff" + i);
                UiKit.Label(row.transform, 640, 6, 200, 24, $"Ур. {node.Level}",
                    _t.SmallSize, unlocked ? _t.Gold : _t.HpCrit, _t,
                    TextAnchor.UpperLeft, "CNodeLvl" + i);
                if (learned)
                {
                    UiKit.Label(row.transform, 850, 16, 250, 30, "✓ ИЗУЧЕНО",
                        _t.SmallSize, _t.Heal, _t, TextAnchor.MiddleCenter,
                        "CNodeDone" + i);
                }
                else if (unlocked)
                {
                    // py: узел открывается уровнем ветки, очки не тратятся
                    var btn = UiKit.WidgetButton(row.transform, 850, 14, 250, 38,
                        "Изучить", _t.SmallSize, _t);
                    btn.onClick.AddListener(() => _pendingLearn = key);
                }
                else
                {
                    UiKit.Label(row.transform, 850, 16, 250, 30,
                        $"Откроется на {node.Level} ур. ветки", _t.TinySize,
                        _t.TextMuted, _t, TextAnchor.MiddleCenter, "CNodeLock" + i);
                }
                y += 72;
            }
        }
    }
}
