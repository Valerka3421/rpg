using Aethelgard.Runtime;
    using Aethelgard.Render;
    using Aethelgard.Systems;
    using UnityEngine;
    using UnityEngine.UI;
    using XnaKeys = Microsoft.Xna.Framework.Input.Keys;
    using XnaColor = Microsoft.Xna.Framework.Color;

    namespace Aethelgard.UI
    {
    using System.Collections.Generic;
    using Aethelgard.Data;
    using Aethelgard.World;
    using Aethelgard.Entities;

    /// <summary>
    /// HUD «Лунный культ» (макет 03): нижняя полоса 170px — карточка героя,
    /// журнал с вкладками и вводом чата, кнопки окон в своей колонке.
    /// Над полосой — панель предметов (10 слотов) и панель способностей
    /// класса; справа сверху — мини-карта в рамке с шапкой.
    /// </summary>
    public partial class HudUI
    {
        private readonly UIManager _ui;
        private readonly UITheme _t;
        private readonly GameController _game;

        public RectTransform Root = null!;

        private const int HudH = 170;
        private const int HudTop = 1080 - HudH; // 910
        private const int Slot = 44, Gap = 6;
        private const int MaxSlots = 14;
        private const int MaxSkills = 6;

        private Text _plate = null!;
        private (GameObject root, Image fill, Text overlay) _hp;
        private (GameObject root, Image fill, Text overlay) _mp;
        private (GameObject root, Image fill, Text overlay) _xp;
        private Text _atkDef = null!;
        private Text _locName = null!;
        private Text _points = null!;
        private Text _gold = null!;
        private readonly Text[] _hotbar = new Text[MaxSlots];
        private readonly Image[] _hotbarFill = new Image[MaxSlots];
        private readonly Image?[] _hotbarIcon = new Image?[MaxSlots];
        private readonly Image[] _hotbarFrame = new Image[MaxSlots];
        private readonly Text[] _skillName = new Text[MaxSkills];
        private readonly Text[] _skillCd = new Text[MaxSkills];
        private readonly Image[] _skillFill = new Image[MaxSkills];
        private readonly Image[] _skillFrame = new Image[MaxSkills];
        private readonly Image[] _tabFill = new Image[5];
        private readonly Text[] _tabText = new Text[5];
        private readonly Button[] _toolbar = new Button[6];
        private Text _log = null!;
        private GameObject _inputRow = null!;
        private Text _input = null!;
        private RawImage _minimap = null!;
        private Texture2D? _miniTex;
        private RectTransform _playerDot = null!;
        private Text _clock = null!;
        private Text _weather = null!;
        private Text _miniFoot = null!;
        private GameObject _clockPanel = null!;
        private Color32[]? _miniColors;                 // без аллокации в кадре
        private readonly HashSet<(int, int)> _miniNpcs = new();
        private readonly HashSet<(int, int)> _miniMobs = new();

        private static readonly string[] TabNames = { "Всё", "Бой", "Предметы", "Общение", "Опыт" };
        private string? _assignSkill;      // способность, выбранная для назначения на панель
        private int _logCount = -1, _logTab = -1;
        private string _lastLogText = "";
        private float _pulse;

        public HudUI(UIManager ui)
        {
            _ui = ui; _t = ui.Theme; _game = ui.Game;
        }

        public void Build()
        {
            var go = UiKit.Node("Hud", null);
            Root = UiKit.Attach(go, _ui.Root);
            Root.gameObject.SetActive(false);

            UiKit.Solid(Root, 0, HudTop, 1920, HudH, _t.BgHud, "HudBg");
            UiKit.Solid(Root, 0, HudTop, 1920, 2, _t.PanelBorder, "HudEdge");

            BuildHeroCard();
            BuildJournal();
            BuildToolbar();
            BuildHotbar();
            BuildSkillBar();
            BuildMinimap();
            BuildClock();
        }

        // ── Карточка героя (слева) ──
        private void BuildHeroCard()
        {
            var hero = UiKit.Panel(Root, 8, HudTop + 10, 416, HudH - 20, _t, "HeroCard");
            var ht = hero.transform;
            UiKit.Label(ht, 20, 10, 376, 24, "ГЕРОЙ", _t.SmallSize, _t.Title, _t,
                TextAnchor.MiddleLeft, "HeroTitle");
            _plate = UiKit.Label(ht, 20, 36, 220, 42, "", _t.BodySize, _t.Text, _t,
                TextAnchor.UpperLeft, "Plate");
            _gold = UiKit.Label(ht, 250, 36, 146, 24, "", _t.BodySize, _t.Gold, _t,
                TextAnchor.UpperRight, "Gold");
            _atkDef = UiKit.Label(ht, 250, 62, 146, 20, "", _t.SmallSize, _t.TextDim, _t,
                TextAnchor.UpperRight, "AtkDef");
            _hp = UiKit.Bar(ht, 20, 84, 376, 20, _t, _t.Hp);
            _mp = UiKit.Bar(ht, 20, 106, 376, 14, _t, _t.ManaPy);
            _xp = UiKit.Bar(ht, 20, 121, 376, 8, _t, _t.Xp);
            // нижняя строка должна целиком уложиться в карточку (150 px) — раньше
            // начиналась на 140-й и срезалась рамкой
            // одна строка, без переноса: подпись локации в 126 px не влезала
            // и её вторая строка срезалась рамкой
            _points = UiKit.Label(ht, 20, 129, 190, 18, "", _t.TinySize + 1, _t.Heal, _t,
                TextAnchor.UpperLeft, "Points");
            _points.horizontalOverflow = HorizontalWrapMode.Overflow;
            _locName = UiKit.Label(ht, 214, 129, 182, 18, "", _t.TinySize + 1, _t.TextDim, _t,
                TextAnchor.UpperRight, "Location");
            _locName.horizontalOverflow = HorizontalWrapMode.Overflow;
        }

        // ── Журнал с вкладками + строка чата ──
        private void BuildJournal()
        {
            var log = UiKit.Panel(Root, 432, HudTop + 10, 1196, HudH - 20, _t, "LogPanel");
            var lt = log.transform;
            UiKit.Label(lt, 14, 6, 110, 24, "ЖУРНАЛ", _t.SmallSize, _t.Title, _t,
                TextAnchor.MiddleLeft, "LogTitle");
            for (int i = 0; i < TabNames.Length; i++)
            {
                int idx = i;
                var tab = UiKit.Node("ChatTab" + i, null);
                UiKit.Place(tab, lt, 120 + i * 96, 6, 90, 24);
                _tabFill[i] = UiKit.Img(tab, _t.SlotFill);
                _tabText[i] = UiKit.Label(tab.transform, 0, 0, 90, 24, TabNames[i],
                    _t.TinySize + 1, _t.TextDim, _t, TextAnchor.MiddleCenter, "T");
                var b = tab.AddComponent<Button>();
                b.targetGraphic = _tabFill[i];
                b.onClick.AddListener(() => { _game.SetChatTab(idx); _logCount = -1; });
            }
            UiKit.Label(lt, 560, 6, 622, 24, "Y — написать · PgUp/PgDn — прокрутка", _t.TinySize + 1,
                _t.TextMuted, _t, TextAnchor.MiddleRight, "LogHint");
            _log = UiKit.Label(lt, 14, 36, 1168, 84, "", _t.SmallSize, _t.Text, _t,
                TextAnchor.LowerLeft, "LogText");
            _log.verticalOverflow = VerticalWrapMode.Truncate;

            _inputRow = UiKit.Node("ChatInput", null);
            UiKit.Place(_inputRow, lt, 14, 122, 1168, 24);
            UiKit.Img(_inputRow, _t.SlotFill);
            UiKit.Frame((RectTransform)_inputRow.transform, _t.BtnSelBorder, 1);
            _input = UiKit.Label(_inputRow.transform, 8, 0, 1152, 24, "", _t.SmallSize,
                _t.TitleLight, _t, TextAnchor.MiddleLeft, "In");
            _inputRow.SetActive(false);
        }

        // ── Кнопки окон: своя колонка справа, журнал её не перекрывает ──
        private void BuildToolbar()
        {
            (string Name, string Key, XnaKeys K)[] items =
            {
                ("Инвентарь", "I", XnaKeys.I), ("Навыки", "N", XnaKeys.N),
                ("Крафт", "K", XnaKeys.K), ("Статы", "C", XnaKeys.C),
                ("Карта", "M", XnaKeys.M), ("Бестиарий", "J", XnaKeys.J),
                ("Пауза", "Esc", XnaKeys.Escape),
            };
            for (int i = 0; i < items.Length; i++)
            {
                int idx = i;
                int x = 1640 + (i % 2) * 138, y = HudTop + 10 + (i / 2) * 52;
                var btn = UiKit.WidgetButton(Root, x, y, 134, 46, items[i].Name,
                    _t.TinySize + 2, _t);
                var k = items[i].K;
                btn.onClick.AddListener(() =>
                    _game.HandleInput(Pressed(k), InputState.PrevKeys, Time.deltaTime));
                var cap = UiKit.Keycap(btn.transform, 100, 12, 32, 22, items[i].Key,
                    _t.TinySize + 1, _t);
                cap.GetComponent<Image>().raycastTarget = false;
                var lbl = btn.GetComponentInChildren<Text>();
                lbl.alignment = TextAnchor.MiddleCenter;
                lbl.rectTransform.anchoredPosition = new Vector2(-16, 0);
                _toolbar[i] = btn;
            }
        }

        // ── Панель предметов (хотбар) ──
        private void BuildHotbar()
        {
            int totalW = MaxSlots * Slot + (MaxSlots - 1) * Gap;
            int hx = (1920 - totalW) / 2 - 170;
            int hy = HudTop - 52;
            var bg = UiKit.Node("Hotbar", null);
            UiKit.Place(bg, Root, hx - 6, hy - 6, totalW + 12, Slot + 12);
            UiKit.Img(bg, _t.HotbarContainer);
            UiKit.Frame((RectTransform)bg.transform, _t.HotbarBorder, 1);
            for (int i = 0; i < MaxSlots; i++)
            {
                int idx = i;
                var s = UiKit.Slot(bg.transform, 6 + i * (Slot + Gap), 6, Slot, _t, "Hotbar" + i);
                _hotbarFill[i] = s.GetComponent<Image>();
                var frame = s.transform.Find("Frame");
                _hotbarFrame[i] = frame.GetChild(0).GetComponent<Image>();
                _hotbarIcon[i] = ItemIcons.Attach(s.transform, null, 6, 6, Slot - 12, Slot - 12,
                    "HotbarIcon" + i);
                _hotbar[i] = UiKit.Label(s.transform, 0, 0, Slot, Slot, $"{(i + 1) % 10}",
                    _t.SmallSize, _t.TextMuted, _t, TextAnchor.MiddleCenter, "Item");
                UiKit.Label(s.transform, 2, Slot - 14, 12, 12, $"{(i + 1) % 10}", _t.TinySize,
                    _t.TextDim, _t, TextAnchor.UpperLeft, "Num").raycastTarget = false;
                var btn = s.AddComponent<Button>();
                btn.targetGraphic = _hotbarFill[i];
                btn.onClick.AddListener(() => OnHotbarClick(idx));
            }
        }

        // ── Панель способностей класса (справа от хотбара) ──
        private void BuildSkillBar()
        {
            int totalW = MaxSlots * Slot + (MaxSlots - 1) * Gap;
            int sx = (1920 - totalW) / 2 - 170 + totalW + 18;
            int hy = HudTop - 52;
            int w = MaxSkills * Slot + (MaxSkills - 1) * Gap;
            var bg = UiKit.Node("SkillBar", null);
            UiKit.Place(bg, Root, sx - 6, hy - 6, w + 12, Slot + 12);
            UiKit.Img(bg, _t.SkillsContainer);
            UiKit.Frame((RectTransform)bg.transform, _t.SkillsBorder, 1);
            for (int i = 0; i < MaxSkills; i++)
            {
                int idx = i;
                var s = UiKit.Slot(bg.transform, 6 + i * (Slot + Gap), 6, Slot, _t, "Skill" + i);
                s.GetComponent<Image>().color = _t.SkillsReady;
                var frame = s.transform.Find("Frame");
                _skillFrame[i] = frame.GetChild(0).GetComponent<Image>();
                _skillFrame[i].color = _t.SkillsReadyBorder;
                _skillName[i] = UiKit.Label(s.transform, 2, 4, Slot - 4, Slot - 18, "",
                    _t.TinySize, _t.Text, _t, TextAnchor.MiddleCenter, "Name");
                _skillCd[i] = UiKit.Label(s.transform, 0, Slot - 18, Slot, 16, "",
                    _t.TinySize, _t.CooldownText, _t, TextAnchor.MiddleCenter, "Cd");
                // Затемнение кулдауна — нижняя плашка поверх слота
                var cd = UiKit.Node("CdShade", null);
                UiKit.Place(cd, s.transform, 1, 1, Slot - 2, Slot - 2);
                _skillFill[i] = UiKit.Img(cd, new Color(0, 0, 0, 0f));
                _skillFill[i].raycastTarget = false;
                cd.transform.SetSiblingIndex(1);
                var btn = s.AddComponent<Button>();
                btn.onClick.AddListener(() => OnSkillClick(idx));
                s.SetActive(false);
            }
        }

        // ── Мини-карта: рамка, шапка «КАРТА», поле, подпись локации ──
        private void BuildMinimap()
        {
            const int W = 260, H = 268;
            var frame = UiKit.Node("Minimap", null);
            UiKit.Place(frame, Root, 1920 - 12 - W, 12, W, H);
            UiKit.Img(frame, _t.Panel);
            UiKit.Frame((RectTransform)frame.transform, _t.PanelBorderDark, 2);
            UiKit.Frame((RectTransform)frame.transform, _t.PanelBorder, 1, 2);
            UiKit.Solid(frame.transform, 2, 2, W - 4, 34, _t.PanelHeader, "MiniHead");
            UiKit.Label(frame.transform, 16, 2, W - 32, 34, "КАРТА", 30, _t.Title, _t,
                TextAnchor.MiddleLeft, "MiniTitle");
            var field = UiKit.Node("MiniField", null);
            UiKit.Place(field, frame.transform, 12, 44, W - 24, H - 44 - 36);
            var bg = UiKit.Img(field, _t.MiniBg);
            bg.raycastTarget = false;
            var rawGo = UiKit.Node("MiniMap", null);
            UiKit.Place(rawGo, frame.transform, 12, 44, W - 24, H - 44 - 36);
            _minimap = rawGo.AddComponent<RawImage>(); // Graphic один на узел
            _minimap.raycastTarget = false;
            var dotGo = UiKit.Node("PlayerDot", null);
            UiKit.Place(dotGo, frame.transform, 0, 0, 6, 6);
            _playerDot = (RectTransform)dotGo.transform;
            var dot = UiKit.Img(dotGo, new Color(1f, 0.95f, 0.4f));
            dot.raycastTarget = false;
            UiKit.Solid(frame.transform, 2, H - 34, W - 4, 32, _t.PanelHeader, "MiniFootBg");
            _miniFoot = UiKit.Label(frame.transform, 12, H - 34, W - 24, 32, "", _t.SmallSize,
                _t.TextDim, _t, TextAnchor.MiddleLeft, "MiniFoot");

            var fps = UiKit.Label(Root, 214, 18, 120, 22, "", _t.SmallSize, _t.Text, _t,
                TextAnchor.UpperLeft, "Fps");
            fps.gameObject.AddComponent<Shadow>().effectColor = new Color(0, 0, 0, 0.8f);
            fps.gameObject.AddComponent<FpsCounter>();
            frame.SetActive(_game.Settings.ShowMinimap);
            fps.gameObject.SetActive(_game.Settings.ShowFps);
        }

        // ── Часы и погода: плашка слева сверху, читаемая поверх мира ──
        private void BuildClock()
        {
            _clockPanel = UiKit.Panel(Root, 12, 12, 190, 72, _t, "ClockPanel");
            var ct = _clockPanel.transform;
            _clock = UiKit.Label(ct, 14, 8, 162, 28, "09:00", _t.H2Size, _t.Text, _t,
                TextAnchor.UpperLeft, "Clock");
            _weather = UiKit.Label(ct, 14, 40, 162, 22, "День · Ясно", _t.SmallSize,
                _t.TextDim, _t, TextAnchor.UpperLeft, "Weather");
        }

        public void ApplySettingsVisibility()
        {
            var mini = Root.Find("Minimap");
            if (mini != null) mini.gameObject.SetActive(_game.Settings.ShowMinimap);
            var fps = Root.Find("Fps");
            if (fps != null) fps.gameObject.SetActive(_game.Settings.ShowFps);
        }
    }

    public class FpsCounter : MonoBehaviour
    {
        private Text _txt = null!;
        private int _frames;
        private float _time;

        private void OnEnable() => _txt = GetComponent<Text>();

        private void Update()
        {
            _frames++;
            _time += Time.unscaledDeltaTime;
            if (_time >= 0.5f && _txt != null)
            {
                _txt.text = $"FPS {Mathf.RoundToInt(_frames / _time)}";
                _frames = 0;
                _time = 0f;
            }
        }
    }

    public partial class HudUI
    {
        private static Microsoft.Xna.Framework.Input.KeyboardState Pressed(XnaKeys k) =>
            new(new[] { k });

        /// <summary>Покрасить все 4 полосы рамки слота.</summary>
        private static void TintFrame(Image firstBar, Color c)
        {
            var frame = firstBar.transform.parent;
            for (int i = 0; i < frame.childCount; i++)
                if (frame.GetChild(i).GetComponent<Image>() is { } img) img.color = c;
        }

        private void Start()
        {
            // Подписи слотов хотбара: количество — в правом нижнем углу
            foreach (var t in _hotbar)
                if (t != null)
                {
                    t.alignment = TextAnchor.LowerRight;
                    t.rectTransform.anchoredPosition = new Vector2(-3, 3);
                    t.rectTransform.sizeDelta = new Vector2(Slot - 6, Slot - 6);
                }
            // Точка игрока — в центре поля мини-карты
            // поле карты: (12,44) 236×188; центр поля → координаты рамки
            _playerDot.anchoredPosition = new Vector2(12 + 236 / 2f - 130,
                268 / 2f - (44 + 188 / 2f));
        }

        public void Draw()
        {
            var p = _game.Player;
            if (p == null) return;
            _pulse += Time.deltaTime;

            string loc = _game.WorldMode == "dungeon"
                ? $"Подземелье, этаж {_game.Depth}"
                : Locations.All.TryGetValue(_game.CurrentLocation, out var ld)
                    ? ld.Name : "Поверхность";
            _plate.text = $"{p.ClassName} · ур. {p.Level}";
            _locName.text = loc;
            _miniFoot.text = $"{loc} · день {_game.DaysPlayed}";

            float hpFrac = p.MaxHp > 0 ? (float)p.Hp / p.MaxHp : 0f;
            _hp.fill.rectTransform.anchorMax = new Vector2(hpFrac, 1f);
            _hp.fill.color = hpFrac < 0.3f
                ? Color.Lerp(_t.Hp, _t.HpCrit,
                    0.5f + 0.5f * Mathf.Sin(_pulse * (2f * Mathf.PI / 0.8f)))
                : _t.Hp;
            _hp.overlay.text = $"HP  {p.Hp} / {p.MaxHp}";
            float mpFrac = p.MaxMana > 0 ? (float)p.Mana / p.MaxMana : 0f;
            _mp.fill.rectTransform.anchorMax = new Vector2(mpFrac, 1f);
            _mp.overlay.text = $"MP  {p.Mana} / {p.MaxMana}";
            float xpFrac = p.XpNext > 0 ? (float)p.Xp / p.XpNext : 0f;
            _xp.fill.rectTransform.anchorMax = new Vector2(xpFrac, 1f);

            _atkDef.text = $"ATK {p.Atk} · DEF {p.Df} ({Rules.DefenseReduction(p) * 100:0}%)";
            _gold.text = $"◆ {p.Gold}";
            _points.text = p.FreePoints > 0 || p.SkillPoints > 0
                ? $"Очки: {p.FreePoints} · Навыки: {p.SkillPoints}" : "";

            DrawHotbar(p);
            DrawSkills(p);
            DrawJournal();
            DrawMinimap(p);

            if (_clockPanel != null)
            {
                _clock.text = Config.ClockString();
                _weather.text = Config.Weather == Weather.Clear
                    ? Config.WeatherString() + " · Ясно"
                    : Config.WeatherString();
            }
        }

        private void DrawHotbar(Player p)
        {
            for (int i = 0; i < MaxSlots && i < p.Quickbar.Length; i++)
            {
                bool visible = i < p.HotbarSlots;
                var slotGo = _hotbar[i].transform.parent.gameObject;
                if (slotGo.activeSelf != visible) slotGo.SetActive(visible);
                if (!visible) continue;
                var key = p.Quickbar[i];
                var icon = _hotbarIcon[i];
                if (string.IsNullOrEmpty(key))
                {
                    _hotbar[i].text = "";
                    if (icon != null) icon.enabled = false;
                    TintFrame(_hotbarFrame[i], _t.HotbarBorder);
                    continue;
                }
                if (key.StartsWith(GameController.SkillSlotPrefix, System.StringComparison.Ordinal))
                {
                    _hotbar[i].text = "✦";
                    if (icon != null) icon.enabled = false;
                    TintFrame(_hotbarFrame[i], _t.SkillsReadyBorder);
                    continue;
                }
                if (ItemData.Get(ItemData.ParseItemKey(key).Base) != null)
                {
                    int count = p.Inventory.GetValueOrDefault(key);
                    _hotbar[i].text = count > 1 ? $"x{count}" : "";
                    if (icon != null)
                    {
                        icon.enabled = true;
                        icon.sprite = ItemIcons.Get(key, 32, ItemData.AffixRarityOf(key));
                    }
                    TintFrame(_hotbarFrame[i], _t.HotbarBorder);
                }
            }
        }

        private void DrawSkills(Player p)
        {
            var skills = p.ActiveSkills();
            // Классам без активных способностей пустую панель не показываем
            _skillName[0].transform.parent.parent.gameObject
                .SetActive(skills != null && skills.Count > 0);
            for (int i = 0; i < MaxSkills; i++)
            {
                var slotGo = _skillName[i].transform.parent.gameObject;
                if (skills == null || i >= skills.Count) { slotGo.SetActive(false); continue; }
                slotGo.SetActive(true);
                var s = skills[i];
                float cd = p.ActiveSkillCd.TryGetValue(s.Key, out var v) ? v : 0f;
                bool ready = cd <= 0f && p.Mana >= s.Mana;
                bool picked = _assignSkill == s.Key;
                _skillName[i].text = ShortName(s.Name);
                _skillCd[i].text = cd > 0f ? $"{cd:0.0}" : $"F{i + 1}";
                _skillFill[i].color = cd > 0f
                    ? _t.CooldownOverlay : p.Mana < s.Mana
                        ? new Color(0.2f, 0.3f, 0.6f, 0.45f) : new Color(0, 0, 0, 0f);
                _skillFrame[i].color = picked ? _t.HexSelRing
                    : ready ? _t.SkillsReadyBorder : _t.PanelBorderDark;
            }
        }

        private static string ShortName(string name)
        {
            string[] parts = name.Split(' ');
            return parts.Length > 1 ? parts[0] + "\n" + string.Join(" ", parts, 1, parts.Length - 1)
                : name;
        }

        /// <summary>Клик по способности: первая — выбор для назначения, повторная — применение.</summary>
        private void OnSkillClick(int idx)
        {
            var skills = _game.Player?.ActiveSkills();
            if (skills == null || idx >= skills.Count) return;
            string key = skills[idx].Key;
            if (_assignSkill == key)
            {
                _assignSkill = null;
                _game.CastSkillByKey(key);
            }
            else
            {
                _assignSkill = key;
                _game.ShowMessage($"{skills[idx].Name}: выберите слот панели предметов");
            }
        }

        private void OnHotbarClick(int idx)
        {
            var p = _game.Player;
            if (p == null) return;
            if (_assignSkill != null)
            {
                p.AssignQuickbar(idx, GameController.SkillSlotPrefix + _assignSkill);
                _game.ShowMessage($"Способность назначена на слот {(idx + 1) % 10}");
                _assignSkill = null;
                return;
            }
            var key = p.Quickbar[idx];
            if (string.IsNullOrEmpty(key)) return;
            if (key.StartsWith(GameController.SkillSlotPrefix, System.StringComparison.Ordinal))
                _game.CastSkillByKey(key[GameController.SkillSlotPrefix.Length..]);
            else if (p.UseItem(key, _game.CurrentMap))
            {
                _game.ShowMessage($"Использовано: {ItemData.DisplayName(key)}");
                if (key.StartsWith("potion")) _game.PotionsUsed++;
            }
        }

        /// <summary>Журнал: последние строки выбранной вкладки + строка ввода чата.</summary>
        private void DrawJournal()
        {
            // For()/All возвращают список напрямую — без копии каждый кадр
            int tab = _game.ChatViewTab;
            var list = tab switch
            {
                1 => _game.Chat.For(GameChat.Tab.Combat),
                2 => _game.Chat.For(GameChat.Tab.Items),
                3 => _game.Chat.For(GameChat.Tab.Social),
                4 => _game.Chat.For(GameChat.Tab.Xp),
                _ => _game.Chat.All,
            };
            int total = _game.Chat.All.Count;
            if (total != _logCount || tab != _logTab || _game.ChatScroll != 0)
            {
                _logCount = total; _logTab = tab; _game.ChatScroll = 0;
                var sb = new System.Text.StringBuilder();
                int skip = Mathf.Max(0, list.Count - 4); // 4 строки по высоте
                for (int i = skip; i < list.Count; i++)
                {
                    string line = list[i].Text;
                    if (line.Length > 76) line = line[..75] + "…";
                    sb.Append("<color=#").Append(ColorUtility.ToHtmlStringRGB(list[i].Color.U()))
                      .Append(">▸ ").Append(line).Append("</color>");
                    if (i < list.Count - 1) sb.Append('\n');
                }
                _lastLogText = sb.ToString();
                _log.text = _lastLogText;
            }
            for (int i = 0; i < TabNames.Length; i++)
            {
                bool on = i == tab;
                _tabFill[i].color = on ? _t.BtnSelTop : _t.SlotFill;
                _tabText[i].color = on ? _t.BtnSelText : _t.TextDim;
            }
            bool input = _game.ChatInputOpen;
            if (_inputRow.activeSelf != input) _inputRow.SetActive(input);
            if (input) _input.text = "> " + _game.ChatLogInput + "_";
        }

        private void DrawMinimap(Player p)
        {
            const int w = 48, h = 34, px = 5;
            if (_miniTex == null)
            {
                _miniTex = new Texture2D(w * px, h * px, TextureFormat.RGBA32, false);
                _miniTex.filterMode = FilterMode.Point;
                _minimap.texture = _miniTex;
            }
            var map = _game.CurrentMap;
            if (map == null) return;
            if (_miniColors == null || _miniColors.Length != w * px * h * px)
                _miniColors = new Color32[w * px * h * px];
            var colors = _miniColors;
            var dim = new Color32(20, 18, 31, 255);
            int ox = p.X - w / 2, oy = p.Y - h / 2;
            _miniNpcs.Clear(); _miniMobs.Clear();
            foreach (var n in _game.AllNpcs()) _miniNpcs.Add((n.X, n.Y));
            foreach (var m in map.Monsters) if (m.Alive && !m.IsNpc) _miniMobs.Add((m.X, m.Y));
            for (int y = 0; y < h; y++)
                for (int x = 0; x < w; x++)
                {
                    int mx = ox + x, my = oy + y;
                    Color32 c = dim;
                    if (mx >= 0 && my >= 0 && mx < map.W && my < map.H && map.IsExplored(mx, my))
                    {
                        c = MapPalette.TileColor(map, mx, my, _game.WorldMode != "dungeon");
                        if (_miniMobs.Contains((mx, my))) c = MapPalette.Monster;
                        else if (_miniNpcs.Contains((mx, my))) c = MapPalette.Npc;
                        else if (map.Transitions.ContainsKey((mx, my))) c = MapPalette.Stairs;
                    }
                    int row0 = (h - 1 - y) * px * (w * px), col0 = x * px;
                    for (int dy = 0; dy < px; dy++)
                        for (int dx = 0; dx < px; dx++)
                            colors[row0 + dy * (w * px) + col0 + dx] = c;
                }
            _miniTex.SetPixels32(colors);
            _miniTex.Apply(false);


        }
    }
}
