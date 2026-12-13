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
                if (a.close) { _selKey = null; _game.ScreenMode = Screens.Game; return; }
                _sig = ""; // перерисовать
            }
        }

        private (string? use, string? unequip, int pageDelta, bool close)? _pendingAction;

        private void Rebuild(Player p)
        {
            if (_panel != null) UnityEngine.Object.Destroy(_panel);
            // Модальное окно по макету 04: scrim + панель + крестик
            UiKit.ScrimOnce(Root, _t);
            _panel = UiKit.Panel(Root, 240, 68, 1440, 952, _t, "InvPanel");
            // Фирменные угловые «заклёпки» главного модального окна
            UiKit.CornerStuds((RectTransform)_panel.transform, _t);
            var parent = _panel.transform;
            const int pw = 1440, ph = 952;

            // Шапка окна: полоса 40px с золотым титулом + крестик
            UiKit.PanelHeader(parent, 0, 0, pw, "ИНВЕНТАРЬ", _t);
            UiKit.CloseButton(parent, pw - 6, 3, () => _pendingAction = (null, null, 0, true), _t);
            UiKit.Label(parent, 24, 52, 400, 24,
                $"Золото: {p.Gold} ◆   Стр. {_game.CurrentPage + 1}/{_game.InventoryPagesCount()}",
                _t.SmallSize, _t.Gold, _t, TextAnchor.UpperLeft, "Gold");
            UiKit.Separator(parent, 24, 84, pw - 48, _t);

            // ── Сетка 10×10 (слот 48): одна ячейка на СТЕК (количество — бейджем),
            //    индексы совпадают с Player.InventoryStacks() для хоткеев 1–8 ──
            var stacks = p.InventoryStacks();
            const int slotSize = 48, gap = 6, cols = 10;
            // выбранного предмета больше нет (израсходован) — карточка закрывается
            if (_selKey != null && !stacks.Any(s => s.Key == _selKey) &&
                _selKey != p.Weapon && _selKey != p.Armor && _selKey != p.Head &&
                _selKey != p.Legs && _selKey != p.Boots)
                _selKey = null;
            const int startX = 24, startY = 104;
            for (int i = 0; i < 100; i++)
            {
                string? key = i < stacks.Count ? stacks[i].Key : null;
                int count = i < stacks.Count ? stacks[i].Count : 0;
                int col = i % cols, row = i / cols;
                var slot = UiKit.Slot(parent, startX + col * (slotSize + gap),
                    startY + row * (slotSize + gap), slotSize, _t, "Slot" + i);
                bool selected = key != null && key == _selKey;
                UiKit.Frame((RectTransform)slot.transform,
                    selected ? _t.BtnSelBorder : key != null ? _t.PanelBorder : _t.SlotBorderEmpty,
                    selected ? 2 : 1);
                if (key != null)
                {
                    var def = ItemData.GetItemData(key);
                    ItemIcons.Attach(slot.transform, key, 4, 4,
                        slotSize - 8, slotSize - 8, rarity: ItemData.AffixRarityOf(key));
                    if (count > 1)
                    {
                        // Бейдж у нижнего края слота (у верхнего — налезал
                        // на иконку и читался как «артефакт» соседней строки)
                        var badge = UiKit.Label(slot.transform, 2, slotSize - 18, slotSize - 6, 14,
                            "x" + count, _t.TinySize, _t.Gold, _t,
                            TextAnchor.LowerRight, "Stack");
                        badge.raycastTarget = false;
                        badge.gameObject.AddComponent<Shadow>().effectColor =
                            new Color(0, 0, 0, 0.9f);
                    }
                    var btn = slot.AddComponent<Button>();
                    btn.onClick.AddListener(() => { _selKey = key; _sig = ""; });
                    AddHover(slot, key, def, _t);
                }
            }

            // ── Пейджер под сеткой ──
            int by = startY + 10 * (slotSize + gap) + 18;
            var prev = UiKit.WidgetButton(parent, startX, by, 38, 28, "‹", _t.BodySize, _t);
            prev.onClick.AddListener(() => _pendingAction = (null, null, -1, false));
            var next = UiKit.WidgetButton(parent, startX + 48, by, 38, 28, "›", _t.BodySize, _t);
            next.onClick.AddListener(() => _pendingAction = (null, null, 1, false));
            UiKit.Label(parent, startX + 96, by + 2, 420, 24,
                $"Стр. {_game.CurrentPage + 1}/{_game.InventoryPagesCount()} · клик по предмету — карточка",
                _t.TinySize + 1, _t.TextMuted, _t, TextAnchor.UpperLeft, "PageHint");

            // ── Экипировка: колонка слотов с иконками ──
            const int ex = 600;
            UiKit.Label(parent, ex, 50, 340, 24, "ЭКИПИРОВКА", _t.SmallSize, _t.Section, _t,
                TextAnchor.UpperLeft, "EqTitle");
            string[] eqNames = { "Оружие", "Броня", "Шлем", "Ноги", "Обувь" };
            string[] eqSlots = { "weapon", "armor", "head", "legs", "boots" };
            string?[] eqKeys = { p.Weapon, p.Armor, p.Head, p.Legs, p.Boots };
            for (int i = 0; i < eqKeys.Length; i++)
            {
                string? k = eqKeys[i];
                int ry = 104 + i * 62;
                bool selected = k != null && k == _selKey;
                UiKit.Label(parent, ex, ry + 10, 120, 24, eqNames[i], _t.SmallSize,
                    _t.TextDim, _t, TextAnchor.UpperLeft, "EqN" + i);
                var eq = UiKit.Slot(parent, ex + 130, ry, 44, _t, "EqSlot" + i);
                if (selected) UiKit.Frame((RectTransform)eq.transform, _t.BtnSelBorder, 2);
                var val = UiKit.Label(parent, ex + 186, ry + 10, 160, 24,
                    k != null ? ItemData.DisplayName(k) : "—", _t.TinySize + 1,
                    k != null ? ItemData.DisplayColor(k).U() : _t.TextMuted, _t,
                    TextAnchor.UpperLeft, "EqV" + i);
                if (k != null)
                {
                    ItemIcons.Attach(eq.transform, k, 5, 5, 34, 34, rarity: ItemData.AffixRarityOf(k));
                    string captured = k;
                    var btn = eq.AddComponent<Button>();
                    btn.onClick.AddListener(() => { _selKey = captured; _sig = ""; });
                    AddHover(eq, k, ItemData.GetItemData(k), _t);
                }
            }

            // ── Карточка предмета ──
            const int cx = 980, cw = 436;
            UiKit.Label(parent, cx, 50, cw, 24, "ПРЕДМЕТ", _t.SmallSize, _t.Section, _t,
                TextAnchor.UpperLeft, "ItemTitle");
            var card = UiKit.Panel(parent, cx, 100, cw, 440, _t, "ItemCard");
            var ct = card.transform;
            if (_selKey != null && ItemData.Get(ItemData.ParseItemKey(_selKey).Base) != null)
                DrawItemCard(ct, _selKey, cw);
            else
                UiKit.Label(ct, 20, 20, cw - 40, 24, "Кликните по предмету в сетке или экипировке.",
                    _t.SmallSize, _t.TextMuted, _t, TextAnchor.UpperLeft, "ItemHint");

            // ── Строка подсказок ──
            UiKit.Separator(parent, 24, ph - 46, pw - 48, _t);
            UiKit.KeyHints(parent, 24, ph - 34, 22, new[]
            {
                ("I", "закрыть"), ("ЛКМ", "выбрать предмет"), ("ЛКМ ‹ ›", "страницы"),
            }, _t);
        }

        /// <summary>Карточка выбранного предмета: иконка, имя, тип, цена,
        /// описание, эффекты, требование и действие (надеть / использовать / снять).</summary>
        private void DrawItemCard(Transform ct, string key, int cw)
        {
            var def = ItemData.GetItemData(key);
            bool equipped = _game.Player!.Weapon == key || _game.Player.Armor == key ||
                _game.Player.Head == key || _game.Player.Legs == key || _game.Player.Boots == key;
            var (baseKey, quality) = ItemData.ParseItemKey(key);
            bool gear = ItemData.IsEquipment(def);
            string type = gear
                ? (def.Kind == ItemData.ItemType.Weapon ? "ОРУЖИЕ" : "БРОНЯ")
                : (def.Type ?? "") switch
                {
                    "heal" => "ЗЕЛЬЕ", "mana" => "ЗЕЛЬЕ МАНЫ", "food" => "ЕДА", "buff" => "УСИЛЕНИЕ",
                    "resource" or "material" => "РЕСУРС", "scroll" => "СВИТОК", "book" => "КНИГА",
                    "potion" => "ЗЕЛЬЕ", _ => def.Type.ToUpperInvariant(),
                };

            var icon = UiKit.Slot(ct, 16, 16, 56, _t, "Icon");
            ItemIcons.Attach(icon.transform, key, 6, 6, 44, 44, rarity: ItemData.AffixRarityOf(key));
            UiKit.Label(ct, 84, 16, cw - 100, 28, ItemData.DisplayName(key), _t.BodySize,
                ItemData.DisplayColor(key).U(), _t, TextAnchor.UpperLeft, "Name");
            UiKit.Label(ct, 84, 48, cw - 100, 20, type, _t.TinySize, _t.Heal, _t,
                TextAnchor.UpperLeft, "Type");
            UiKit.Separator(ct, 16, 84, cw - 32, _t);

            int y = 96;
            if (gear)
            {
                double stat = def.Kind == ItemData.ItemType.Weapon ? def.Value : def.DfBonus;
                string statName = def.Kind == ItemData.ItemType.Weapon ? "АТК" : "ЗАЩ";
                double bonus = ItemData.ParseAffixes(key).Where(a => a.Stat == "atk" || a.Stat == "df")
                    .Sum(a => a.Val);
                string statVal = (stat + bonus).ToString("0.#");
                UiKit.Label(ct, 20, y, cw - 40, 22, $"{statName}: {statVal}", _t.SmallSize,
                    _t.Gold, _t, TextAnchor.UpperLeft, "Stat");
                y += 28;
            }
            UiKit.Label(ct, 20, y, cw - 40, 22, "Цена продажи: " + ItemData.SellPrice(key) + " ◆",
                _t.SmallSize, _t.Text, _t, TextAnchor.UpperLeft, "Price");
            y += 26;
            var desc = UiKit.Label(ct, 20, y, cw - 40, 60, def.Desc ?? "", _t.SmallSize,
                _t.TextDim, _t, TextAnchor.UpperLeft, "Desc");
            y += 66;
            var affixes = ItemData.ParseAffixes(key);
            if (affixes.Count > 0)
            {
                string fx = string.Join(", ", affixes.Select(a => ItemData.FormatAffix(a.Stat, a.Val)));
                UiKit.Label(ct, 20, y, cw - 40, 44, "Эффект: " + fx, _t.SmallSize,
                    _t.Text, _t, TextAnchor.UpperLeft, "Fx");
                y += 50;
            }
            UiKit.Label(ct, 20, y, cw - 40, 22, "Требуется: уровень " + def.LevelReq, _t.SmallSize,
                _t.TextDim, _t, TextAnchor.UpperLeft, "Req");
            y += 36;

            if (equipped)
            {
                var off = UiKit.WidgetButton(ct, 20, y, 200, 40, "Снять", _t.SmallSize, _t);
                off.onClick.AddListener(() =>
                {
                    var pl = _game.Player!;
                    string slot = pl.Weapon == key ? "weapon" : pl.Armor == key ? "armor"
                        : pl.Head == key ? "head" : pl.Legs == key ? "legs" : "boots";
                    _pendingAction = (null, slot, 0, false);
                });
            }
            else if (ItemData.IsUsable(def))
            {
                // Действие — только для предметов, применяемых напрямую:
                // на материалах «Использовать» тратила предмет впустую
                var use = UiKit.WidgetButton(ct, 20, y, 200, 40,
                    gear ? "Надеть" : "Использовать", _t.SmallSize, _t);
                use.onClick.AddListener(() => _pendingAction = (key, null, 0, false));
            }
        }

        private string? _selKey;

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
            const int tw = 316;
            var (pw, ph) = UiKit.ParentSize(grid);
            var sp = ((RectTransform)slot.transform).anchoredPosition;
            const int half = 24;                       // половина слота 48
            int slotLeft = Mathf.RoundToInt(sp.x + pw / 2f - half);
            bool flip = slotLeft + half * 2 + tw > pw; // у правого края — влево
            int x = slotLeft + (flip ? -(half + tw) : half + half);
            int y = Mathf.RoundToInt(ph / 2f - sp.y - half);
            UiKit.Place(tip, grid, Mathf.Clamp(x, 0, (int)pw - tw), Mathf.Max(0, y), tw, 64);
            UiKit.Img(tip, UITheme.C(16, 14, 26, 246f / 255f));
            UiKit.Frame((RectTransform)tip.transform, t.PanelBorder, 1);
            var desc = UiKit.Label(tip.transform, 12, 10, 292, 44, text,
                t.TinySize + 1, t.Ink, t, TextAnchor.UpperLeft, "HoverDesc");
            desc.supportRichText = true;
            tip.SetActive(false);

            var trigger = slot.AddComponent<UnityEngine.EventSystems.EventTrigger>();
            var entry = new UnityEngine.EventSystems.EventTrigger.Entry
            { eventID = UnityEngine.EventSystems.EventTriggerType.PointerEnter };
            entry.callback.AddListener(_ =>
            {
                tip.SetActive(true);
                tip.transform.SetAsLastSibling();
                // высота — по тексту, без пустого поля под короткими подписями
                int th = Mathf.CeilToInt(desc.preferredHeight) + 20;
                UiKit.Place(tip, grid, Mathf.Clamp(x, 0, (int)pw - tw),
                    Mathf.Clamp(y, 0, (int)ph - th), tw, th);
                UiKit.Place(desc.gameObject, tip.transform, 12, 10, 292, th - 20);
            });
            trigger.triggers.Add(entry);
            var exit = new UnityEngine.EventSystems.EventTrigger.Entry
            { eventID = UnityEngine.EventSystems.EventTriggerType.PointerExit };
            exit.callback.AddListener(_ => tip.SetActive(false));
            trigger.triggers.Add(exit);
        }
    }
}
