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
            string sig = $"{p.ClassKey}|{_game.SkillTab}|{p.SkillPoints}|{p.Level}|{p.LearnedNodes.Count}|" +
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
            HoverTip.Theme = _t;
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
        private Vector2 _size;                // размер карты (квадрат), центр — в TreeHubX
        private const string ClassSel = "class:";
        private const string ActiveSel = "active:";      // active:<класс>:<номер>

        private TreeViewport _vp = null!;
        private float _zoom;              // вид фрейма между перестройками
        private Vector2 _pan;
        private Text _zoomLabel = null!;
        private int _zoomPct = -1;

        // Радиальная раскладка (как в Path of Exile): корень в центре, каждый
        // ярус — своя окружность, сектор ребёнка пропорционален весу поддерева.
        // ── Раскладка по образцу Another RPG Mod (Terraria): единая паутина,
        //    где классы — обычные узлы между узлами навыков и характеристик:
        //    центр (Т1) → опорный навык → класс Т2 → ОБЩАЯ характеристика
        //    (одна на двух соседей-Т2) → класс Т3 → навык → навык/характеристика.
        //    Секторов столько, сколько классов Т2 у ветки. ──
        private const float RA = 160f, RE = 320f, RT = 480f;       // навык, характеристика, Т3
        private static readonly float[] ChainR = { 630f, 780f, 930f };
        private const float ChainStep = 17f;                        // шаг Т3 внутри сектора, град.
        private Vector2 _hub;
        private string? _planKey;
        private readonly Vector2[] _plan = new Vector2[18];        // смещение узла от центра

        /// <summary>Точка на луче: угол в градусах от «вверх» по часовой стрелке.</summary>
        private static Vector2 Pol(float deg, float r)
        {
            float a = deg * Mathf.Deg2Rad;
            return new Vector2(Mathf.Sin(a), -Mathf.Cos(a)) * r;
        }

        private static float SectorAngle(int i, int n) => n <= 1 ? 0f : 360f * i / n;
        private static float EdgeAngle(int i, int n) => n <= 1 ? 0f : 360f * (i + 0.5f) / n;
        private static int Tier2Count(List<ClassData.Def> ladder) => ladder.Count(c => c.Tier == 2);

        /// <summary>Угол класса Т3: наследники Т2 идут веером внутри сектора.</summary>
        private static float T3Angle(int sector, int index, int count, int n) =>
            SectorAngle(sector, n) + (index - (count - 1) / 2f) * ChainStep;

        private static Vector2 ClassCenter(List<ClassData.Def> ladder, ClassData.Def def)
        {
            int n = Tier2Count(ladder);
            if (def.Tier <= 1) return _hubStatic;
            var t2 = ladder.Where(c => c.Tier == 2).ToList();
            int si = t2.FindIndex(c => c.Key == def.Key);
            if (def.Tier == 2 && si >= 0) return _hubStatic + Pol(SectorAngle(si, n), RE);
            int pi = t2.FindIndex(c => Array.IndexOf(c.Next, def.Key) >= 0);
            if (pi < 0) return _hubStatic;
            int j = Array.IndexOf(t2[pi].Next, def.Key);
            return _hubStatic + Pol(T3Angle(pi, j, t2[pi].Next.Length, n), RT);
        }

        private static Vector2 _hubStatic;    // центр карты (ставится в BuildPlan)

        /// <summary>Класс, из которого переходят в def (Т1 → Т2 → Т3).</summary>
        private static ClassData.Def? FromClass(List<ClassData.Def> ladder, ClassData.Def def)
        {
            if (def.Tier == 2) return ladder.FirstOrDefault(c => c.Tier == 1);
            return ladder.FirstOrDefault(c => c.Tier == 2 && Array.IndexOf(c.Next, def.Key) >= 0);
        }

        private static int ClassDiameter(ClassData.Def def) =>
            def.Tier <= 1 ? 104 : def.Tier == 2 ? 92 : 80;

        /// <summary>План раскладки 18 узлов навыков под конкретную лестницу
        /// классов: опорные навыки и общие характеристики — ближние кольца,
        /// остальные узлы — цепочками за классами Т3 (чем дальше, тем выше уровень).</summary>
        private void BuildPlan(List<ClassData.Def> ladder)
        {
            string key = string.Join(",", ladder.Where(c => c.Tier == 2).Select(c => c.Next.Length));
            if (key == _planKey) return;
            _planKey = key;
            for (int i = 0; i < _plan.Length; i++) _plan[i] = Vector2.zero;

            var stats = new Queue<int>(Enumerable.Range(12, 6));
            var skills = new Queue<int>(Enumerable.Range(0, 12));
            var t2 = ladder.Where(c => c.Tier == 2).ToList();
            int n = t2.Count;
            float maxR = RA;
            if (n == 0)
            {
                // нет лестницы классов: узлы тремя кольцами по уровню
                for (int i = 0; i < 18; i++)
                {
                    float r = 170f + i / 6 * 150f;
                    _plan[i] = Pol(360f * (i % 6) / 6f + (i / 6) * 30f, r);
                    maxR = Mathf.Max(maxR, r);
                }
            }
            else
            {
                for (int i = 0; i < n && skills.Count > 0; i++)
                    _plan[skills.Dequeue()] = Pol(SectorAngle(i, n), RA);
                // общая характеристика — на «ребре» между соседними секторами
                int edges = n >= 2 ? n : 0;
                var edgeStat = new int[n];
                for (int i = 0; i < edges; i++)
                {
                    int pos = stats.Count > 0 ? stats.Dequeue() : skills.Dequeue();
                    edgeStat[i] = pos;
                    _plan[pos] = Pol(EdgeAngle(i, n), RE);
                }
                maxR = Mathf.Max(RA, edges > 0 ? RE : RA);
                // цепочки за каждым Т3
                var slots = new List<(int Sector, int Index, int Count)>();
                foreach (var (c, si) in t2.Select((c, i) => (c, i)))
                    for (int j = 0; j < c.Next.Length; j++) slots.Add((si, j, c.Next.Length));
                var rest = new Queue<int>(Enumerable.Range(0, 18).Where(i => _plan[i] == Vector2.zero));
                for (int ring = 0; ring < ChainR.Length && rest.Count > 0; ring++)
                    foreach (var (si, j, cnt) in slots)
                    {
                        if (rest.Count == 0) break;
                        _plan[rest.Dequeue()] = Pol(T3Angle(si, j, cnt, n), ChainR[ring]);
                        maxR = Mathf.Max(maxR, ChainR[ring]);
                    }
            }
            _extent = maxR + 110f;
            BuildActives(ladder);
        }

        /// <summary>Слоты активных навыков: у КАЖДОГО класса ветки — своя
        /// ветка (Т1 — между секторами, Т2 — внутрь к центру, Т3 — параллельно
        /// цепочке навыков). Если навык ещё не описан в данных, слот остаётся
        /// зарезервированным и займётся, когда навык добавят.</summary>
        private const int ActivesPerClass = 2;
        private const float ActiveD = 48f;
        private readonly List<(ClassData.Def Def, int Index, Vector2 Pos)> _actives = new();
        private string? _activesKey;

        private void BuildActives(List<ClassData.Def> ladder)
        {
            string key = string.Join(",", ladder.Select(c => c.Key + ":" + c.ActiveSkills.Count));
            if (key == _activesKey) return;
            _activesKey = key;
            _actives.Clear();
            var t2 = ladder.Where(c => c.Tier == 2).ToList();
            int n = t2.Count;
            if (ladder.Count > 0)
            {
                int rootSlots = Mathf.Max(ActivesPerClass, n);
                for (int i = 0; i < rootSlots; i++)
                    _actives.Add((ladder[0], i, Pol(n >= 2 ? EdgeAngle(i, n) : (i - (rootSlots - 1) / 2f) * 40f, RA)));
            }
            foreach (var c in ladder)
            {
                if (c.Tier == 2)
                {
                    int si = t2.IndexOf(c);
                    for (int k = 0; k < ActivesPerClass; k++)
                        _actives.Add((c, k, Pol(SectorAngle(si, n) + (k == 0 ? 22f : -22f), 215f)));
                }
                else if (c.Tier >= 3)
                {
                    var par = t2.FirstOrDefault(x => Array.IndexOf(x.Next, c.Key) >= 0);
                    if (par == null) continue;
                    float ang = T3Angle(t2.IndexOf(par), Array.IndexOf(par.Next, c.Key), par.Next.Length, n) + 9f;
                    for (int k = 0; k < ActivesPerClass; k++)
                        _actives.Add((c, k, Pol(ang, RT + 120f + 90f * k)));
                }
            }
            foreach (var a in _actives)
                _extent = Mathf.Max(_extent, a.Pos.magnitude + 110f);
        }

        private Vector2 ActivePos(ClassData.Def def, int index)
        {
            foreach (var a in _actives)
                if (a.Def == def && a.Index == index) return _hub + a.Pos;
            return ClassCenter(Ladder(_game.Player), def);
        }

        private float _extent = 800f;

        private Vector2 NodeCenter(int position) => _hub + _plan[position];
        private int NodeDiameter(int position) => position < 12 &&
            _plan[position].magnitude <= RA + 1f ? 62 : 54;

        private int EdgeStat(int i, int n)
        {
            // позиция узла-характеристики на ребре i (между секторами i и i+1)
            for (int pos = 12; pos < 18; pos++)
                if (_plan[pos] == Pol(EdgeAngle(i, n), RE)) return pos;
            return -1;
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

            // План раскладки и размер карты зависят от лестницы классов
            BuildPlan(Ladder(p));
            _size = new Vector2(_extent * 2f, _extent * 2f);
            _hub = new Vector2(_extent, _extent);
            _hubStatic = _hub;
            var content = UiKit.Node("TreeContent", area.transform);
            UiKit.RegisterSize(content.transform, _size);
            var map = UiKit.Solid(content.transform, 0, 0, (int)_size.x, (int)_size.y,
                UITheme.Shade(_t.PanelDark, 1.3f), "MapBg");
            map.GetComponent<Image>().raycastTarget = false;

            var vp = area.AddComponent<TreeViewport>();
            vp.Setup((RectTransform)content.transform, new Vector2(TreeW, TreeH),
                _size);
            _vp = vp;
            _zoomPct = -1;
            if (_zoom <= 0f)
                // первый показ: верх карты (дерево навыков) в читаемом масштабе;
                // вся карта целиком — кнопка «ВСЯ КАРТА»
                // первый показ: вся карта, если она читаема, иначе центр крупнее
                if (Mathf.Min(TreeW / _size.x, TreeH / _size.y) >= 0.55f) vp.FitAll();
                else vp.SetView(0.8f, new Vector2(0f, -10000f));
            else vp.SetView(_zoom, _pan);

            // Выбранный узел по умолчанию — первый доступный
            if (_selNodeKey != null && !nodes.Any(n => n.Key == _selNodeKey)
                && !_selNodeKey.StartsWith(ClassSel) && !_selNodeKey.StartsWith(ActiveSel))
                _selNodeKey = null;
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

            // ── Связи паутины (рисуются под узлами). Подложка даёт глубину,
            //    светлый ход — у изученных/пройденных участков ──
            var ladder = Ladder(p);
            var open = ClassData.AvailablePromotions(p);
            var t2 = ladder.Where(c => c.Tier == 2).ToList();
            var rootCls = ladder.Count > 0 ? ladder[0] : null;
            int sectors = t2.Count;
            bool Has(int position) => SkillTree.HasNode(p, nodes[position].Key);
            void Tie(Vector2 a, float da, Vector2 b, float db, bool lit)
            {
                var dir = (b - a).normalized;
                Vector2 from = a + dir * (da / 2f + 2f), to = b - dir * (db / 2f + 2f);
                Link(content.transform, from, to, UITheme.C(10, 9, 20, 0.9f), 9);
                Link(content.transform, from, to,
                    lit ? _t.LinkLearned : UITheme.C(96, 88, 138, 0.75f), lit ? 5 : 3);
            }
            // Центр (Т1) → опорный навык сектора
            for (int i = 0; i < sectors; i++)
            {
                int ap = -1;
                for (int pos = 0; pos < 18 && ap < 0; pos++)
                    if (_plan[pos] == Pol(SectorAngle(i, sectors), RA)) ap = pos;
                if (ap < 0) continue;
                if (rootCls != null)
                    Tie(_hub, ClassDiameter(rootCls), NodeCenter(ap), NodeDiameter(ap), OnPath(p, rootCls.Key));
                // опорный навык → класс Т2 этого сектора
                if (rootCls != null)
                    Tie(NodeCenter(ap), NodeDiameter(ap), ClassCenter(ladder, t2[i]), ClassDiameter(t2[i]), Has(ap));
            }
            // Т2 → общая характеристика на рёбрах → Т3; за Т3 — цепочки навыков
            for (int i = 0; i < sectors; i++)
            {
                var c2 = t2[i];
                Vector2 cc = ClassCenter(ladder, c2);
                int plus = EdgeStat(i, sectors), minus = EdgeStat((i + sectors - 1) % sectors, sectors);
                if (sectors >= 2)
                {
                    Tie(cc, ClassDiameter(c2), NodeCenter(plus), NodeDiameter(plus), OnPath(p, c2.Key));
                    Tie(cc, ClassDiameter(c2), NodeCenter(minus), NodeDiameter(minus), OnPath(p, c2.Key));
                }
                for (int j = 0; j < c2.Next.Length; j++)
                {
                    var c3 = ClassData.Get(c2.Next[j]);
                    if (c3 == null) continue;
                    Vector2 tc = ClassCenter(ladder, c3);
                    // сторона веера Т3: ближе к какому ребру — от того и связь
                    float off = j - (c2.Next.Length - 1) / 2f;
                    if (sectors >= 2)
                    {
                        if (off >= 0f)
                            Tie(NodeCenter(plus), NodeDiameter(plus), tc, ClassDiameter(c3), Has(plus));
                        if (off <= 0f)
                            Tie(NodeCenter(minus), NodeDiameter(minus), tc, ClassDiameter(c3), Has(minus));
                    }
                    else
                        Tie(cc, ClassDiameter(c2), tc, ClassDiameter(c3), OnPath(p, c2.Key));
                    // цепочка за Т3 по лучу
                    float ang = T3Angle(i, j, c2.Next.Length, sectors);
                    Vector2 prev = tc; float prevD = ClassDiameter(c3); bool prevLit = OnPath(p, c3.Key);
                    foreach (float r in ChainR)
                    {
                        int cp = -1;
                        for (int pos = 0; pos < 18 && cp < 0; pos++)
                            if (_plan[pos] == Pol(ang, r)) cp = pos;
                        if (cp < 0) continue;
                        Tie(prev, prevD, NodeCenter(cp), NodeDiameter(cp), prevLit);
                        prev = NodeCenter(cp); prevD = NodeDiameter(cp); prevLit = Has(cp);
                    }
                }
            }
            // Ветки активных навыков: класс → свой навык (у Т3 второй — за первым)
            foreach (var (def, index, apos) in _actives)
            {
                bool chain = def.Tier >= 3 && index > 0;
                Vector2 from = chain ? ActivePos(def, index - 1) : ClassCenter(ladder, def);
                Tie(from, chain ? ActiveD : ClassDiameter(def), _hub + apos, ActiveD, OnPath(p, def.Key));
            }
            foreach (var node in nodes)
                DrawNode(content.transform, p, node, NodeCenter(node.Position));
            foreach (var def in ladder)
                DrawClassNode(content.transform, p, def, ClassCenter(ladder, def),
                    def.Tier <= 1, open);
            foreach (var (def, index, apos) in _actives)
                DrawActiveNode(content.transform, p, def, index, _hub + apos);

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
            rt.anchoredPosition = new Vector2(mid.x - _size.x / 2f, _size.y / 2f - mid.y);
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

            var icon = LoadNodeIcon(node);
            var shape = UiKit.Node("Shape", null);
            UiKit.Place(shape, holder.transform, pad, pad, d, d);
            var img = shape.AddComponent<Image>();
            // Узел навыка — круглая «медаль» с иконкой эффекта; состояние показывают
            // внешнее кольцо и бейдж. Без иконки — круг с глифом.
            img.sprite = UiKit.Circle(fill, border, 3, d);
            img.raycastTarget = true;
            Ring(holder.transform, mid, d / 2f + 1f, border, learned || open ? 3 : 2);
            if (icon != null)
            {
                int isz = d - 12;
                var iconGo = UiKit.Node("Icon", null);
                UiKit.Place(iconGo, shape.transform, 6, 6, isz, isz);
                var ii = iconGo.AddComponent<Image>();
                ii.sprite = icon;
                ii.preserveAspect = true;
                ii.color = blocked ? new Color(0.5f, 0.48f, 0.56f) : Color.white;
                ii.raycastTarget = false;
            }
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

            var tip = holder.AddComponent<HoverTip>();
            tip.Title = blocked ? new string('?', 3) : node.Name;
            tip.Accent = learned ? _t.HexLearnedBorder : open ? _t.HexAvailBorder : _t.TextMuted;
            tip.Body = blocked ? $"Требуется уровень персонажа {node.Level}"
                : Lines(node.Desc, EffectLine(node),
                  learned ? "Изучено" : canLearn ? "Цена: 1 очко навыка" : "Нужно очко навыка");
        }

        /// <summary>Строки подсказки: пустые (нет описания у узла) пропускаются.</summary>
        private static string Lines(params string?[] parts) =>
            string.Join("\n", parts.Where(x => !string.IsNullOrEmpty(x)));

        /// <summary>Строка эффектов узла для карточки и подсказки.</summary>
        private static string EffectLine(SkillTree.Node node) =>
            node.Effects != null && node.Effects.Count > 0
                ? string.Join("   ", node.Effects.Select(e => $"{EffectName(e.Key)} +" +
                    (e.Value < 0.5 ? $"{Mathf.RoundToInt((float)(e.Value * 100))}%" : e.Value)))
                : node.Perk ?? "";

        /// <summary>Один класс на тир: тир уже пройден (или его класс выбран
        /// другим путём) — аналоги этого тира закрыты навсегда.</summary>
        private static bool RuledOut(Player p, ClassData.Def def, bool current, bool passed, bool isOpen)
        {
            if (current || passed || isOpen || def.Tier <= 1) return false;
            int curTier = ClassData.Get(p.ClassKey)?.Tier ?? 1;
            if (def.Tier <= curTier) return true;
            var up = FromClass(Ladder(p), def);
            return up != null && !OnPath(p, up.Key);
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
                : RuledOut(p, def, current, passed, isOpen) ? "Т" + def.Tier + " · выбор сделан"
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

            var tip = holder.AddComponent<HoverTip>();
            tip.Title = def.Name;
            tip.Accent = current || passed ? _t.HexLearnedBorder : isOpen ? _t.HexAvailBorder : _t.TextMuted;
            tip.Body = Lines(status, def.Desc);
        }

        private static string GlyphOfKind(string? kind) => kind switch
        {
            "heal" => "✚", "buff" => "▲", "debuff" => "▼", _ => "✦",
        };

        /// <summary>Узел активного навыка класса (или зарезервированный слот).</summary>
        private void DrawActiveNode(Transform parent, Player p, ClassData.Def def, int index, Vector2 pos)
        {
            bool own = p.ClassKey == def.Key;
            bool passed = !own && OnPath(p, def.Key);
            bool has = index < def.ActiveSkills.Count;
            var skill = has ? def.ActiveSkills[index] : null;
            bool selected = _selNodeKey == ActiveSel + def.Key + ":" + index;
            const int d = (int)ActiveD, pad = 12;

            Color border = own ? UITheme.C(216, 252, 246)
                : passed ? UITheme.C(120, 170, 166) : UITheme.C(78, 72, 106);
            Color fill = own ? UITheme.C(60, 124, 118) : UITheme.C(27, 25, 42);
            Color ink = own ? Color.white : UITheme.C(106, 100, 136);

            var holder = UiKit.Node("Active_" + def.Key + "_" + index, null);
            UiKit.Place(holder, parent, Mathf.RoundToInt(pos.x - d / 2 - pad),
                Mathf.RoundToInt(pos.y - d / 2 - pad), d + pad * 2, d + pad * 2);
            var mid = new Vector2(d / 2f + pad, d / 2f + pad);
            if (selected)
                Ring(holder.transform, mid, d / 2f + 7f, _t.BtnSelHiLine, 3);

            var shape = UiKit.Node("Shape", null);
            UiKit.Place(shape, holder.transform, pad, pad, d, d);
            var img = shape.AddComponent<Image>();
            img.sprite = UiKit.Circle(fill, def.Color.U(), 3, d);     // обод цвета класса
            img.raycastTarget = true;
            Ring(holder.transform, mid, d / 2f + 1f, border, own || passed ? 2 : 1);
            var aicon = LoadActiveIcon(skill);
            if (aicon != null)
            {
                int isz = d - 10;
                var iconGo = UiKit.Node("Icon", null);
                UiKit.Place(iconGo, shape.transform, 5, 5, isz, isz);
                var ii = iconGo.AddComponent<Image>();
                ii.sprite = aicon;
                ii.preserveAspect = true;
                ii.raycastTarget = false;
            }
            if (aicon == null)
            {
                var glyph = UiKit.Label(shape.transform, 0, 0, d, d, GlyphOfKind(skill?.Kind), _t.H2Size,
                    ink, _t, TextAnchor.MiddleCenter, "Glyph");
                glyph.raycastTarget = false;
            }

            // бейдж: у навыка — стоимость маны, у слота — «…»
            const int bd = 20;
            var badge = UiKit.Node("Badge", null);
            UiKit.Place(badge, holder.transform, pad + d - bd + 5, pad + d - bd + 5, bd, bd);
            var bi = badge.AddComponent<Image>();
            bi.sprite = UiKit.Circle(has ? UITheme.C(74, 112, 206) : UITheme.C(70, 66, 92),
                UITheme.C(226, 236, 230), 2, bd);
            bi.raycastTarget = false;
            UiKit.Label(badge.transform, 0, 0, bd, bd, has ? skill!.Mana.ToString() : "…",
                _t.TinySize - 1, Color.white, _t, TextAnchor.MiddleCenter, "BadgeT")
                .raycastTarget = false;

            string name = has ? skill!.Name : "Навык класса";
            string note = !has ? "появится позже"
                : own ? "мана " + skill!.Mana + " · кд " + skill.Cooldown + " с"
                : "класс: " + def.Name;
            var nameL = UiKit.Label(holder.transform, -76, d + pad * 2 - 6, d + 152, 20, name,
                _t.TinySize + 1, own ? _t.Text : _t.TextDim, _t, TextAnchor.MiddleCenter, "NodeName");
            nameL.raycastTarget = false;
            var noteL = UiKit.Label(holder.transform, -76, d + pad * 2 + 14, d + 152, 18, note,
                _t.TinySize, own ? _t.HexAvailBorder : _t.TextMuted, _t, TextAnchor.MiddleCenter, "NodeStatus");
            noteL.raycastTarget = false;

            string captured = ActiveSel + def.Key + ":" + index;
            var btn = shape.AddComponent<Button>();
            btn.targetGraphic = img;
            btn.onClick.AddListener(() => { if (!JustDragged) _selNodeKey = captured; });

            var tip = holder.AddComponent<HoverTip>();
            tip.Title = name;
            tip.Accent = own ? _t.HexAvailBorder : _t.TextMuted;
            tip.Body = has
                ? Lines(skill!.Desc, "Мана: " + skill.Mana + " · Перезарядка: " + skill.Cooldown.ToString("0.#") + " с",
                  own ? "Навык вашего класса" : "Доступен с получением класса «" + def.Name + "»")
                : "Активный навык класса «" + def.Name + "» появится позже.";
        }

        /// <summary>Панель активного навыка класса (или зарезервированного слота).</summary>
        private void DrawActivePanel(Transform parent, Player p, ClassData.Def def, int index, int px, int pw)
        {
            bool has = index < def.ActiveSkills.Count;
            var skill = has ? def.ActiveSkills[index] : null;
            bool own = p.ClassKey == def.Key;

            UiKit.Label(parent, px, TreeTop + 10, pw, 26, "АКТИВНЫЙ НАВЫК", _t.H2Size, _t.Title, _t,
                TextAnchor.UpperLeft, "NodePanelTitle");
            var card = UiKit.Panel(parent, px, TreeTop + 46, pw, 330, _t, "ActiveCard");
            var ct = card.transform;
            var ig = UiKit.Node("IconImg", null);
            UiKit.Place(ig, ct, 20, 20, 72, 72);
            var ii = ig.AddComponent<Image>();
            ii.sprite = UiKit.Circle(own ? UITheme.C(60, 124, 118) : UITheme.C(27, 25, 42), def.Color.U(), 4, 72);
            ii.raycastTarget = false;
            var picon = LoadActiveIcon(skill);
            if (picon != null)
            {
                var pic = UiKit.Node("IconImg", null);
                UiKit.Place(pic, ig.transform, 6, 6, 60, 60);
                var pi = pic.AddComponent<Image>();
                pi.sprite = picon;
                pi.preserveAspect = true;
                pi.raycastTarget = false;
            }
            else
            {
                var gl = UiKit.Label(ig.transform, 0, 0, 72, 72, GlyphOfKind(skill?.Kind), _t.H2Size,
                    own ? Color.white : UITheme.C(106, 100, 136), _t, TextAnchor.MiddleCenter, "Glyph");
                gl.raycastTarget = false;
            }
            UiKit.Label(ct, 104, 22, pw - 124, 30, has ? skill!.Name : "Зарезервированный слот",
                _t.H2Size, _t.Title, _t, TextAnchor.UpperLeft, "NodeName");
            UiKit.Label(ct, 104, 56, pw - 124, 22, $"Класс: {def.Name} · Т{def.Tier}", _t.SmallSize,
                _t.TextDim, _t, TextAnchor.UpperLeft, "NodeBranch");
            UiKit.Separator(ct, 20, 100, pw - 40, _t);
            UiKit.Label(ct, 20, 110, pw - 40, 70, has ? skill!.Desc ?? "" : def.Perk ?? "", _t.SmallSize,
                _t.Text, _t, TextAnchor.UpperLeft, "NodeDesc");
            UiKit.Label(ct, 20, 186, pw - 40, 22,
                has ? $"Мана: {skill!.Mana}   Перезарядка: {skill.Cooldown:0.#} с   Вид: {skill.Kind}"
                    : "Навык этого класса ещё не добавлен.", _t.SmallSize, _t.Text, _t,
                TextAnchor.UpperLeft, "NodeFx");
            UiKit.Label(ct, 20, 214, pw - 40, 70,
                has ? "Активный навык прикрепляется на панель предметов (клавиша «skill») и срабатывает по своей клавише."
                    : "Слот уже занимает место в древе: когда навык добавят, он появится здесь.",
                _t.SmallSize, _t.TextDim, _t, TextAnchor.UpperLeft, "NodePerk");
            UiKit.Label(ct, 20, 290, pw - 40, 22, own ? "Это навык вашего класса." : "Доступен с получением класса.",
                _t.SmallSize, _t.TextDim, _t, TextAnchor.UpperLeft, "NodeCost");

            var state = UiKit.Panel(parent, px, TreeTop + 392, pw, 52, _t, "NodeDone");
            state.GetComponent<Image>().color = UITheme.Shade(own ? _t.Heal : _t.PanelDark, 0.22f);
            var fr = state.transform.Find("Frame");
            for (int i = 0; i < fr.childCount; i++)
                fr.GetChild(i).GetComponent<Image>().color = own ? _t.Heal : _t.PanelBorderDark;
            UiKit.Label(state.transform, 0, 0, pw, 52,
                has ? (own ? "✓ НАВЫК ДОСТУПЕН" : "ДОСТУПЕН С ПОЛУЧЕНИЕМ КЛАССА") : "В РАЗРАБОТКЕ",
                _t.SmallSize + 1, own ? _t.Heal : _t.TextDim, _t, TextAnchor.MiddleCenter, "DoneT");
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
            if (_selNodeKey != null && _selNodeKey.StartsWith(ActiveSel))
            {
                var parts = _selNodeKey.Substring(ActiveSel.Length).Split(':');
                var owner = ClassData.Get(parts[0]);
                if (owner != null && parts.Length > 1 && int.TryParse(parts[1], out int activeIdx))
                {
                    DrawActivePanel(parent, p, owner, activeIdx, px, pw);
                    return;
                }
            }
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
            var sp = LoadNodeIcon(node);
            var ig = UiKit.Node("IconImg", null);
            UiKit.Place(ig, ct, 20, 20, 84, 84);
            var ii = ig.AddComponent<Image>();
            ii.sprite = sp != null ? sp : UiKit.NodeArrow(
                learned ? UITheme.C(90, 220, 210) : UITheme.C(30, 96, 90), _t.PanelBorderDark);
            ii.preserveAspect = true;
            ii.raycastTarget = false;
            ii.color = blocked ? new Color(0.5f, 0.48f, 0.56f) : Color.white;
            UiKit.Label(ct, 124, 22, pw - 144, 30, node.Name, _t.H2Size, _t.Title, _t,
                TextAnchor.UpperLeft, "NodeName");
            UiKit.Label(ct, 124, 56, pw - 144, 22,
                $"Ветка: {ArchNameNominative(arch)} · уровень {node.Level}", _t.SmallSize,
                _t.TextDim, _t, TextAnchor.UpperLeft, "NodeBranch");
            UiKit.Separator(ct, 20, 92, pw - 40, _t);
            UiKit.Label(ct, 20, 102, pw - 40, 44, node.Desc ?? "", _t.SmallSize, _t.Text, _t,
                TextAnchor.UpperLeft, "NodeDesc");
            string effects = EffectLine(node);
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
                : isOpen ? "Переход доступен. Навыки предыдущих классов сохраняются."
                : RuledOut(p, def, current, false, isOpen)
                    ? "Этот тир уже занят другим классом: одновременно можно иметь только один класс тира."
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

        private static Sprite? LoadStreamingSprite(string dir, string name,
            System.Collections.Generic.Dictionary<string, Sprite?> cache)
        {
            if (cache.TryGetValue(name, out var cached)) return cached;
            Sprite? sp = null;
            try
            {
                string path = System.IO.Path.Combine(Application.streamingAssetsPath, dir, name + ".png");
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
            cache[name] = sp;
            return sp;
        }

        /// <summary>Спрайт класса из StreamingAssets/Sprites (тот же, что в мире):
        /// иконки умений — тёмные кружки, на карточке класса они не читаются.</summary>
        private static Sprite? LoadClassSprite(string classKey) =>
            LoadStreamingSprite("Sprites", classKey, _classSpriteCache);

        /// <summary>Ключ иконки узла навыков: по главному эффекту
        /// (StreamingAssets/SkillIcons/fx_&lt;эффект&gt;.png); без иконки — null.</summary>
        private static string? IconKey(SkillTree.Node node)
        {
            string key = node.Effects?.Keys.FirstOrDefault() ?? "";
            key = key switch
            {
                "df_stat" => "df", "rage" => "frenzy", "quest_gold" => "gold_pct", "quest_xp" => "xp_pct",
                "alchemy_xp" or "smithing_xp" or "engineering_xp" or "artisan" => "craft_xp",
                "plain_weapons" or "warrior" => "atk", "mage" => "mana", "rogue" => "dodge",
                _ => key,
            };
            return System.Array.IndexOf(IconEffects, key) >= 0 ? "fx_" + key : null;
        }

        private static readonly string[] IconEffects =
        {
            "atk", "df", "hp", "mana", "crit", "dodge", "lifesteal", "attack_speed", "move_speed",
            "gold_pct", "xp_pct", "craft_xp", "craft_quality", "str", "vit", "agi", "luk", "int",
            "thorns", "summon", "slow_hit", "frenzy", "fov", "extra_stats",
            "alchemy", "blacksmith", "magic_engineering",
        };

        private static Sprite? LoadNodeIcon(SkillTree.Node node)
        {
            string? key = IconKey(node);
            return key == null ? null : LoadStreamingSprite("SkillIcons", key, _iconCache);
        }

        /// <summary>Иконка активного навыка класса (StreamingAssets/SkillIcons/sk_&lt;ключ&gt;.png).</summary>
        private static Sprite? LoadActiveIcon(ClassData.ActiveSkill? skill) =>
            skill == null ? null : LoadStreamingSprite("SkillIcons", "sk_" + skill.Key, _iconCache);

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
