using System;
using System.Collections.Generic;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Microsoft.Xna.Framework.Input;

namespace Aethelgard.Desktop;

/// <summary>
/// MonoGame game loop. Delegates to GameController (state/input)
/// and renderers. Mirrors Python main.py architecture.
///
/// Режимы (GameController.ScreenMode):
///   menu / menu_saves / menu_settings / menu_controls / menu_credits /
///   menu_multiplayer / menu_mp_join  — главное меню и подменю
///   class_select → game              — одиночная игра
///   game + модальные экраны          — инвентарь/навыки/магазин/...
///   mp_game                          — мультиплеер (из меню «Мультиплеер»)
///
/// Отрисовка идёт в render target 1920×1080 и масштабируется под выбранное
/// разрешение окна (настройка «Разрешение» в меню).
/// </summary>
public class AethelgardGame : Microsoft.Xna.Framework.Game
{
    /// <summary>Тестовый хук: вызывается в конце каждого кадра (для снятия скриншотов).</summary>
    public static Action<GraphicsDevice>? CaptureHook;

    private GraphicsDeviceManager _graphics;
    private SpriteBatch _spriteBatch;
    private GameController _game;
    private GameRenderer _renderer;
    private InventoryScreen _inventory;
    private SkillScreen _skills;
    private ClassSelectScreen _classSelect;
    private ShopScreen _shop;
    private QuestScreen _quests;
    private DialogueScreen _dialogue;
    private MpRenderer _mpRenderer;
    private DevConsoleScreen _devConsole;
    private BigmapScreen _bigmap;
    private CraftScreen _craft;
    private StatsScreen _stats;
    private PauseScreen _pause;
    private MainMenuScreen _menu;
    private RenderTarget2D? _target;
    private KeyboardState _prevKeys;
    private MouseState _prevMouse;
    private float _fps;
    private float _fpsTimer;
    private int _fpsFrames;

    public const int ScreenW = 1920;
    public const int ScreenH = 1080;

    private static readonly string[] MenuModes =
    {
        ScreenMode.Menu, ScreenMode.MenuSaves, ScreenMode.MenuSettings, ScreenMode.MenuControls,
        ScreenMode.MenuCredits, ScreenMode.MenuMultiplayer, ScreenMode.MenuMpJoin,
    };

    public AethelgardGame()
    {
        _graphics = new GraphicsDeviceManager(this)
        {
            PreferredBackBufferWidth = ScreenW,
            PreferredBackBufferHeight = ScreenH,
            SynchronizeWithVerticalRetrace = true,
        };
        Content.RootDirectory = "Content";
        IsMouseVisible = true;
        TargetElapsedTime = TimeSpan.FromMilliseconds(1000.0 / 60.0);
        IsFixedTimeStep = true;

        // Символьный ввод с учётом раскладки (рус/англ): событие окна даёт
        // готовые символы, независимо от физической клавиши.
        Window.TextInput += OnTextInput;
    }

    private void OnTextInput(object? sender, TextInputEventArgs e)
    {
        if (_game != null && !char.IsControl(e.Character))
            _game.TextInput.Enqueue(e.Character);
    }

    /// <summary>
    /// Создать атласы шрифтов и раздать их всем рендерерам. Вызывается в
    /// LoadContent и при каждом GraphicsDevice.DeviceResetting — старые
    /// текстуры атласов после сброса устройства недействительны.
    /// </summary>
    private void CreateFonts()
    {
        // Набор как в python render/theme.py:
        // H1 = 40 bold, H2 = 22 bold, BODY = 18, SMALL = 14, TINY = 12.
        var fontH1 = RuntimeFont.Create(GraphicsDevice, 40, bold: true);
        var fontH2 = RuntimeFont.Create(GraphicsDevice, 22, bold: true);
        var font = RuntimeFont.Create(GraphicsDevice, 18);
        if (fontH1 == null || font == null)
        {
            // Понятная ошибка вместо NRE на первом кадре: шрифты DejaVu Sans
            // идут в комплекте (Content/fonts) — их отсутствие значит, что
            // поставка сломана (файлы не попали в билд).
            throw new InvalidOperationException(
                "Не удалось создать шрифты. Ожидались Content/fonts/DejaVuSans.ttf " +
                "и DejaVuSans-Bold.ttf (проверьте, что папка Content/fonts попала в сборку), " +
                "либо установленный в системе шрифт (Segoe UI/Arial). " +
                "Подробности — в логе (RuntimeFont failed).");
        }
        var fontSmall = RuntimeFont.Create(GraphicsDevice, 14);
        var fontTiny = RuntimeFont.Create(GraphicsDevice, 12);
        if (fontH1 != null) Fonts.H1 = fontH1;
        if (fontH2 != null) Fonts.H2 = fontH2;
        if (font != null) Fonts.Body = font;
        if (fontSmall != null) Fonts.Small = fontSmall;
        if (fontTiny != null) Fonts.Tiny = fontTiny;
        var fontBig = fontH1 ?? fontH2 ?? font;
        if (font != null)
        {
            _renderer.LoadFont(font);
            _inventory.LoadFont(font);
            _skills.LoadFont(font);
            _classSelect.LoadFont(font);
            _shop.LoadFont(font);
            _quests.LoadFont(font);
            _dialogue.LoadFont(font);
            _mpRenderer.LoadFont(font);
            _devConsole.LoadFont(font);
            _bigmap.LoadFont(font);
            _craft.LoadFont(font);
            _stats.LoadFont(font);
            _pause.LoadFont(font);
        }
        if (fontBig != null && font != null)
            _menu.LoadFont(font, fontBig);
        else if (font != null)
            _menu.LoadFont(font, font);
    }

    protected override void OnExiting(object sender, EventArgs args)
    {
        // Освобождаем аудио: без этого DynamicSoundEffectInstance не
        // возвращает ресурсы устройства до завершения процесса.
        _game.Audio?.Dispose();
        base.OnExiting(sender, args);
    }

    protected override void Initialize()
    {
        _game = new GameController();
        base.Initialize();
    }

    protected override void LoadContent()
    {
        _spriteBatch = new SpriteBatch(GraphicsDevice);
        _renderer = new GameRenderer(GraphicsDevice, _spriteBatch);
        _inventory = new InventoryScreen(GraphicsDevice, _spriteBatch);
        _skills = new SkillScreen(GraphicsDevice, _spriteBatch);
        _classSelect = new ClassSelectScreen(GraphicsDevice, _spriteBatch);
        _shop = new ShopScreen(GraphicsDevice, _spriteBatch);
        _quests = new QuestScreen(GraphicsDevice, _spriteBatch);
        _dialogue = new DialogueScreen(GraphicsDevice, _spriteBatch);
        _mpRenderer = new MpRenderer(GraphicsDevice, _spriteBatch);
        _devConsole = new DevConsoleScreen(GraphicsDevice, _spriteBatch);
        _bigmap = new BigmapScreen(GraphicsDevice, _spriteBatch);
        _craft = new CraftScreen(GraphicsDevice, _spriteBatch);
        _stats = new StatsScreen(GraphicsDevice, _spriteBatch);
        _pause = new PauseScreen(GraphicsDevice, _spriteBatch);
        _menu = new MainMenuScreen(GraphicsDevice, _spriteBatch);

        // Generate fonts at runtime (no MGCB content pipeline needed).
        // Набор как в python render/theme.py:
        // H1 = 40 bold, H2 = 22 bold, BODY = 18, SMALL = 14, TINY = 12.
        CreateFonts();

        // Атлас шрифтов — GPU-текстуры: после DeviceReset (fullscreen,
        // смена разрешения, потеря контекста) они становятся инвалидными —
        // пересоздаём шрифты заново.
        GraphicsDevice.DeviceResetting += (s, e) => CreateFonts();

        // Render target фиксированного «дизайн-разрешения»
        _target = new RenderTarget2D(GraphicsDevice, ScreenW, ScreenH);

        // Initialize audio
        _game.Audio = new Aethelgard.Audio.AudioSystem();
        _game.Audio.Start();
        _game.ApplySettings();

        // Геймпад (#15): MonoGame GamePad → виртуальные клавиши GameController.
        // Крестовина/левый стик (dead zone 0.3) — движение, A — атака,
        // B — интеракт, Y — инвентарь, X — добыча, Start — пауза.
        GameController.PadKeysProvider = () => DesktopPadKeys(_game);

        // Применяем настройки окна (разрешение / полный экран)
        var s = _game.Settings;
        _graphics.PreferredBackBufferWidth = s.Resolution[0];
        _graphics.PreferredBackBufferHeight = s.Resolution[1];
        _graphics.IsFullScreen = s.Fullscreen;
        _graphics.ApplyChanges();

        WireMenu();
        _game.ScreenMode = ScreenMode.Menu;
        _menu.OpenMain();
    }

    /// <summary>Связывает колбэки главного меню с игровым состоянием.</summary>
    private void WireMenu()
    {
        _menu.GetSettings = () => _game.Settings;

        _menu.OnStartNew = slot =>
        {
            _game.CurrentSlot = slot;
            _game.PendingMpHost = false;
            _game.PendingMpFresh = false;
            _classSelect.Selected = 0;   // python: class_selection = 0
            _game.ScreenMode = ScreenMode.ClassSelect;
        };
        _menu.OnSaveSlot = slot =>
        {
            _game.CurrentSlot = slot;
            bool ok = SaveSystem.Save(_game, slot);
            _game.ShowMessage(ok ? $"Сохранено в слот {slot}" : "Ошибка сохранения!");
            if (_menu.FromGame && ok)
            {
                _game.Modals.Clear();   // из паузы через сейв-экран — стек модалей пуст
                _game.ScreenMode = ScreenMode.Game;
                _menu.OpenFromGame();
            }
        };
        _menu.OnLoadSlot = slot =>
        {
            _game.CurrentSlot = slot;
            var data = SaveSystem.Load(slot);
            if (data != null)
            {
                if (SaveSystem.ApplyLoad(_game, data))
                {
                    _game.ScreenMode = ScreenMode.Game;
                    return;
                }
                // Применить не удалось — показываем реальную причину
                _game.ShowMessage($"Ошибка загрузки: {SaveSystem.LastError}");
            }
            else if (SaveSystem.SlotExists(slot))
                _game.ShowMessage($"Ошибка загрузки: {SaveSystem.LastError}");
            else
                _game.ShowMessage($"Слот {slot} пуст");
        };
        _menu.OnResume = () => { _game.Modals.Clear(); _game.ScreenMode = ScreenMode.Game; };
        _menu.OnExitToMenu = () =>
        {
            SaveSystem.Save(_game, _game.CurrentSlot);  // тихое сохранение (python exit_to_main_menu)
            _game.Modals.Clear();
            _game.ScreenMode = ScreenMode.Menu;
            _menu.OpenMain();
        };
        _menu.OnExit = () =>
        {
            _game.Settings.Save();
            Exit();
        };
        _menu.OnMpHost = freshStart =>
        {
            // «Продолжить игру»: мир восстанавливается из сейва, класс тоже
            // (python: skip_class=True — класс восстанавливается из сейва)
            if (!_game.StartMpHost(freshStart, "warrior"))
                _game.ShowMessage("Не удалось запустить сервер мультиплеера");
        };
        _menu.OnMpCreate = () =>
        {
            _game.PendingMpHost = true;
            _game.PendingMpFresh = true;
            _game.ScreenMode = ScreenMode.ClassSelect;
        };
        _menu.OnMpJoin = hostPort =>
        {
            if (!_game.StartMpJoin(hostPort))
                _game.ShowMessage("Не удалось подключиться к серверу");
        };
        _menu.OnResolution = res =>
        {
            _graphics.PreferredBackBufferWidth = res[0];
            _graphics.PreferredBackBufferHeight = res[1];
            _graphics.IsFullScreen = false;
            _graphics.ApplyChanges();
        };
        _menu.OnFullscreen = fs =>
        {
            _graphics.IsFullScreen = fs;
            _graphics.ApplyChanges();
        };
        _menu.OnVolume = _ => _game.ApplySettings();
    }

    /// <summary>
    /// Мышь приходит в координатах клиентской области окна (логических,
    /// как их отдаёт SDL/MonoGame), а весь UI размечен в дизайн-координатах
    /// 1920×1080 (render target рисуется с letterbox внутри окна).
    /// Пересчитываем: вычитаем смещение полей и делим на единый масштаб.
    /// Важно: используем Window.ClientBounds, а не GraphicsDevice.Viewport —
    /// при масштабировании Windows (125%/150%) viewport измеряется в
    /// физических пикселях и мышь «не точь в точь» попадает по UI.
    /// </summary>
    private MouseState ScaleMouse(MouseState m)
    {
        int vw, vh;
        try { vw = Window.ClientBounds.Width; vh = Window.ClientBounds.Height; }
        catch { return m; }
        if (vw <= 0 || vh <= 0)
        {
            MouseScaleX = MouseScaleY = 1;
            return m;
        }
        float fit = MathF.Min(vw / (float)ScreenW, vh / (float)ScreenH);
        int dstW = (int)(ScreenW * fit), dstH = (int)(ScreenH * fit);
        int offX = (vw - dstW) / 2, offY = (vh - dstH) / 2;
        if (dstW == vw && dstH == vh && offX == 0 && offY == 0)
        {
            MouseScaleX = MouseScaleY = 1;
            return m;
        }
        MouseScaleX = 1f / fit;
        MouseScaleY = 1f / fit;
        return new MouseState(
            (int)MathF.Round((m.X - offX) / fit),
            (int)MathF.Round((m.Y - offY) / fit),
            m.ScrollWheelValue,
            m.LeftButton, m.MiddleButton, m.RightButton, m.XButton1, m.XButton2);
    }

    /// <summary>Текущий масштаб мыши (для Mouse.GetState() вне Game.Update).</summary>
    public static float MouseScaleX = 1f, MouseScaleY = 1f;

    /// <summary>
    /// Состояние геймпада → «виртуальные клавиши» для GameController (#15):
    /// DPad/левый стик (dead zone 0.3) — движение, A — атака, B — интеракт
    /// (F), Y — инвентарь, X — добыча (E), Start — пауза. Клавиши берутся
    /// из биндингов (Settings.Bindings); геймпад не подключён — пустой
    /// список (все кнопки Released, стик в мёртвой зоне).
    /// </summary>
    private static List<Keys> DesktopPadKeys(GameController game)
    {
        var pad = GamePad.GetState(PlayerIndex.One);
        var result = new List<Keys>();
        bool up = pad.DPad.Up == ButtonState.Pressed || pad.ThumbSticks.Left.Y > 0.3f;
        bool down = pad.DPad.Down == ButtonState.Pressed || pad.ThumbSticks.Left.Y < -0.3f;
        bool left = pad.DPad.Left == ButtonState.Pressed || pad.ThumbSticks.Left.X < -0.3f;
        bool right = pad.DPad.Right == ButtonState.Pressed || pad.ThumbSticks.Left.X > 0.3f;
        if (up) result.Add(game.KeyForAction("MoveUp", Keys.Up));
        if (down) result.Add(game.KeyForAction("MoveDown", Keys.Down));
        if (left) result.Add(game.KeyForAction("MoveLeft", Keys.Left));
        if (right) result.Add(game.KeyForAction("MoveRight", Keys.Right));
        if (pad.Buttons.A == ButtonState.Pressed)
            result.Add(game.KeyForAction("Attack", Keys.Space));
        if (pad.Buttons.B == ButtonState.Pressed)
            result.Add(game.KeyForAction("Interact", Keys.F));
        if (pad.Buttons.Y == ButtonState.Pressed)
            result.Add(game.KeyForAction("Inventory", Keys.I));
        if (pad.Buttons.X == ButtonState.Pressed)
            result.Add(game.KeyForAction("Harvest", Keys.E));
        if (pad.Buttons.Start == ButtonState.Pressed)
            result.Add(game.KeyForAction("Pause", Keys.Escape));
        return result;
    }

    protected override void Update(GameTime gameTime)
    {
        var keys = Keyboard.GetState();
        var mouse = ScaleMouse(Mouse.GetState());
        // Кламп dt: при лаге/зависании таймеры (реген, статусы, ИИ) не должны
        // прыгать на секунды за один тик.
        float dt = MathF.Min((float)gameTime.ElapsedGameTime.TotalSeconds, 0.1f);

        // FPS — усреднённый за окно (мгновенный 1/dt дёргается на лагах)
        _fpsTimer += dt;
        _fpsFrames++;
        if (_fpsTimer >= 0.5f)
        {
            _fps = _fpsFrames / _fpsTimer;
            _fpsTimer = 0;
            _fpsFrames = 0;
        }
        _game.Fps = _fps;

        string mode = _game.ScreenMode;

        // ── Главное меню и подменю ──
        if (Array.IndexOf(MenuModes, mode) >= 0)
        {
            _menu.HandleInput(keys, _prevKeys);
            _menu.HandleMouse(mouse, _prevMouse);
            _prevKeys = keys;
            _prevMouse = mouse;
            base.Update(gameTime);
            return;
        }

        // ── ESC-навигация вне меню ──
        // Важно: если ESC закрыл модальный экран, кадр «поглощается» —
        // иначе тот же ESC в этом же кадре увидит GameController и сразу
        // откроет паузу (баг: Esc из магазина открывал паузу).
        bool escPressed = keys.IsKeyDown(Keys.Escape) && !_prevKeys.IsKeyDown(Keys.Escape);
        bool escConsumed = false;
        if (escPressed)
        {
            switch (mode)
            {
                case ScreenMode.MpGame:
                    // Сначала контекстные действия (закрыть попап обмена/дуэли,
                    // ввод чата) — раньше ESC в любой момент рвал соединение,
                    // и подсказка «Esc — отмена» была мёртвой
                    if (_game.MpPopupPid.HasValue || _game.ChatActive)
                    {
                        _game.HandleInput(keys, _prevKeys, dt);
                        escConsumed = true;
                        break;
                    }
                    // Отключиться и вернуться в главное меню
                    _game.StopMultiplayer();
                    _game.ScreenMode = ScreenMode.Menu;
                    _menu.OpenMain();
                    escConsumed = true;
                    break;
                case ScreenMode.ClassSelect:
                    // Назад в главное меню + сброс слота (python menu_back).
                    _game.CurrentSlot = 1;
                    _game.PendingMpHost = false;
                    _game.PendingMpFresh = false;
                    _game.ScreenMode = ScreenMode.Menu;
                    _menu.OpenMain();
                    escConsumed = true;
                    break;
                case ScreenMode.Inventory: case ScreenMode.Skills: case ScreenMode.Shop: case ScreenMode.Quests:
                case ScreenMode.Dialogue: case ScreenMode.Craft: case ScreenMode.Stats: case ScreenMode.Bigmap:
                case ScreenMode.StatsRun: case ScreenMode.Pause: case ScreenMode.Game:
                    // Единый ESC-контракт (стек модалей): модал — шаг вверх,
                    // в игре — пауза.
                    _game.HandleEscape();
                    escConsumed = true;
                    break;
            }
            if (escConsumed)
            {
                _prevKeys = keys;
                _prevMouse = mouse;
                base.Update(gameTime);
                return;
            }
        }

        if (mode == ScreenMode.MpGame)
        {
            _game.HandleInput(keys, _prevKeys, dt);
            _game.UpdateMp(dt);
        }
        else if (mode == ScreenMode.ClassSelect)
        {
            // Выбор класса рисуется в Draw (он сам обрабатывает ввод)
        }
        else if (mode == ScreenMode.Pause)
        {
            // Меню паузы: 5 пунктов (python MENU_PAUSE)
            int? choice = _pause.HandleInput(keys, _prevKeys);
            int? mouseChoice = _pause.HandleMouse(mouse, _prevMouse);
            if (mouseChoice.HasValue) choice = mouseChoice;
            if (escPressed) _game.HandleEscape();
            else if (choice == 0) _game.CloseModal();   // пауза снимается со стека
            else if (choice == 1)
            {
                _menu.FromGame = true;
                _menu.OpenSaves(true);
                _game.ScreenMode = ScreenMode.MenuSaves;
            }
            else if (choice == 2)
            {
                _menu.FromGame = true;
                _menu.OpenSaves(false);
                _game.ScreenMode = ScreenMode.MenuSaves;
            }
            else if (choice == 3)
            {
                _menu.FromGame = true;
                _menu.OpenSettings();
                _game.ScreenMode = ScreenMode.MenuSettings;
            }
            else if (choice == 4) _menu.OnExitToMenu?.Invoke();
        }
        else if (mode == ScreenMode.Bigmap)
        {
            // Экран карты сам обрабатывает ввод (Tab/стрелки/Enter);
            // игровое движение при открытой карте отключено.
            if (_bigmap.HandleInput(keys, _prevKeys, _game))
                _game.ScreenMode = ScreenMode.Game;
        }
        else
        {
            _inventory.CurrentPage = _game.CurrentPage;
            _skills.CurrentTab = _game.SkillTab;
            // Клик по кнопкам интерфейса (приоритет над игровым вводом)
            if (_renderer.HandleButtonClick(mouse, _prevMouse, _game))
            {
                _prevKeys = keys;
                _prevMouse = mouse;
                base.Update(gameTime);
                return;
            }
            _game.HandleInput(keys, _prevKeys, dt);
            _game.Update(dt);
        }

        _prevKeys = keys;
        _prevMouse = mouse;
        base.Update(gameTime);
    }

    protected override void Draw(GameTime gameTime)
    {
        if (_target == null) return;

        // Вся отрисовка — в render target 1920×1080
        GraphicsDevice.SetRenderTarget(_target);
        GraphicsDevice.Clear(new Color(12, 12, 18));

        var keys = Keyboard.GetState();
        var mouse = ScaleMouse(Mouse.GetState());
        string mode = _game.ScreenMode;

        if (Array.IndexOf(MenuModes, mode) >= 0)
        {
            _spriteBatch.Begin();
            _menu.Draw(_game);
            _spriteBatch.End();
        }
        else if (mode == ScreenMode.ClassSelect)
        {
            _spriteBatch.Begin();
            var selected = _classSelect.Draw(keys, _prevKeys, mouse);
            _spriteBatch.End();
            if (_classSelect.BackRequested)
            {
                // «Назад» — как python menu_back: сброс слота и в главное меню.
                _game.CurrentSlot = 1;
                _game.PendingMpHost = false;
                _game.PendingMpFresh = false;
                _game.ScreenMode = ScreenMode.Menu;
                _menu.OpenMain();
            }
            else if (selected != null)
            {
                if (_game.PendingMpHost)
                {
                    bool fresh = _game.PendingMpFresh;
                    _game.PendingMpHost = false;
                    _game.PendingMpFresh = false;
                    if (!_game.StartMpHost(fresh, selected))
                    {
                        _game.ScreenMode = ScreenMode.Menu;
                        _menu.OpenMain();
                        _game.ShowMessage("Не удалось запустить сервер мультиплеера");
                    }
                }
                else
                    _game.NewGame(selected);
            }
        }
        else if (mode == ScreenMode.MpGame)
        {
            _mpRenderer.Draw(_game);
        }
        else if (mode == ScreenMode.Pause)
        {
            // Пауза — тот же экран, что и главное меню (python draw_main).
            _spriteBatch.Begin();
            _menu.DrawPause(_pause.Selected);
            _spriteBatch.End();
        }
        else
        {
            // Мир рисуется всегда (GameRenderer сам делает Begin/End),
            // в паузе фон перекрывается панелью паузы.
            _renderer.Draw(_game, mouse);

            _spriteBatch.Begin();
            switch (mode)
            {
                case ScreenMode.Inventory:
                {
                    var act = _inventory.Draw(_game.Player, mouse);
                    if (act.Item != null) _game.UseInventoryItem(act.Item);
                    if (act.Unequip != null) _game.UnequipInventorySlot(act.Unequip);
                    if (act.PageDelta != 0) _game.ChangeInventoryPage(act.PageDelta);
                    if (act.Close) _game.ScreenMode = ScreenMode.Game;
                    break;
                }
                case ScreenMode.Skills:
                {
                    var cmd = _skills.Draw(_game.Player, mouse);
                    _game.HandleSkillClick(cmd);
                    break;
                }
                case ScreenMode.Shop:
                {
                    var act = _shop.Draw(_game, mouse);
                    if (act.BuyIndex >= 0) _game.BuyItem(act.BuyIndex);
                    if (act.SellIndex >= 0) _game.SellItem(act.SellIndex);
                    if (act.ToggleMode) _game.ToggleShopMode();
                    if (act.Reroll) _game.RerollShop();
                    if (act.Close) _game.ScreenMode = ScreenMode.Game;
                    break;
                }
                case ScreenMode.Quests: _quests.Draw(_game); break;
                case ScreenMode.Dialogue: _dialogue.Draw(_game); break;
                case ScreenMode.Bigmap:
                    _bigmap.Draw(_game);
                    // Переход по Enter/клику на карте (клик ставится в Draw)
                    var travelKey = _bigmap.ConsumeTravel();
                    if (travelKey != null && _game.FastTravel(travelKey))
                        _game.ScreenMode = ScreenMode.Game;
                    break;
                case ScreenMode.Craft: _craft.Draw(_game, mouse); break;
                case ScreenMode.Stats: _stats.Draw(_game, mouse); break;
                case ScreenMode.StatsRun: _quests.DrawRunStats(_game); break;
            }
            // Dev console overlay (always on top)
            if (_game.Console.Open)
                _devConsole.Draw(_game.Console);
            _spriteBatch.End();
        }

        // Масштабируем render target под окно, сохраняя пропорции 16:9:
        // при произвольном ресайзе по бокам появляются чёрные поля
        // (letterbox), картинка не растягивается.
        GraphicsDevice.SetRenderTarget(null);
        GraphicsDevice.Clear(new Color(6, 5, 4));
        var vp = GraphicsDevice.Viewport;
        float fit = MathF.Min(vp.Width / (float)ScreenW, vp.Height / (float)ScreenH);
        int dstW = (int)(ScreenW * fit), dstH = (int)(ScreenH * fit);
        int dstX = (vp.Width - dstW) / 2, dstY = (vp.Height - dstH) / 2;
        Ui.ViewRect = new Rectangle(dstX, dstY, dstW, dstH);
        _spriteBatch.Begin(SpriteSortMode.Immediate, BlendState.Opaque,
            SamplerState.LinearClamp, null, null);
        _spriteBatch.Draw(_target, Ui.ViewRect, Color.White);
        _spriteBatch.End();

        base.Draw(gameTime);
        CaptureHook?.Invoke(GraphicsDevice);
    }
}
