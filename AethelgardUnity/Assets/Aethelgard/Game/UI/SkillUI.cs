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
            bool enter = Runtime.InputState.Keys.IsKeyDown(Microsoft.Xna.Framework.Input.Keys.Enter)
                && !Runtime.InputState.PrevKeys.IsKeyDown(Microsoft.Xna.Framework.Input.Keys.Enter);
            if (_game.SkillTab == 0 && enter && _learnCmd == null && _promoteCmd == null
                && _selNodeKey != null)
            {
                if (_selNodeKey.StartsWith(ClassSel))
                {
                    var pick = ClassData.Get(_selNodeKey.Substring(ClassSel.Length));
                    if (pick != null && ClassData.AvailablePromotions(p).Contains(pick.Key))
                        _promoteCmd = "promote:" + pick.Key;
                }
                else
                {
                    var sel = SkillTree.GetNodes(p).FirstOrDefault(n => n.Key == _selNodeKey);
                    if (sel != null)
                    {
                        NodeState(p, sel, out bool ok, out _);
                        if (ok) _learnCmd = "learn:" + sel.Key;
                    }
                }
            }
            // Проценты масштаба — без пересборки панели и без аллокации в кадре
            if (_vp != null && _zoomLabel != null)
            {
                int pct = Mathf.RoundToInt(_vp.Zoom * 100f);
                if (pct != _zoomPct) { _zoomPct = pct; _zoomLabel.text = pct + "%"; }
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
            if (_panel != null)
            {
                // вид фрейма (мастаб/сдвиг) переживает перестройку панели
                if (_vp != null) { _zoom = _vp.Zoom; _pan = _vp.Pan; }
                _zoomLabel = null;
                UnityEngine.Object.Destroy(_panel);
            }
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

        // ── Общее древо архетипа: внутри фрейма (маска + зум колесом +
        //    перетаскивание ЛКМ) лежит «большая карта»: сверху дерево навыков
        //    «корнем вверх» (общее для всей ветки), под ним лестница классов
        //    Т1 → Т2 → Т3 со связями переходов, справа — панель выбранного ──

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

        private const int TreeLeft = 60, TreeTop = 132, TreeW = 920, TreeH = 856; // фрейм
        private const int ContentW = 1360, ContentH = 1440;                       // карта
        private const string ClassSel = "class:";

        private TreeViewport _vp = null!;
        private float _zoom;              // вид фрейма между перестройками
        private Vector2 _pan;
        private Text _zoomLabel = null!;
        private int _zoomPct = -1;

        // Радиальная раскладка (как в Path of Exile): корень в центре, каждый
        // ярус — своя окружность, сектор ребёнка пропорционален весу поддерева.
        private static readonly float[] RowRadius = { 130f, 250f, 370f, 490f, 600f };
        private const float SkillArc = 100f;         // полуширина веера навыков, град.
        private const float ClassT2R = 400f, ClassT3R = 650f, ClassArc = 46f;
        private static readonly Vector2 TreeHub = new Vector2(ContentW / 2f, 690f);
        private static Vector2[]? _radial;

        /// <summary>Точка на луче: угол в градусах от «вверх» по часовой стрелке.</summary>
        private static Vector2 Pol(float deg, float r)
        {
            float a = deg * Mathf.Deg2Rad;
            return new Vector2(Mathf.Sin(a), -Mathf.Cos(a)) * r;
        }

        private static int Weight(int pos)
        {
            int w = 1;                                   // «своя» доля сектора
            for (int c = 0; c < ParentOf.Length; c++)
                if (ParentOf[c] == pos) w += Weight(c);
            return w;
        }

        private static Vector2 NodeCenter(int position)
        {
            if (_radial == null)
            {
                _radial = new Vector2[ParentOf.Length];
                // веер навыков — вверх; внизу место под ярусы классов
                AssignSector(0, -SkillArc, SkillArc);
            }
            return TreeHub + _radial[position];
        }

        private static void AssignSector(int pos, float a0, float a1)
        {
            var (row, _, _, _) = LayoutOf(pos);
            _radial![pos] = Pol((a0 + a1) / 2f, RowRadius[row]);
            var kids = new List<int>(4);
            for (int c = 0; c < ParentOf.Length; c++)
                if (ParentOf[c] == pos) kids.Add(c);
            int total = 0;
            foreach (var k in kids) total += Weight(k);
            float a = a0;
            foreach (var k in kids)
            {
                float next = a + (a1 - a0) * Weight(k) / Mathf.Max(1, total);
                AssignSector(k, a, next);
                a = next;
            }
        }

        /// <summary>Узел класса в древе: базовый — центр, Т2 — нижний веер
        /// (180° = вниз), Т3 — за своим родителем Т2.</summary>
        private static Vector2 ClassCenter(List<ClassData.Def> ladder, ClassData.Def def)
        {
            var t2 = ladder.Where(c => c.Tier == 2).ToList();
            if (def.Tier <= 1) return TreeHub;
            if (def.Tier == 2)
                return TreeHub + Pol(ClassAngle(t2.IndexOf(def), t2.Count), ClassT2R);
            var parent = t2.FirstOrDefault(c => Array.IndexOf(c.Next, def.Key) >= 0);
            if (parent == null) return TreeHub + Pol(180f, ClassT3R);
            int n = parent.Next.Length;
            int i = Array.IndexOf(parent.Next, def.Key);
            return TreeHub + Pol(ClassAngle(t2.IndexOf(parent), t2.Count) + (i - (n - 1) / 2f) * 46f,
                ClassT3R);
        }

        private static float ClassAngle(int index, int count) =>
            count <= 1 ? 180f : 180f - ClassArc + index / (count - 1f) * ClassArc * 2f;

        /// <summary>Класс, из которого переходят в def (Т1 → Т2 → Т3).</summary>
        private static ClassData.Def? FromClass(List<ClassData.Def> ladder, ClassData.Def def)
        {
            if (def.Tier == 2) return ladder.FirstOrDefault(c => c.Tier == 1);
            return ladder.FirstOrDefault(c => c.Tier == 2 && Array.IndexOf(c.Next, def.Key) >= 0);
        }

        private static int ClassDiameter(ClassData.Def def) =>
            def.Tier <= 1 ? 100 : def.Tier == 2 ? 86 : 74;

        /// <summary>Диаметр узла: чем ближе к корню — тем крупнее (иерархия).</summary>
        private static int NodeDiameter(int position)
        {
            var (row, _, _, _) = LayoutOf(position);
            return row == 0 ? 66 : row <= 2 ? 62 : row == 3 ? 56 : 50;
        }

        /// <summary>Лестница классов ветки: Т1, его наследники (Т2), их наследники (Т3).</summary>
        private static List<ClassData.Def> Ladder(Player p)
        {
            var list = new List<ClassData.Def>();
            var root = ClassData.Get(SkillTree.ArchetypeOf(p.ClassKey));
            if (root != null)
            {
                list.Add(root);
                foreach (var k2 in root.Next)
                {
                    var c2 = ClassData.Get(k2);
                    if (c2 == null) continue;
                    list.Add(c2);
                    foreach (var k3 in c2.Next)
                    {
                        var c3 = ClassData.Get(k3);
                        if (c3 != null && !list.Contains(c3)) list.Add(c3);
                    }
                }
            }
            return list;
        }

        /// <summary>classKey — текущий класс игрока или его предок по Base-цепочке.</summary>
        private static bool OnPath(Player p, string classKey)
        {
            var cur = ClassData.Get(p.ClassKey);
            for (int guard = 0; cur != null && guard < 4; guard++)
            {
                if (cur.Key == classKey) return true;
                cur = ClassData.Get(cur.Base);
            }
            return false;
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

            // Фрейм: фон ловит колесо и перетаскивание, маска обрезает карту.
            // Рамка рисуется последней (поверх содержимого).
            var area = UiKit.Node("TreeArea", null);
            UiKit.Place(area, parent, TreeLeft, TreeTop, TreeW, TreeH);
            UiKit.Img(area, _t.PanelDark);
            area.AddComponent<RectMask2D>();

            var content = UiKit.Node("TreeContent", area.transform);
            UiKit.RegisterSize(content.transform, new Vector2(ContentW, ContentH));
            var map = UiKit.Solid(content.transform, 0, 0, ContentW, ContentH,
                UITheme.Shade(_t.PanelDark, 1.3f), "MapBg");
            map.GetComponent<Image>().raycastTarget = false;

            var vp = area.AddComponent<TreeViewport>();
            vp.Setup((RectTransform)content.transform, new Vector2(TreeW, TreeH),
                new Vector2(ContentW, ContentH));
            _vp = vp;
            _zoomPct = -1;
            if (_zoom <= 0f)
                // первый показ: верх карты (дерево навыков) в читаемом масштабе;
                // вся карта целиком — кнопка «ВСЯ КАРТА»
                vp.SetView(0.8f, new Vector2(0f, -10000f));
            else vp.SetView(_zoom, _pan);

            // Выбранный узел по умолчанию — первый доступный
            if (_selNodeKey != null && !nodes.Any(n => n.Key == _selNodeKey)
                && !_selNodeKey.StartsWith(ClassSel)) _selNodeKey = null;
            if (_selNodeKey != null && _selNodeKey.StartsWith(ClassSel)
                && ClassData.Get(_selNodeKey.Substring(ClassSel.Length)) == null) _selNodeKey = null;
            if (_selNodeKey == null && nodes.Length > 0)
            {
                _selNodeKey = nodes[0].Key;
                foreach (var n in nodes)
                {
                    NodeState(p, n, out bool candidate, out _);
                    if (candidate) { _selNodeKey = n.Key; break; }
                }
            }

            // Направляющие дуги: ярусы навыков — верхний веер, классы — нижний
            for (int ring = 1; ring < RowRadius.Length; ring++)
                GuideArc(content.transform, TreeHub, RowRadius[ring] + 48f,
                    -SkillArc - 8f, SkillArc + 8f, UITheme.C(92, 84, 140, 0.28f));
            GuideArc(content.transform, TreeHub, ClassT2R + 58f, 126f, 234f, UITheme.C(92, 84, 140, 0.28f));
            GuideArc(content.transform, TreeHub, ClassT3R + 52f, 108f, 252f, UITheme.C(92, 84, 140, 0.28f));
            Ring(content.transform, TreeHub, RowRadius[1] - 52f, UITheme.C(120, 220, 210, 0.35f), 2);

            foreach (var node in nodes)
                DrawNode(content.transform, p, node, NodeCenter(node.Position));

            // Классы — часть того же древа: базовый класс в центре (корень),
            // Т2 — нижний ярус, Т3 — за ним; связи переходов идут по лучам
            var ladder = Ladder(p);
            var open = ClassData.AvailablePromotions(p);
            if (ladder.Count > 0)
            {
                foreach (var def in ladder)
                {
                    var from = FromClass(ladder, def);
                    if (from == null) continue;
                    Vector2 a = ClassCenter(ladder, from), b = ClassCenter(ladder, def);
                    var dir = (b - a).normalized;
                    Vector2 fromPt = a + dir * (ClassDiameter(from) / 2f + 3f);
                    Vector2 to = b - dir * (ClassDiameter(def) / 2f + 3f);
                    bool lit = OnPath(p, from.Key);
                    Link(content.transform, fromPt, to, UITheme.C(10, 9, 20, 0.9f), 9);
                    Link(content.transform, fromPt, to,
                        lit ? _t.LinkLearned : UITheme.C(96, 88, 138, 0.75f), lit ? 5 : 3);
                }
                // корень → первый узел навыков
                Vector2 hubTop = TreeHub + Pol(0f, ClassDiameter(ladder[0]) / 2f + 3f);
                Vector2 first = TreeHub + Pol(0f, RowRadius[0] - NodeDiameter(0) / 2f - 3f);
                Link(content.transform, hubTop, first, UITheme.C(10, 9, 20, 0.9f), 9);
                Link(content.transform, hubTop, first,
                    OnPath(p, ladder[0].Key) ? _t.LinkLearned : _t.LinkLocked, 5);
                foreach (var def in ladder)
                    DrawClassNode(content.transform, p, def, ClassCenter(ladder, def),
                        def.Tier <= 1, open);
            }

            // Рамка фрейма — поверх карты
            UiKit.Frame((RectTransform)area.transform, _t.PanelBorder, 1);

            // Подписи фрейма (поверх маски)
            var title = UiKit.Solid(parent, TreeLeft + 2, TreeTop + 2, 430, 28, _t.PanelDark, "TitleBg");
            title.GetComponent<Image>().raycastTarget = false;
            UiKit.Label(parent, TreeLeft + 18, TreeTop + 4, 420, 26,
                $"ДРЕВО {ArchNameGenitive(arch).ToUpperInvariant()} · Т1 → Т3",
                _t.H2Size, accent, _t, TextAnchor.UpperLeft, "TreeTitle");

            // Управление масштабом
            var fit = UiKit.WidgetButton(parent, TreeLeft + TreeW - 268, TreeTop + 4, 124, 26,
                "ВСЯ КАРТА", _t.TinySize + 1, _t);
            fit.onClick.AddListener(() => vp.FitAll());
            var zoomOut = UiKit.WidgetButton(parent, TreeLeft + TreeW - 136, TreeTop + 4, 36, 26,
                "−", _t.SmallSize, _t);
            zoomOut.onClick.AddListener(() => vp.ZoomAt(vp.Zoom * 0.8f, Vector2.zero));
            var zoomIn = UiKit.WidgetButton(parent, TreeLeft + TreeW - 40, TreeTop + 4, 36, 26,
                "+", _t.SmallSize, _t);
            zoomIn.onClick.AddListener(() => vp.ZoomAt(vp.Zoom * 1.25f, Vector2.zero));
            _zoomLabel = UiKit.Label(parent, TreeLeft + TreeW - 96, TreeTop + 4, 52, 26, "",
                _t.TinySize + 1, _t.Text, _t, TextAnchor.MiddleCenter, "ZoomPct");

            // Легенда и подсказка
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
                lx += 128;
            }
            UiKit.Label(parent, TreeLeft + 470, TreeTop + TreeH - 26, 442, 20,
                "колесо — масштаб · протяжка — карта · ЛКМ — выбрать",
                _t.TinySize + 1, _t.TextMuted, _t, TextAnchor.UpperRight, "TreeHint");

            DrawNodePanel(parent, p, nodes, arch);
        }

        /// <summary>Линия между точками (координаты карты, Y вниз).</summary>
        private void Link(Transform parent, Vector2 a, Vector2 b, Color c, int thickness)
        {
            var go = UiKit.Node("Link", null);
            var rt = UiKit.Attach(go, parent);
            rt.anchorMin = rt.anchorMax = new Vector2(0.5f, 0.5f);
            var mid = (a + b) / 2f;
            rt.anchoredPosition = new Vector2(mid.x - ContentW / 2f, ContentH / 2f - mid.y);
            rt.sizeDelta = new Vector2(Vector2.Distance(a, b), thickness);
            rt.localRotation = Quaternion.Euler(0, 0,
                Mathf.Atan2(-(b.y - a.y), b.x - a.x) * Mathf.Rad2Deg);
            UiKit.Img(go, c).raycastTarget = false;
        }

        /// <summary>Кольцо заданного радиуса — обводка узла, бейдж.</summary>
        private static Image Ring(Transform parent, Vector2 c, float r, Color border, int borderPx)
        {
            var go = UiKit.Node("Ring", null);
            int size = Mathf.RoundToInt(r * 2f);
            UiKit.Place(go, parent, Mathf.RoundToInt(c.x - r), Mathf.RoundToInt(c.y - r), size, size);
            var img = UiKit.Img(go, Color.white);
            img.sprite = UiKit.Circle(new Color(0f, 0f, 0f, 0f), border, borderPx, size);
            img.raycastTarget = false;
            return img;
        }

        /// <summary>Направляющая дуга из отрезков (толщина в точных px).</summary>
        private void GuideArc(Transform parent, Vector2 c, float r, float a0, float a1, Color color)
        {
            int seg = Mathf.Max(6, Mathf.RoundToInt(Mathf.Abs(a1 - a0) / 5f));
            Vector2 prev = c + Pol(a0, r);
            for (int i = 1; i <= seg; i++)
            {
                Vector2 cur = c + Pol(a0 + (a1 - a0) * i / seg, r);
                Link(parent, prev, cur, color, 2);
                prev = cur;
            }
        }

        private void DrawNode(Transform parent, Player p, SkillTree.Node node, Vector2 pos)
        {
            bool learned = NodeState(p, node, out bool canLearn, out bool blocked);
            bool open = !learned && !blocked;
            int d = NodeDiameter(node.Position);
            const int pad = 12;                        // поле под свечение и бейдж

            Color fill = learned ? UITheme.C(98, 214, 204)
                : open ? UITheme.C(60, 62, 96) : UITheme.C(27, 25, 42);
            Color border = learned ? UITheme.C(216, 252, 246)
                : open ? UITheme.C(152, 212, 208) : UITheme.C(78, 72, 106);
            Color ink = learned ? UITheme.C(14, 58, 56)
                : open ? _t.Text : UITheme.C(106, 100, 136);

            var holder = UiKit.Node("Node_" + node.Key, null);
            UiKit.Place(holder, parent, Mathf.RoundToInt(pos.x - d / 2 - pad),
                Mathf.RoundToInt(pos.y - d / 2 - pad), d + pad * 2, d + pad * 2);
            var mid = new Vector2(d / 2f + pad, d / 2f + pad);
            if (_selNodeKey == node.Key)
                Ring(holder.transform, mid, d / 2f + 7f, _t.BtnSelHiLine, 3);

            var icon = LoadSkillIcon(SkillTree.ArchetypeOf(p.ClassKey), node.Position);
            var shape = UiKit.Node("Shape", null);
            UiKit.Place(shape, holder.transform, pad, pad, d, d);
            var img = shape.AddComponent<Image>();
            // Иконка умения — круглая «медаль»: она и есть тело узла, состояние
            // показывает внешнее кольцо и бейдж. Без иконки — круг с глифом.
            img.sprite = icon != null ? icon : UiKit.Circle(fill, border, 3, d);
            img.preserveAspect = true;
            img.raycastTarget = true;
            img.color = blocked ? new Color(0.5f, 0.48f, 0.56f) : Color.white;
            if (icon != null)
                Ring(holder.transform, mid, d / 2f + 1f, border, learned || open ? 3 : 2);
            else
            {
                var glyph = UiKit.Label(shape.transform, 0, 0, d, d, GlyphOf(node), _t.H2Size,
                    ink, _t, TextAnchor.MiddleCenter, "Glyph");
                glyph.raycastTarget = false;
            }

            // Бейдж в правом нижнем углу: изучено — зелёная галочка,
            // закрыто — красный с требуемым уровнем (как на референсе)
            if (learned || blocked)
            {
                const int bd = 22;
                var badge = UiKit.Node("Badge", null);
                UiKit.Place(badge, holder.transform, pad + d - bd + 5, pad + d - bd + 5, bd, bd);
                var bi = badge.AddComponent<Image>();
                bi.sprite = UiKit.Circle(learned ? UITheme.C(104, 196, 92) : UITheme.C(196, 64, 60),
                    UITheme.C(226, 236, 230), 2, bd);
                bi.raycastTarget = false;
                UiKit.Label(badge.transform, 0, 0, bd, bd, learned ? "✓" : node.Level.ToString(),
                    _t.TinySize - 1, Color.white, _t, TextAnchor.MiddleCenter, "BadgeT")
                    .raycastTarget = false;
            }

            // Подпись под узлом: изучено/открыто — суть эффекта, закрыто — ???
            string label = blocked ? new string('?', 3) : ShortLabel(node);
            var name = UiKit.Label(holder.transform, -70, d + pad * 2 - 4, d + 140, 20, label,
                _t.TinySize + 1, learned ? _t.Text : open ? _t.TextDim : _t.TextMuted, _t,
                TextAnchor.MiddleCenter, "NodeName");
            name.raycastTarget = false;

            string captured = node.Key;
            var btn = shape.AddComponent<Button>();
            btn.targetGraphic = img;
            btn.onClick.AddListener(() => { if (!JustDragged) _selNodeKey = captured; });
        }

        /// <summary>Клик сразу после перетаскивания карты не выбирает узел.</summary>
        private bool JustDragged => _vp != null && Time.frameCount - _vp.DragEndFrame <= 1;

        /// <summary>Узел класса в древе (тот же язык, что у узлов навыков):
        /// медаль со спрайтом, обод в цвет класса, кольцо состояния, бейдж.</summary>
        private void DrawClassNode(Transform parent, Player p, ClassData.Def def, Vector2 pos,
            bool isRoot, string[] open)
        {
            bool current = p.ClassKey == def.Key;
            bool passed = !current && OnPath(p, def.Key);
            bool isOpen = open.Contains(def.Key);
            bool selected = _selNodeKey == ClassSel + def.Key;
            int d = ClassDiameter(def);
            const int pad = 16;

            Color border = current || passed ? UITheme.C(216, 252, 246)
                : isOpen ? UITheme.C(152, 212, 208) : UITheme.C(78, 72, 106);
            Color fill = current ? UITheme.C(98, 214, 204)
                : passed ? UITheme.C(48, 104, 100)
                : isOpen ? UITheme.C(60, 62, 96) : UITheme.C(27, 25, 42);

            var holder = UiKit.Node("Class_" + def.Key, null);
            UiKit.Place(holder, parent, Mathf.RoundToInt(pos.x - d / 2 - pad),
                Mathf.RoundToInt(pos.y - d / 2 - pad), d + pad * 2, d + pad * 2);
            var mid = new Vector2(d / 2f + pad, d / 2f + pad);
            if (selected)
                Ring(holder.transform, mid, d / 2f + 8f, _t.BtnSelHiLine, 3);

            var shape = UiKit.Node("Shape", null);
            UiKit.Place(shape, holder.transform, pad, pad, d, d);
            var img = shape.AddComponent<Image>();
            img.sprite = UiKit.Circle(fill, def.Color.U(), 4, d);   // обод цвета класса
            img.raycastTarget = true;

            var icon = LoadClassSprite(def.Key);
            if (icon != null)
            {
                int isz = d - 16;
                var iconGo = UiKit.Node("Icon", null);
                UiKit.Place(iconGo, shape.transform, 8, 8, isz, isz);
                var ii = iconGo.AddComponent<Image>();
                ii.sprite = icon;
                ii.preserveAspect = true;
                ii.color = current || passed || isOpen ? Color.white : new Color(0.5f, 0.48f, 0.56f);
                ii.raycastTarget = false;
            }
            Ring(holder.transform, mid, d / 2f + 1f, border, current || passed || isOpen ? 3 : 2);

            // бейдж: пройден/текущ — галочка, иначе требуемый уровень перехода
            int tierLevel = ClassData.ClassChangeLevels[
                Math.Min(p.ClassChanges, ClassData.ClassChangeLevels.Length - 1)];
            if (current || passed || !isRoot)
            {
                const int bd = 24;
                bool done = current || passed;
                var badge = UiKit.Node("Badge", null);
                UiKit.Place(badge, holder.transform, pad + d - bd + 6, pad + d - bd + 6, bd, bd);
                var bi = badge.AddComponent<Image>();
                bi.sprite = UiKit.Circle(done ? UITheme.C(104, 196, 92) : UITheme.C(196, 64, 60),
                    UITheme.C(226, 236, 230), 2, bd);
                bi.raycastTarget = false;
                UiKit.Label(badge.transform, 0, 0, bd, bd, done ? "✓" : tierLevel.ToString(),
                    _t.TinySize - 1, Color.white, _t, TextAnchor.MiddleCenter, "BadgeT")
                    .raycastTarget = false;
            }

            string status = isRoot ? "Т1 · базовый класс"
                : current ? "Т" + def.Tier + " · ваш класс"
                : passed ? "Т" + def.Tier + " · пройден"
                : isOpen ? "Т" + def.Tier + " · доступен переход"
                : "Т" + def.Tier + " · переход с ур. " + tierLevel;
            var name = UiKit.Label(holder.transform, -100, d + pad * 2 - 8, d + 200, 22, def.Name,
                _t.SmallSize, current || passed ? _t.Text : isOpen ? _t.TextDim : _t.TextMuted, _t,
                TextAnchor.MiddleCenter, "NodeName");
            name.raycastTarget = false;
            var note = UiKit.Label(holder.transform, -100, d + pad * 2 + 14, d + 200, 18, status,
                _t.TinySize, current ? _t.HexLearnedBorder : isOpen ? _t.HexAvailBorder : _t.TextMuted,
                _t, TextAnchor.MiddleCenter, "NodeStatus");
            note.raycastTarget = false;

            string captured = ClassSel + def.Key;
            var btn = shape.AddComponent<Button>();
            btn.targetGraphic = img;
            btn.onClick.AddListener(() => { if (!JustDragged) _selNodeKey = captured; });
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
            if (_selNodeKey != null && _selNodeKey.StartsWith(ClassSel))
            {
                var picked = ClassData.Get(_selNodeKey.Substring(ClassSel.Length));
                if (picked != null) { DrawClassPanel(parent, p, picked, arch, px, pw); return; }
            }
            UiKit.Label(parent, px, TreeTop + 10, pw, 26, "УЗЕЛ ДРЕВА", _t.H2Size, _t.Title, _t,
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

        }

        /// <summary>Панель класса лестницы: описание, особенность, прибавки, путь.</summary>
        private void DrawClassPanel(Transform parent, Player p, ClassData.Def def, string arch, int px, int pw)
        {
            bool current = p.ClassKey == def.Key;
            bool isOpen = ClassData.AvailablePromotions(p).Contains(def.Key);
            Color accent = def.Color.U();

            UiKit.Label(parent, px, TreeTop + 10, pw, 26, "КЛАСС В ДРЕВЕ", _t.H2Size, _t.Title, _t,
                TextAnchor.UpperLeft, "NodePanelTitle");
            var card = UiKit.Panel(parent, px, TreeTop + 46, pw, 384, _t, "ClassCard");
            var ct = card.transform;
            var icon = LoadClassSprite(def.Key);
            var ig = UiKit.Node("IconImg", null);
            UiKit.Place(ig, ct, 20, 20, 64, 64);
            var ii = ig.AddComponent<Image>();
            ii.sprite = icon != null ? icon : UiKit.NodeArrow(UITheme.C(30, 96, 90), _t.PanelBorderDark);
            ii.preserveAspect = true;
            ii.raycastTarget = false;
            ii.color = Color.white;
            UiKit.Label(ct, 96, 22, pw - 116, 30, def.Name, _t.H2Size, _t.Title, _t,
                TextAnchor.UpperLeft, "NodeName");
            UiKit.Label(ct, 96, 56, pw - 116, 22, $"Тир {def.Tier} · {ArchNameNominative(arch)}",
                _t.SmallSize, _t.TextDim, _t, TextAnchor.UpperLeft, "NodeBranch");
            UiKit.Separator(ct, 20, 92, pw - 40, _t);
            UiKit.Label(ct, 20, 102, pw - 40, 66, def.Desc ?? "", _t.SmallSize, _t.Text, _t,
                TextAnchor.UpperLeft, "NodeDesc");
            string bonus = def.Bonus.Count == 0 ? "" : string.Join("   ",
                def.Bonus.Select(e => $"{EffectName(e.Key)} +{e.Value}"));
            UiKit.Label(ct, 20, 170, pw - 40, 22, "Прибавки: " + bonus, _t.SmallSize, _t.Text, _t,
                TextAnchor.UpperLeft, "NodeFx");
            UiKit.Label(ct, 20, 196, pw - 40, 66, "Особенность: " + (def.Perk ?? ""), _t.SmallSize,
                _t.TextDim, _t, TextAnchor.UpperLeft, "NodePerk");
            // Путь от базового класса до выбранного
            // Base ведёт к архетипу, а не к предыдущему классу: путь — по Next
            var chain = new List<string>();
            var rootCls = ClassData.Get(SkillTree.ArchetypeOf(def.Key));
            var mid = rootCls?.Next.Select(k => ClassData.Get(k))
                .FirstOrDefault(c => c != null && Array.IndexOf(c.Next, def.Key) >= 0);
            if (rootCls != null && rootCls.Key != def.Key) chain.Add(rootCls.Name);
            if (mid != null && mid.Key != def.Key) chain.Add(mid.Name);
            chain.Add(def.Name);
            UiKit.Label(ct, 20, 264, pw - 40, 44, "Путь: " + string.Join(" → ", chain), _t.SmallSize,
                _t.TextDim, _t, TextAnchor.UpperLeft, "NodePath");
            int tierLevel = ClassData.ClassChangeLevels[
                Math.Min(p.ClassChanges, ClassData.ClassChangeLevels.Length - 1)];
            UiKit.Label(ct, 20, 312, pw - 40, 44,
                current ? "Это ваш текущий класс."
                : isOpen ? "Переход доступен."
                : $"Переход открывается на уровне {tierLevel} из предыдущего класса ветки.",
                _t.SmallSize, _t.TextDim, _t, TextAnchor.UpperLeft, "NodeCost");

            if (current)
            {
                var done = UiKit.Panel(parent, px, TreeTop + 446, pw, 52, _t, "NodeDone");
                done.GetComponent<Image>().color = UITheme.Shade(_t.Heal, 0.22f);
                var fr = done.transform.Find("Frame");
                for (int i = 0; i < fr.childCount; i++) fr.GetChild(i).GetComponent<Image>().color = _t.Heal;
                UiKit.Label(done.transform, 0, 0, pw, 52, "✓ ТЕКУЩИЙ КЛАСС", _t.H2Size, _t.Heal, _t,
                    TextAnchor.MiddleCenter, "DoneT");
            }
            else
            {
                var go = UiKit.WidgetButton(parent, px, TreeTop + 446, pw, 52,
                    isOpen ? "ПЕРЕЙТИ В ЭТОТ КЛАСС (ENTER)" : "ПЕРЕХОД ЗАКРЫТ",
                    _t.SmallSize + 1, _t);
                go.interactable = isOpen;
                string captured = def.Key;
                go.onClick.AddListener(() => _promoteCmd = "promote:" + captured);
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
        private static readonly System.Collections.Generic.Dictionary<string, Sprite?> _classSpriteCache = new();

        /// <summary>Спрайт класса из StreamingAssets/Sprites (тот же, что в мире):
        /// иконки умений — тёмные кружки, на карточке класса они не читаются.</summary>
        private static Sprite? LoadClassSprite(string classKey)
        {
            if (_classSpriteCache.TryGetValue(classKey, out var cached)) return cached;
            Sprite? sp = null;
            try
            {
                string path = System.IO.Path.Combine(Application.streamingAssetsPath,
                    "Sprites", classKey + ".png");
                if (System.IO.File.Exists(path))
                {
                    var tex = new Texture2D(2, 2, TextureFormat.RGBA32, false);
                    tex.filterMode = FilterMode.Point;
                    if (tex.LoadImage(System.IO.File.ReadAllBytes(path)))
                        sp = Sprite.Create(tex, new Rect(0, 0, tex.width, tex.height),
                            new Vector2(0.5f, 0.5f), tex.width);
                    else UnityEngine.Object.Destroy(tex);
                }
            }
            catch (System.Exception) { sp = null; }
            _classSpriteCache[classKey] = sp;
            return sp;
        }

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
            "df_stat" => "DEF",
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
