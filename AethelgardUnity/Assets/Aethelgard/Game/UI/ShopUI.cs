using Aethelgard.Render;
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
    /// Магазин (порт Render/ShopScreen.cs): сетка товаров 3 колонки,
    /// переключение Покупка/Продажа, переролл, цены и золото.
    /// </summary>
    public class ShopUI
    {
        private readonly UIManager _ui;
        private readonly UITheme _t;
        private readonly GameController _game;

        public RectTransform Root = null!;
        private GameObject? _panel;
        private string _sig = "";
        private (bool buy, int buyIdx, int sellIdx, bool toggleMode, bool reroll, bool close)? _pending;

        public ShopUI(UIManager ui)
        {
            _ui = ui;
            _t = ui.Theme;
            _game = ui.Game;
        }

        public void Build()
        {
            var go = UiKit.Node("Shop", null);
            Root = UiKit.Attach(go, _ui.Root);
            Root.gameObject.SetActive(false);
        }

        public void Draw(XnaMouse mouse, XnaMouse prevMouse)
        {
            // Трофейная лавка старейшины (C2 #4): фиксированные 4 оффера за
            // трофеи; покупка идёт через _game.BuyItem → ElderTrophyBuy.
            if (_game.TrophyShopMode)
            {
                string tsig = $"trophy|{_game.Player!.Trophies}|{_game.Player.GoldGlyph}" +
                    $"|{_game.Player.QuickbarExtra}";
                if (tsig != _sig)
                {
                    _sig = tsig;
                    RebuildTrophy();
                }
            }
            else
            {
                var stock = _game.CurrentShopStock();
                string sig = $"{_game.ShopSubMode}|{_game.ShopPage}|{stock.Count}";
                if (sig != _sig)
                {
                    _sig = sig;
                    Rebuild(stock);
                }
            }
            if (_pending != null)
            {
                var p = _pending.Value;
                _pending = null;
                if (p.buyIdx >= 0) _game.BuyItem(p.buyIdx);
                if (p.sellIdx >= 0) _game.SellItem(p.sellIdx);
                if (p.toggleMode) _game.ToggleShopMode();
                if (p.reroll) _game.RerollShop();
                if (p.close) { _game.ScreenMode = Screens.Game; return; }
                _sig = "";
            }
        }

        /// <summary>Вкладка «Трофеи» старейшины: 4 товара за Player.Trophies.</summary>
        private void RebuildTrophy()
        {
            if (_panel != null) UnityEngine.Object.Destroy(_panel);
            var p = _game.Player!;
            UiKit.ScrimOnce(Root, _t);
            _panel = UiKit.Panel(Root, 240, 120, 1440, 840, _t, "ShopPanel");
            // Фирменные угловые «заклёпки» главного модального окна
            UiKit.CornerStuds((RectTransform)_panel.transform, _t);
            var parent = _panel.transform;

            // Шапка окна: полоса 40px с золотым титулом + линия снизу
            UiKit.PanelHeader(parent, 0, 0, 1440, "СТАРЕЙШИНА · ТРОФЕИ", _t);
            UiKit.CloseButton(parent, 1440 - 6, 3,
                () => _pending = (false, -1, -1, false, false, true), _t);
            UiKit.Label(parent, 24, 54, 300, 24, $"Трофеи: {p.Trophies}",
                _t.SmallSize, _t.Gold, _t, TextAnchor.UpperLeft, "Trophies");
            UiKit.Separator(parent, 24, 86, 1440 - 48, _t);

            var offers = ShopSystem.TrophyOffers;
            int cellW = 340, cellH = 120, gap = 16;
            int startX = 60, startY = 140;
            for (int i = 0; i < offers.Length; i++)
            {
                var offer = offers[i];
                int col = i % 2, row = i / 2;
                var slot = UiKit.Node("Trophy" + i, null);
                UiKit.Place(slot, parent, startX + col * (cellW + gap),
                    startY + row * (cellH + gap), cellW, cellH);
                UiKit.Img(slot, _t.SlotFill);
                UiKit.Frame((RectTransform)slot.transform, _t.PanelBorder, 1);
                bool owned = offer.Key == "gold_glyph" && p.GoldGlyph;
                bool maxed = offer.Key == "quickbar_slot"
                    && p.QuickbarExtra >= Player.QuickbarExtraMax;
                UiKit.Label(slot.transform, 12, 8, cellW - 24, 26, $"{i + 1}. {offer.Name}",
                    _t.SmallSize, owned || maxed ? _t.TextMuted : _t.Gold, _t,
                    TextAnchor.UpperLeft, "N");
                UiKit.Label(slot.transform, 12, 38, cellW - 24, 46, offer.Desc,
                    _t.TinySize, _t.TextDim, _t, TextAnchor.UpperLeft, "D");
                UiKit.Label(slot.transform, 12, cellH - 28, cellW - 24, 22,
                    owned ? "уже активно" : maxed ? "достигнут максимум"
                        : $"{offer.Cost} троф.", _t.TinySize,
                    owned || maxed ? _t.TextMuted
                        : p.Trophies >= offer.Cost ? _t.Gold : _t.HpCrit,
                    _t, TextAnchor.UpperLeft, "P");
                if (!owned && !maxed)
                {
                    int captured = i;
                    var btn = slot.AddComponent<Button>();
                    btn.onClick.AddListener(() => _pending = (true, captured, -1, false, false, false));
                }
            }
        }

        private void Rebuild(System.Collections.Generic.List<RecipeData.ShopEntry> stock)
        {
            if (_panel != null) UnityEngine.Object.Destroy(_panel);
            var p = _game.Player!;
            // Модальное окно python-final (_base.py) + заголовок T.MERCH
            UiKit.ScrimOnce(Root, _t);
            _panel = UiKit.Panel(Root, 240, 120, 1440, 840, _t, "ShopPanel");
            // Фирменные угловые «заклёпки» главного модального окна
            UiKit.CornerStuds((RectTransform)_panel.transform, _t);
            var parent = _panel.transform;

            // Шапка окна: полоса 40px с золотым титулом + линия снизу
            string npc = _game.ActiveShopNpc ?? "merchant";
            UiKit.PanelHeader(parent, 0, 0, 1440, $"ЛАВКА · {NpcName(npc).ToUpperInvariant()}", _t);
            UiKit.CloseButton(parent, 1440 - 6, 3,
                () => _pending = (false, -1, -1, false, false, true), _t);
            UiKit.Label(parent, 24, 54, 300, 24, $"Золото: {p.Gold}",
                _t.SmallSize, _t.Gold, _t, TextAnchor.UpperLeft, "Gold");

            // Скупщик Клык: скидка по репутации с деревней гоблинов (0/5/10/15%)
            if (npc == "fence")
            {
                int discount = CityData.FenceDiscountPercent(p.GoblinRep);
                UiKit.Label(parent, 340, 54, 500, 24,
                    $"Репутация: {p.GoblinRep}   Скидка: {discount}%",
                    _t.SmallSize, discount > 0 ? _t.Xp : _t.TextDim, _t,
                    TextAnchor.UpperLeft, "FenceDiscount");
            }
            UiKit.Separator(parent, 24, 86, 1440 - 48, _t);

            // Переключатель режима: покупка = золото, продажа = HP_CRIT (_shop.py)
            bool buy = _game.ShopSubMode == "buy";
            var modeBtn = UiKit.WidgetButton(parent, 700, 50, 150, 30,
                buy ? "ПРОДАТЬ" : "КУПИТЬ", _t.SmallSize, _t);
            modeBtn.image.color = buy ? _t.HpCrit : _t.Gold;
            modeBtn.onClick.AddListener(() => _pending = (false, -1, -1, true, false, false));

            var reroll = UiKit.WidgetButton(parent, 880, 50, 220, 30, "Обновить (реролл)",
                _t.SmallSize, _t);
            reroll.onClick.AddListener(() => _pending = (false, -1, -1, false, true, false));

            // Товары: сетка 3×3. Ячейка выше, чтобы редкий/мастерский
            // предмет показал не только название, но и свои аффиксы.
            int cellW = 112, cellH = 122, gap = 10;
            int startX = 60, startY = 140;
            for (int i = 0; i < 9; i++)
            {
                int col = i % 3, row = i / 3;
                var slot = UiKit.Node("Goods" + i, null);
                UiKit.Place(slot, parent, startX + col * (cellW + gap),
                    startY + row * (cellH + gap), cellW, cellH);
                UiKit.Img(slot, _t.SlotFill);
                UiKit.Frame((RectTransform)slot.transform, _t.PanelBorder, 1);
                int idx = _game.ShopPage * 9 + i;
                if (idx < stock.Count)
                {
                    var entry = stock[idx];
                    // Иконка слева (32×32, по центру зоны названия), название
                    // — правее; клики ловит ячейка (иконка raycastTarget=false).
                    ItemIcons.Attach(slot.transform, entry.Key, 6, 20, 32, 32,
                        rarity: ItemData.AffixRarityOf(entry.Key));
                    UiKit.Label(slot.transform, 40, 0, cellW - 44, 44,
                        ItemData.DisplayName(entry.Key), _t.TinySize,
                        ItemData.DisplayColor(entry.Key).U(), _t,
                        TextAnchor.MiddleCenter, "Item");

                    // Строка аффиксов (редкий/мастерский): что именно даёт
                    // редкость — урон, скорость атаки, DEF и т.п.
                    var affixes = ItemData.ParseAffixes(entry.Key);
                    if (affixes.Count > 0)
                    {
                        int rarity = ItemData.AffixRarityOf(entry.Key);
                        string text = string.Join("\n",
                            affixes.Select(a => ItemData.FormatAffix(a.Stat, a.Val)));
                        Color32 dim = _t.TextDim;
                        var color = ItemData.AffixColors.TryGetValue(rarity, out var ac)
                            ? ac.U() : dim;
                        UiKit.Label(slot.transform, 2, 44, cellW - 4, 48,
                            text, _t.TinySize, color, _t, TextAnchor.UpperCenter, "Affix");
                    }

                    UiKit.Label(slot.transform, 0, cellH - 26, cellW, 22,
                        buy ? $"{entry.Price} з." : $"{ItemData.SellPrice(entry.Key)} з.",
                        _t.TinySize, _t.Gold, _t, TextAnchor.MiddleCenter, "Price");
                    var btn = slot.AddComponent<Button>();
                    btn.onClick.AddListener(() => _pending =
                        (buy, buy ? idx : -1, buy ? -1 : idx, false, false, false));
                }
            }

            int by = startY + 3 * (cellH + gap) + 24;
            var prev = UiKit.WidgetButton(parent, 60, by, 38, 28, "‹", _t.BodySize, _t);
            prev.onClick.AddListener(() => { _game.ShopPage = Mathf.Max(0, _game.ShopPage - 1); _sig = ""; });
            UiKit.Label(parent, 110, by, 120, 28,
                $"{_game.ShopPage + 1}/{_game.ShopPagesCount()}", _t.BodySize, _t.Text, _t,
                TextAnchor.MiddleCenter, "Page");
            var next = UiKit.WidgetButton(parent, 240, by, 38, 28, "›", _t.BodySize, _t);
            next.onClick.AddListener(() => { _game.ShopPage = Mathf.Min(_game.ShopPagesCount() - 1, _game.ShopPage + 1); _sig = ""; });
        }

        private static string NpcName(string key) => key switch
        {
            "blacksmith" => "Кузнец",
            "alchemist" => "Алхимик",
            "innkeeper" => "Трактирщик",
            "merchant" => "Торговец",
            "fence" => "Скупщик Клык",
            _ => "Торговец",
        };
    }
}
