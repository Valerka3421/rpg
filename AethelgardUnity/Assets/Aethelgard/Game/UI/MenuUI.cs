using Aethelgard.Runtime;
    using Aethelgard.Render;
    using System;
    using System.Collections.Generic;
    using Aethelgard.Systems;
    using UnityEngine;
    using UnityEngine.UI;
    using XnaKeys = Microsoft.Xna.Framework.Input.Keys;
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
    /// Главное меню и все подменю (saves/settings/controls/credits/mp/mpjoin)
    /// + меню паузы. Точная компоновка python-final (menu_renderer.py +
    /// menu_controller.py): кнопки 400×56 по центру с шагом 80, заголовок
    /// с двойным подчёркиванием, стрелка-выделение, градиент подменю.
    /// </summary>
    public class MenuUI
    {
        private readonly UIManager _ui;
        private readonly UITheme _t;
        private readonly GameController _game;

        public RectTransform Root = null!;
        public bool FromGame;

        private GameObject? _panel;
        private readonly List<GameObject> _buttons = new();
        private readonly List<string> _labels = new();
        private readonly List<Button> _selButtons = new();
        private string _lastMode = "";
        private readonly string[] _pauseItems =
            { "Вернуться в игру", "Сохранить игру", "Загрузить игру", "Настройки", "Выйти в главное меню" };
        private string _ipBuffer = "";
        private int _pauseSelected;
        private bool _pauseBuilt;
        private GameObject? _pausePanel;
        private readonly List<Button> _pauseButtons = new();

        // python-final menu_controller.button_rects(): 400×56, y=200, шаг 80
        private const int BtnW = 400;
        private const int BtnH = 56;
        private const int BtnY = 200;
        private const int BtnStep = 80;
        private const int BtnX = (1920 - 400) / 2; // 760

        // Главное меню по макету 01: крупный титул и широкие кнопки ниже
        private const int MainTitleSize = 92;
        private const int MainBtnW = 480;
        private const int MainBtnH = 56;
        private const int MainBtnY = 338;
        private const int MainBtnStep = 68;

        private static readonly (int W, int H)[] Resolutions =
            { (1280, 720), (1600, 900), (1920, 1080), (2560, 1440) };

        public MenuUI(UIManager ui)
        {
            _ui = ui;
            _t = ui.Theme;
            _game = ui.Game;
            SyncSettingsFromGame();
        }

        public void Build()
        {
            var go = UiKit.Node("Menu", null);
            Root = UiKit.Attach(go, _ui.Root);
            Root.gameObject.SetActive(false);

            // Анимированный ландшафт python-final (menu_background.py)
            MenuBackdrop.Create(Root, _t);
        }

        public void OpenMain() { _game.ScreenMode = Screens.Menu; FromGame = false; }
        public void OpenFromGame() { }
        public void OpenSaves(bool saveMode)
        {
            _game.ScreenMode = Screens.MenuSaves;
            _saveMode = saveMode;
        }
        public void OpenSettings() => _game.ScreenMode = Screens.MenuSettings;
        private bool _saveMode = false;
        private string? _rebind;   // действие, для которого ждём новую клавишу
        private string _notice = "";

        /// <summary>Обработка ввода меню (клавиатура, как в MonoGame-версии).</summary>
        public void Handle(Microsoft.Xna.Framework.Input.KeyboardState keys,
            Microsoft.Xna.Framework.Input.KeyboardState prevKeys,
            XnaMouse mouse, XnaMouse prevMouse)
        {
            string mode = _game.ScreenMode;

            // «Нажмите клавишу» на экране «Управление»: ловим первую нажатую
            if (_rebind != null)
            {
                foreach (var k in Runtime.UnityInput.JustPressed(keys, prevKeys))
                {
                    if (k != XnaKeys.Escape) Bind(_rebind, k);
                    _rebind = null;
                    _lastMode = "";
                    return;
                }
                return;
            }

            // Esc — на уровень вверх
            bool esc = keys.IsKeyDown(XnaKeys.Escape) && !prevKeys.IsKeyDown(XnaKeys.Escape);
            if (esc && mode != Screens.Menu)
            {
                MenuBack(mode);
                return;
            }

            var items = ItemsFor(mode);
            if (items.Length == 0) return;

            bool up = keys.IsKeyDown(XnaKeys.Up) && !prevKeys.IsKeyDown(XnaKeys.Up);
            bool down = keys.IsKeyDown(XnaKeys.Down) && !prevKeys.IsKeyDown(XnaKeys.Down);
            bool enter = keys.IsKeyDown(XnaKeys.Enter) && !prevKeys.IsKeyDown(XnaKeys.Enter);

            if (mode == Screens.MenuMpJoin)
            {
                HandleIpTyping(keys, prevKeys);
                // Enter подтверждает подключение (было доступно только мышью)
                if (enter) Activate(mode, _sel);
                return;
            }

            // Выбор не должен «переезжать» между экранами с разным числом пунктов
            if (_sel >= items.Length) _sel = 0;
            if (up) _sel = (_sel + items.Length - 1) % items.Length;
            if (down) _sel = (_sel + 1) % items.Length;
            if (mode == Screens.MenuSettings)
            {
                bool left = keys.IsKeyDown(XnaKeys.Left) && !prevKeys.IsKeyDown(XnaKeys.Left);
                bool right = keys.IsKeyDown(XnaKeys.Right) && !prevKeys.IsKeyDown(XnaKeys.Right);
                if (left || right)
                {
                    AdjustSetting(_sel, right ? 1 : -1);
                    _lastMode = "";
                    return;
                }
            }
            if (enter) Activate(mode, _sel);
        }

        // ── Настройки: изменение значения (Enter — вперёд, ←/→ — в обе стороны) ──

        private void AdjustSetting(int idx, int dir)
        {
            switch (idx)
            {
                case 0: CycleResolution(dir); break;
                case 1:
                    _fullscreen = !_fullscreen;
                    _ui.OnFullscreen(_fullscreen);
                    break;
                case 2:
                    _game.Settings.Volume = Mathf.Clamp(_game.Settings.Volume + dir, 0, 10);
                    _ui.OnVolume();
                    break;
                case 3:
                    _game.Settings.ShowFps = !_game.Settings.ShowFps;
                    _ui.ApplyHudSettings();
                    break;
                case 4:
                    _game.Settings.ShowMinimap = !_game.Settings.ShowMinimap;
                    _ui.ApplyHudSettings();
                    break;
                case 5: _game.ScreenMode = Screens.MenuControls; break;
            }
            _game.Settings.Save();
        }

        // ── Управление: переназначение клавиш ──

        /// <summary>Назначить клавишу действию; если она занята другим
        /// действием — обменять (клавиша не пропадает молча).</summary>
        private void Bind(string action, XnaKeys key)
        {
            var b = _game.Settings.Bindings;
            var def = Settings.DefaultBindings();
            if (!def.ContainsKey(action)) return;
            string name = key.ToString();
            if (b.TryGetValue(action, out var mine) && mine == name) return;
            foreach (var other in new List<string>(b.Keys))
            {
                if (other == action || !def.ContainsKey(other) || b[other] != name) continue;
                b[other] = def[other] == name ? def[action] : (mine ?? def[other]);
                _notice = $"Клавиша была занята — назначение «{ActionName(other)}» изменено";
            }
            b[action] = name;
            _game.Settings.Save();
            _game.RefreshBindings();
            Runtime.UnityInput.ResetPadBindings();
        }

        private static readonly Dictionary<string, string> ActionNames = new()
        {
            ["MoveUp"] = "Движение вверх", ["MoveDown"] = "Движение вниз",
            ["MoveLeft"] = "Движение влево", ["MoveRight"] = "Движение вправо",
            ["Attack"] = "Атака (по ближайшему врагу)",
            ["Harvest"] = "Собрать ресурс рядом",
            ["Talk"] = "Говорить с NPC / магазин / доска",
            ["Interact"] = "Лестница / ворота",
            ["QuickPotion"] = "Быстрое зелье лечения",
            ["Inventory"] = "Инвентарь", ["Stats"] = "Характеристики",
            ["Craft"] = "Крафт", ["Skills"] = "Древо навыков", ["Quests"] = "Квесты",
            ["Bestiary"] = "Бестиарий",
            ["Bigmap"] = "Большая карта мира", ["Pause"] = "Меню / закрыть окно",
        };
        private static string ActionName(string action) =>
            ActionNames.TryGetValue(action, out var n) ? n : action;

        private static string KeyLabel(string name) => name switch
        {
            "Space" => "Пробел", "Up" => "↑", "Down" => "↓", "Left" => "←", "Right" => "→",
            "Escape" => "Esc", "PageUp" => "PgUp", "PageDown" => "PgDn", "Back" => "Bksp",
            "OemOpenBrackets" => "[", "OemCloseBrackets" => "]", "OemTilde" => "`",
            "OemPeriod" => ".", "OemComma" => ",", "OemMinus" => "-", "OemPlus" => "=",
            "Return" or "Enter" => "Enter", "LeftShift" => "Shift",
            _ => name,
        };

        /// <summary>Подпись клавиши действия по текущему биндингу.</summary>
        private string KeyOf(string action)
        {
            if (_rebind == action) return "…";
            return _game.Settings.Bindings.TryGetValue(action, out var k) ? KeyLabel(k) : "?";
        }
        private int _sel;

        private void HandleIpTyping(Microsoft.Xna.Framework.Input.KeyboardState keys,
            Microsoft.Xna.Framework.Input.KeyboardState prevKeys)
        {
            foreach (var k in keys.GetPressedKeys())
            {
                if (prevKeys.IsKeyDown(k)) continue;
                if (k == XnaKeys.Backspace && _ipBuffer.Length > 0)
                    _ipBuffer = _ipBuffer[..^1];
                else if (k >= XnaKeys.D0 && k <= XnaKeys.D9)
                    _ipBuffer += (char)('0' + (k - XnaKeys.D0));
                else if (k >= XnaKeys.NumPad0 && k <= XnaKeys.NumPad9)
                    _ipBuffer += (char)('0' + (k - XnaKeys.NumPad0));
                else if (k == XnaKeys.OemPeriod) _ipBuffer += ".";
                else if (k >= XnaKeys.A && k <= XnaKeys.Z) _ipBuffer += (char)('a' + (k - XnaKeys.A));
                else if (k == XnaKeys.Space || k == XnaKeys.Tab) _ipBuffer += ":";
            }
            // Перерисовываем только при изменении буфера (каждый кадр текало GC)
            if (_ipBuffer != _lastIp)
            {
                _lastIp = _ipBuffer;
                _lastMode = "";
            }
        }
        private string _lastIp = "";

        // Точная структура python-final (menu_controller.MENU_START): 6 пунктов,
        // «Создатели» вместо «О игре», «Управление» — строка ВНУТРИ настроек
        private string[] ItemsFor(string mode) => mode switch
        {
            Screens.Menu => new[] { "Начать игру", "Загрузить игру", "Мультиплеер", "Настройки", "Создатели", "Выйти" },
            Screens.MenuSaves => new[] { "СЛОТ 1", "СЛОТ 2", "СЛОТ 3" },
            // Порядок python-final: разрешение, полный экран, громкость, FPS,
            // мини-карта, управление
            Screens.MenuSettings => new[] { "РАЗРЕШЕНИЕ", "ПОЛНЫЙ ЭКРАН", "ЗВУК", "FPS", "МИНИ-КАРТА", "УПРАВЛЕНИЕ" },
            Screens.MenuControls => Array.Empty<string>(),
            Screens.MenuCredits => Array.Empty<string>(),
            Screens.MenuMultiplayer => new[] { "СОЗДАТЬ ИГРУ (НОВЫЙ МИР)", "СОЗДАТЬ ИГРУ (ПРОДОЛЖИТЬ)", "ПОДКЛЮЧИТЬСЯ" },
            Screens.MenuMpJoin => new[] { "ПОДКЛЮЧИТЬСЯ" },
            _ => Array.Empty<string>(),
        };

        private void Activate(string mode, int idx)
        {
            switch (mode)
            {
                case Screens.Menu:
                    switch (idx)
                    {
                        case 0: _ui.OnStartNew(1); break;
                        case 1: OpenSaves(false); break;
                        case 2: _game.ScreenMode = Screens.MenuMultiplayer; break;
                        case 3: _game.ScreenMode = Screens.MenuSettings; break;
                        case 4: _game.ScreenMode = Screens.MenuCredits; break;
                        case 5: _ui.OnExit(); break;
                    }
                    break;
                case Screens.MenuSaves:
                {
                    int slot = idx + 1;
                    if (_saveMode) _ui.OnSaveSlot(slot);
                    else _ui.OnLoadSlot(slot);
                    break;
                }
                case Screens.MenuSettings:
                    // Клик мышью подсвечивает именно ту строку, которую меняли
                    _sel = idx;
                    AdjustSetting(idx, 1);
                    break;
                case Screens.MenuMultiplayer:
                    if (idx == 0) _ui.OnMpCreate();
                    else if (idx == 1) _ui.OnMpHost(false);
                    else if (idx == 2) _game.ScreenMode = Screens.MenuMpJoin;
                    break;
                case Screens.MenuMpJoin:
                    if (idx == 0) _ui.OnMpJoin(_ipBuffer);
                    break;
            }
        }

        /// <summary>Кнопка «Назад» (BACK_RECT (34,28,52,48)) и Esc — как в python.
        /// Уровни: настройки→меню, управление→настройки, mpjoin→мультиплеер.</summary>
        private void MenuBack(string mode)
        {
            if (mode == Screens.MenuControls)
            {
                _game.ScreenMode = Screens.MenuSettings;
                _sel = 5;
            }
            else if (mode == Screens.MenuMpJoin)
                _game.ScreenMode = Screens.MenuMultiplayer;
            else if (FromGame)
            {
                // Настройки/слоты открыты из паузы: Esc возвращает В ПАУЗУ,
                // а не в главное меню (так терялся текущий забег).
                _game.ScreenMode = Screens.Pause;
                _lastMode = "";
            }
            else
            {
                _game.ScreenMode = Screens.Menu;
                _sel = 0;
            }
        }

        private int _resIdx = 2;
        private bool _fullscreen;

        /// <summary>Текущие значения настроек — из Settings (а не «2 и выкл»,
        /// как раньше: экран показывал не то, что реально применено).</summary>
        private void SyncSettingsFromGame()
        {
            _fullscreen = _game.Settings.Fullscreen;
            var res = _game.Settings.Resolution;
            if (res is { Length: 2 })
                _resIdx = System.Array.FindIndex(Resolutions, r => r.W == res[0] && r.H == res[1]);
            if (_resIdx < 0) _resIdx = 2;
        }

        private void CycleResolution(int dir = 1)
        {
            _resIdx = (_resIdx + dir + Resolutions.Length) % Resolutions.Length;
            var (w, h) = Resolutions[_resIdx];
            _ui.OnResolution(w, h);
        }

        /// <summary>Отрисовка меню (перестройка при смене режима).</summary>
        public void Draw(string mode)
        {
            if (mode != _lastMode)
            {
                _lastMode = mode;
                Rebuild(mode);
            }
            else if (mode == Screens.MenuMpJoin)
            {
                Rebuild(mode); // IP-поле меняется при вводе
            }
            // Обычное меню не должно просвечивать сквозь панель паузы и
            // показываться после выхода из неё.
            if (_pausePanel != null) _pausePanel.SetActive(false);
            if (_panel != null) _panel.SetActive(true);
            ApplyMenuSelection();
        }

        /// <summary>
        /// Клавиатурная подсветка python-final: градиент (96,76,44), золотая
        /// рамка, светлая верхняя линия, стрелка слева (MenuButtonSkin).
        /// </summary>
        private void ApplyMenuSelection()
        {
            for (int i = 0; i < _selButtons.Count && i < _labels.Count; i++)
            {
                var btn = _selButtons[i];
                if (btn == null) continue; // кнопка уже уничтожена (перестройка)
                bool sel = i == _sel;
                UiKit.SetKeyboardSelected(btn, sel);
            }
        }

        private void ClearButtons()
        {
            foreach (var b in _buttons) UnityEngine.Object.Destroy(b);
            _buttons.Clear();
            _cards.Clear();
            _labels.Clear();
            _selButtons.Clear();
        }

        private void Rebuild(string mode)
        {
            ClearButtons();
            if (_panel != null) UnityEngine.Object.Destroy(_panel);
            _panel = UiKit.Node("MenuPanel", Root);
            UiKit.Attach(_panel, Root);
            var pt = _panel.transform;

            bool main = mode == Screens.Menu;
            if (!main)
            {
                // Подменю: вертикальный градиент (10,9,7)→(30,24,18) вместо ландшафта
                var bg = UiKit.Node("SubMenuBg", pt);
                UiKit.Attach(bg, pt);
                var img = UiKit.Img(bg, _t.PanelDark);
                img.sprite = UiKit.BtnGradient();
                img.type = Image.Type.Simple;
                img.color = _t.PanelDark; // верх; низ темнее (×0.545)
                bg.transform.SetAsFirstSibling();
            }

            string title = mode switch
            {
                Screens.MenuSaves => _saveMode ? "СОХРАНИТЬ" : "ЗАГРУЗИТЬ",
                Screens.MenuSettings => "НАСТРОЙКИ",
                Screens.MenuControls => "УПРАВЛЕНИЕ",
                Screens.MenuCredits => "СОЗДАТЕЛИ",
                Screens.MenuMultiplayer => "МУЛЬТИПЛЕЕР",
                Screens.MenuMpJoin => "ПОДКЛЮЧЕНИЕ",
                _ => "ЭТЕЛЬГАРД",
            };
            if (main)
            {
                // Крупный главный титул: светлая мята с тёмно-бирюзовой тенью (+4,+4)
                UiKit.Label(pt, 4, 116, 1920, MainTitleSize + 20, title, MainTitleSize,
                    UITheme.C(16, 64, 60), _t, TextAnchor.MiddleCenter, "TitleShadow");
                UiKit.Label(pt, 0, 112, 1920, MainTitleSize + 20, title, MainTitleSize,
                    _t.Title, _t, TextAnchor.MiddleCenter, "Title");
                // Двойное подчёркивание: две линии 440px с зазором (макет 01)
                UiKit.Solid(pt, (1920 - 440) / 2, 226, 440, 3, _t.PanelBorder, "Underline1");
                UiKit.Solid(pt, (1920 - 440) / 2, 234, 440, 3,
                    UITheme.Shade(_t.Gold, 0.55f), "Underline2");
            }
            else
            {
                // Крупный пиксельный титул по центру (макеты 13/14) + линия
                UiKit.Label(pt, 0, 58, 1920, 66, title, 42, UITheme.C(99, 220, 211), _t,
                    TextAnchor.MiddleCenter, "Title");
                UiKit.Solid(pt, (1920 - 600) / 2, 128, 600, 1, _t.PanelBorderDark, "TitleLine");
            }

            string sub = mode switch
            {
                Screens.Menu => "Роглайк-приключение в мире Этельгард",
                Screens.MenuMpJoin => "Введите IP:порт хоста (Tab — разделитель)",
                _ => "",
            };
            if (sub.Length > 0)
                UiKit.Label(pt, 0, main ? 262 : 136, 1920, 30, sub,
                    main ? _t.TinySize + 2 : _t.SmallSize, _t.TextDim, _t,
                    TextAnchor.MiddleCenter, "Subtitle");

            if (mode == Screens.MenuControls)
                DrawControlsScreen(pt);
            if (mode == Screens.MenuCredits)
            {
                // Точное содержимое экрана «Создатели» (menu_renderer.draw_credits)
                UiKit.Label(pt, 0, 128, 1920, 26, "Игра разработана командой EVA",
                    _t.BodySize, _t.TextDim, _t, TextAnchor.MiddleCenter, "CrTeam");
                int y = 190;
                foreach (var (cat, names) in CreditsSections)
                {
                    UiKit.Section(pt, 460, y, 1000, cat, _t.H2Size, _t);
                    y += 40;
                    foreach (var name in names)
                    {
                        UiKit.Label(pt, 0, y, 1920, 26, name, _t.BodySize, _t.Text, _t,
                            TextAnchor.MiddleCenter, "CrName" + y);
                        y += 32;
                    }
                    y += 16;
                }
                UiKit.Label(pt, 0, y + 8, 1920, 24, "Все права на изображения принадлежат ей",
                    _t.SmallSize, _t.TextMuted, _t, TextAnchor.MiddleCenter, "CrFooter");
            }

            var items = ItemsFor(mode);
            // Подменю — строки 700×46, шаг 60 (settings), иначе кнопки 400×56
            bool compact = !main && mode != Screens.MenuMultiplayer && mode != Screens.MenuMpJoin;
            int y2 = main ? MainBtnY : 210;
            for (int i = 0; i < items.Length; i++)
            {
                string label = items[i];
                // Динамические подписи настроек (порядок python-final)
                if (mode == Screens.MenuSettings)
                {
                    if (i == 0) label = $"РАЗРЕШЕНИЕ: {Resolutions[_resIdx].W}×{Resolutions[_resIdx].H}";
                    if (i == 1) label = $"ПОЛНЫЙ ЭКРАН: {(_fullscreen ? "ВКЛ" : "ВЫКЛ")}";
                    if (i == 2) label = $"ЗВУК: {_game.Settings.Volume} {VolumeBar(_game.Settings.Volume)}";
                    if (i == 3) label = $"FPS: {(_game.Settings.ShowFps ? "ВКЛ" : "ВЫКЛ")}";
                    if (i == 4) label = $"МИНИ-КАРТА: {(_game.Settings.ShowMinimap ? "ВКЛ" : "ВЫКЛ")}";
                    if (i == 5) label = "УПРАВЛЕНИЕ — список клавиш";
                }
                if (mode == Screens.MenuSaves)
                {
                    DrawSlotCard(pt, i, y2, 700);
                    y2 += SlotStep;
                    continue;
                }
                if (mode == Screens.MenuMpJoin && i == 0 && _ipBuffer.Length > 0)
                    label = $"ПОДКЛЮЧИТЬСЯ: {_ipBuffer}";

                int idx = i;
                int bw = compact ? 700 : (main ? MainBtnW : BtnW);
                int bh = compact ? 46 : (main ? MainBtnH : BtnH);
                int bx = (1920 - bw) / 2;
                var btn = UiKit.WidgetButton(pt, bx, y2, bw, bh,
                    label, compact ? _t.BodySize : _t.H2Size, _t, menuArrow: true);
                btn.onClick.AddListener(() =>
                {
                    if (mode == Screens.MenuMpJoin)
                    {
                        if (idx == 0) Activate(mode, idx);
                    }
                    else Activate(mode, idx);
                    _lastMode = ""; // перерисовать с новыми значениями
                });
                _buttons.Add(btn.gameObject);
                _labels.Add(label);
                _selButtons.Add(btn);
                y2 += compact ? 60 : (main ? MainBtnStep : BtnStep);
            }

            // Подсказки клавиш внизу (макеты 13/14)
            if (mode == Screens.MenuSettings)
            {
                UiKit.Keycap(pt, 676, 1022, 40, 26, "Esc", _t.SmallSize, _t);
                UiKit.Label(pt, 724, 1022, 90, 26, "— назад", _t.SmallSize, _t.TextDim, _t, TextAnchor.MiddleLeft, "H1");
                UiKit.Keycap(pt, 816, 1022, 60, 26, "Enter", _t.SmallSize, _t);
                UiKit.Label(pt, 884, 1022, 140, 26, "— переключить", _t.SmallSize, _t.TextDim, _t, TextAnchor.MiddleLeft, "H2");
                UiKit.Keycap(pt, 1024, 1022, 28, 26, "←", _t.SmallSize, _t);
                UiKit.Keycap(pt, 1058, 1022, 28, 26, "→", _t.SmallSize, _t);
                UiKit.Label(pt, 1094, 1022, 170, 26, "— изменить значение", _t.SmallSize, _t.TextDim, _t, TextAnchor.MiddleLeft, "H3");
            }
            if (mode == Screens.MenuSaves)
            {
                // Выделение карточек слотов с клавиатуры (↑/↓ + Enter)
                for (int i = 0; i < _cards.Count; i++)
                    if (_cards[i] != null)
                    {
                        var img = _cards[i].GetComponent<Image>();
                        img.color = i == _sel ? _t.BtnSelTop : _t.Panel;
                        var fr = _cards[i].transform.Find("Frame");
                        for (int f = 0; f < fr.childCount; f++)
                            fr.GetChild(f).GetComponent<Image>().color =
                                i == _sel ? _t.BtnSelBorder : _t.PanelBorderDark;
                    }
                UiKit.Label(pt, 0, 1022, 1920, 26, _saveMode
                    ? "Enter — сохранить в выбранный слот · Esc — назад"
                    : "Enter — загрузить · Esc — назад", _t.SmallSize, _t.TextDim, _t,
                    TextAnchor.MiddleCenter, "SlotHint");
            }

            if (main)
            {
                // Нижний колонтитул как на макете: версия, подпись, клавиши
                UiKit.Label(pt, 36, 1038, 260, 22, "v0.3.0",
                    _t.TinySize, _t.TextMuted, _t, TextAnchor.MiddleLeft, "FooterVer");
                UiKit.Label(pt, 0, 1038, 1920, 22, "Игра разработана командой EVA",
                    _t.TinySize, _t.TextMuted, _t, TextAnchor.MiddleCenter, "FooterCredits");
                int fx = 1548;
                UiKit.Keycap(pt, fx, 1032, 28, 28, "↑", _t.SmallSize, _t);
                UiKit.Keycap(pt, fx + 46, 1032, 28, 28, "↓", _t.SmallSize, _t);
                UiKit.Label(pt, fx + 82, 1032, 86, 28, "— выбор",
                    _t.TinySize, _t.TextDim, _t, TextAnchor.MiddleLeft, "FooterKeys1");
                UiKit.Keycap(pt, fx + 182, 1032, 62, 28, "Enter", _t.SmallSize, _t);
                UiKit.Label(pt, fx + 250, 1032, 150, 28, "— подтвердить",
                    _t.TinySize, _t.TextDim, _t, TextAnchor.MiddleLeft, "FooterKeys2");
            }
        }

        // ── Карточки слотов сохранения (класс, уровень, золото, время) ──

        private const int SlotStep = 170;
        private readonly List<GameObject> _cards = new();

        private static string VolumeBar(int volume)
        {
            var sb = new System.Text.StringBuilder(10);
            for (int i = 0; i < 10; i++) sb.Append(i < volume ? '■' : '□');
            return sb.ToString();
        }

        private void DrawSlotCard(Transform pt, int i, int y, int w)
        {
            const int h = 150;
            int x = (1920 - w) / 2;
            var info = SaveSystem.SlotInfoFull(i + 1);
            var card = UiKit.Panel(pt, x, y, w, h, _t, "Slot" + (i + 1));
            _cards.Add(card);
            var ct = card.transform;
            UiKit.Label(ct, 24, 14, 300, 26, $"СЛОТ {i + 1}", _t.SmallSize, _t.TextDim, _t,
                TextAnchor.UpperLeft, "SlotN");
            if (info == null)
            {
                UiKit.Label(ct, 0, 0, w, h, "— пусто —", _t.H2Size, _t.TextMuted, _t,
                    TextAnchor.MiddleCenter, "Empty");
            }
            else
            {
                var cls = ClassData.Get(info.ClassKey);
                var portrait = UiKit.Slot(ct, 24, 46, 84, _t, "Portrait");
                var imgGo = UiKit.Node("Sprite", null);
                UiKit.Place(imgGo, portrait.transform, 6, 6, 72, 72);
                var img = imgGo.AddComponent<Image>();
                img.sprite = Aethelgard.Render.SpriteStore.Get("player_" + info.ClassKey,
                    cls?.Color ?? new Microsoft.Xna.Framework.Color(120, 230, 130));
                img.preserveAspect = true;
                img.raycastTarget = false;
                UiKit.Label(ct, 130, 44, w - 160, 34, $"{info.Class} · ур. {info.Level}",
                    _t.H2Size, _t.TitleLight, _t, TextAnchor.UpperLeft, "Cls");
                UiKit.Label(ct, 130, 82, w - 160, 24,
                    info.WorldMode == "dungeon" ? $"Подземелье, этаж {info.Depth}" : "Поверхность",
                    _t.SmallSize, _t.TextDim, _t, TextAnchor.UpperLeft, "Loc");
                UiKit.Label(ct, 130, 110, w - 160, 24,
                    $"◆ {info.Gold} золота   ·   {info.Timestamp:dd.MM.yyyy HH:mm}",
                    _t.SmallSize, _t.Gold, _t, TextAnchor.UpperLeft, "Meta");
            }
            var btn = card.AddComponent<Button>();
            btn.targetGraphic = card.GetComponent<Image>();
            int idx = i;
            btn.onClick.AddListener(() =>
            {
                _sel = idx;
                Activate(Screens.MenuSaves, idx);
                _lastMode = "";
            });
        }

        // Строка экрана: (действие для переназначения или null, клавиша, описание)
        private static readonly (string Title, (string? Act, string Key, string Desc)[] Rows)[] ControlsColumns =
        {
            ("ДВИЖЕНИЕ", new (string?, string, string)[]
            {
                ("MoveUp", "", "Движение вверх"), ("MoveLeft", "", "Движение влево"),
                ("MoveDown", "", "Движение вниз"), ("MoveRight", "", "Движение вправо"),
                (null, "↑", "Движение вверх · по лестнице наверх"),
                (null, "↓", "Движение вниз · по лестнице вниз"),
                (null, "←", "Движение влево (дубль)"), (null, "→", "Движение вправо (дубль)"),
                ("Attack", "", "Атака (по ближайшему врагу)"),
                ("Harvest", "", "Собрать ресурс рядом"),
                ("Talk", "", "Говорить с NPC / магазин / доска"),
                ("Interact", "", "Лестница / ворота"),
            }),
            ("ИНТЕРФЕЙС", new (string?, string, string)[]
            {
                ("Inventory", "", "Инвентарь (1–9 — использовать)"),
                ("Stats", "", "Характеристики (1–6 — вложить очко)"),
                ("Bestiary", "", "Бестиарий (страницы ‹ ›)"),
                ("Craft", "", "Крафт ([ / ] — размер партии)"),
                ("Skills", "", "Древо навыков"),
                ("Quests", "", "Квесты (Enter — взять/сдать)"),
                (null, "Tab", "Статистика забега"),
                ("Bigmap", "", "Большая карта мира"),
                ("QuickPotion", "", "Быстрое зелье лечения"),
                (null, "F1–F8", "Активные навыки класса"),
                (null, "1–8", "Быстрая панель предметов"),
                (null, "Shift+1–8", "Назначить предмет на панель"),
                (null, "U / V", "Снять оружие / броню"),
                (null, "H / B / N", "Снять шлем / поножи / обувь"),
            }),
            ("СЛУЖЕБНЫЕ", new (string?, string, string)[]
            {
                ("Pause", "", "Меню / закрыть окно"),
                (null, "F5 / F9", "Сохранить / загрузить"),
                (null, "PgUp / PgDn", "Журнал: прокрутка"),
                (null, "Home / End", "Журнал: в начало / в конец"),
                (null, "[ / ]", "Крафт: размер партии"),
                (null, "Y", "Написать в чат"),
                (null, "S / R", "Магазин: продать / обновить"),
                (null, "F12 / `", "Консоль разработчика"),
            }),
        };

        /// <summary>Экран «Управление» (макет 14): три панели, одна строка —
        /// одна клавиша; клик по клавише переносначает её.</summary>
        private void DrawControlsScreen(Transform pt)
        {
            int x = 40;
            for (int c = 0; c < ControlsColumns.Length; c++)
            {
                var (title, rows) = ControlsColumns[c];
                int h = 110 + rows.Length * 46 + 150;
                var panel = UiKit.Panel(pt, x, 180, 600, h, _t, "CtlCol" + c);
                UiKit.CornerStuds((RectTransform)panel.transform, _t);
                UiKit.Label(panel.transform, 20, 12, 560, 30, title, _t.H2Size, _t.Title, _t,
                    TextAnchor.UpperLeft, "CtlTitle" + c);
                UiKit.Separator(panel.transform, 20, 48, 560, _t);
                int y = 66;
                foreach (var (act, key, desc) in rows)
                {
                    string label = act != null ? KeyOf(act) : key;
                    var cap = UiKit.Keycap(panel.transform, 24, y, act != null ? 128 : 128, 34,
                        label, _t.SmallSize, _t);
                    if (act != null)
                    {
                        string captured = act;
                        var btn = cap.AddComponent<Button>();
                        btn.targetGraphic = cap.GetComponent<Image>();
                        btn.onClick.AddListener(() => { _rebind = captured; _notice = ""; _lastMode = ""; });
                        var capTxt = cap.GetComponentInChildren<Text>();
                        capTxt.color = _rebind == act ? _t.BtnSelBorder : _t.KeyText;
                    }
                    UiKit.Label(panel.transform, 170, y + 2, 410, 30, desc, _t.SmallSize,
                        _t.Text, _t, TextAnchor.MiddleLeft, "CtlD" + c + y);
                    y += 46;
                }
                if (c == 0)
                {
                    // Плашка настройки клавиш + сброс
                    y += 10;
                    var box = UiKit.Panel(panel.transform, 20, y, 560, 120, _t, "RebindBox");
                    box.GetComponent<Image>().color = UITheme.Shade(_t.BtnSelTop, 0.8f);
                    UiKit.Label(box.transform, 16, 10, 400, 24, "НАСТРОЙКА КЛАВИШ",
                        _t.SmallSize, _t.Title, _t, TextAnchor.UpperLeft, "RbT");
                    UiKit.Label(box.transform, 16, 40, 528, 40,
                        _rebind != null ? $"Нажмите новую клавишу для «{ActionName(_rebind)}»… (Esc — отмена)"
                            : _notice.Length > 0 ? _notice
                            : "Клик по клавише — назначение новой клавиши. Esc — отмена.",
                        _t.TinySize + 2, _t.TextDim, _t, TextAnchor.UpperLeft, "RbD");
                    var reset = UiKit.WidgetButton(box.transform, 16, 76, 220, 34,
                        "Сбросить по умолчанию", _t.TinySize + 1, _t);
                    reset.onClick.AddListener(() =>
                    {
                        _game.Settings.Bindings = Settings.DefaultBindings();
                        _game.Settings.Save();
                        _game.RefreshBindings();
                        Runtime.UnityInput.ResetPadBindings();
                        _notice = "Раскладка сброшена";
                        _lastMode = "";
                    });
                }
                x += 620;
            }
            UiKit.Keycap(pt, 700, 1050, 40, 26, "Esc", _t.SmallSize, _t);
            UiKit.Label(pt, 748, 1050, 100, 26, "— назад", _t.SmallSize, _t.TextDim, _t, TextAnchor.MiddleLeft, "CH1");
            // Ниже панелей колонок: на 1022 строка налезала на среднюю колонку
            UiKit.Label(pt, 848, 1050, 380, 26, "клик по клавише — переназначить",
                _t.SmallSize, _t.TextDim, _t, TextAnchor.MiddleLeft, "CH2");
        }

        private static readonly (string, string[])[] CreditsSections =
        {
            ("Создатели", new[] { "Dodik", "Don't talk to people", "And don't write" }),
            ("Художник", new[] { "Лизабет еБатори" }),
        };

        // ── Пауза (та же компоновка, что главное меню — как в python-final) ──

        public void DrawPause(float dt)
        {
            if (!_pauseBuilt) RebuildPause(); // ленивая сборка (для превью/генерации)
            // Скрываем панель обычного меню, иначе её заголовок «ЭТЕЛЬГАРД»
            // просвечивает под «ПАУЗА» и получается «ЭТПАУЗАРД».
            if (_panel != null) _panel.SetActive(false);
            if (_pausePanel != null) _pausePanel.SetActive(true);

            var keys = InputState.Keys;
            var prevKeys = InputState.PrevKeys;
            bool up = keys.IsKeyDown(XnaKeys.Up) && !prevKeys.IsKeyDown(XnaKeys.Up);
            bool down = keys.IsKeyDown(XnaKeys.Down) && !prevKeys.IsKeyDown(XnaKeys.Down);
            bool enter = keys.IsKeyDown(XnaKeys.Enter) && !prevKeys.IsKeyDown(XnaKeys.Enter);
            if (up) { _pauseSelected = (_pauseSelected + _pauseItems.Length - 1) % _pauseItems.Length; UpdatePauseSelection(); }
            if (down) { _pauseSelected = (_pauseSelected + 1) % _pauseItems.Length; UpdatePauseSelection(); }
            if (enter) _ui.PauseChoice(_pauseSelected);
        }

        private void RebuildPause()
        {
            _pauseBuilt = true;
            if (_pausePanel != null) UnityEngine.Object.Destroy(_pausePanel);
            _pauseButtons.Clear();
            _pausePanel = UiKit.Node("PausePanel", Root);
            UiKit.Attach(_pausePanel, Root);
            var pt = _pausePanel.transform;
            // Затемнение модального окна (единый слой, из темы)
            UiKit.ScrimOnce(pt, _t, "PauseScrim");

            // Центральная модальная панель (макет 12): 800×636, чуть выше центра
            const int Pw = 800, Ph = 636;
            int px = (1920 - Pw) / 2, py = (1080 - Ph) / 2 - 38;
            var panel = UiKit.Node("PauseWindow", null);
            UiKit.Place(panel, pt, px, py, Pw, Ph);
            UiKit.Img(panel, _t.Panel);
            UiKit.Frame((RectTransform)panel.transform, _t.PanelBorder, 2);
            UiKit.CornerStuds((RectTransform)panel.transform, _t);
            var w = panel.transform;

            // Шапка 40px с титулом по центру
            UiKit.Solid(w, 0, 0, Pw, 40, _t.PanelHeader, "HeaderBg");
            UiKit.Solid(w, 0, 40, Pw, 2, _t.PanelBorderDark, "HeaderEdge");
            // Пиксельный титул (Press Start 2P — размер ≥ 30)
            UiKit.Label(w, 0, 0, Pw, 40, "ПАУЗА", 30, UITheme.C(120, 232, 222), _t,
                TextAnchor.MiddleCenter, "Title");

            int y = 78;
            for (int i = 0; i < _pauseItems.Length; i++)
            {
                int idx = i;
                var btn = UiKit.WidgetButton(w, 110, y, 580, 52,
                    _pauseItems[i], _t.H2Size, _t, menuArrow: true);
                btn.onClick.AddListener(() => _ui.PauseChoice(idx));
                _pauseButtons.Add(btn);
                y += 72;
            }

            // Строка подсказок — кейкапами (макет 12)
            UiKit.KeyHints(w, 120, 508, 18, new[]
            {
                ("↑ ↓", "выбор"), ("Enter", "подтвердить"), ("Esc", "продолжить"),
            }, _t);
            var run = _game.Player;
            UiKit.Label(w, 0, 544, Pw, 22, run == null
                    ? "Сохранение — в любой момент · F9 — загрузить"
                    : $"Забег: дней {_game.DaysPlayed} · Глубина {_game.Depth} · Уровень {run.Level} · " +
                      $"Золото {run.Gold} · FPS {Mathf.RoundToInt(_game.Fps)}",
                _t.TinySize, _t.TextMuted, _t, TextAnchor.MiddleCenter, "Hint2");
            UpdatePauseSelection();
        }

        private void UpdatePauseSelection()
        {
            for (int i = 0; i < _pauseButtons.Count; i++)
            {
                if (_pauseButtons[i] == null) continue;
                UiKit.SetKeyboardSelected(_pauseButtons[i], i == _pauseSelected);
            }
        }

    }
}
