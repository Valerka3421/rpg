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

        private int _sel = -1;                       // рецепт в панели справа

        private void Rebuild(System.Collections.Generic.List<(string Key, ItemData.Def Item)> list)
        {
            if (_panel != null) UnityEngine.Object.Destroy(_panel);
            // Окно по макету 09: слева список рецептов, справа — карточка
            // рецепта с ингредиентами, кнопкой «Создать» и мини-игрой молота
            UiKit.ScrimOnce(Root, _t);
            _panel = UiKit.Panel(Root, 240, 68, 1440, 952, _t, "CraftPanel");
            var parent = _panel.transform;
            const int pw = 1440, ph = 952;
            // Фирменные угловые «заклёпки» главного модального окна
            UiKit.CornerStuds((RectTransform)_panel.transform, _t);

            UiKit.PanelHeader(parent, 0, 0, pw, "КУЗНИЦА И МАСТЕРСКАЯ", _t);
            UiKit.CloseButton(parent, pw - 6, 3, () => _pending = (-1, true), _t);

            // Табы ремёсел: «Все крафты» + 3 ветки (вкладки «Ветки» больше
            // нет — узлы ремёсел живут на вкладках древа навыков)
            var tabs = RecipeData.CraftTabs;
            int tx = 24;
            for (int i = 0; i < tabs.Length; i++)
            {
                int idx = i;
                bool active = _game.CraftTab == i;
                var tab = UiKit.Node("Tab" + i, null);
                UiKit.Place(tab, parent, tx, 52, 230, 28);
                UiKit.Img(tab, active ? _t.PanelHeader : _t.SlotFill);
                UiKit.Frame((RectTransform)tab.transform,
                    active ? _t.Gold : _t.PanelBorder, 1);
                var tabBtn = tab.AddComponent<Button>();
                tabBtn.targetGraphic = tab.GetComponent<Image>();
                tabBtn.onClick.AddListener(() =>
                {
                    _game.CraftTab = idx;
                    _game.CraftPage = 0;
                    _sel = -1;
                    _sig = "";
                });
                UiKit.Label(tab.transform, 0, 0, 230, 28, tabs[i].Name, _t.SmallSize,
                    active ? _t.Gold : _t.TextDim, _t, TextAnchor.MiddleCenter, "TabT");
                tx += 238;
            }
            UiKit.Separator(parent, 24, 90, pw - 48, _t);

            // ── Слева: 8 строк списка, блокировка по уровню ветки
            //    (макет 09: закрытый рецепт — «откроется позже», не крафтится) ──
            const int lw = 560;
            int branchLevel(string itemKey) => _game.Player.CraftLevels
                .GetValueOrDefault(ItemData.CategoryOf(itemKey), 1);
            int y = 104;
            int start = _game.CraftPage * 8;
            if (_sel < start || _sel >= Math.Min(start + 8, list.Count)) _sel = start < list.Count ? start : -1;
            for (int i = 0; i < 8 && start + i < list.Count; i++)
            {
                var (key, def) = list[start + i];
                int rowIdx = start + i;
                bool unlocked = branchLevel(key) >= def.SkillReq;
                bool selected = _sel == rowIdx;
                var row = UiKit.Panel(parent, 24, y, lw, 50, _t, "Recipe" + i);
                var cardImg = row.GetComponent<Image>();
                cardImg.color = selected ? _t.PanelHeader : _t.PanelDark;
                for (int c = 0; c < row.transform.childCount; c++)
                {
                    var img = row.transform.GetChild(c).GetComponent<Image>();
                    if (img != null) img.color = selected ? _t.Gold : _t.PanelBorderDark;
                }
                ItemIcons.Attach(row.transform, key, 8, 8, 34, 34);
                UiKit.Label(row.transform, 52, 0, lw - 190, 50, ItemData.DisplayName(key), _t.SmallSize,
                    unlocked ? _t.Text : _t.TextMuted, _t, TextAnchor.MiddleLeft, "Name")
                    .raycastTarget = false;
                UiKit.Label(row.transform, lw - 150, 0, 134, 50,
                    unlocked ? "ур. " + def.SkillReq : "откроется позже",
                    _t.TinySize + 1, unlocked ? _t.Heal : _t.HpCrit, _t,
                    TextAnchor.MiddleRight, "Lvl").raycastTarget = false;
                int captured = rowIdx;
                var btn = row.AddComponent<Button>();
                btn.targetGraphic = cardImg;
                btn.onClick.AddListener(() => { _sel = captured; _sig = ""; });
                y += 56;
            }

            // Страницы: кламп в обе стороны — за списком не листаем
            int pages = _game.CraftPagesCount();
            if (_game.CraftPage >= pages) { _game.CraftPage = pages - 1; }
            var prev = UiKit.WidgetButton(parent, 24, y + 10, 38, 28, "‹", _t.BodySize, _t);
            prev.interactable = _game.CraftPage > 0;
            prev.onClick.AddListener(() => { _game.CraftPage--; _sel = -1; _sig = ""; });
            UiKit.Label(parent, 72, y + 12, 200, 26,
                $"СТР. {_game.CraftPage + 1} / {pages}", _t.TinySize + 1, _t.TextDim, _t,
                TextAnchor.MiddleLeft, "Page");
            var next = UiKit.WidgetButton(parent, 280, y + 10, 38, 28, "›", _t.BodySize, _t);
            next.interactable = _game.CraftPage < pages - 1;
            next.onClick.AddListener(() => { _game.CraftPage++; _sel = -1; _sig = ""; });

            // ── Справа: рецепт ──
            const int rx = 616, rw = 800;
            var pl = _game.Player;
            if (_sel >= 0 && _sel < list.Count)
            {
                var (key, def) = list[_sel];
                bool unlocked = branchLevel(key) >= def.SkillReq;
                var (mats, count, _) = ItemData.SelectRecipe(key, pl.Inventory);
                bool hasMats = mats != null;
                if (mats == null)
                    mats = ItemData.RecipesOf(key).FirstOrDefault()?.Materials;

                UiKit.Label(parent, rx, 100, rw, 26, "РЕЦЕПТ:  " + ItemData.DisplayName(key).ToUpperInvariant(),
                    _t.SmallSize, _t.Section, _t, TextAnchor.UpperLeft, "RecipeTitle");
                var head = UiKit.Panel(parent, rx, 132, rw, 64, _t, "RecipeHead");
                ItemIcons.Attach(head.transform, key, 12, 12, 40, 40);
                UiKit.Label(head.transform, 64, 0, rw - 80, 64, ItemData.DisplayName(key), _t.BodySize,
                    unlocked ? _t.Text : _t.TextMuted, _t, TextAnchor.MiddleLeft, "Name").raycastTarget = false;

                UiKit.Label(parent, rx, 212, rw, 22, "ИНГРЕДИЕНТЫ", _t.SmallSize, _t.Section, _t,
                    TextAnchor.UpperLeft, "IngTitle");
                int iy = 242;
                foreach (var m in mats ?? Enumerable.Empty<KeyValuePair<string, int>>())
                {
                    int have = pl.ItemCount(m.Key);
                    bool ok = have >= m.Value * _game.CraftQty;
                    UiKit.Solid(parent, rx + 4, iy + 7, 10, 10, ok ? _t.Heal : _t.HpCrit, "Dot");
                    UiKit.Label(parent, rx + 26, iy, 380, 24, ItemData.DisplayName(m.Key), _t.SmallSize,
                        ok ? _t.Text : _t.TextDim, _t, TextAnchor.UpperLeft, "Ing").raycastTarget = false;
                    int need = m.Value * _game.CraftQty;
                    UiKit.Label(parent, rx + 400, iy, 396, 24,
                        $"{Math.Min(have, need)} / {need} шт.",
                        _t.SmallSize, ok ? _t.Gold : _t.HpCrit, _t, TextAnchor.UpperRight, "IngN")
                        .raycastTarget = false;
                    iy += 28;
                }
                if (mats == null)
                    UiKit.Label(parent, rx, iy, rw, 24, "Рецепт неизвестен.", _t.SmallSize, _t.TextMuted,
                        _t, TextAnchor.UpperLeft, "IngNone").raycastTarget = false;

                // ── Действия: партия − / + и «Создать» ──
                int ay = Math.Max(iy + 14, 330);
                if (unlocked)
                {
                    var create = UiKit.WidgetButton(parent, rx, ay, 250, 44, "СОЗДАТЬ  (ENTER)", _t.SmallSize + 1, _t);
                    create.GetComponent<Image>().color = UITheme.Shade(_t.BtnSelTop, 1f);
                    create.interactable = hasMats;
                    int idx = _sel;
                    create.onClick.AddListener(() =>
                    {
                        // Материалы могли уйти с момента построения списка
                        if (ItemData.SelectRecipe(key, pl.Inventory).Mats == null)
                        {
                            _game.ShowMessage("Недостаточно материалов.");
                            return;
                        }
                        _pending = (idx, false);
                    });
                    UiKit.WidgetButton(parent, rx + 274, ay, 40, 44, "−", _t.BodySize, _t)
                        .onClick.AddListener(() => { _game.CraftQty = Math.Max(1, _game.CraftQty - 1); _sig = ""; });
                    UiKit.Label(parent, rx + 318, ay, 60, 44, "×" + _game.CraftQty, _t.BodySize, _t.Gold, _t,
                        TextAnchor.MiddleCenter, "Qty").raycastTarget = false;
                    UiKit.WidgetButton(parent, rx + 380, ay, 40, 44, "+", _t.BodySize, _t)
                        .onClick.AddListener(() => { _game.CraftQty = Math.Min(9, _game.CraftQty + 1); _sig = ""; });
                    UiKit.Label(parent, rx, ay + 50, rw, 22,
                        def.Desc ?? "", _t.TinySize, _t.TextMuted, _t, TextAnchor.UpperLeft, "Desc")
                        .raycastTarget = false;
                }
                else
                {
                    var create = UiKit.WidgetButton(parent, rx, ay, 250, 44, "СОЗДАТЬ  (ENTER)", _t.SmallSize + 1, _t);
                    create.GetComponent<Image>().color = UITheme.Shade(_t.BtnSelTop, 1f);
                    create.interactable = false;
                    UiKit.Label(parent, rx, ay + 50, rw, 22,
                        $"Откроется на {def.SkillReq} ур. ветки.", _t.SmallSize, _t.TextMuted, _t,
                        TextAnchor.UpperLeft, "Lock").raycastTarget = false;
                }
            }
            else
            {
                UiKit.Label(parent, rx, 50, rw, 26, "РЕЦЕПТ", _t.SmallSize, _t.Section, _t,
                    TextAnchor.UpperLeft, "RecipeTitle");
                UiKit.Label(parent, rx, 90, rw, 24, "Выберите рецепт в списке.", _t.SmallSize, _t.TextMuted,
                    _t, TextAnchor.UpperLeft, "RecipeHint").raycastTarget = false;
            }

            // ── Мини-игра молота ──
            var mg = UiKit.Panel(parent, rx, 500, rw, 96, _t, "Minigame");
            UiKit.Label(mg.transform, 0, 8, rw, 22, "УДАР МОЛОТОМ — ПРОБЕЛ!",
                _t.BodySize, _t.Gold, _t, TextAnchor.MiddleCenter, "MgTitle");
            UiKit.Label(mg.transform, 20, 38, 110, 20, "ПРОГРЕСС", _t.TinySize, _t.Section, _t,
                TextAnchor.UpperLeft, "MgCap").raycastTarget = false;
            var bar = UiKit.Bar(mg.transform, 130, 36, rw - 150, 16, _t, _t.ProgressCraft);
            _mgBar = bar;
            _mgHint = UiKit.Label(mg.transform, 20, 62, rw - 40, 22, "", _t.TinySize,
                _t.TextDim, _t, TextAnchor.MiddleCenter, "MgHint");
            mg.gameObject.SetActive(_game.MinigameActive);

            // ── Строка подсказок ──
            UiKit.Separator(parent, 24, ph - 46, pw - 48, _t);
            UiKit.KeyHints(parent, 24, ph - 34, 22, new[]
            {
                ("K", "закрыть"), ("ЛКМ", "выбрать рецепт"), ("Пробел", "удар молота"),
            }, _t);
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
