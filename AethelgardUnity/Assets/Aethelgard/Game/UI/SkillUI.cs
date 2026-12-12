using Aethelgard.Render;
    using System.Linq;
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
    /// Дерево навыков — улучшенная версия (порт Render/SkillScreen.cs):
    /// 4 таба (Класс / Ковка / Алхимия / Инженерия), 18 узлов общего древа
    /// архетипа (12 узлов класса + 6 узлов статов, позиции 12..17),
    /// расположенных тремя кольцами вокруг центра, PNG-иконки из
    /// Resources/SkillIcons, линии-связи между уровнями, тултипы с эффектами,
    /// бейдж доступных очков, состояния узлов: изучен / доступен / заблокирован.
    /// Промоушен класса по уровням ClassData.ClassChangeLevels (5/15,
    /// зарезервированы 30/45 под будущие тиры песочницы).
    /// </summary>
    public class SkillUI
    {
        private readonly UIManager _ui;
        private readonly UITheme _t;
        private readonly GameController _game;

        public RectTransform Root = null!;
        private GameObject? _panel;
        private string _sig = "";
        private string? _learnCmd;
        private string? _promoteCmd;
        private bool _close;
        private static Sprite? _dotSprite;

        public SkillUI(UIManager ui)
        {
            _ui = ui; _t = ui.Theme; _game = ui.Game;
        }

        public void Build()
        {
            var go = UiKit.Node("Skills", null);
            Root = UiKit.Attach(go, _ui.Root);
            Root.gameObject.SetActive(false);
        }

        public void Draw(XnaMouse mouse, XnaMouse prevMouse)
        {
            var p = _game.Player;
            if (p == null) return;
            string sig = $"{_game.SkillTab}|{p.SkillPoints}|{p.Level}|{p.LearnedNodes.Count}|" +
                         $"{CraftBranchLevel(p)}";
            if (sig != _sig)
            {
                _sig = sig;
                Rebuild(p);
            }

            if (_learnCmd != null)
            {
                string cmd = _learnCmd; _learnCmd = null;
                _game.HandleSkillClick(cmd);
                _sig = "";
            }
            if (_promoteCmd != null)
            {
                string cmd = _promoteCmd; _promoteCmd = null;
                _game.HandleSkillClick(cmd);
                _sig = "";
            }
            if (_close) { _close = false; _game.ScreenMode = Screens.Game; _sig = ""; }
        }

        private int CraftBranchLevel(Player p)
        {
            if (_game.SkillTab < 1) return 0;
            var keys = BranchKeys();
            if (_game.SkillTab - 1 >= keys.Length) return 0;
            // Уровень ветки живёт у игрока (Player.CraftLevels), а не в
            // статических данных SkillTree.CraftBranches
            return p.CraftLevels.GetValueOrDefault(keys[_game.SkillTab - 1], 1);
        }

        /// <summary>Ключи трёх ремёсел: CraftTabs начинается с «все крафты»,
        /// поэтому прямой индекс SkillTab-1 попадал не в ту ветку (в «Ковке»
        /// было пусто, «Алхимия» показывала кузнечное дело и т.д.).</summary>
        private static string[] BranchKeys() =>
            RecipeData.CraftTabs.Where(t => t.Key != "all").Select(t => t.Key).ToArray();

        private void Rebuild(Player p)
        {
            if (_panel != null) UnityEngine.Object.Destroy(_panel);
            _panel = UiKit.Panel(Root, 180, 40, 1560, 1000, _t, "SkillPanel");
            var parent = _panel.transform;
            // Фирменные угловые «заклёпки» главного окна
            UiKit.CornerStuds((RectTransform)_panel.transform, _t);

            // Шапка окна: полоса PanelHeader 40px с золотым титулом + бейдж очков
            UiKit.PanelHeader(parent, 0, 0, 1560, "ДРЕВО НАВЫКОВ", _t);
            UiKit.Badge(parent, 1256, 5, 236, 30,
                $"ОЧКОВ: {p.SkillPoints}", _t.SmallSize, _t);
            UiKit.CloseButton(parent, 1560 - 10, 3, () => _close = true, _t);

            // Табы: ровная сетка от x=80, единая высота 28, активный — золото
            var tabs = new[] { "КЛАСС", "КОВКА", "АЛХИМИЯ", "ИНЖЕНЕРИЯ" };
            int tx = 80;
            for (int i = 0; i < tabs.Length; i++)
            {
                int idx = i;
                bool active = _game.SkillTab == i;
                var tab = UiKit.Node("Tab" + i, null);
                UiKit.Place(tab, parent, tx, 84, 340, 28);
                UiKit.Img(tab, active ? _t.PanelHeader : _t.SlotFill);
                UiKit.Frame((RectTransform)tab.transform,
                    active ? _t.Gold : _t.PanelBorder, 1);
                var tabBtn = tab.AddComponent<Button>();
                tabBtn.targetGraphic = tab.GetComponent<Image>();
                tabBtn.onClick.AddListener(() => { _game.SkillTab = idx; _sig = ""; });
                UiKit.Label(tab.transform, 0, 0, 340, 28, tabs[i], _t.SmallSize,
                    active ? _t.Gold : _t.TextDim, _t, TextAnchor.MiddleCenter, "TabT");
                tx += 360;
            }

            if (_game.SkillTab == 0) DrawClassTree(parent, p);
            else DrawCraftBranch(parent, p, _game.SkillTab - 1);

            // Промоушен класса: уровень берём из ClassData.ClassChangeLevels
            // по индексу ClassChanges — та же лестница, что в Promote/
            // AvailablePromotions (5 → тир 2, 15 → тир 3, 30/45 — резерв).
            var cls = ClassData.Get(p.ClassKey);
            if (cls != null && cls.Next is { Length: > 0 } nexts)
            {
                int tierLevel = ClassData.ClassChangeLevels[
                    Math.Min(p.ClassChanges, ClassData.ClassChangeLevels.Length - 1)];
                int py = 880;
                UiKit.Label(parent, 60, py, 1000, 24,
                    $"ПЕРЕХОД НА НОВЫЙ КЛАСС (ур. {tierLevel}):",
                    _t.SmallSize, _t.GoldSoft, _t, TextAnchor.UpperLeft, "PromoTitle");
                int nx = 80;
                foreach (var nk in nexts)
                {
                    var nd = ClassData.Get(nk);
                    if (nd == null) continue;
                    var btn = UiKit.WidgetButton(parent, nx, py + 30, 400, 48,
                        $"{nd.Name} — {nd.Perk}", _t.TinySize, _t);

                    string captured = nk;
                    btn.onClick.AddListener(() =>
                        _promoteCmd = $"promote:{captured}");
                    btn.interactable = p.Level >= tierLevel;
                    nx += 420;
                }
            }

        }

        // ── Общее древо архетипа: центральный узел + 17 вокруг, линии-связи ──

        private void DrawClassTree(Transform parent, Player p)
        {
            var nodes = SkillTree.GetNodes(p);
            string arch = SkillTree.ArchetypeOf(p.ClassKey);
            var cls = ClassData.Get(arch);
            Color accent = cls?.Color.U() ?? _t.GoldSoft;

            // Заголовок дерева: общее для всей ветки архетипа
            UiKit.Label(parent, 80, 150, 900, 26,
                $"ОБЩЕЕ ДРЕВО {ArchNameGenitive(arch).ToUpperInvariant()}",
                _t.H2Size, accent, _t, TextAnchor.UpperLeft, "TreeTitle");

            // Центр дерева
            const int cx = 760, cy = 470;

            // Линии-связи: узлы идут в порядке позиций 0..17 (0..11 — класс,
            // 12..17 — статы) — соединяем последовательно лёгкими линиями
            var positions = new (SkillTree.Node node, Vector2 pos)[nodes.Length];
            for (int i = 0; i < nodes.Length; i++)
            {
                var n = nodes[i];
                double angle = (n.Position % 6) / 6f * 360f;
                float rad = (float)(angle * Mathf.Deg2Rad);
                // Три кольца по 6: 0-5 ближнее, 6-11 дальнее, 12-17 статы;
                // внешнее кольцо сплюснуто, чтобы не задавать промо-блок
                (int rx, int ry) ring = n.Position < 6 ? (150, 150)
                    : n.Position < 12 ? (260, 260) : (400, 250);
                positions[i] = (n, new Vector2(
                    cx + Mathf.Cos(rad) * ring.rx,
                    cy + Mathf.Sin(rad) * ring.ry));
            }
            // Линии между соседними узлами по уровням:
            // изучено — сплошное золото (198,162,74) w3, иначе пунктир-цвет (92,79,56)
            for (int i = 1; i < positions.Length; i++)
            {
                var a = positions[i - 1].pos;
                var b = positions[i].pos;
                bool learnedLink = p.LearnedNodes.Contains(nodes[i].Key);
                DrawLine(parent, a, b,
                    learnedLink ? _t.LinkLearned : _t.LinkLocked,
                    learnedLink ? 3 : 2);
            }

            // Узлы
            foreach (var (node, pos) in positions)
            {
                DrawNode(parent, p, node, pos, accent);
            }
        }

        private void DrawNode(Transform parent, Player p, SkillTree.Node node,
            Vector2 pos, Color accent)
        {
            bool learned = SkillTree.HasNode(p, node.Key);
            bool canLearn = !learned && p.Level >= node.Level && p.SkillPoints > 0;
            bool blocked = !learned && p.Level < node.Level;

            // Гексагон python-final (_skills.py): внешняя тень, фаска, рамка
            const float r = 46;
            Color fill = learned ? _t.HexLearnedFill
                : canLearn ? _t.HexAvailFill : _t.HexLockedFill;
            Color border = learned ? _t.HexLearnedBorder
                : canLearn ? _t.HexAvailBorder : _t.HexLockedBorder;
            Color glyph = learned ? _t.HexLearnedGlyph
                : canLearn ? _t.HexAvailGlyph : _t.HexLockedGlyph;

            const int size = 128; // r+pad
            var holder = UiKit.Node("Node_" + node.Key, null);
            UiKit.Place(holder, parent, (int)(pos.x - size / 2),
                (int)(1000 - pos.y - size / 2), size, size);
            var hexImg = holder.AddComponent<Image>();
            hexImg.sprite = UiKit.Hex(r, 3, fill, border, outer: _t.HexOuter);
            hexImg.type = Image.Type.Simple;
            hexImg.raycastTarget = true;
            if (canLearn)
            {
                // Доступный — светящееся кольцо-выделение не нужно постоянно,
                // но рамка золотая уже задана; добавим мягкую пульсацию нельзя —
                // оставляем статичный вид как в python (selected ring по hover).
            }

            // Иконка из Resources (parity: assets/skills/class/<архетип>_<idx>.png —
            // древо общее, иконки всегда берутся по базовому архетипу)
            var icon = LoadSkillIcon(SkillTree.ArchetypeOf(p.ClassKey), node.Position);
            if (icon != null)
            {
                var imgGo = UiKit.Node("Icon", null);
                var irt = UiKit.Place(imgGo, holder.transform, 34, 34, 60, 60);
                var img = imgGo.AddComponent<Image>();
                img.sprite = icon;
                img.preserveAspect = true;
                img.color = blocked ? _t.HexLockedGlyph : glyph;
                img.raycastTarget = false;
            }
            else
            {
                UiKit.Label(holder.transform, 0, 0, size, size,
                    node.Level.ToString(), _t.H2Size, glyph, _t,
                    TextAnchor.MiddleCenter, "Lvl");
            }

            // Имя под узлом
            UiKit.Label(holder.transform, -60, size, 220, 20,
                learned ? node.Name : $"{node.Name} (ур.{node.Level})",
                _t.TinySize, learned ? _t.Text : _t.TextDim, _t,
                TextAnchor.MiddleCenter, "NodeName");

            // Клик — изучить
            var btn = holder.AddComponent<Button>();
            btn.onClick.AddListener(() =>
            {
                if (canLearn) _learnCmd = $"learn:{node.Key}";
            });

            // Тултип с эффектами
            string effects = node.Effects != null && node.Effects.Count > 0
                ? string.Join("\n", node.Effects.Select(e =>
                    $"• {EffectName(e.Key)}: {(e.Value >= 0.5 ? "+" : "")}" +
                    (e.Value < 0.5
                        ? $"{Mathf.RoundToInt((float)(e.Value * 100))}%"
                        : $"+{e.Value}")))
                : node.Perk ?? "";
            var tip = UiKit.Label(holder.transform, -80, -110, 260, 100,
                $"<b>{node.Name}</b>\nУр. {node.Level}\n{effects}\n" +
                (learned ? "<i>Изучено</i>" : canLearn ? "<i>Нажмите, чтобы изучить</i>"
                    : "<i>Недоступно</i>"),
                _t.TinySize, _t.Ink, _t, TextAnchor.UpperLeft, "Tooltip");
            tip.gameObject.SetActive(false);
            tip.supportRichText = true;
            var trigger = holder.AddComponent<UnityEngine.EventSystems.EventTrigger>();
            var entry = new UnityEngine.EventSystems.EventTrigger.Entry
            { eventID = UnityEngine.EventSystems.EventTriggerType.PointerEnter };
            entry.callback.AddListener(_ => tip.gameObject.SetActive(true));
            trigger.triggers.Add(entry);
            var exit = new UnityEngine.EventSystems.EventTrigger.Entry
            { eventID = UnityEngine.EventSystems.EventTriggerType.PointerExit };
            exit.callback.AddListener(_ => tip.gameObject.SetActive(false));
            trigger.triggers.Add(exit);
        }

        private void DrawLine(Transform parent, Vector2 a, Vector2 b, Color c, int thickness)
        {
            var go = UiKit.Node("Link", null);
            var rt = UiKit.Attach(go, parent);
            rt.anchorMin = rt.anchorMax = new Vector2(0.5f, 0.5f); // точка для линий дерева
            Vector2 mid = (a + b) / 2f;
            // Координаты: дизайн (x, y вверх) → anchoredPosition
            rt.anchoredPosition = new Vector2(mid.x - 780, 500 - mid.y); // панель 1560×1000
            float len = Vector2.Distance(a, b);
            rt.sizeDelta = new Vector2(len, thickness);
            rt.pivot = new Vector2(0.5f, 0.5f);
            float ang = Mathf.Atan2(b.y - a.y, b.x - a.x) * Mathf.Rad2Deg;
            rt.localRotation = Quaternion.Euler(0, 0, ang);
            UiKit.Img(go, c);
            go.GetComponent<Image>().raycastTarget = false;
        }

        private static readonly System.Collections.Generic.Dictionary<string, Sprite?> _iconCache = new();

        private static Sprite? LoadSkillIcon(string classKey, int idx)
        {
            string name = $"{classKey}_{idx}";
            if (_iconCache.TryGetValue(name, out var cached) && cached != null)
                return cached;
            var sp = Resources.Load<Sprite>($"SkillIcons/Class/{name}");
            if (sp == null)
            {
                var tex = Resources.Load<Texture2D>($"SkillIcons/Class/{name}");
                if (tex != null)
                    sp = Sprite.Create(tex, new Rect(0, 0, tex.width, tex.height),
                        new Vector2(0.5f, 0.5f), 64f);
            }
            _iconCache[name] = sp;
            return sp;
        }

        private static string EffectName(string key) => key switch
        {
            "atk" => "Атака",
            "df" => "Защита",
            "hp" => "Здоровье",
            "mana" => "Мана",
            "crit" => "Крит. удар",
            "dodge" => "Уклонение",
            "lifesteal" => "Вампиризм",
            "attack_speed" => "Скорость атаки",
            "move_speed" => "Скорость движения",
            "gold_pct" => "Золото",
            "xp_pct" => "Опыт",
            "craft_xp" => "Опыт ремёсел",
            "thorns" => "Шипы",
            "summon" => "Призыв",
            // Узлы статов (ключи читаются Player.Recalc)
            "str" => "Сила",
            "vit" => "Живучесть",
            "agi" => "Ловкость",
            "luk" => "Удача",
            "int" => "Интеллект",
            _ => key,
        };

        /// <summary>Родительный падеж имени архетипа для заголовка дерева
        /// («Общее древо воина»). Неизвестный ключ — как есть.</summary>
        private static string ArchNameGenitive(string archKey) => archKey switch
        {
            "warrior" => "воина",
            "mage" => "мага",
            "rogue" => "разбойника",
            "artisan" => "ремесленника",
            _ => archKey,
        };

        // ── Ремесленные ветки (Ковка/Алхимия/Инженерия) ──

        private void DrawCraftBranch(Transform parent, Player p, int tab)
        {
            var branches = SkillTree.CraftBranches;
            var keys = BranchKeys();
            if (tab >= keys.Length) return;
            var br = branches.GetValueOrDefault(keys[tab]);
            if (br == null) return;
            // Уровень/XP ветки — у игрока (Player.CraftLevels/CraftXp),
            // кривая опыта — RecipeData.SkillXpToNext (26·lvl^1.28)
            int lvl = p.CraftLevels.GetValueOrDefault(keys[tab], 1);
            int xp = p.CraftXp.GetValueOrDefault(keys[tab], 0);
            int xpNext = RecipeData.SkillXpToNext(lvl);

            var accent = _t.GoldSoft;

            UiKit.Label(parent, 80, 160, 800, 30, br.Name.ToUpperInvariant(),
                _t.H2Size, accent, _t, TextAnchor.UpperLeft, "BrName");
            UiKit.Label(parent, 80, 200, 900, 24, br.Desc, _t.SmallSize, _t.InkDim, _t,
                TextAnchor.UpperLeft, "BrDesc");

            // 25 уровней — 25 пипсов, текущий уровень золотой
            const int px0 = 80, py0 = 250, pip = 44;
            for (int i = 0; i < 25; i++)
            {
                int col = i % 13, row = i / 13;
                var pipGo = UiKit.Node("Pip" + i, null);
                UiKit.Place(pipGo, parent, px0 + col * pip, py0 + row * pip, 34, 34);
                UiKit.Img(pipGo, i < lvl ? accent : _t.Inset);
                UiKit.Frame((RectTransform)pipGo.transform,
                    i < lvl ? _t.Gold : _t.Bronze, 1);
            }

            UiKit.Separator(parent, 80, 396, 1400, _t);

            var xpBar = UiKit.Bar(parent, 80, 360, 560, 26, _t, accent);
            xpBar.fill.rectTransform.anchorMax = new Vector2(
                Mathf.Clamp01((float)xp / xpNext), 1f);
            xpBar.overlay.text = $"УР. {lvl} · {xp}/{xpNext} XP";

            // Рецепты по уровням ветки
            int y = 420;
            foreach (var kv in br.Recipes.OrderBy(kv => kv.Key))
            {
                bool unlocked = lvl >= kv.Key;
                UiKit.Label(parent, 80, y, 900, 22,
                    $"Ур. {kv.Key}: {string.Join(", ", kv.Value.Select(k => ItemData.DisplayName(k)))}",
                    _t.SmallSize, unlocked ? _t.Ink : _t.InkFaint, _t,
                    TextAnchor.UpperLeft, "R" + kv.Key);
                y += 26;
            }
        }
    }
}
