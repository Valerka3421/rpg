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

            var list = _game.CraftableList();
            string sig = $"{_game.CraftTab}|{_game.CraftPage}|{_game.CraftQty}|{list.Count}|{_game.MinigameActive}" +
                         $"|{_game.Player.CraftLevels.Values.Sum()}|{_game.Player.Inventory.GetHashCode()}";
            if (sig != _sig)
            {
                _sig = sig;
                Rebuild(list);
            }

            // Мини-игра: полоса движется сама, Space — удар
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

            if (_pending != null)
            {
                var pg = _pending.Value;
                _pending = null;
                if (pg.craftIdx >= 0) _game.StartCraft(pg.craftIdx);
                if (pg.close) { _game.ScreenMode = Screens.Game; return; }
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
            // Фирменные угловые «заклёпки» главного окна
            UiKit.CornerStuds((RectTransform)_panel.transform, _t);

            UiKit.PanelHeader(parent, 0, 0, 1200, "КУЗНИЦА И МАСТЕРСКАЯ", _t);
            UiKit.CloseButton(parent, 1200 - 10, 3, () => _pending = (-1, true), _t);

            // Табы ремёсел: «Все крафты» + 3 ветки (вкладки «Ветки» больше
            // нет — узлы ремёсел живут на вкладках древа навыков)
            var tabs = RecipeData.CraftTabs;
            int tx = 20;
            for (int i = 0; i < tabs.Length; i++)
            {
                int idx = i;
                bool active = _game.CraftTab == i;
                var tab = UiKit.Node("Tab" + i, null);
                UiKit.Place(tab, parent, tx, 84, 280, 30);
                UiKit.Img(tab, active ? _t.PanelHeader : _t.SlotFill);
                UiKit.Frame((RectTransform)tab.transform,
                    active ? _t.Gold : _t.PanelBorder, 1);
                var tabBtn = tab.AddComponent<Button>();
                tabBtn.targetGraphic = tab.GetComponent<Image>();
                tabBtn.onClick.AddListener(() =>
                {
                    _game.CraftTab = idx;
                    _game.CraftPage = 0;
                    _sig = "";
                });
                UiKit.Label(tab.transform, 0, 0, 280, 30, tabs[i].Name, _t.SmallSize,
                    active ? _t.Gold : _t.TextDim, _t, TextAnchor.MiddleCenter, "TabT");
                tx += 292;
            }

            // Рецепты — 6 строк с материалами и блокировкой по уровню ветки
            // (макет 09: закрытый рецепт — «откроется позже», не крафтится)
            int y = 140;
            int start = _game.CraftPage * 6;
            int branchLevel(string itemKey) => _game.Player.CraftLevels
                .GetValueOrDefault(ItemData.CategoryOf(itemKey), 1);
            for (int i = 0; i < 6 && start + i < list.Count; i++)
            {
                var (key, def) = list[start + i];
                bool unlocked = branchLevel(key) >= def.SkillReq;
                bool hasMats = ItemData.SelectRecipe(key, _game.Player.Inventory).Mats != null;
                var row = UiKit.Panel(parent, 40, y, 1120, 92, _t, "Recipe" + i);
                UiKit.Solid(row.transform, 0, 0, 6, 92,
                    unlocked ? _t.Gold : _t.PanelBorderDark, "Stripe");
                UiKit.Label(row.transform, 20, 8, 400, 26,
                    ItemData.DisplayName(key), _t.BodySize,
                    unlocked ? _t.Text : _t.TextMuted, _t, TextAnchor.UpperLeft, "Name");
                string mats = string.Join(", ",
                    ItemData.RecipesOf(key).FirstOrDefault()?.Materials
                        .Select(m => $"{ItemData.DisplayName(m.Key)} " +
                            $"{_game.Player.ItemCount(m.Key)}/{m.Value}") ?? Array.Empty<string>());
                UiKit.Label(row.transform, 20, 38, 620, 22,
                    unlocked ? mats : $"Откроется на {def.SkillReq} ур. ветки",
                    _t.TinySize, unlocked ? _t.TextDim : _t.TextMuted, _t,
                    TextAnchor.UpperLeft, "Mats");
                UiKit.Label(row.transform, 20, 62, 620, 22, def.Desc, _t.TinySize,
                    _t.TextMuted, _t, TextAnchor.UpperLeft, "Desc");
                if (unlocked)
                {
                    // Размер партии − / + (макет 09: «Крафт ×N»)
                    UiKit.WidgetButton(row.transform, 660, 22, 36, 48, "−", _t.BodySize, _t)
                        .onClick.AddListener(() =>
                        {
                            _game.CraftQty = Math.Max(1, _game.CraftQty - 1);
                            _sig = "";
                        });
                    UiKit.Label(row.transform, 700, 22, 70, 48, "×" + _game.CraftQty,
                        _t.BodySize, _t.Gold, _t, TextAnchor.MiddleCenter, "Qty");
                    UiKit.WidgetButton(row.transform, 774, 22, 36, 48, "+", _t.BodySize, _t)
                        .onClick.AddListener(() =>
                        {
                            _game.CraftQty = Math.Min(9, _game.CraftQty + 1);
                            _sig = "";
                        });
                    var craftBtn = UiKit.WidgetButton(row.transform, 830, 22, 240, 48,
                        "Крафт", _t.SmallSize, _t);
                    craftBtn.interactable = hasMats;
                    int idx = start + i;
                    craftBtn.onClick.AddListener(() =>
                    {
                        // Материалы могли уйти с момента построения списка
                        if (ItemData.SelectRecipe(key, _game.Player.Inventory).Mats == null)
                        {
                            _game.ShowMessage("Недостаточно материалов.");
                            return;
                        }
                        _pending = (idx, false);
                    });
                }
                else
                {
                    UiKit.Label(row.transform, 830, 22, 240, 48,
                        "Ур. ветки: " + def.SkillReq, _t.SmallSize, _t.TextMuted, _t,
                        TextAnchor.MiddleCenter, "Lock");
                }
                y += 100;
            }

            // Страницы: кламп в обе стороны — за списком не листаем
            int pages = _game.CraftPagesCount();
            if (_game.CraftPage >= pages) { _game.CraftPage = pages - 1; }
            UiKit.Separator(parent, 40, 748, 1120, _t);
            var prev = UiKit.WidgetButton(parent, 40, 764, 38, 28, "‹", _t.BodySize, _t);
            prev.interactable = _game.CraftPage > 0;
            prev.onClick.AddListener(() => { _game.CraftPage--; _sig = ""; });
            UiKit.Label(parent, 90, 764, 160, 28,
                $"СТР. {_game.CraftPage + 1} / {pages}", _t.SmallSize, _t.TextDim, _t,
                TextAnchor.MiddleCenter, "Page");
            var next = UiKit.WidgetButton(parent, 250, 764, 38, 28, "›", _t.BodySize, _t);
            next.interactable = _game.CraftPage < pages - 1;
            next.onClick.AddListener(() => { _game.CraftPage++; _sig = ""; });

            // ── Минигейм молота ──
            var mg = UiKit.Panel(parent, 340, 816, 720, 70, _t, "Minigame");
            UiKit.Label(mg.transform, 0, 6, 720, 20, "УДАР МОЛОТОМ — ПРОБЕЛ!",
                _t.BodySize, _t.Gold, _t, TextAnchor.MiddleCenter, "MgTitle");
            var bar = UiKit.Bar(mg.transform, 30, 34, 380, 12, _t, _t.ProgressCraft);
            _mgBar = bar;
            _mgHint = UiKit.Label(mg.transform, 420, 30, 290, 22, "", _t.TinySize,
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

    }
}
