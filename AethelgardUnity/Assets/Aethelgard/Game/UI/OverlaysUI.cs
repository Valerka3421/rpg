using System;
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
    /// Прочие экраны: диалог NPC, большая карта, дев-консоль,
    /// экран смерти/победы (закрывает пробел паритета с python overlay_renderer),
    /// всплывающие сообщения.
    /// </summary>

    // ── Диалог с NPC ──
    public class DialogueUI
    {
        private readonly UIManager _ui;
        private readonly UITheme _t;
        private readonly GameController _game;
        public RectTransform Root = null!;
        private GameObject? _panel;
        private string _sig = "";
        private static readonly System.Collections.Generic.Dictionary<string, Color> RoleColors =
            new()
            {
                ["guard"] = new Color(0.43f, 0.55f, 0.82f),
                ["blacksmith"] = new Color(0.82f, 0.47f, 0.35f),
                ["alchemist"] = new Color(0.47f, 0.75f, 0.43f),
                ["innkeeper"] = new Color(0.86f, 0.67f, 0.35f),
                ["merchant"] = new Color(0.9f, 0.75f, 0.39f),
                ["elder"] = new Color(0.78f, 0.67f, 0.47f),
                ["quest_board"] = new Color(0.9f, 0.78f, 0.43f),
                ["default"] = new Color(0.59f, 0.55f, 0.47f),
            };

        public DialogueUI(UIManager ui)
        {
            _ui = ui; _t = ui.Theme; _game = ui.Game;
        }

        public void Build()
        {
            var go = UiKit.Node("Dialogue", null);
            Root = UiKit.Attach(go, _ui.Root);
            Root.gameObject.SetActive(false);
        }

        public void Draw(XnaMouse mouse)
        {
            string sig = $"{_game.DialogueNpc}|{Hash(_game.DialogueText)}";
            if (sig == _sig) return;
            _sig = sig;
            if (_game.DialogueText == null || _game.DialogueNpc == null) return;

            if (_panel != null) UnityEngine.Object.Destroy(_panel);
            _panel = UiKit.Panel(Root, 360, 780, 1200, 250, _t, "DialoguePanel");
            var parent = _panel.transform;

            string roleKey = FindNpcRole(_game.DialogueNpc);
            var role = RoleColors.GetValueOrDefault(roleKey, RoleColors["default"]);
            // Шапка окна: имя NPC — золотом, полоса 40px
            UiKit.PanelHeader(parent, 0, 0, 1200, _game.DialogueNpc.ToUpperInvariant(), _t);
            UiKit.CornerStuds((RectTransform)_panel.transform, _t);
            var portrait = UiKit.Slot(parent, -60, -110, 160, _t, "Portrait");
            UiKit.Frame((RectTransform)portrait.transform, role, 3);
            UiKit.Label(parent, 60, 60, 1080, 130, _game.DialogueText, _t.BodySize,
                _t.Text, _t, TextAnchor.UpperLeft, "Text");
            UiKit.Label(parent, 800, 210, 380, 24, "Enter / T / Esc — далее",
                _t.TinySize, _t.TextMuted, _t, TextAnchor.LowerRight, "Hint");
        }

        private string FindNpcRole(string name)
        {
            foreach (var n in _game.AllNpcs())
                if (n.Name == name && n is Entity { NpcType: { } t }) return t;
            return "default";
        }

        private static string Hash(string? s) => s?.GetHashCode().ToString() ?? "";
    }

    // ── Большая карта ──
    public class BigmapUI
    {
        private readonly UIManager _ui;
        private readonly UITheme _t;
        private readonly GameController _game;
        public RectTransform Root = null!;
        private GameObject? _panel;
        private string _mapKey = "";   // WorldMode|Depth — карта перестраивается при смене локации
        private Texture2D? _mapTex;
        // поле карты (слева) и колонка легенды (справа) — по макету 10
        private const int MapX = 40, MapY = 84, MapW = 880, MapH = 800;

        public BigmapUI(UIManager ui)
        {
            _ui = ui; _t = ui.Theme; _game = ui.Game;
        }

        public void Build()
        {
            var go = UiKit.Node("Bigmap", null);
            Root = UiKit.Attach(go, _ui.Root);
            Root.gameObject.SetActive(false);
        }

        public void Draw()
        {
            var map = _game.CurrentMap;
            if (map == null || _game.Player == null) return;
            // Перестраиваем при смене локации (спуск в подземелье, новый забег)
            string key = $"{_game.WorldMode}|{_game.Depth}";
            if (_panel != null && key != _mapKey)
            {
                UnityEngine.Object.Destroy(_panel);
                _panel = null;
                if (_mapTex != null) { UnityEngine.Object.Destroy(_mapTex); _mapTex = null; }
            }
            if (_panel != null) return;
            _mapKey = key;

            UiKit.ScrimOnce(Root, _t);
            _panel = UiKit.Panel(Root, 260, 40, 1400, 1000, _t, "BigmapPanel");
            var parent = _panel.transform;
            UiKit.PanelHeader(parent, 0, 0, 1400, "КАРТА МИРА", _t);
            UiKit.CornerStuds((RectTransform)_panel.transform, _t);

            // Карта — RawImage с текстурой, сгенерированной из MapPalette
            int mw = map.W, mh = map.H; // размеры текущей локации, не глобальные
            var tex = _mapTex = new Texture2D(mw, mh, TextureFormat.RGBA32, false);
            tex.filterMode = FilterMode.Point;
            var colors = new Color32[mw * mh];
            bool overworld = _game.WorldMode != "dungeon";
            for (int y = 0; y < mh; y++)
                for (int x = 0; x < mw; x++)
                    colors[(mh - 1 - y) * mw + x] = MapPalette.TileColor(map, x, y, overworld);
            tex.SetPixels32(colors);
            tex.Apply();
            var rawGo = new GameObject("MapImage", typeof(RectTransform));
            UiKit.Place(rawGo, parent, MapX, MapY, MapW, MapH);
            var raw = rawGo.AddComponent<RawImage>();
            raw.texture = tex;
            raw.raycastTarget = false;

            // Маркеры: игрок, NPC, монстры, врата/лестницы (как на миникарте)
            var npcs = new System.Collections.Generic.HashSet<(int, int)>();
            foreach (var n in _game.AllNpcs()) npcs.Add((n.X, n.Y));
            foreach (var m in map.Monsters)
            {
                if (!m.Alive || m.IsNpc) continue;
                Mark(parent, mw, mh, m.X, m.Y, 8,
                    m.Boss ? MapPalette.Boss : MapPalette.Monster);
            }
            foreach (var (pos, _) in map.Transitions)
                Mark(parent, mw, mh, pos.Item1, pos.Item2, 8, MapPalette.Stairs);
            foreach (var (pos, _) in map.Harvestables)
                if (pos.Item1 >= 0 && pos.Item1 < mw && pos.Item2 >= 0 && pos.Item2 < mh)
                    Mark(parent, mw, mh, pos.Item1, pos.Item2, 4,
                        new Color32(110, 204, 90, 255));
            foreach (var (pos, _) in map.Items)
                if (pos.Item1 >= 0 && pos.Item1 < mw && pos.Item2 >= 0 && pos.Item2 < mh)
                    Mark(parent, mw, mh, pos.Item1, pos.Item2, 4, MapPalette.Item);
            foreach (var pos in npcs)
                Mark(parent, mw, mh, pos.Item1, pos.Item2, 8, MapPalette.Npc);
            int px = MapX + _game.Player!.X * MapW / mw;
            int py = MapY + (mh - 1 - _game.Player.Y) * MapH / mh;
            var dot = UiKit.Solid(parent, px - 7, py - 7, 14, 14, MapPalette.Player, "PlayerDot");
            UiKit.Frame((RectTransform)dot.transform, new Color32(20, 18, 12, 255), 2);

            string title = _game.WorldMode == "dungeon"
                ? $"Подземелье — этаж {_game.Depth}"
                : Aethelgard.World.Locations.All.TryGetValue(_game.CurrentLocation,
                    out var ld) ? ld.Name : "Поверхность";
            UiKit.Label(parent, 0, 42, 1400, 30, title, _t.H2Size, _t.Title, _t,
                TextAnchor.MiddleCenter, "LocTitle");

            // ── Легенда ──
            var legend = UiKit.Panel(parent, MapX + MapW + 24, MapY, 1400 - 48 - MapW - 24, 420, _t, "Legend");
            var lt = legend.transform;
            UiKit.Label(lt, 16, 10, 380, 24, "ЛЕГЕНДА", _t.SmallSize, _t.Section, _t,
                TextAnchor.UpperLeft, "LegendTitle").raycastTarget = false;
            var entries = new (string Name, Color32 C, int Size)[]
            {
                ("Игрок", MapPalette.Player, 10), ("NPC города и поездов", MapPalette.Npc, 8),
                ("Монстры", MapPalette.Monster, 8), ("Боссы и элиты", MapPalette.Boss, 8),
                ("Лестницы и врата", MapPalette.Stairs, 8), ("Предметы на земле", MapPalette.Item, 6),
                ("Ресурсы для сбора", new Color32(110, 204, 90, 255), 6),
            };
            for (int i = 0; i < entries.Length; i++)
            {
                int ey = 44 + i * 28;
                var sw = UiKit.Solid(lt, 20, ey + 6, entries[i].Size, entries[i].Size, entries[i].C, "Swatch");
                sw.raycastTarget = false;
                UiKit.Label(lt, 44, ey, 340, 24, entries[i].Name, _t.TinySize + 1, _t.TextDim, _t,
                    TextAnchor.UpperLeft, "LegendN").raycastTarget = false;
            }
            UiKit.Label(lt, 16, 262, 1400 - 48 - MapW - 24 - 32, 22,
                $"{map.W}×{map.H} тайлов · местность видна по мере исследования", _t.TinySize,
                _t.TextMuted, _t, TextAnchor.UpperLeft, "LegendFoot").raycastTarget = false;

            // ── Строка подсказок ──
            UiKit.Separator(parent, 24, 1000 - 46, 1400 - 48, _t);
            UiKit.KeyHints(parent, 24, 1000 - 34, 22, new[]
            {
                ("B", "закрыть"), ("Esc", "закрыть"),
            }, _t);
        }

        /// <summary>Маркер точки на карте: цветной квадрат, привязанный к тайлу.</summary>
        private static void Mark(Transform parent, int mw, int mh, int x, int y, int size,
            Color32 c)
        {
            int mx = MapX + x * MapW / mw - size / 2;
            int my = MapY + (mh - 1 - y) * MapH / mh - size / 2;
            var go = UiKit.Solid(parent, mx, my, size, size, c, "Mark");
            go.GetComponent<Image>().raycastTarget = false;
        }
    }

    // ── Дев-консоль ──
    public class ConsoleUI
    {
        private readonly UIManager _ui;
        private readonly UITheme _t;
        private readonly GameController _game;
        public RectTransform Root = null!;
        private GameObject? _panel;
        private Text? _output;
        private Text? _input;

        public ConsoleUI(UIManager ui)
        {
            _ui = ui; _t = ui.Theme; _game = ui.Game;
        }

        public void Build()
        {
            var go = UiKit.Node("DevConsole", null);
            Root = UiKit.Attach(go, _ui.Root);
            Root.gameObject.SetActive(false);
        }

        public void Draw()
        {
            Root.gameObject.SetActive(true); // консоль рисуется поверх всего
            var c = _game.Console;
            if (_panel == null)
            {
                _panel = UiKit.Panel(Root, 200, 400, 1520, 620, _t, "ConsolePanel");
                UiKit.PanelHeader(_panel.transform, 0, 0, 1520,
                    "КОНСОЛЬ РАЗРАБОТЧИКА (F12)", _t);
                UiKit.CornerStuds((RectTransform)_panel.transform, _t);

                _output = UiKit.Label(_panel.transform, 20, 54, 1480, 440, c.Output,
                    _t.SmallSize, _t.Text, _t, TextAnchor.UpperLeft, "Output");
                _input = UiKit.Label(_panel.transform, 20, 520, 1480, 30, "> " + c.Buffer,
                    _t.BodySize, _t.Gold, _t, TextAnchor.UpperLeft, "Input");
            }
            _output!.text = c.Output + (string.IsNullOrEmpty(c.Error) ? "" : $"\n{c.Error}");
            _input!.text = "> " + c.Buffer;
        }
    }

    // ── Экран смерти / победы (parity python overlay_renderer) ──
    public class DeathUI
    {
        private readonly UIManager _ui;
        private readonly UITheme _t;
        private readonly GameController _game;
        public RectTransform Root = null!;

        public DeathUI(UIManager ui)
        {
            _ui = ui; _t = ui.Theme; _game = ui.Game;
        }

        public void Build()
        {
            var go = UiKit.Node("DeathVictory", null);
            Root = UiKit.Attach(go, _ui.Root);
            Root.gameObject.SetActive(false);
        }

        public void Draw()
        {
            if (_rootPanel != null) return;
            bool victory = _game.Victory;
            // overlay_renderer.py: dim (7,6,5,225); смерть — панель 700×480
            // PANEL_DARK с рамкой HP_CRIT; победа — 520×170 с рамкой WIN.
            // Затемнение одним слоем в контейнере оверлея (Clear() чистит всё)
            _dim = UiKit.Solid(Root, 0, 0, 1920, 1080, UITheme.C(7, 6, 5, 225f / 255f), "Dim");
            _rootPanel = UiKit.Panel(Root, victory ? 700 : 610, victory ? 430 : 260,
                victory ? 520 : 700, victory ? 170 : 480, _t, "OverlayPanel");
            UiKit.CornerStuds((RectTransform)_rootPanel.transform, _t);
            var parent = _rootPanel.transform;

            UiKit.Label(parent, 0, 30, victory ? 520 : 700, 60, victory ? "ПОБЕДА!" : "ВЫ ПОГИБЛИ",
                _t.H1Size, victory ? _t.Win : _t.HpCrit, _t, TextAnchor.MiddleCenter,
                "BigTitle");

            if (!victory)
            {
                var ts = DateTime.Now - _game.RunStart;
                int mins = (int)ts.TotalSeconds / 60, secs = (int)ts.TotalSeconds % 60;
                var p = _game.Player!;
                var stats = new (string, string)[]
                {
                    ("Убито мобов", _game.KillsTotal.ToString()),
                    ("Боссов", _game.BossKills.ToString()),
                    ("Уровень", p.Level.ToString()),
                    ("Золото добыто", _game.GoldEarned.ToString()),
                    ("Время", $"{mins}:{secs:D2}"),
                };
                int y = 130;
                foreach (var (name, val) in stats)
                {
                    UiKit.Label(parent, 120, y, 340, 24, name, _t.BodySize, _t.TextDim, _t,
                        TextAnchor.UpperLeft, "S" + y);
                    UiKit.Label(parent, 460, y, 220, 24, val, _t.BodySize, _t.Text, _t,
                        TextAnchor.UpperRight, "Sv" + y);
                    y += 34;
                }

                var restart = UiKit.WidgetButton(parent, 140, y + 40, 250, 50,
                    "R — Заново", _t.BodySize, _t);
                restart.onClick.AddListener(() =>
                {
                    _game.Victory = false;
                    _game.NewGame(p.ClassKey);
                    Clear();
                });
                var load = UiKit.WidgetButton(parent, 420, y + 40, 250, 50,
                    "F9 — Загрузить", _t.BodySize, _t);
                load.onClick.AddListener(() =>
                {
                    var data = SaveSystem.Load(_game.CurrentSlot);
                    if (data != null)
                    {
                        _game.Victory = false;
                        SaveSystem.ApplyLoad(_game, data);
                        _game.ScreenMode = Screens.Game;
                        Clear();
                    }
                    else _game.ShowMessage("Слот пуст");
                });
            }
            else
            {
                UiKit.Label(parent, 0, 100, 520, 30, "Esc — продолжить", _t.SmallSize,
                    _t.TextDim, _t, TextAnchor.MiddleCenter, "Hint");
            }
        }

        private GameObject? _rootPanel;
        private Image? _dim;

        private void Clear()
        {
            if (_rootPanel != null) UnityEngine.Object.Destroy(_rootPanel);
            _rootPanel = null;
            // Гасим и слой затемнения — иначе он накапливался при рестартах
            if (_dim != null) UnityEngine.Object.Destroy(_dim.gameObject);
            _dim = null;
        }

        /// <summary>Esc на экране победы/смерти — закрыть оверлей (подсказка «Esc — продолжить»).</summary>
        public void Dismiss()
        {
            _game.Victory = false;
            Clear();
        }
    }

    // ── Всплывающее сообщение ──
    public class MessageUI
    {
        private readonly UIManager _ui;
        private readonly UITheme _t;
        private readonly GameController _game;
        public RectTransform Root = null!;
        private GameObject? _panel;
        private Text? _label;

        public MessageUI(UIManager ui)
        {
            _ui = ui; _t = ui.Theme; _game = ui.Game;
        }

        public void Build()
        {
            var go = UiKit.Node("Message", null);
            Root = UiKit.Attach(go, _ui.Root);
            Root.gameObject.SetActive(false);
        }

        public void Draw()
        {
            // Всплывающие уведомления в игре убраны: вся информация дублируется
            // в журнал с вкладками (HUD). Попап остаётся только в меню/подменю,
            // где журнала нет, — и в виде компактного тоста внизу слева.
            // Показываем ТОЛЬКО в меню/подменю (там, где нет журнала);
            // в игре и игровых модалках информацию несёт журнал HUD.
            bool inMenu = _game.ScreenMode is
                Screens.Menu or Screens.MenuSaves or Screens.MenuSettings
                or Screens.MenuControls or Screens.MenuCredits
                or Screens.MenuMultiplayer or Screens.MenuMpJoin
                or Screens.ClassSelect;
            bool show = inMenu && _game.LastMessage != null && _game.MessageTimer > 0;
            Root.gameObject.SetActive(show);
            if (!show) return;
            if (_panel == null)
            {
                _panel = UiKit.Panel(Root, 24, 1000, 760, 60, _t, "MsgPanel");
                UiKit.CornerStuds((RectTransform)_panel.transform, _t);
                _label = UiKit.Label(_panel.transform, 14, 8, 732, 44,
                    _game.LastMessage ?? "", _t.SmallSize, _t.Gold, _t,
                    TextAnchor.MiddleLeft, "Msg");
            }
            if (_label != null) _label.text = _game.LastMessage ?? "";
        }
    }
}
