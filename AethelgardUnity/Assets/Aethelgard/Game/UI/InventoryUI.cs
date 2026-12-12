using Aethelgard.Runtime;
    using Aethelgard.Render;
    using System.Collections.Generic;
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
    /// Инвентарь (порт Render/InventoryScreen.cs): сетка предметов с страницами,
    /// панель экипировки, кнопки «Использовать»/«Снять», золото.
    /// </summary>
    public class InventoryUI
    {
        private readonly UIManager _ui;
        private readonly UITheme _t;
        private readonly GameController _game;

        public RectTransform Root = null!;
        private GameObject? _panel;
        private string _sig = "";
        private int _useSel = -1;

        public InventoryUI(UIManager ui)
        {
            _ui = ui;
            _t = ui.Theme;
            _game = ui.Game;
        }

        public void Build()
        {
            var go = UiKit.Node("Inventory", null);
            Root = UiKit.Attach(go, _ui.Root);
            Root.gameObject.SetActive(false);
        }

        public void Draw(XnaMouse mouse, XnaMouse prevMouse)
        {
            var p = _game.Player;
            if (p == null) return;

            // Золото/экипировка в сигнатуре: иначе лейблы могли устареть,
            // пока панель открыта (трата золота в магазине и т.п.)
            string sig = $"{_game.CurrentPage}|{p.Inventory.Count}|{p.Gold}" +
                $"|{p.Weapon}|{p.Armor}|{p.Head}|{p.Legs}|{p.Boots}";
            if (sig != _sig)
            {
                _sig = sig;
                Rebuild(p);
            }
            _useSel = -1;
            // Обработанные клики записаны в _pendingAction
            if (_pendingAction != null)
            {
                var a = _pendingAction.Value;
                _pendingAction = null;
                if (a.use != null) _game.UseInventoryItem(a.use);
                if (a.unequip != null) _game.UnequipInventorySlot(a.unequip);
                if (a.pageDelta != 0) _game.ChangeInventoryPage(a.pageDelta);
                if (a.close) { _game.ScreenMode = Screens.Game; return; }
                _sig = ""; // перерисовать
            }
        }

        private (string? use, string? unequip, int pageDelta, bool close)? _pendingAction;

        private void Rebuild(Player p)
        {
            if (_panel != null) UnityEngine.Object.Destroy(_panel);
            // Модальное окно python-final (_base.py): scrim + панель + крестик
            UiKit.ScrimOnce(Root, _t);
            _panel = UiKit.Panel(Root, 240, 68, 1440, 952, _t, "InvPanel");
            // Фирменные угловые «заклёпки» главного модального окна
            UiKit.CornerStuds((RectTransform)_panel.transform, _t);
            var parent = _panel.transform;

            // Шапка окна: полоса 40px с золотым титулом + линия снизу
            UiKit.PanelHeader(parent, 0, 0, 1440, "ИНВЕНТАРЬ", _t);
            UiKit.CloseButton(parent, 1440 - 6, 3, () => _pendingAction = (null, null, 0, true), _t);
            UiKit.Label(parent, 24, 54, 400, 24,
                $"Золото: {_game.Player!.Gold}    Стр. {_game.CurrentPage + 1}/{_game.InventoryPagesCount()}",
                _t.SmallSize, _t.Gold, _t, TextAnchor.UpperLeft, "Gold");
            UiKit.Separator(parent, 24, 86, 1440 - 48, _t);

            // Сетка 10×10: одна ячейка на СТЕК (количество — бейджем),
            // индексы совпадают с Player.InventoryStacks() для хоткеев 1–8
            var stacks = p.InventoryStacks();
            int slotSize = 64, gap = 4, cols = 10;
            int startX = 24, startY = 110;
            for (int i = 0; i < 100; i++)
            {
                string? key = i < stacks.Count ? stacks[i].Key : null;
                int count = i < stacks.Count ? stacks[i].Count : 0;
                int col = i % cols, row = i / cols;
                var slot = UiKit.Slot(parent, startX + col * (slotSize + gap),
                    startY + row * (slotSize + gap), slotSize, _t, "Slot" + i);
                UiKit.Frame((RectTransform)slot.transform,
                    key != null ? _t.PanelBorder : _t.SlotBorderEmpty, 1);
                if (key != null)
                {
                    var def = ItemData.GetItemData(key);
                    ItemIcons.Attach(slot.transform, key, 4, 4,
                        slotSize - 8, slotSize - 8, rarity: ItemData.AffixRarityOf(key));
                    if (count > 1)
                    {
                        // Бейдж у нижнего края слота (у верхнего — налезал
                        // на иконку и читался как «артефакт» соседней строки)
                        var badge = UiKit.Label(slot.transform, 4, slotSize - 20, slotSize - 8, 14,
                            "x" + count, _t.TinySize, _t.Gold, _t,
                            TextAnchor.LowerRight, "Stack");
                        badge.raycastTarget = false;
                        badge.gameObject.AddComponent<Shadow>().effectColor =
                            new Color(0, 0, 0, 0.9f);
                    }
                    int captured = i;
                    var btn = slot.AddComponent<Button>();
                    btn.onClick.AddListener(() => ShowActions(key, captured));
                    AddHover(slot, key, def, _t);
                }
            }

            // Экипировка — правая колонка, заголовок-секция + разделитель
            int ex = startX + cols * (slotSize + gap) + 40;
            UiKit.Label(parent, ex, 110, 380, 24, "ЭКИПИРОВКА", _t.SmallSize, _t.Section, _t,
                TextAnchor.UpperLeft, "EqTitle");
            UiKit.Separator(parent, ex, 138, 380, _t);
            string[] eqNames = { "Оружие", "Броня", "Шлем", "Ноги", "Обувь" };
            string?[] eqKeys = { p.Weapon, p.Armor, p.Head, p.Legs, p.Boots };
            int ey = 146;
            for (int i = 0; i < eqKeys.Length; i++)
            {
                string? k = eqKeys[i];
                UiKit.Label(parent, ex, ey + i * 46, 110, 22, eqNames[i], _t.SmallSize,
                    _t.TextDim, _t, TextAnchor.UpperLeft, "EqN" + i);
                var val = UiKit.Label(parent, ex + 120, ey + i * 46, 260, 22,
                    k != null ? ItemData.DisplayName(k) : "—", _t.SmallSize,
                    k != null ? ItemData.DisplayColor(k).U() : _t.TextMuted, _t,
                    TextAnchor.UpperLeft, "EqV" + i);
                if (k != null)
                {
                    string captured = k;
                    var btn = val.gameObject.AddComponent<Button>();
                    btn.onClick.AddListener(() =>
                        _pendingAction = (null, captured, 0, false));
                }
            }

            // Кнопки страниц «‹ ›» 38×28 (python) + закрытие
            int by = startY + 10 * (slotSize + gap) + 16;
            var prev = UiKit.WidgetButton(parent, startX, by, 38, 28, "‹",
                _t.BodySize, _t);
            prev.onClick.AddListener(() => _pendingAction = (null, null, -1, false));
            var next = UiKit.WidgetButton(parent, startX + 50, by, 38, 28, "›",
                _t.BodySize, _t);
            next.onClick.AddListener(() => _pendingAction = (null, null, 1, false));

            // Панель действий по выбору
            if (_useSel >= 0 && _selKey != null)
            {
                var def = ItemData.GetItemData(_selKey);
                var actions = UiKit.Panel(parent, ex - 20, 420, 460, 130, _t, "Actions");
                UiKit.PanelHeader(actions.transform, 0, 0, 460, "ПРЕДМЕТ", _t);
                UiKit.Label(actions.transform, 14, 48, 460 - 28, 26, def.Name, _t.BodySize,
                    _t.Gold, _t, TextAnchor.UpperLeft, "SelName");
                // Кнопка действия — только для предметов, применяемых напрямую:
                // раньше «Использовать» была и на материалах, где она ничего
                // не делала, кроме траты предмета впустую
                if (ItemData.IsUsable(def))
                {
                    var use = UiKit.WidgetButton(actions.transform, 40, 84, 200, 36,
                        ItemData.IsEquipment(def) ? "Надеть" : "Использовать",
                        _t.SmallSize, _t);
                    use.onClick.AddListener(() =>
                    {
                        _pendingAction = (_selKey, null, 0, false);
                        _useSel = -1;
                    });
                }
                var drop = UiKit.WidgetButton(actions.transform, 260, 84, 200, 36,
                    "Отмена", _t.SmallSize, _t);
                drop.onClick.AddListener(() => { _useSel = -1; _sig = ""; });
            }
        }

        private string? _selKey;

        private void ShowActions(string key, int idx)
        {
            _selKey = key;
            _useSel = idx;
            _sig = ""; // перерисовать
        }

        /// <summary>Тултип предмета на НЕПРОЗРАЧНОЙ панели (раньше текст
        /// висел прямо над интерфейсом и читался сквозь него).</summary>
        private static void AddHover(GameObject slot, string itemKey, ItemData.Def def, UITheme t)
        {
            var affixLines = ItemData.ParseAffixes(itemKey)
                .Select(a => ItemData.FormatAffix(a.Stat, a.Val))
                .ToList();
            string affixText = affixLines.Count > 0
                ? "\n" + string.Join("\n", affixLines) : "";
            string hint = ItemData.IsUsable(def)
                ? (ItemData.IsEquipment(def)
                    ? "\n<color=#5ADCD2>Клик — надеть</color>"
                    : "\n<color=#5ADCD2>Клик — использовать</color>")
                : "";
            string text = "<b>" + ItemData.DisplayName(itemKey) + "</b>" +
                (ItemData.AffixRarityOf(itemKey) > 0 ? " <color=#78B4FF>(редкий)</color>" : "") +
                "\nЦена: " + ItemData.SellPrice(itemKey) + " ◆" + affixText +
                "\n" + def.Desc + hint;

            // Панель кладём НЕ внутрь слота: как ребёнок слота она рисовалась
            // под следующими слотами сетки и её не было видно. Держим её на
            // уровне сетки, поверх всех слотов, рядом со слотом предмета.
            // Именно через Place: он регистрирует размер панели, иначе
            // подпись внутри неё раскладывается по размеру всей сетки.
            var tip = UiKit.Node("HoverTip", null);
            var grid = slot.transform.parent;
            const int tw = 316, th = 292;
            var (pw, ph) = UiKit.ParentSize(grid);
            var sp = ((RectTransform)slot.transform).anchoredPosition;
            int slotLeft = Mathf.RoundToInt(sp.x + pw / 2f - 32f);
            bool flip = slotLeft + 32 + tw > pw; // у правого края — влево
            int x = slotLeft + (flip ? -(32 + tw) : 32);
            int y = Mathf.RoundToInt(ph / 2f - sp.y - 32f);
            UiKit.Place(tip, grid,
                Mathf.Clamp(x, 0, (int)pw - tw), Mathf.Clamp(y, 0, (int)ph - th), tw, th);
            UiKit.Img(tip, UITheme.C(16, 14, 26, 246f / 255f));
            UiKit.Frame((RectTransform)tip.transform, t.PanelBorder, 1);
            var desc = UiKit.Label(tip.transform, 12, 10, 292, 272, text,
                t.TinySize + 1, t.Ink, t, TextAnchor.UpperLeft, "HoverDesc");
            desc.supportRichText = true;
            tip.SetActive(false);

            var trigger = slot.AddComponent<UnityEngine.EventSystems.EventTrigger>();
            var entry = new UnityEngine.EventSystems.EventTrigger.Entry
            { eventID = UnityEngine.EventSystems.EventTriggerType.PointerEnter };
            entry.callback.AddListener(_ => { tip.SetActive(true); tip.transform.SetAsLastSibling(); });
            trigger.triggers.Add(entry);
            var exit = new UnityEngine.EventSystems.EventTrigger.Entry
            { eventID = UnityEngine.EventSystems.EventTriggerType.PointerExit };
            exit.callback.AddListener(_ => tip.SetActive(false));
            trigger.triggers.Add(exit);
        }
    }
}
