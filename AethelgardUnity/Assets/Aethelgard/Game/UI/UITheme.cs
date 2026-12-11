using UnityEngine;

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
    /// Тема интерфейса «Этельгард» — редизайн v2 «Лунный культ».
    /// Стиль: холодная пиксель-ретро палитра (индиго-фиолетовые панели на
    /// почти-чёрном индиго, бирюзовый акцент), двойные пиксельные рамки
    /// (тёмная внешняя + светлая внутренняя), плоские «chunky» кнопки;
    /// функциональные цвета HP/MP/зелий/редкостей сохранены.
    ///
    /// ЭТО ГЛАВНАЯ ТОЧКА НАСТРОЙКИ ВНЕШНЕГО ВИДА UI:
    /// актив Resources/UITheme.asset открывается в инспекторе — правка любого
    /// поля сразу меняет все меню и окна игры.
    /// </summary>
    [CreateAssetMenu(fileName = "UITheme", menuName = "Aethelgard/UI Theme")]
    public class UITheme : ScriptableObject
    {
        // ── Фон и панели «Этельгард Pixel» ──

        [Header("Фон и панели (Лунный культ)")]
        public Color Bg = C(20, 18, 31);          // #14121F
        public Color BgHud = C(13, 12, 22);       // #0D0C16
        public Color BgMapDim = C(20, 18, 31);
        public Color Panel = C(34, 30, 51);       // #221E33
        public Color PanelDark = C(21, 19, 32);   // #151320
        public Color PanelHeader = C(44, 39, 66); // #2C2742
        public Color PanelBorder = C(110, 100, 152);  // #6E6498
        public Color PanelBorderDark = C(52, 46, 74); // #342E4A

        [Header("Текст (Лунный культ)")]
        public Color Text = C(225, 225, 238);      // #E1E1EE
        public Color TextDim = C(170, 166, 196);   // #AAA6C4 — читаемость +
        public Color TextMuted = C(134, 128, 162); // #8680A2 — читаемость +
        public Color Title = C(90, 220, 210);      // #5ADCD2 — бирюза (макеты)
        public Color TitleLight = C(224, 255, 252);
        public Color Section = C(150, 232, 226);

        [Header("Полосы состояния (Pixel v2)")]
        public Color Hp = C(194, 58, 50);
        public Color HpCrit = C(255, 107, 74);
        public Color HpBg = C(42, 18, 14);
        public Color Xp = C(88, 168, 200);
        public Color ManaPy = C(78, 127, 232);           // MP-бар HUD
        public Color ManaBg = C(16, 20, 42);
        public Color ManaLabel = C(120, 160, 255);
        public Color XpBg = C(14, 34, 48);
        public Color ProgressCraft = C(110, 204, 90);    // прогресс крафта

        [Header("Игровые акценты (Лунный культ)")]
        public Color Gold = C(90, 220, 210);      // «золото» эпохи культа — бирюза
        public Color Dmg = C(232, 84, 72);
        public Color Crit = C(255, 200, 80);
        public Color Heal = C(110, 204, 90);
        public Color Dodge = C(150, 178, 196);
        public Color Win = C(150, 245, 236);
        public Color Merch = C(150, 232, 226);

        [Header("Ряды и клавиши (Лунный культ)")]
        public Color RowHover = C(44, 39, 66);
        public Color RowBorder = C(110, 100, 152);
        public Color KeyBg = C(34, 30, 51);
        public Color KeyBorder = C(110, 100, 152);
        public Color KeyText = C(225, 225, 238);

        [Header("Мир (Pixel v2)")]
        public Color Wall = C(84, 76, 64);
        public Color WallDim = C(36, 32, 27);
        public Color Floor = C(62, 57, 49);
        public Color FloorDim = C(24, 22, 18);
        public Color Player = C(124, 184, 80);
        public Color Stairs = C(240, 195, 78);

        [Header("Кнопки (Лунный культ: плоские chunky, без градиента)")]
        public Color BtnNormalTop = C(54, 49, 77);       // #342E4A
        public Color BtnNormalBottom = C(40, 35, 58);
        public Color BtnNormalBorder = C(80, 74, 108);
        public Color BtnNormalText = C(200, 198, 216);
        public Color BtnSelTop = C(42, 84, 90);        // #1E6E66
        public Color BtnSelBottom = C(28, 58, 64);
        public Color BtnSelBorder = C(90, 220, 210);     // бирюза
        public Color BtnSelHiLine = C(160, 245, 238);
        public Color BtnSelText = C(224, 255, 252);
        public Color BtnShadow = C(0, 0, 0, 110f / 255f);

        [Header("Слоты и модальные окна (Лунный культ)")]
        public Color SlotFill = C(13, 12, 22);
        public Color SlotHover = C(52, 46, 74);
        public Color SlotBorderEmpty = C(74, 67, 104);
        public Color ModalDim = C(6, 5, 12, 190f / 255f);
        public Color ModalPanel = C(34, 30, 51, 242f / 255f);
        public Color CloseBtnFill = C(84, 30, 26);
        public Color CloseBtnBorder = C(220, 96, 78);
        public Color CloseBtnX = C(255, 140, 110);

        [Header("Хотбар и панель навыков (Лунный культ)")]
        public Color HotbarContainer = C(21, 19, 32);
        public Color HotbarBorder = C(110, 100, 152);
        public Color HotbarSlot = C(34, 30, 51);
        public Color SkillsContainer = C(21, 19, 32);
        public Color SkillsBorder = C(110, 100, 152);
        public Color SkillsReady = C(38, 56, 68);
        public Color SkillsReadyBorder = C(90, 220, 210);
        public Color SkillsReadyHover = C(150, 240, 232);
        public Color CooldownOverlay = C(0, 0, 0, 150f / 255f);
        public Color CooldownText = C(200, 255, 250);
        public Color ManaCost = C(140, 180, 255);
        public Color ManaCostNo = C(230, 100, 100);

        [Header("Миникарта (Лунный культ)")]
        public Color MiniBg = C(13, 12, 22, 210f / 255f);
        public Color MiniWall = C(110, 100, 152, 210f / 255f);
        public Color MiniFloor = C(52, 46, 74, 210f / 255f);
        public Color MiniExit = C(124, 184, 80);
        public Color MiniFrame = C(34, 30, 51);
        public Color MiniFrameBorder = C(110, 100, 152);

        [Header("Гексагоны дерева навыков (Лунный культ)")]
        public Color HexOuter = C(13, 12, 22);
        public Color HexLearnedFill = C(30, 78, 72);
        public Color HexLearnedBorder = C(90, 220, 210);
        public Color HexLearnedGlyph = C(180, 250, 244);
        public Color HexAvailFill = C(34, 30, 51);
        public Color HexAvailBorder = C(120, 200, 192);
        public Color HexAvailGlyph = C(200, 240, 236);
        public Color HexLockedFill = C(21, 19, 32);
        public Color HexLockedBorder = C(52, 46, 74);
        public Color HexLockedGlyph = C(101, 95, 128);
        public Color HexSelRing = C(224, 255, 252);
        public Color HexHubFill1 = C(44, 39, 66);
        public Color HexHubFill2 = C(34, 30, 51);
        public Color LinkLearned = C(90, 220, 210);
        public Color LinkDot = C(180, 250, 244);
        public Color LinkLocked = C(52, 46, 74);

        [Header("Выбор класса (Лунный культ)")]
        public Color ChipFill = C(34, 30, 51);
        public Color ChipBorder = C(110, 100, 152);
        public Color AttrAtk = C(240, 152, 110);
        public Color AttrDef = C(150, 170, 200);
        public Color AttrHp = C(232, 96, 80);
        public Color AttrMp = C(120, 160, 255);
        public Color AttrDodge = C(150, 178, 196);
        public Color AttrCrit = C(255, 200, 80);
        public Color BarStr = C(232, 120, 100);
        public Color BarAgi = C(124, 184, 80);
        public Color BarVit = C(232, 120, 110);
        public Color BarLuk = C(240, 210, 110);
        public Color BarDef = C(150, 170, 210);
        public Color BarInt = C(130, 170, 240);
        public Color AttrBarBg = C(13, 12, 22);
        public Color CardPreviewFill = C(34, 30, 51, 238f / 255f);
        public Color PortraitFill = C(13, 12, 22);

        [Header("Квесты (Лунный культ)")]
        public Color QuestCardFill = C(34, 30, 51);
        public Color QuestCardBorder = C(110, 100, 152);
        public Color QuestCardSelFill = C(52, 46, 74);
        public Color QuestStateTake = C(176, 186, 192);
        public Color QuestStateActive = C(90, 220, 210);
        public Color QuestStateDone = C(110, 204, 90);
        public Color QuestReward = C(255, 224, 100);

        [Header("Legacy COL_* (лог, урон, плавающие числа)")]
        public Color ColText = C(225, 225, 238);
        public Color ColDim = C(158, 154, 184);
        public Color ColHp = C(220, 70, 60);
        public Color ColXp = C(90, 170, 240);
        public Color ColGold = C(90, 220, 210);
        public Color ColDmg = C(255, 110, 100);
        public Color ColCrit = C(255, 210, 70);
        public Color ColHeal = C(120, 240, 120);
        public Color ColDodge = C(180, 180, 255);
        public Color ColWin = C(255, 220, 80);
        public Color ColMerch = C(240, 200, 100);

        [Header("Шрифты (Pixel v2: моноширинный, крупная типографика)")]
        public string FontName = "Consolas";
        public int H1Size = 36;
        public int H2Size = 24;
        public int BodySize = 18;
        public int SmallSize = 15;
        public int TinySize = 13;

        [Header("Геометрия (Pixel v2)")]
        [Tooltip("Толщина рамки панелей, px")]
        public int FrameThickness = 2;
        [Tooltip("Внутренний отступ окон, px")]
        public int Padding = 20;
        [Tooltip("Высота строки списка, px")]
        public int RowHeight = 48;
        [Tooltip("Высота кнопки главного меню, px")]
        public int ButtonHeight = 60;
        [Tooltip("Ширина кнопки главного меню, px")]
        public int ButtonWidth = 420;
        [Tooltip("Шаг кнопок главного меню, px")]
        public int ButtonStep = 78;
        [Tooltip("Радиусы скруглений: Pixel v2 — всё прямоугольное, 0")]
        public int RadiusSm = 0;
        public int RadiusMd = 0;
        public int RadiusLg = 0;
        [Tooltip("Тень под панелями (Pixel v2 — плоский стиль, по умолчанию выкл)")]
        public bool PanelShadow = false;

        [Header("Мир: свет и тьма (textures/game_renderer, 1:1)")]
        public Color DarkTint = C(4, 5, 12, 135f / 255f);   // тени уходят в индиго
        public float TorchGlowK = 88f;

        [Header("Фон меню (menu_background.py)")]
        public Color MenuEmber = C(235, 135, 60);  // «лунные» искры — бирюза
        public int MenuEmbers = 44;
        public int MenuBackgroundSeed = 20241114;

        // ── Совместимость со старыми именами (используются экранами) ──
        public Color WindowBg => Panel;
        public Color WindowBgTop => PanelHeader;
        public Color Inset => SlotFill;
        public Color Bronze => PanelBorder;
        public Color BronzeHi => Gold;
        public Color GoldSoft => Title;
        public Color Ink => Text;
        public Color InkDim => TextDim;
        public Color InkFaint => TextMuted;
        public Color Life => Hp;
        public Color Mana => ManaPy;
        public Color Experience => Xp;
        public Color Danger => Dmg;
        public Color Success => Heal;
        public int BodySize2 => BodySize;

        /// <summary>Тема: ассет Resources/UITheme (создаётся меню Aethelgard),
        /// иначе — значения по умолчанию.</summary>
        public static UITheme Default
        {
            get
            {
                if (_default == null)
                {
                    _default = Resources.Load<UITheme>("UITheme");
                    if (_default == null)
                    {
                        _default = CreateInstance<UITheme>();
                        _default.name = "UITheme (runtime default)";
                    }
                }
                return _default;
            }
        }
        private static UITheme? _default;

        /// <summary>Цвет из 0–255 компонент (как в python).</summary>
        public static Color C(int r, int g, int b, float a = 1f) =>
            new(r / 255f, g / 255f, b / 255f, a);

        /// <summary>Приглушить/осветлить цвет множителем (аналог shade() из textures.py).</summary>
        public static Color Shade(Color c, float k) => new(c.r * k, c.g * k, c.b * k, c.a);

        /// <summary>Кривая холодного света из textures.apply_light:
        /// тени уходят в сине-зелёный, не в серый.</summary>
        public static Color ApplyLight(Color c, float f)
        {
            f = Mathf.Clamp01(f);
            return new Color(c.r * (0.28f + 0.72f * f), c.g * (0.32f + 0.68f * f),
                c.b * (0.40f + 0.60f * f), c.a);
        }
    }
}
