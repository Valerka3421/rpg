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
        private string? _selNodeKey;   // выбранный узел (панель справа)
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
                         $"{CraftBranchLevel(p)}|{_selNodeKey}";
            if (sig != _sig)
            {
                _sig = sig;
                Rebuild(p);
            }

            // Enter — изучить выбранный узел (если доступен)
            if (_game.SkillTab == 0 && Runtime.InputState.Keys.IsKeyDown(Microsoft.Xna.Framework.Input.Keys.Enter)
                && !Runtime.InputState.PrevKeys.IsKeyDown(Microsoft.Xna.Framework.Input.Keys.Enter)
                && _learnCmd == null && _selNodeKey != null)
            {
                var sel = SkillTree.GetNodes(p).FirstOrDefault(n => n.Key == _selNodeKey);
                if (sel != null)
                {
                    NodeState(p, sel, out bool ok, out _);
                    if (ok) _learnCmd = "learn:" + sel.Key;
                }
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
        }

        // ── Общее древо архетипа (макет 06): слева дерево «корнем вверх»,
        //    линии родитель → ребёнок, справа — панель выбранного узла ──

        // Первый узел ряда: [0], [1-2], [3-6], [7-11] — класс; [12-17] — статы
        private static readonly int[] RowFirst = { 0, 1, 3, 7, 12, 18 };
        private static readonly int[] RowCount = { 1, 2, 4, 5, 6 };
        private static readonly int[] ParentOf =
        {
            -1, 0, 0, 1, 1, 2, 2, 3, 4, 4, 5, 6, 7, 8, 9, 9, 10, 11,
        };

        /// <summary>Слот узла в раскладке: ряд, позиция в ряду, родитель (-1 — корень).</summary>
        private static (int Row, int Index, int Count, int Parent) LayoutOf(int position)
        {
            int row = 0;
            while (row < RowCount.Length - 1 && position >= RowFirst[row + 1]) row++;
            int parent = position >= 0 && position < ParentOf.Length ? ParentOf[position] : -1;
            return (row, position - RowFirst[row], RowCount[row], parent);
        }

        private const int TreeLeft = 60, TreeTop = 132, TreeW = 920, TreeH = 672;

        private static Vector2 NodeCenter(int position)
        {
            var (row, index, count, _) = LayoutOf(position);
            float x = TreeLeft + 30 + (index + 0.5f) * (TreeW - 60) / count;
            return new Vector2(x, TreeTop + 84 + row * 108);
        }

        private static bool NodeState(Player p, SkillTree.Node node, out bool canLearn, out bool blocked)
        {
            bool learned = SkillTree.HasNode(p, node.Key);
            blocked = !learned && p.Level < node.Level;
            canLearn = !learned && !blocked && p.SkillPoints > 0;
            return learned;
        }

        private void DrawClassTree(Transform parent, Player p)
        {
            var nodes = SkillTree.GetNodes(p);
            string arch = SkillTree.ArchetypeOf(p.ClassKey);
            var cls = ClassData.Get(arch);
            Color accent = cls?.Color.U() ?? _t.GoldSoft;

            // Тёмная вставка-подложка дерева
            var area = UiKit.Node("TreeArea", null);
            UiKit.Place(area, parent, TreeLeft, TreeTop, TreeW, TreeH);
            UiKit.Img(area, _t.PanelDark);
            UiKit.Frame((RectTransform)area.transform, _t.PanelBorderDark, 1);
            area.GetComponent<Image>().raycastTarget = false;
            UiKit.Label(parent, TreeLeft + 20, TreeTop + 10, 700, 26,
                $"ОБЩЕЕ ДРЕВО {ArchNameGenitive(arch).ToUpperInvariant()}",
                _t.H2Size, accent, _t, TextAnchor.UpperLeft, "TreeTitle");

            // Выбранный узел по умолчанию — первый доступный
            if (_selNodeKey != null && !nodes.Any(n => n.Key == _selNodeKey)) _selNodeKey = null;
            if (_selNodeKey == null && nodes.Length > 0)
            {
                _selNodeKey = nodes[0].Key;
                foreach (var n in nodes)
                {
                    NodeState(p, n, out bool candidate, out _);
                    if (candidate) { _selNodeKey = n.Key; break; }
                }
            }

            // Линии: родитель → ребёнок (изучено/доступно — светлые)
            foreach (var n in nodes)
            {
                int par = ParentOf[n.Position];
                if (par < 0) continue;
                var parentNode = nodes.FirstOrDefault(x => x.Position == par);
                if (parentNode == null) continue;
                bool lit = SkillTree.HasNode(p, parentNode.Key);
                Link(parent, NodeCenter(par) + new Vector2(0, 34),
                    NodeCenter(n.Position) + new Vector2(0, -34),
                    lit ? _t.LinkLearned : _t.LinkLocked);
            }

            foreach (var node in nodes)
                DrawNode(parent, p, node, NodeCenter(node.Position));

            // Легенда
            int lx = TreeLeft + 20;
            foreach (var (text, color) in new[]
            {
                ("изучено", _t.HexLearnedBorder), ("доступно", _t.HexAvailBorder),
                ("заблокировано", _t.HexLockedBorder),
            })
            {
                UiKit.Solid(parent, lx, TreeTop + TreeH - 20, 8, 8, color, "LegendDot");
                UiKit.Label(parent, lx + 14, TreeTop + TreeH - 26, 150, 20, text,
                    _t.TinySize + 1, _t.TextDim, _t, TextAnchor.UpperLeft, "Legend" + lx);
                lx += 170;
            }
            UiKit.Label(parent, TreeLeft + 560, TreeTop + TreeH - 26, 340, 20,
                "ЛКМ — выбрать узел · Enter — изучить", _t.TinySize + 1, _t.TextMuted, _t,
                TextAnchor.UpperRight, "TreeHint");

            DrawNodePanel(parent, p, nodes, arch);
        }

        /// <summary>Линия между точками (координаты панели, Y вниз).</summary>
        private void Link(Transform parent, Vector2 a, Vector2 b, Color c)
        {
            var go = UiKit.Node("Link", null);
            var rt = UiKit.Attach(go, parent);
            rt.anchorMin = rt.anchorMax = new Vector2(0.5f, 0.5f);
            var mid = (a + b) / 2f;
            rt.anchoredPosition = new Vector2(mid.x - 780, 500 - mid.y); // панель 1560×1000
            rt.sizeDelta = new Vector2(Vector2.Distance(a, b), 3);
            rt.localRotation = Quaternion.Euler(0, 0,
                Mathf.Atan2(-(b.y - a.y), b.x - a.x) * Mathf.Rad2Deg);
            UiKit.Img(go, c).raycastTarget = false;
        }

        private void DrawNode(Transform parent, Player p, SkillTree.Node node, Vector2 pos)
        {
            bool learned = NodeState(p, node, out bool canLearn, out bool blocked);
            bool open = !learned && !blocked;
            const int w = 58, h = 68;

            Color fill = learned ? UITheme.C(90, 220, 210)
                : open ? UITheme.C(30, 96, 90) : UITheme.C(30, 28, 46);
            Color border = learned ? UITheme.C(200, 250, 245)
                : open ? UITheme.C(120, 230, 220) : _t.PanelBorderDark;
            Color glyph = learned ? UITheme.C(16, 64, 60)
                : open ? UITheme.C(210, 252, 248) : UITheme.C(110, 104, 140);

            var holder = UiKit.Node("Node_" + node.Key, null);
            UiKit.Place(holder, parent, (int)(pos.x - w / 2 - 6), (int)(pos.y - h / 2 - 6),
                w + 12, h + 12);
            if (_selNodeKey == node.Key)
            {
                var ring = UiKit.Solid(holder.transform, 0, 0, w + 12, h + 12,
                    _t.BtnSelHiLine, "SelRing");
                ring.GetComponent<Image>().raycastTarget = false;
                var inset = UiKit.Solid(holder.transform, 3, 3, w + 6, h + 6,
                    _t.PanelDark, "SelInset");
                inset.GetComponent<Image>().raycastTarget = false;
            }
            var shape = UiKit.Node("Shape", null);
            UiKit.Place(shape, holder.transform, 6, 6, w, h);
            var img = shape.AddComponent<Image>();
            img.sprite = UiKit.NodeArrow(fill, border);
            img.raycastTarget = true;

            var icon = LoadSkillIcon(SkillTree.ArchetypeOf(p.ClassKey), node.Position);
            if (icon != null)
            {
                var iconGo = UiKit.Node("Icon", null);
                UiKit.Place(iconGo, shape.transform, 10, 14, 38, 38);
                var ii = iconGo.AddComponent<Image>();
                ii.sprite = icon;
                ii.preserveAspect = true;
                ii.color = glyph;
                ii.raycastTarget = false;
            }
            else
            {
                UiKit.Label(shape.transform, 0, 0, w - 14, h, GlyphOf(node), _t.H2Size,
                    glyph, _t, TextAnchor.MiddleCenter, "Glyph");
            }

            // Подпись под узлом: изучено/открыто — суть эффекта, закрыто — ???
            string label = blocked ? "???" : ShortLabel(node);
            UiKit.Label(holder.transform, -32, h + 14, w + 76, 20, label, _t.TinySize + 1,
                learned ? _t.Text : open ? _t.TextDim : _t.TextMuted, _t,
                TextAnchor.MiddleCenter, "NodeName");
            if (blocked)
                UiKit.Label(holder.transform, -32, h + 32, w + 76, 18, $"ур. {node.Level}",
                    _t.TinySize, _t.TextMuted, _t, TextAnchor.MiddleCenter, "NodeLvl");

            string captured = node.Key;
            shape.AddComponent<Button>().onClick.AddListener(() => _selNodeKey = captured);
        }

        private static string GlyphOf(SkillTree.Node node)
        {
            string key = node.Effects?.Keys.FirstOrDefault() ?? "";
            return key switch
            {
                "hp" or "vit" or "str" => "+", "atk" => "✦", "df" => "◈",
                "crit" => "✕", "dodge" => "≈", "lifesteal" or "vampire" => "♥",
                "xp_pct" => "%", "gold_pct" => "◆", _ => "★",
            };
        }

        /// <summary>Короткая подпись эффекта узла («HP+10», «КРИТ. УДАР»).</summary>
        private static string ShortLabel(SkillTree.Node node)
        {
            if (node.Effects == null || node.Effects.Count == 0)
                return node.Name.ToUpperInvariant();
            var e = node.Effects.First();
            string v = e.Value < 0.5 ? $"{Mathf.RoundToInt((float)(e.Value * 100))}%" : $"{e.Value:0.#}";
            return e.Key switch
            {
                "hp" => $"HP+{e.Value:0.#}", "atk" => $"ATK+{e.Value:0.#}", "df" => $"DEF+{e.Value:0.#}",
                "mana" => $"MP+{e.Value:0.#}", "crit" => "КРИТ. УДАР", "dodge" => "УКЛОНЕНИЕ",
                "lifesteal" => "ВАМПИРИЗМ", "attack_speed" => "СКОР. АТАКИ", "move_speed" => "СКОР. ДВИЖ.",
                "gold_pct" => "ЗОЛОТО", "xp_pct" => "ОПЫТ", "thorns" => "ШИПЫ",
                "str" => "STR+1", "vit" => "VIT+1", "agi" => "AGI+1", "luk" => "LUK+1", "int" => "INT+1",
                _ => node.Name.ToUpperInvariant(),
            };
        }

        /// <summary>Правая колонка: карточка выбранного узла, «Изучить», переход класса.</summary>
        private void DrawNodePanel(Transform parent, Player p, SkillTree.Node[] nodes, string arch)
        {
            const int px = 1010, pw = 490;
            UiKit.Label(parent, px, TreeTop + 10, pw, 26, "УЗЕЛ ДЕРЕВА", _t.H2Size, _t.Title, _t,
                TextAnchor.UpperLeft, "NodePanelTitle");

            var node = nodes.FirstOrDefault(n => n.Key == _selNodeKey) ?? nodes[0];
            bool learned = NodeState(p, node, out bool canLearn, out bool blocked);
            var card = UiKit.Panel(parent, px, TreeTop + 46, pw, 232, _t, "NodeCard");
            var ct = card.transform;
            var icon = UiKit.Slot(ct, 20, 20, 84, _t, "Icon");
            var sp = LoadSkillIcon(SkillTree.ArchetypeOf(p.ClassKey), node.Position);
            var ig = UiKit.Node("IconImg", null);
            UiKit.Place(ig, ct, 30, 30, 64, 64);
            var ii = ig.AddComponent<Image>();
            ii.sprite = sp != null ? sp : UiKit.NodeArrow(
                learned ? UITheme.C(90, 220, 210) : UITheme.C(30, 96, 90), _t.PanelBorderDark);
            ii.preserveAspect = true;
            ii.raycastTarget = false;
            ii.color = sp != null ? (blocked ? _t.TextMuted : _t.Text) : Color.white;
            UiKit.Label(ct, 124, 22, pw - 144, 30, node.Name, _t.H2Size, _t.Title, _t,
                TextAnchor.UpperLeft, "NodeName");
            UiKit.Label(ct, 124, 56, pw - 144, 22,
                $"Ветка: {ArchNameNominative(arch)} · уровень {node.Level}", _t.SmallSize,
                _t.TextDim, _t, TextAnchor.UpperLeft, "NodeBranch");
            UiKit.Separator(ct, 20, 92, pw - 40, _t);
            UiKit.Label(ct, 20, 102, pw - 40, 44, node.Desc ?? "", _t.SmallSize, _t.Text, _t,
                TextAnchor.UpperLeft, "NodeDesc");
            string effects = node.Effects != null && node.Effects.Count > 0
                ? string.Join("   ", node.Effects.Select(e => $"{EffectName(e.Key)} +" +
                    (e.Value < 0.5 ? $"{Mathf.RoundToInt((float)(e.Value * 100))}%" : e.Value)))
                : node.Perk ?? "";
            UiKit.Label(ct, 20, 150, pw - 40, 22, "Эффект: " + effects, _t.SmallSize, _t.Text, _t,
                TextAnchor.UpperLeft, "NodeFx");
            UiKit.Label(ct, 20, 180, pw - 40, 22,
                learned ? "Изучено" : blocked
                    ? $"Требование: уровень персонажа {node.Level}"
                    : "Цена: 1 очко навыка", _t.SmallSize, _t.TextDim, _t,
                TextAnchor.UpperLeft, "NodeCost");

            if (learned)
            {
                var done = UiKit.Panel(parent, px, TreeTop + 294, pw, 52, _t, "NodeDone");
                done.GetComponent<Image>().color = UITheme.Shade(_t.Heal, 0.22f);
                var fr = done.transform.Find("Frame");
                for (int i = 0; i < fr.childCount; i++) fr.GetChild(i).GetComponent<Image>().color = _t.Heal;
                UiKit.Label(done.transform, 0, 0, pw, 52, "✓ ИЗУЧЕНО", _t.H2Size, _t.Heal, _t,
                    TextAnchor.MiddleCenter, "DoneT");
            }
            else
            {
                var learn = UiKit.WidgetButton(parent, px, TreeTop + 294, pw, 52,
                    blocked ? "ЗАКРЫТО" : canLearn ? "ИЗУЧИТЬ (ENTER)" : "НЕТ ОЧКОВ НАВЫКА",
                    _t.H2Size, _t);
                learn.interactable = canLearn;
                string captured = node.Key;
                learn.onClick.AddListener(() => _learnCmd = "learn:" + captured);
            }

            // ── Переход на новый класс (та же лестница уровней, что в Promote) ──
            var cls = ClassData.Get(p.ClassKey);
            int py = TreeTop + 380;
            if (cls != null && cls.Next is { Length: > 0 } nexts)
            {
                int tierLevel = ClassData.ClassChangeLevels[
                    Math.Min(p.ClassChanges, ClassData.ClassChangeLevels.Length - 1)];
                UiKit.Label(parent, px, py, pw, 24,
                    $"ПЕРЕХОД НА НОВЫЙ КЛАСС (УР. {tierLevel})", _t.SmallSize, _t.Title, _t,
                    TextAnchor.UpperLeft, "PromoTitle");
                int by = py + 36;
                foreach (var nk in nexts.Take(4))
                {
                    var nd = ClassData.Get(nk);
                    if (nd == null) continue;
                    var btn = UiKit.WidgetButton(parent, px, by, pw, 52,
                        $"{nd.Name} — {nd.Perk}", _t.SmallSize, _t);
                    string captured = nk;
                    btn.onClick.AddListener(() => _promoteCmd = "promote:" + captured);
                    btn.interactable = p.Level >= tierLevel;
                    by += 62;
                }
            }
        }

        private static string ArchNameNominative(string archKey) => archKey switch
        {
            "warrior" => "воин", "mage" => "маг", "rogue" => "разбойник",
            "artisan" => "ремесленник", _ => archKey,
        };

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
