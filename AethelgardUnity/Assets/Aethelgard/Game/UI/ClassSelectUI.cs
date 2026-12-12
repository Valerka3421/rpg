using Aethelgard.Runtime;
    using Aethelgard.Render;
    using System.Linq;
    using Aethelgard.Systems;
    using UnityEngine;
    using UnityEngine.UI;
    using XnaKeys = Microsoft.Xna.Framework.Input.Keys;
    using XnaMouse = Microsoft.Xna.Framework.Input.MouseState;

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
    /// Выбор класса (порт Render/ClassSelectScreen.cs): карточки классов слева,
    /// предпросмотр справа — производные статы, полоски атрибутов, стартовый
    /// набор, особенность, кнопка «ИГРАТЬ ЗА …».
    /// </summary>
    public class ClassSelectUI
    {
        private readonly UIManager _ui;
        private readonly UITheme _t;
        private readonly GameController _game;
        public RectTransform Root = null!;
        public int Selected;

        private GameObject? _panel;
    private GameObject? _cards;
        private string _sig = "";
        private bool _startClicked;

        private static readonly string[] StarterClasses = { "warrior", "mage", "rogue", "artisan" };

        public ClassSelectUI(UIManager ui)
        {
            _ui = ui; _t = ui.Theme; _game = ui.Game;
        }

        public void Build()
        {
            var go = UiKit.Node("ClassSelect", null);
            Root = UiKit.Attach(go, _ui.Root);
            Root.gameObject.SetActive(false);
            MenuBackdrop.Create(Root, _t);
        }

        public void HandleKeys(Microsoft.Xna.Framework.Input.KeyboardState keys, Microsoft.Xna.Framework.Input.KeyboardState prevKeys)
        {
            bool up = (keys.IsKeyDown(XnaKeys.Up) && !prevKeys.IsKeyDown(XnaKeys.Up)) ||
                      (keys.IsKeyDown(XnaKeys.W) && !prevKeys.IsKeyDown(XnaKeys.W));
            bool down = (keys.IsKeyDown(XnaKeys.Down) && !prevKeys.IsKeyDown(XnaKeys.Down)) ||
                        (keys.IsKeyDown(XnaKeys.S) && !prevKeys.IsKeyDown(XnaKeys.S));
            bool enter = keys.IsKeyDown(XnaKeys.Enter) && !prevKeys.IsKeyDown(XnaKeys.Enter);
            if (up) { Selected = (Selected + StarterClasses.Length - 1) % StarterClasses.Length; _sig = ""; }
            if (down) { Selected = (Selected + 1) % StarterClasses.Length; _sig = ""; }
            if (enter) _startClicked = true;
        }

        /// <summary>Отрисовка экрана выбора класса (без клавиатуры).</summary>
        public void Redraw()
        {
            string sig = $"cls{Selected}";
            if (sig != _sig)
            {
                _sig = sig;
                Rebuild();
            }

            if (_startClicked)
            {
                _startClicked = false;
                _ui.HandleClassSelection(StarterClasses[Selected]);
                _sig = "";
            }
        }

        private void Rebuild()
        {
            // Уничтожаем ВСЁ содержимое экрана (карточки и «←» тоже — иначе
            // они накапливались при каждой смене выбора)
            if (_panel != null) UnityEngine.Object.Destroy(_panel);
            if (_cards != null) UnityEngine.Object.Destroy(_cards);
            string key = StarterClasses[Selected];
            var cls = ClassData.Get(key);
            if (cls == null) return;
            var color = cls.Color.U();

            // Контейнер карточек (пересоздаётся вместе с превью)
            _cards = UiKit.Node("Cards", null);
            UiKit.Attach(_cards, Root);
            var cardsT = _cards.transform;

            // python-final: слева карточки 380×96 (x=70, y=118, шаг 110),
            // справа превью-панель с рамкой цвета класса
            for (int i = 0; i < StarterClasses.Length; i++)
            {
                var cardCls = ClassData.Get(StarterClasses[i]);
                if (cardCls == null) continue;
                var cColor = cardCls.Color.U();
                var card = UiKit.Node("ClassCard" + i, null);
                UiKit.Place(card, cardsT, 70, 118 + i * 110, 380, 96);
                UiKit.Img(card, i == Selected ? UITheme.C(43, 58, 73) : _t.Panel);
                UiKit.Frame((RectTransform)card.transform,
                    i == Selected ? cColor : _t.PanelBorder, 2);
                var cardBtn = card.AddComponent<Button>();
                cardBtn.targetGraphic = card.GetComponent<Image>();
                int captured = i;
                cardBtn.onClick.AddListener(() => { Selected = captured; _sig = ""; });
                // Портрет-миниатюра в карточке
                var thumb = UiKit.Node("Thumb", null);
                UiKit.Place(thumb, card.transform, 8, 8, 80, 80);
                var thumbImg = thumb.AddComponent<Image>();
                thumbImg.sprite = Aethelgard.Render.SpriteStore.Get(
                    "player_" + StarterClasses[i], cardCls.Color);
                thumbImg.preserveAspect = true;
                UiKit.Label(card.transform, 100, 8, 270, 26, cardCls.Name, _t.H2Size,
                    cColor, _t, TextAnchor.UpperLeft, "CardName");
                UiKit.Label(card.transform, 100, 38, 270, 20,
                    $"Ступень {cardCls.Tier} · базовый класс",
                    _t.TinySize, _t.TextDim, _t, TextAnchor.UpperLeft, "CardTier");
                string nextNames = string.Join(" · ", (cardCls.Next ?? Array.Empty<string>())
                    .Select(n => ClassData.Get(n)?.Name).Where(n => !string.IsNullOrEmpty(n)));
                if (nextNames.Length > 0)
                    UiKit.Label(card.transform, 100, 60, 270, 30, nextNames,
                        _t.TinySize, _t.TextMuted, _t, TextAnchor.UpperLeft, "CardNext");
            }

            // Правая панель превью (26,22,18,α236) + рамка цвета класса (α90)
            _panel = UiKit.Node("ClassPanel", null);
            UiKit.Place(_panel, Root, 520, 60, 1340, 960);
            var pImg = UiKit.Img(_panel, _t.CardPreviewFill);
            UiKit.Frame((RectTransform)_panel.transform, UITheme.C(112, 102, 152), 2);
            var parent = _panel.transform;

            // Экранный титул (макет 02): выше панели описания, с зазором
            UiKit.Label(Root, 0, 8, 1920, 62, "ВЫБОР КЛАССА", 42, UITheme.C(99, 220, 211), _t,
                TextAnchor.MiddleCenter, "ScreenTitle");

            // Крупное имя класса по центру панели + ступень под ним
            UiKit.Label(parent, 0, 12, 1340, 58, cls.Name, 42, UITheme.C(99, 220, 211), _t,
                TextAnchor.MiddleCenter, "ClassTitle");
            UiKit.CornerStuds((RectTransform)_panel.transform, _t);

            // Строка как в макете: ступень · базовый класс · оружие
            string weapons = string.Join(", ", (cls.Weapons ?? Array.Empty<string>())
                .Take(6).Select(w => ClassData.WeaponNames.TryGetValue(w, out var wn) ? wn : w));
            string tierLine = $"Ступень {cls.Tier} · базовый класс";
            if (weapons.Length > 0) tierLine += " · Оружие: " + weapons;
            UiKit.Label(parent, 0, 70, 1340, 24, tierLine,
                _t.SmallSize, _t.TextDim, _t, TextAnchor.MiddleCenter, "Tier");
            UiKit.Separator(parent, 80, 108, 640, _t);
            UiKit.Label(parent, 60, 124, 1200, 60, cls.Desc, _t.BodySize, _t.Text, _t,
                TextAnchor.UpperLeft, "Desc");

            // Портрет 180 — «вдавленный» слот + рамка цвета класса
            var portrait = UiKit.Slot(parent, 300, 190, 180, _t, "Portrait");
            UiKit.Frame((RectTransform)portrait.transform, UITheme.Shade(color, 0.47f), 2);
            var imgGo = UiKit.Node("Sprite", null);
            UiKit.Place(imgGo, portrait.transform, 10, 10, 160, 160);
            var img = imgGo.AddComponent<Image>();
            img.sprite = Aethelgard.Render.SpriteStore.Get(
                "player_" + key, cls.Color);
            img.preserveAspect = true;

            // Производные статы — чипы (34,29,23)/(70,60,46), цвета python
            var stats = Aethelgard.Entities.Player.ComputeStats(
                cls.Stats.GetValueOrDefault("str", 5), cls.Stats.GetValueOrDefault("agi", 5),
                cls.Stats.GetValueOrDefault("vit", 5), cls.Stats.GetValueOrDefault("luk", 5),
                cls.Stats.GetValueOrDefault("df_stat", 5), cls.Stats.GetValueOrDefault("int", 5),
                1, cls.StartWeapon, cls.StartArmor, null, null, null,
                cls.Effects ?? new System.Collections.Generic.Dictionary<string, double>());
            (string, string, Color)[] chips =
            {
                ("ATK", stats.Atk.ToString(), _t.AttrAtk),
                ("DEF", stats.Df.ToString(), _t.AttrDef),
                ("HP", stats.MaxHp.ToString(), _t.AttrHp),
                ("MP", stats.MaxMana.ToString(), _t.AttrMp),
                ("Уклон", $"{Mathf.Round(stats.Dodge * 100)}%", _t.AttrDodge),
                ("Крит", $"{Mathf.Round(stats.Crit * 100)}%", _t.AttrCrit),
            };
            int cx0 = 300, cy0 = 640;
            for (int i = 0; i < chips.Length; i++)
            {
                int col = i % 3, row = i / 3;
                var chip = UiKit.Node("Chip" + i, null);
                UiKit.Place(chip, parent, cx0 + col * 210, cy0 + row * 62, 196, 48);
                UiKit.Img(chip, _t.ChipFill);
                UiKit.Frame((RectTransform)chip.transform, _t.ChipBorder, 1);
                UiKit.Label(chip.transform, 10, 6, 100, 20, chips[i].Item1, _t.TinySize,
                    _t.TextMuted, _t, TextAnchor.UpperLeft, "CL");
                UiKit.Label(chip.transform, 10, 22, 176, 24, chips[i].Item2, _t.H2Size,
                    chips[i].Item3, _t, TextAnchor.LowerLeft, "CV");
            }

            // Атрибуты полосками (цвета python, фон (20,18,15), максимум 12)
            const int maxVal = 12;
            (string, int, Color)[] attrs =
            {
                ("STR", cls.Stats.GetValueOrDefault("str", 5), _t.BarStr),
                ("AGI", cls.Stats.GetValueOrDefault("agi", 5), _t.BarAgi),
                ("VIT", cls.Stats.GetValueOrDefault("vit", 5), _t.BarVit),
                ("LUK", cls.Stats.GetValueOrDefault("luk", 5), _t.BarLuk),
                ("DEF", cls.Stats.GetValueOrDefault("df_stat", 5), _t.BarDef),
                ("INT", cls.Stats.GetValueOrDefault("int", 5), _t.BarInt),
            };
            int ay = 190;
            foreach (var (label, val, barColor) in attrs)
            {
                UiKit.Label(parent, 560, ay, 60, 22, label, _t.SmallSize, _t.Text, _t,
                    TextAnchor.UpperLeft, "A" + label);
                var bar = UiKit.Bar(parent, 620, ay + 3, 380, 13, _t, barColor);
                bar.fill.rectTransform.anchorMax = new Vector2(
                    Mathf.Clamp01(val / (float)maxVal), 1f);
                UiKit.Label(parent, 1010, ay, 60, 22, val.ToString(), _t.SmallSize,
                    barColor, _t, TextAnchor.UpperRight, "Av" + label);
                ay += 45;
            }

            // ПЕРК (как на макете 02 — перед стартовым набором)
            UiKit.Label(parent, 560, ay + 6, 600, 22, "ПЕРК", _t.SmallSize,
                _t.Section, _t, TextAnchor.UpperLeft, "PerkTitle");
            UiKit.Label(parent, 560, ay + 34, 740, 60,
                string.IsNullOrEmpty(cls.Perk) ? cls.Desc : cls.Perk, _t.SmallSize,
                _t.Text, _t, TextAnchor.UpperLeft, "Perk");

            // Стартовый набор
            int gearY = ay + 92;
            UiKit.Label(parent, 560, gearY, 600, 22, "СТАРТОВЫЙ НАБОР", _t.SmallSize,
                _t.Section, _t, TextAnchor.UpperLeft, "GearTitle");
            int gy = gearY + 26;
            var gear = StartGear(cls);
            foreach (var line in gear.Take(4))
            {
                UiKit.Label(parent, 570, gy, 640, 20, "◆ " + line, _t.SmallSize,
                    _t.TextDim, _t, TextAnchor.UpperLeft, "G" + gy);
                gy += 22;
            }

            // Кнопки «НАЧАТЬ» и «← НАЗАД» внизу панели (как на макете 02)
            var start = UiKit.Node("StartButton", null);
            UiKit.Place(start, parent, 300, 860, 420, 54);
            UiKit.Img(start, UITheme.C(37, 110, 104));
            UiKit.Frame((RectTransform)start.transform, _t.BtnSelBorder, 2);
            UiKit.Label(start.transform, 0, 0, 420, 54,
                "НАЧАТЬ", _t.H2Size, UITheme.C(214, 252, 246), _t,
                TextAnchor.MiddleCenter, "StartText");
            var startBtn = start.AddComponent<Button>();
            startBtn.targetGraphic = start.GetComponent<Image>();
            startBtn.onClick.AddListener(() => _startClicked = true);

            var back = UiKit.WidgetButton(parent, 740, 860, 220, 54, "← НАЗАД",
                _t.H2Size, _t);
            // Строка подсказок внизу панели — кейкапами (макет 02)
            UiKit.KeyHints(parent, 300, 922, 22, new[]
            {
                ("← →", "выбор класса"), ("Enter", "начать"), ("Esc", "назад"),
            }, _t);
            back.onClick.AddListener(() => _ui.HandleClassSelection(null));

            // Подсказка внизу колонки карточек (кнопка «назад» одна — в панели)
            UiKit.Label(cardsT, 70, 588, 380, 48, "Esc — назад в меню",
                _t.SmallSize, _t.TextDim, _t, TextAnchor.MiddleLeft, "BackHint");
        }

        private static System.Collections.Generic.List<string> StartGear(ClassData.Def cls)
        {
            var gear = new System.Collections.Generic.List<string>();
            if (!string.IsNullOrEmpty(cls.StartWeapon) && ItemData.Get(cls.StartWeapon) is { } w)
                gear.Add(w.Name);
            if (!string.IsNullOrEmpty(cls.StartArmor) && ItemData.Get(cls.StartArmor) is { } a)
                gear.Add(a.Name);
            if (cls.StartItems != null)
                foreach (var (key, count) in cls.StartItems)
                    if (ItemData.Get(key) is { } it)
                        gear.Add($"{count}× {it.Name}");
            if (gear.Count == 0) gear.Add("Пустые руки — всё впереди");
            return gear;
        }
    }
}
