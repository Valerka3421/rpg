using Aethelgard.Runtime;
    using Aethelgard.Render;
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
    /// Корень интерфейса: один Canvas 1920×1080, контейнеры всех экранов,
    /// диспетчеризация по ScreenMode (порт Update/Draw World/Game.cs) и HUD.
    /// Экраны собираются кодом по UITheme; тему и виджеты можно править в
    /// инспекторе Unity. ESC-навигация повторяет MonoGame-версию.
    /// </summary>
    public class UIManager : MonoBehaviour
    {
        public GameController Game = null!;
        public UITheme Theme = null!;
        public string? PendingClassSelection;   // результат ClassSelect
        public bool ClassBackRequested;

        private RectTransform _root = null!;
        private CanvasScaler _scaler = null!;

        /// <summary>Доля «высоты» в масштабе канваса. На экранах уже 16:9
        /// (4:3) масштаб берётся по ширине целиком: иначе канвас 1920×1080
        /// обрезается по бокам и HUD срезается. GameLoop считает мышь по той же
        /// формуле — менять только парой.</summary>
        public static float MatchFor(int w, int h) =>
            h > 0 && (float)w / h < 16f / 9f - 0.01f ? 0f : 0.5f;
        private MenuUI _menu = null!;
        private ClassSelectUI _classSelect = null!;
        private HudUI _hud = null!;
        private InventoryUI _inventory = null!;
        private ShopUI _shop = null!;
        private SkillUI _skills = null!;
        private CraftUI _craft = null!;
        private StatsUI _stats = null!;
        private QuestsUI _quests = null!;
        private DialogueUI _dialogue = null!;
        private BigmapUI _bigmap = null!;
        private BestiaryUI _bestiary = null!;
        private ConsoleUI _console = null!;
        private MpUI _mp = null!;
        private DeathUI _death = null!;
        private MessageUI _message = null!;

        private static readonly string[] MenuModes =
        {
            Screens.Menu, Screens.MenuSaves, Screens.MenuSettings,
            Screens.MenuControls, Screens.MenuCredits, Screens.MenuMultiplayer,
            Screens.MenuMpJoin,
        };

        public void Init(GameController game, UITheme theme)
        {
            Game = game;
            Theme = theme;

            var canvasGo = gameObject;
            var canvas = canvasGo.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            var scaler = _scaler = canvasGo.AddComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920, 1080);
            scaler.matchWidthOrHeight = MatchFor(Screen.width, Screen.height);
            canvasGo.AddComponent<GraphicRaycaster>();

            // EventSystem — без него кнопки не реагируют на мышь
            if (UnityEngine.EventSystems.EventSystem.current == null)
            {
                var esGo = new GameObject("EventSystem");
                esGo.AddComponent<UnityEngine.EventSystems.EventSystem>();
                esGo.AddComponent<UnityEngine.EventSystems.StandaloneInputModule>();
            }

            _root = (RectTransform)transform;
            _root.anchorMin = Vector2.zero;
            _root.anchorMax = Vector2.one;
            _root.offsetMin = _root.offsetMax = Vector2.zero;

            _menu = new MenuUI(this);
            _classSelect = new ClassSelectUI(this);
            _hud = new HudUI(this);
            _inventory = new InventoryUI(this);
            _shop = new ShopUI(this);
            _skills = new SkillUI(this);
            _craft = new CraftUI(this);
            _stats = new StatsUI(this);
            _quests = new QuestsUI(this);
            _dialogue = new DialogueUI(this);
            _bigmap = new BigmapUI(this);
            _bestiary = new BestiaryUI(this);
            _console = new ConsoleUI(this);
            _mp = new MpUI(this);
            _death = new DeathUI(this);
            _message = new MessageUI(this);

            _menu.Build();
            _classSelect.Build();
            _hud.Build();
            _inventory.Build();
            _shop.Build();
            _skills.Build();
            _craft.Build();
            _stats.Build();
            _quests.Build();
            _dialogue.Build();
            _bigmap.Build();
            _bestiary.Build();
            _console.Build();
            _mp.Build();
            _death.Build();
            _message.Build();

            // Корни экранов всегда считаются 1920×1080 (в edit-mode канвас
            // может иметь произвольный размер — иначе Place() считает неверно)
            foreach (var root in new[]
            {
                _menu.Root, _classSelect.Root, _hud.Root, _inventory.Root, _shop.Root,
                _skills.Root, _craft.Root, _stats.Root, _quests.Root, _dialogue.Root,
                _bigmap.Root, _bestiary.Root, _console.Root, _mp.Root, _death.Root, _message.Root,
            })
                UiKit.RegisterSize(root, new Vector2(1920, 1080));
        }

        public RectTransform Root => _root;

        /// <summary>Кадр экрана выбора класса (клик по кнопке «ИГРАТЬ» уже в UI).</summary>
        public void DrawClassSelect()
        {
            var keys = Runtime.InputState.Keys;
            var prevKeys = Runtime.InputState.PrevKeys;
            _classSelect.HandleKeys(keys, prevKeys);
            _classSelect.Redraw();
        }

        /// <summary>Показ/скрытие контейнеров по ScreenMode.</summary>
        public void Show(string mode)
        {
            bool menu = System.Array.IndexOf(MenuModes, mode) >= 0;
            SetActive(_menu.Root, menu || mode == Screens.Pause);
            SetActive(_classSelect.Root, mode == Screens.ClassSelect);
            // карта мира — модальное окно (макет 10): HUD под ней скрыт
            SetActive(_hud.Root, mode == Screens.Game || mode == Screens.MpGame ||
                mode == Screens.Dialogue || mode == Screens.StatsRun);
            SetActive(_inventory.Root, mode == Screens.Inventory);
            SetActive(_shop.Root, mode == Screens.Shop);
            SetActive(_skills.Root, mode == Screens.Skills);
            SetActive(_craft.Root, mode == Screens.Craft);
            SetActive(_stats.Root, mode == Screens.Stats);
            SetActive(_quests.Root, mode == Screens.Quests || mode == Screens.StatsRun);
            SetActive(_dialogue.Root, mode == Screens.Dialogue);
            SetActive(_bigmap.Root, mode == Screens.Bigmap);
            SetActive(_bestiary.Root, mode == Screens.Bestiary);
            SetActive(_mp.Root, mode == Screens.MpGame);
            SetActive(_death.Root, ShouldShowDeath(mode));
        }

        private bool ShouldShowDeath(string mode) =>
            Game.Victory && mode == Screens.Game && Game.Player?.Alive == true;

        private static void SetActive(RectTransform? rt, bool active)
        {
            if (rt != null) rt.gameObject.SetActive(active);
        }

        /// <summary>
        /// Кадр UI. Возвращает true, если кадр поглощён (меню/пауза) —
        /// GameController не должен обрабатывать этот кадр.
        /// </summary>
        public bool Tick(XnaMouse mouse, XnaMouse prevMouse, float dt)
        {
            // разрешение могли сменить в настройках
            float match = MatchFor(Screen.width, Screen.height);
            if (_scaler != null && !Mathf.Approximately(_scaler.matchWidthOrHeight, match))
                _scaler.matchWidthOrHeight = match;
            bool consumed = TickInner(mouse, prevMouse, dt);
            // Слой редактируемости применяется в любом режиме, в конце кадра
            ApplyScreenPrefabs();
            return consumed;
        }

        private bool TickInner(XnaMouse mouse, XnaMouse prevMouse, float dt)
        {
            var keys = InputState.Keys;
            var prevKeys = InputState.PrevKeys;
            string mode = Game.ScreenMode;
            Show(mode); // видимость экранов обновляется каждый кадр

            // ── Меню и подменю ──
            if (System.Array.IndexOf(MenuModes, mode) >= 0)
            {
                _menu.Handle(keys, prevKeys, mouse, prevMouse);
                _menu.Draw(mode);
                return true;
            }

            // ── ESC-навигация (порт World/Game.cs) ──
            bool escPressed = keys.IsKeyDown(XnaKeys.Escape) &&
                              !prevKeys.IsKeyDown(XnaKeys.Escape);
            // Экран победы/смерти: Esc закрывает оверлей («Esc — продолжить»)
            if (escPressed && mode == Screens.Game && Game.Victory &&
                Game.Player is { Alive: true })
            {
                _death.Dismiss();
                return true;
            }
            if (escPressed)
            {
                switch (mode)
                {
                    case Screens.MpGame:
                        Game.StopMultiplayer();
                        Game.ScreenMode = Screens.Menu;
                        _menu.OpenMain();
                        return true;
                    case Screens.ClassSelect:
                        Game.CurrentSlot = 1;
                        Game.PendingMpHost = false;
                        Game.PendingMpFresh = false;
                        Game.ScreenMode = Screens.Menu;
                        _menu.OpenMain();
                        return true;
                    case Screens.Inventory: case Screens.Skills: case Screens.Shop:
                    case Screens.Quests: case Screens.Dialogue: case Screens.Craft:
                    case Screens.Stats: case Screens.Bigmap: case Screens.StatsRun:
                    case Screens.Trade: case Screens.Bestiary:
                        Game.ScreenMode = Screens.Game;
                        return true;
                }
            }

            // ── Обновление активного экрана ──
            switch (mode)
            {
                case Screens.MpGame:
                    _hud.Draw();
                    _mp.Draw(dt);
                    break;
                case Screens.Game:
                    _hud.Draw();
                    _death.Draw();
                    break;
                case Screens.Inventory:
                    _inventory.Draw(mouse, prevMouse);
                    break;
                case Screens.Skills:
                    _skills.Draw(mouse, prevMouse);
                    break;
                case Screens.Shop:
                    _shop.Draw(mouse, prevMouse);
                    break;
                case Screens.Craft:
                    _craft.Draw(dt, mouse, prevMouse);
                    break;
                case Screens.Stats:
                    _stats.Draw(mouse, prevMouse);
                    break;
                case Screens.Quests:
                    _quests.Draw();
                    break;
                case Screens.StatsRun:
                    _quests.DrawRunStats();
                    break;
                case Screens.Dialogue:
                    _hud.Draw();
                    _dialogue.Draw(mouse);
                    break;
                case Screens.Bigmap:
                    _bigmap.Draw();
                    break;
                case Screens.Bestiary:
                    _bestiary.Draw();
                    break;
                case Screens.Pause:
                    _menu.DrawPause(dt);
                    break;
            }

            // Дев-консоль поверх всего (скрывается при закрытии F12)
            _console.Root.gameObject.SetActive(Game.Console.Open);
            if (Game.Console.Open)
                _console.Draw();

            // Всплывающее сообщение
            _message.Draw();

            return false;
        }

        /// <summary>
        /// Накладывает префабы (Resources/Screens/*.prefab) на построенные
        /// экраны В КОНЦЕ кадра — после того как код построил содержимое.
        /// Правка раскладки и текстов (узлы «!») делается в Editor:
        /// Aethelgard → Generate Screen Prefabs / Preview Screen / Apply.
        /// </summary>
        private void ApplyScreenPrefabs()
        {
            foreach (Transform root in Root)
            {
                if (!root.gameObject.activeSelf) continue;
                switch (root.name)
                {
                    case "Menu":
                        TryApply(root, "MenuPanel", "Menu");
                        TryApply(root, "PausePanel", "Pause");
                        break;
                    case "Quests":
                        TryApply(root, "QuestPanel", "Quests");
                        TryApply(root, "RunStatsPanel", "RunStats");
                        break;
                    case "DevConsole":
                        TryApply(root, "ConsolePanel", "Console");
                        break;
                    case "DeathVictory":
                        TryApply(root, "OverlayPanel", "Death");
                        break;
                    case "Hud":
                        ScreenPrefabs.Apply(root.gameObject, "Hud");
                        break;
                    case "ClassSelect":
                        TryApply(root, "ClassPanel", "ClassSelect");
                        break;
                    case "Inventory":
                        TryApply(root, "InvPanel", "Inventory");
                        break;
                    case "Message":
                        TryApply(root, "MsgPanel", "Message");
                        break;
                    default:
                        TryApply(root, root.name + "Panel", root.name);
                        break;
                }
            }
        }

        private static void TryApply(Transform root, string panelName, string prefabName)
        {
            var panel = root.Find(panelName);
            if (panel != null && panel.gameObject.activeInHierarchy)
                ScreenPrefabs.Apply(panel.gameObject, prefabName);
        }

        // ── Колбэки меню (порт WireMenu) ──

        public void OnStartNew(int slot)
        {
            Game.CurrentSlot = slot;
            Game.PendingMpHost = false;
            Game.PendingMpFresh = false;
            _classSelect.Selected = 0;
            Game.ScreenMode = Screens.ClassSelect;
        }

        public void OnSaveSlot(int slot)
        {
            Game.CurrentSlot = slot;
            bool ok = SaveSystem.Save(Game, slot);
            Game.ShowMessage(ok ? $"Сохранено в слот {slot}" : "Ошибка сохранения!");
            if (_menu.FromGame && ok)
            {
                Game.ScreenMode = Screens.Game;
                _menu.OpenFromGame();
            }
        }

        public void OnLoadSlot(int slot)
        {
            Game.CurrentSlot = slot;
            var data = SaveSystem.Load(slot);
            if (data != null)
            {
                SaveSystem.ApplyLoad(Game, data);
                Game.ScreenMode = Screens.Game;
            }
            else
                Game.ShowMessage($"Слот {slot} пуст");
        }

        public void OnResume() => Game.ScreenMode = Screens.Game;

        public void OnExitToMenu()
        {
            SaveSystem.Save(Game, Game.CurrentSlot);
            Game.ScreenMode = Screens.Menu;
            _menu.OpenMain();
        }

        public void OnExit()
        {
            Game.Settings.Save();
    #if UNITY_EDITOR
            UnityEditor.EditorApplication.isPlaying = false;
    #else
            Application.Quit();
    #endif
        }

        public void OnMpHost(bool freshStart)
        {
            if (!Game.StartMpHost(freshStart, "warrior"))
                Game.ShowMessage("Не удалось запустить сервер мультиплеера");
        }

        public void OnMpCreate()
        {
            Game.PendingMpHost = true;
            Game.PendingMpFresh = true;
            Game.ScreenMode = Screens.ClassSelect;
        }

        public void OnMpJoin(string hostPort)
        {
            if (!Game.StartMpJoin(hostPort))
                Game.ShowMessage("Не удалось подключиться к серверу");
        }

        public void OnResolution(int w, int h)
        {
            Game.Settings.Resolution = new[] { w, h };
            Screen.SetResolution(w, h, Game.Settings.Fullscreen
                ? FullScreenMode.FullScreenWindow : FullScreenMode.Windowed);
        }

        public void OnFullscreen(bool fs)
        {
            Game.Settings.Fullscreen = fs;
            Screen.fullScreenMode = fs ? FullScreenMode.FullScreenWindow : FullScreenMode.Windowed;
        }

        public void OnVolume() => Game.ApplySettings();

        // Включение/выключение миникарты и FPS из настроек меню
    public void ApplyHudSettings() => _hud.ApplySettingsVisibility();

    public void HandleClassSelection(string? selected)
        {
            // selected == null — «назад» (ClassSelectUI.«←» / Esc в выборщике)
            if (selected != null)
            {
                if (Game.PendingMpHost)
                {
                    bool fresh = Game.PendingMpFresh;
                    Game.PendingMpHost = false;
                    Game.PendingMpFresh = false;
                    if (!Game.StartMpHost(fresh, selected))
                    {
                        Game.ScreenMode = Screens.Menu;
                        _menu.OpenMain();
                        Game.ShowMessage("Не удалось запустить сервер мультиплеера");
                    }
                }
                else
                    Game.NewGame(selected);
            }
            else
            {
                // «Назад» из выбора класса — возвращаемся в главное меню
                // (то же поведение, что у Esc в Screens.ClassSelect).
                Game.CurrentSlot = 1;
                Game.PendingMpHost = false;
                Game.PendingMpFresh = false;
                Game.ScreenMode = Screens.Menu;
                _menu.OpenMain();
            }
        }

        // ── Пауза (порт логики Pause из World/Game.cs) ──

        public void PauseChoice(int choice)
        {
            if (choice == 0) Game.ScreenMode = Screens.Game;
            else if (choice == 1)
            {
                _menu.FromGame = true;
                _menu.OpenSaves(true);
                Game.ScreenMode = Screens.MenuSaves;
            }
            else if (choice == 2)
            {
                _menu.FromGame = true;
                _menu.OpenSaves(false);
                Game.ScreenMode = Screens.MenuSaves;
            }
            else if (choice == 3)
            {
                _menu.FromGame = true;
                _menu.OpenSettings();
                Game.ScreenMode = Screens.MenuSettings;
            }
            else if (choice == 4) OnExitToMenu();
        }
    }
}
