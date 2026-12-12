using UnityEngine;
    using UnityEngine.UI;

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
    /// Конструктор uGUI-виджетов по теме. Все панели/кнопки/бары игры
    /// создаются здесь — единый источник стиля, ВСЕ цвета из UITheme
    /// (точная копия палитры python-final). Виджеты — обычные GameObject'ы
    /// с Image/Text: их можно править в инспекторе Unity в Play Mode
    /// и генерировать в префабы (Editor → Aethelgard → Generate UI Prefabs).
    /// </summary>
    public static class UiKit
    {
        private static Font? _font;
        private static Font? _fontHead;
        private static Font? _fontBody;
        private static bool _headTried, _bodyTried;

        /// <summary>
        /// Пиксельные шрифты «Лунного культа» из Resources/Fonts:
        /// Press Start 2P для заголовков, Pixelify Sans для текста.
        /// Если ассеты не найдены — откат на Consolas из архива.
        /// </summary>
        private static Font? LoadBundled(string name)
        {
            try { return UnityEngine.Resources.Load<Font>("Fonts/" + name); }
            catch { return null; }
        }

        public static Font GetFont(UITheme t, int size = 18)
        {
            if (size >= 30)
            {
                if (!_headTried)
                {
                    _fontHead = LoadBundled("PressStart2P");
                    _headTried = true;
                }
                if (_fontHead != null) return _fontHead;
            }

            if (!_bodyTried)
            {
                _fontBody = LoadBundled("PixelifySans");
                _bodyTried = true;
            }
            if (_fontBody != null) return _fontBody;

            if (_font == null)
                _font = UnityEngine.Font.CreateDynamicFontFromOSFont(t.FontName, 20);
            return _font;
        }

        // ── Процедурные спрайты (кэш) ──

        private static readonly Dictionary<string, Sprite> _sprites = new();

        /// <summary>
        /// Вертикальный градиент для кнопок (base_renderer.py): белый верх,
        /// затемнение к низу — итоговые цвета задаются Image.color (верхним
        /// цветом градиента), низ автоматически темнее (24/44 ≈ 0.545).
        /// </summary>
        public static Sprite BtnGradient()
        {
            if (_sprites.TryGetValue("btnGrad", out var s) && s != null) return s;
            var tex = new Texture2D(4, 64, TextureFormat.RGBA32, false);
            tex.filterMode = FilterMode.Bilinear;
            for (int y = 0; y < 64; y++)
            {
                float k = y / 63f; // верх = 1 (светлее), низ = 0 (темнее)
                byte v = (byte)Mathf.RoundToInt(255f * (0.90f + 0.10f * k));
                for (int x = 0; x < 4; x++)
                    tex.SetPixel(x, y, new Color32(v, v, v, 255));
            }
            tex.Apply();
            s = Sprite.Create(tex, new Rect(0, 0, 4, 64), Vector2.one * 0.5f, 100,
                0, SpriteMeshType.FullRect, Vector4.zero);
            _sprites["btnGrad"] = s;
            return s;
        }

        /// <summary>
        /// Треугольная «стрелка-курсор» меню (▶): белый спрайт 14×14
        /// (макет 01), заливается цветом через Image.color.
        /// </summary>
        public static Sprite PlayTriangle()
        {
            if (_sprites.TryGetValue("playTri", out var s) && s != null) return s;
            const int w = 14, h = 14;
            var tex = new Texture2D(w, h, TextureFormat.RGBA32, false);
            int half = (h - 1) / 2;
            for (int y = 0; y < h; y++)
            {
                int d = Mathf.Abs(y - half);
                int rowW = Mathf.Max(2, Mathf.RoundToInt(w - d * 1.6f));
                for (int x = 0; x < w; x++)
                    tex.SetPixel(x, y, x < rowW
                        ? new Color32(255, 255, 255, 255)
                        : new Color32(255, 255, 255, 0));
            }
            tex.Apply();
            tex.filterMode = FilterMode.Point;
            s = Sprite.Create(tex, new Rect(0, 0, w, h), Vector2.one * 0.5f, 100,
                0, SpriteMeshType.FullRect, Vector4.zero);
            _sprites["playTri"] = s;
            return s;
        }

        /// <summary>
        /// Круглый радиальный градиент (тьма с «дырой», ореолы факелов):
        /// альфа = a·(r/half)^pow от края к центру.
        /// </summary>
        public static Sprite RadialGradient(int size, float pow)
        {
            string key = $"radial{size}_{pow}";
            if (_sprites.TryGetValue(key, out var s) && s != null) return s; // Unity-null: уничтоженный в прошлом Play
            var tex = new Texture2D(size, size, TextureFormat.RGBA32, false);
            tex.filterMode = FilterMode.Bilinear;
            float half = size / 2f;
            var px = new Color32[size * size];
            for (int y = 0; y < size; y++)
                for (int x = 0; x < size; x++)
                {
                    float dx = (x + 0.5f - half) / half, dy = (y + 0.5f - half) / half;
                    float r = Mathf.Sqrt(dx * dx + dy * dy);
                    float a = Mathf.Clamp01(Mathf.Pow(Mathf.Clamp01(r), pow));
                    px[y * size + x] = new Color32(255, 255, 255,
                        (byte)Mathf.RoundToInt(a * 255f));
                }
            tex.SetPixels32(px);
            tex.Apply();
            s = Sprite.Create(tex, new Rect(0, 0, size, size), Vector2.one * 0.5f, 100,
                0, SpriteMeshType.FullRect, Vector4.zero);
            _sprites[key] = s;
            return s;
        }

        /// <summary>
        /// Слой тьмы на ВЕСЬ экран: непрозрачный по краям, прозрачный круг
        /// радиуса inner (доля половины стороны) в центре. Раньше тьма была
        /// квадратом 1280px с дырой — на экране 1920 он читался как «чёрный
        /// квадрат по центру».
        /// </summary>
        public static Sprite Darkness(float inner)
        {
            inner = Mathf.Clamp(inner, 0.05f, 0.9f);
            string key = $"dark{Mathf.RoundToInt(inner * 100)}";
            if (_sprites.TryGetValue(key, out var s) && s != null) return s;
            const int size = 256;
            var tex = new Texture2D(size, size, TextureFormat.RGBA32, false);
            tex.filterMode = FilterMode.Bilinear;
            tex.wrapMode = TextureWrapMode.Clamp;
            var px = new Color32[size * size];
            float half = size / 2f;
            for (int y = 0; y < size; y++)
                for (int x = 0; x < size; x++)
                {
                    float dx = (x + 0.5f - half) / half, dy = (y + 0.5f - half) / half;
                    float t = Mathf.Clamp01((Mathf.Sqrt(dx * dx + dy * dy) - inner)
                        / Mathf.Max(0.05f, 0.96f - inner));
                    t = t * t * (3f - 2f * t); // smoothstep
                    px[y * size + x] = new Color32(255, 255, 255, (byte)Mathf.RoundToInt(t * 255f));
                }
            tex.SetPixels32(px);
            tex.Apply();
            s = Sprite.Create(tex, new Rect(0, 0, size, size), Vector2.one * 0.5f, 100,
                0, SpriteMeshType.FullRect, Vector4.zero);
            _sprites[key] = s;
            return s;
        }

        /// <summary>Узел дерева навыков — «стрелка»-пентагон (макет 06):
        /// прямоугольник с остриём вправо, рамка 4px. Цветы запекаются.</summary>
        public static Sprite NodeArrow(Color fill, Color border)
        {
            string key = $"arrow{(int)(fill.r * 255)}{(int)(fill.g * 255)}{(int)(fill.b * 255)}_" +
                $"{(int)(border.r * 255)}{(int)(border.g * 255)}{(int)(border.b * 255)}";
            if (_sprites.TryGetValue(key, out var s) && s != null) return s;
            const int w = 64, h = 76;
            var pts = new Vector2[] { new(8, 8), new(42, 8), new(60, 38), new(42, 68), new(8, 68) };
            var center = new Vector2(32, 38);
            var inner = new Vector2[pts.Length];
            for (int i = 0; i < pts.Length; i++) inner[i] = center + (pts[i] - center) * 0.82f;
            var tex = new Texture2D(w, h, TextureFormat.RGBA32, false);
            tex.filterMode = FilterMode.Point;
            var px = new Color32[w * h];
            var f = (Color32)fill; var b = (Color32)border; var none = new Color32(0, 0, 0, 0);
            for (int y = 0; y < h; y++)
                for (int x = 0; x < w; x++)
                {
                    var p = new Vector2(x + 0.5f, y + 0.5f);
                    px[(h - 1 - y) * w + x] = !Inside(p, pts) ? none
                        : Inside(p, inner) ? f : b;
                }
            tex.SetPixels32(px);
            tex.Apply();
            s = Sprite.Create(tex, new Rect(0, 0, w, h), Vector2.one * 0.5f, 100,
                0, SpriteMeshType.FullRect, Vector4.zero);
            _sprites[key] = s;
            return s;
        }

        private static bool Inside(Vector2 p, Vector2[] poly)
        {
            bool sign = false;
            for (int i = 0; i < poly.Length; i++)
            {
                var a = poly[i];
                var b = poly[(i + 1) % poly.Length];
                float cross = (b.x - a.x) * (p.y - a.y) - (b.y - a.y) * (p.x - a.x);
                if (i == 0) sign = cross > 0f;
                else if ((cross > 0f) != sign) return false;
            }
            return true;
        }

        /// <summary>Круг заданного диаметра (px) с рамкой и бликом сверху-слева —
        /// узел дерева навыков, бейдж. Печётся в точном размере: при ином
        /// масштабе пиксели «плывут».</summary>
        public static Sprite Circle(Color fill, Color border, int borderPx, int size = 64)
        {
            borderPx = Mathf.Max(1, borderPx);
            size = Mathf.Max(8, size);
            string key = $"circ{size}_{borderPx}_{(int)(fill.r * 255)}{(int)(fill.g * 255)}" +
                $"{(int)(fill.b * 255)}{(int)(fill.a * 255)}_{(int)(border.r * 255)}" +
                $"{(int)(border.g * 255)}{(int)(border.b * 255)}";
            if (_sprites.TryGetValue(key, out var s) && s != null) return s;
            var tex = new Texture2D(size, size, TextureFormat.RGBA32, false);
            tex.filterMode = FilterMode.Point;
            var px = new Color32[size * size];
            float half = size / 2f;
            var f = (Color32)fill;
            var b = (Color32)border;
            var hi = new Color32((byte)Mathf.Min(255f, fill.r * 255f * 1.18f + 10f),
                (byte)Mathf.Min(255f, fill.g * 255f * 1.18f + 10f),
                (byte)Mathf.Min(255f, fill.b * 255f * 1.18f + 10f), f.a);
            var none = new Color32(0, 0, 0, 0);
            for (int y = 0; y < size; y++)
                for (int x = 0; x < size; x++)
                {
                    float dx = x + 0.5f - half, dy = y + 0.5f - half;
                    float dist = Mathf.Sqrt(dx * dx + dy * dy);
                    px[(size - 1 - y) * size + x] = dist > half - 0.4f ? none
                        : dist > half - borderPx ? b
                        : dist > half - borderPx - 2f && dx + dy < 0f ? hi
                        : f;
                }
            tex.SetPixels32(px);
            tex.Apply();
            s = Sprite.Create(tex, new Rect(0, 0, size, size), Vector2.one * 0.5f, 100,
                0, SpriteMeshType.FullRect, Vector4.zero);
            _sprites[key] = s;
            return s;
        }

        /// <summary>Гексагон (pointy-top) с рамкой — узел дерева навыков.</summary>
        public static Sprite Hex(float radius, int border, Color fill, Color borderColor,
            Color? outer = null)
        {
            string key = $"hex{radius}_{border}_{(int)(fill.r*255)}{(int)(fill.g*255)}" +
                $"{(int)(fill.b*255)}_{(int)(borderColor.r*255)}{(int)(borderColor.g*255)}" +
                $"{(int)(borderColor.b*255)}_{outer != null}";
            if (_sprites.TryGetValue(key, out var s) && s != null) return s; // Unity-null: уничтоженный в прошлом Play
            int pad = 6;
            int size = Mathf.CeilToInt(radius * 2) + pad * 2;
            var tex = new Texture2D(size, size, TextureFormat.RGBA32, false);
            tex.filterMode = FilterMode.Bilinear;
            float cx = size / 2f, cy = size / 2f;
            var px = new Color32[size * size];
            var corners = new (float, float)[6];
            for (int i = 0; i < 6; i++)
            {
                float ang = Mathf.PI / 180f * (60f * i + 90f);
                corners[i] = (Mathf.Cos(ang), Mathf.Sin(ang));
            }
            float Inside(float x, float y, float rr)
            {
                // полуплоскости по 6 рёбрам
                float min = 1f;
                for (int i = 0; i < 6; i++)
                {
                    var (x1, y1) = corners[i];
                    var (x2, y2) = corners[(i + 1) % 6];
                    float ex = x2 - x1, ey = y2 - y1;
                    float len = Mathf.Sqrt(ex * ex + ey * ey);
                    float d = ((x - cx - x1 * rr) * ey - (y - cy - y1 * rr) * ex) / len;
                    min = Mathf.Min(min, d / 2f + 0.5f); // 0.5 на ребре, внутри >0.5
                }
                return min;
            }
            for (int y = 0; y < size; y++)
                for (int x = 0; x < size; x++)
                {
                    float fx = x + 0.5f - cx, fy = y + 0.5f - cy;
                    float dist = Mathf.Sqrt(fx * fx + fy * fy);
                    Color32 c;
                    if (outer != null && dist <= radius + pad - 2 &&
                        Inside(x, y, radius + pad - 2) > 0.5f)
                        c = outer.Value;
                    else if (dist <= radius + border && Inside(x, y, radius + border) > 0.5f)
                        c = borderColor;
                    else if (dist <= radius && Inside(x, y, radius) > 0.5f)
                        c = fill;
                    else
                        c = new Color32(0, 0, 0, 0);
                    px[y * size + x] = c;
                }
            tex.SetPixels32(px);
            tex.Apply();
            s = Sprite.Create(tex, new Rect(0, 0, size, size), Vector2.one * 0.5f, 100,
                0, SpriteMeshType.FullRect, Vector4.zero);
            _sprites[key] = s;
            return s;
        }

        // ── Базовые элементы ──

        public static GameObject Node(string name, Transform parent)
        {
            var go = new GameObject(name, typeof(RectTransform));
            if (parent != null) go.transform.SetParent(parent, false);
            return go;
        }

        public static RectTransform Attach(GameObject go, Transform parent)
        {
            go.transform.SetParent(parent, false);
            var rt = go.GetComponent<RectTransform>();
            // По умолчанию контейнер растягивается на весь родитель:
            // дефолтный rect 100×100 ломал центрирование панелей.
            // (Place() переопределяет якоря для обычных детей.)
            rt.anchorMin = Vector2.zero;
            rt.anchorMax = Vector2.one;
            rt.offsetMin = Vector2.zero;
            rt.offsetMax = Vector2.zero;
            return rt;
        }

        public static RectTransform Rect(GameObject go, Transform parent,
            Vector2 anchorMin, Vector2 anchorMax, Vector2 offsetMin, Vector2 offsetMax)
        {
            var rt = Attach(go, parent);
            rt.anchorMin = anchorMin;
            rt.anchorMax = anchorMax;
            rt.offsetMin = offsetMin;
            rt.offsetMax = offsetMax;
            return rt;
        }

        /// <summary>
        /// Позиционировать по прямоугольнику в координатах РОДИТЕЛЯ
        /// (x,y — левый верхний угол, отсчёт сверху). Для корня канваса
        /// это дизайн-координаты 1920×1080.
        /// </summary>
        public static RectTransform Place(GameObject go, Transform parent,
            int x, int y, int w, int h)
        {
            var rt = Attach(go, parent);
            rt.anchorMin = rt.anchorMax = new Vector2(0.5f, 0.5f);
            var (pw, ph) = ParentSize(parent);
            rt.anchoredPosition = new Vector2(
                x + w / 2f - pw / 2f, ph / 2f - (y + h / 2f));
            rt.sizeDelta = new Vector2(w, h);
            _sizes[rt] = new Vector2(w, h);
            PruneSizes();
            return rt;
        }

        // Размеры, заданные через Place (rect может быть ещё не посчитан
        // на момент построения UI в Awake, поэтому храним сами).
        // Периодически чистим записи уничтоженных панелей, иначе утечка.
        private static readonly Dictionary<Transform, Vector2> _sizes = new();
        private static int _placeCalls;

        /// <summary>
        /// Явно задать размер контейнера для расчёта Place() (нужно в
        /// edit-mode: канвас там может быть 0×0, а не 1920×1080).
        /// </summary>
        public static void RegisterSize(Transform t, Vector2 size) => _sizes[t] = size;

        internal static (float, float) ParentSize(Transform p)
        {
            // 1) размер, заданный через Place/RegisterSize;
            // 2) ближайший зарегистрированный предок (edit-mode канвас);
            // 3) фактический rect; 4) дизайн 1920×1080.
            for (var t = p; t != null; t = t.parent)
                if (_sizes.TryGetValue(t, out var s)) return (s.x, s.y);
            if (p is RectTransform pr && pr.rect.width > 0)
                return (pr.rect.width, pr.rect.height);
            return (1920, 1080); // корень канваса (дизайн-разрешение)
        }

        /// <summary>Чистка записей уничтоженных Transform (раз в 256 вызовов).</summary>
        private static void PruneSizes()
        {
            if (++_placeCalls % 256 != 0) return;
            List<Transform>? dead = null;
            foreach (var kv in _sizes)
                if (kv.Key == null) (dead ??= new List<Transform>()).Add(kv.Key);
            if (dead != null)
                foreach (var t in dead) _sizes.Remove(t);
        }

        public static Image Img(GameObject go, Color c)
        {
            var img = go.AddComponent<Image>();
            img.color = c;
            img.type = Image.Type.Sliced;
            return img;
        }

        public static Image Solid(Transform parent, int x, int y, int w, int h, Color c, string name = "solid")
        {
            var go = Node(name, null);
            Place(go, parent, x, y, w, h);
            return Img(go, c);
        }

        // ── Панель «Этельгард Pixel»: тёмная внешняя рамка 2px + светлая
        //    внутренняя 1px (двойной пиксельный контур), угловые пиксели-акценты.
        //    Опциональная drop shadow сохранена для совместимости ассетов. ──

        public static GameObject Panel(Transform parent, int x, int y, int w, int h,
            UITheme t, string name = "Panel")
        {
            var go = Node(name, null);
            var rt = Place(go, parent, x, y, w, h);
            if (t.PanelShadow)
            {
                var shadow = Node("Shadow", rt);
                var srt = (RectTransform)shadow.transform;
                srt.anchorMin = Vector2.zero; srt.anchorMax = Vector2.one;
                srt.offsetMin = new Vector2(-3, -3);
                srt.offsetMax = new Vector2(3, 3);
                var si = Img(shadow, t.BtnShadow);
                si.raycastTarget = false;
                shadow.transform.SetAsFirstSibling();
            }
            Img(go, t.Panel);
            // Внешняя тёмная рамка (по самому краю панели)
            Frame(rt, t.PanelBorderDark, 2);
            // Внутренняя светлая рамка (с отступом 2) — «выбитый» пиксельный контур
            Frame(rt, t.PanelBorder, 1, 2);
            return go;
        }

        /// <summary>
        /// Полоса-заголовок панели «Этельгард Pixel»: тёмная подложка во всю
        /// ширину, текст-титул, тонкая линия снизу. Возвращает высоту шапки (40).
        /// </summary>
        public static int PanelHeader(Transform parent, int x, int y, int w, string title,
            UITheme t)
        {
            Solid(parent, x, y, w, 40, t.PanelHeader, "HeaderBg");
            Solid(parent, x, y + 40, w, 2, t.PanelBorderDark, "HeaderEdge");
            // Пиксельный титул по центру шапки (как на макетах 04–10)
            Label(parent, x, y, w, 40, title, 30, UITheme.C(99, 220, 211), t,
                TextAnchor.MiddleCenter, "HeaderText");
            return 40;
        }

        /// <summary>
        /// Угловые пиксели-акценты панели: по 2 пикселя золота в каждом углу
        /// (визуальная «заклёпка», фирменный приём стиля).
        /// </summary>
        public static void CornerStuds(RectTransform panel, UITheme t, int inset = 3)
        {
            var w = panel.rect.width > 1 ? (int)panel.rect.width : 0;
            var h = panel.rect.height > 1 ? (int)panel.rect.height : 0;
            if (w <= 0 || h <= 0) { RegisterSize(panel, new Vector2(1920, 1080)); return; }
            int s = 3;
            Solid(panel, inset, inset, s, s, t.Gold, "StudTL");
            Solid(panel, w - inset - s, inset, s, s, t.Gold, "StudTR");
            Solid(panel, inset, h - inset - s, s, s, t.Gold, "StudBL");
            Solid(panel, w - inset - s, h - inset - s, s, s, t.Gold, "StudBR");
        }

        /// <summary>Бронзовая рамка (4 полосы) вокруг RectTransform.</summary>
        public static GameObject Frame(RectTransform owner, Color c, int thickness,
            int inset = 0)
        {
            var frame = Node("Frame", owner);
            var frt = (RectTransform)frame.transform;
            frt.anchorMin = Vector2.zero;
            frt.anchorMax = Vector2.one;
            frt.offsetMin = new Vector2(inset, inset);
            frt.offsetMax = new Vector2(-inset, -inset);
            foreach (var (nm, amin, amax, omin, omax) in new[]
            {
                ("top", Vector2.zero, new Vector2(1, 0), new Vector2(0, -thickness), new Vector2(0, 0)),
                ("bottom", Vector2.zero, new Vector2(1, 0), new Vector2(0, 0), new Vector2(0, thickness)),
                ("left", Vector2.zero, new Vector2(0, 1), new Vector2(0, thickness), new Vector2(thickness, -thickness)),
                ("right", new Vector2(1, 0), new Vector2(1, 1), new Vector2(-thickness, thickness), Vector2.zero),
            })
            {
                var bar = Node(nm, frame.transform);
                var brt = (RectTransform)bar.transform;
                brt.anchorMin = amin; brt.anchorMax = amax;
                brt.offsetMin = omin; brt.offsetMax = omax;
                Img(bar, c);
            }
            return frame;
        }

        // ── Текст ──

        public static Text Label(Transform parent, int x, int y, int w, int h,
            string s, int size, Color c, UITheme t,
            TextAnchor align = TextAnchor.UpperLeft, string name = "Text")
        {
            var go = Node(name, null);
            Place(go, parent, x, y, w, h);
            var txt = go.AddComponent<Text>();
            txt.font = GetFont(t, size);
            txt.fontSize = size;
            txt.color = c;
            txt.alignment = align;
            txt.text = s;
            txt.supportRichText = true;
            txt.horizontalOverflow = HorizontalWrapMode.Wrap;
            txt.verticalOverflow = VerticalWrapMode.Overflow;
            return txt;
        }

        /// <summary>Заголовок-секция с линиями по бокам (Theme.section).</summary>
        public static void Section(Transform parent, int x, int y, int w, string s,
            int size, UITheme t)
        {
            var txt = Label(parent, x, y, w, size + 8, s, size, t.Section, t,
                TextAnchor.MiddleCenter, "Section");
            txt.gameObject.AddComponent<Shadow>();
            int lineW = w / 2 - s.Length * size / 2 - 16;
            if (lineW > 10)
            {
                Solid(parent, x, y + (size + 8) / 2, lineW, 1, t.PanelBorder, "SecLineL");
                Solid(parent, x + w - lineW, y + (size + 8) / 2, lineW, 1, t.PanelBorder, "SecLineR");
            }
        }

        /// <summary>Клавиша-кейкап (Theme.keycap): KEY_BG / KEY_BORDER / KEY_TEXT.</summary>
        public static GameObject Keycap(Transform parent, int x, int y, int w, int h,
            string s, int size, UITheme t)
        {
            var go = Node("Key_" + s, null);
            Place(go, parent, x, y, w, h);
            Img(go, t.KeyBg);
            Frame((RectTransform)go.transform, t.KeyBorder, 1);
            Label(go.transform, 0, 0, w, h, s, size, t.KeyText, t, TextAnchor.MiddleCenter);
            return go;
        }

        /// <summary>Строка подсказок внизу окна (по макетам): кейкап, подпись,
        /// отступ — и так по всем парам. Возвращает x конца строки.</summary>
        public static int KeyHints(Transform parent, int x, int y, int gap,
            (string Key, string Text)[] items, UITheme t)
        {
            const int h = 24;
            foreach (var (key, text) in items)
            {
                int kw = Mathf.Max(24, key.Length * (t.TinySize * 5 / 8) + 14);
                if (key.Length > 0) Keycap(parent, x, y, kw, h, key, t.TinySize, t);
                else kw = 0;
                int tw = text.Length * (t.TinySize * 5 / 8) + 6;
                if (text.Length > 0)
                {
                    var l = Label(parent, x + kw + 6, y, tw, h, text, t.TinySize, t.TextMuted, t,
                        TextAnchor.MiddleLeft, "Hint");
                    l.raycastTarget = false;
                }
                x += kw + (text.Length > 0 ? tw + 6 : 0) + gap;
            }
            return x;
        }

        /// <summary>Бейдж (Theme.badge): тёмно-золотой фон, золотой текст.</summary>
        public static GameObject Badge(Transform parent, int x, int y, int w, int h,
            string s, int size, UITheme t)
        {
            var go = Node("Badge_" + s, null);
            Place(go, parent, x, y, w, h);
            Img(go, UITheme.Shade(t.Gold, 0.24f));
            Label(go.transform, 0, 0, w, h, s, size, t.Gold, t, TextAnchor.MiddleCenter);
            return go;
        }

        /// <summary>Разделитель (Theme.divider) — тёмная + светлая линии.</summary>
        public static void Separator(Transform parent, int x, int y, int w, UITheme t)
        {
            Solid(parent, x, y, w, 1, t.PanelBorder, "SepDark");
            Solid(parent, x, y + 1, w, 1, UITheme.Shade(t.Gold, 0.55f), "SepHi");
        }

        // ── Кнопка (base_renderer.py, 1:1) ──

        /// <summary>
        /// Кнопка «Этельгард Pixel»: плоская «chunky» плашка (58,48,32) с тёмной
        /// рамкой 2px и нижней тёмной кромкой; выделенная — бронзовая плашка
        /// (110,86,32), золотая рамка (240,195,78), верхняя светлая линия и стрелка слева.
        /// </summary>
        public static Button WidgetButton(Transform parent, int x, int y, int w, int h,
            string label, int fontSize, UITheme t, bool menuArrow = false)
        {
            string up = label.ToUpperInvariant();
            var go = Node("Button_" + up, null);
            Place(go, parent, x, y, w, h);
            var grad = go.AddComponent<Image>();
            grad.sprite = BtnGradient();
            grad.type = Image.Type.Simple;
            grad.color = t.BtnNormalTop; // низ градиента даёт тёмную нижнюю кромку

            var frame = Frame((RectTransform)go.transform, t.BtnNormalBorder, 2);
            var hi = Solid(go.transform, 2, 2, w - 4, 1, new Color(0, 0, 0, 0), "HiLine");
            hi.raycastTarget = false;
            // Тёмно-бирюзовая нижняя кромка (как на макетах): ~9px у больших кнопок
            int edgeH = Mathf.Clamp(h / 6, 3, 9);
            var edge = Solid(go.transform, 2, h - 2 - edgeH, w - 4, edgeH,
                UITheme.C(30, 56, 58), "BottomEdge");
            edge.raycastTarget = false;

            // Стрелка-треугольник слева, внутри кнопки (макет 01), скрыта по умолчанию
            var arrowGo = Node("Arrow", null);
            Place(arrowGo, go.transform, 37, (h - 14) / 2, 14, 14);
            var arrowImg = arrowGo.AddComponent<Image>();
            arrowImg.sprite = PlayTriangle();
            arrowImg.color = t.BtnSelBorder;
            arrowImg.raycastTarget = false;
            arrowGo.SetActive(false);
            var arrow = (RectTransform)arrowGo.transform;

            // На макетах подпись меню выровнена по левому краю (x=79 от кромки),
            // а не по центру — так она совпадает у выбранного и обычных пунктов.
            var txt = menuArrow
                ? Label(go.transform, 79, 0, w - 87, h, up, fontSize,
                    t.BtnNormalText, t, TextAnchor.MiddleLeft)
                : Label(go.transform, 0, 0, w, h, up, fontSize,
                    t.BtnNormalText, t, TextAnchor.MiddleCenter);
            txt.fontStyle = FontStyle.Bold;
            txt.horizontalOverflow = HorizontalWrapMode.Overflow;
            txt.verticalOverflow = VerticalWrapMode.Overflow;
            txt.gameObject.AddComponent<Shadow>();

            var btn = go.AddComponent<Button>();
            var colors = btn.colors;
            colors.normalColor = Color.white;
            colors.highlightedColor = Color.white;
            colors.pressedColor = Color.white;
            colors.selectedColor = Color.white;
            colors.disabledColor = new Color(0.55f, 0.55f, 0.55f);
            colors.colorMultiplier = 1f;
            colors.fadeDuration = 0.05f;
            btn.targetGraphic = grad;
            btn.image = grad;

            // Скин кнопки: переключение градиент/рамка/стрелка при выборе
            var skin = go.AddComponent<MenuButtonSkin>();
            skin.Init(grad, frame.transform, hi.rectTransform, arrow,
                txt, t, menuArrow, null);
            return btn;
        }

        /// <summary>Визуально подсветить кнопку как выбранную клавиатурой.</summary>
        public static void SetKeyboardSelected(Button? btn, bool selected)
        {
            if (btn == null) return;
            var skin = btn.GetComponent<MenuButtonSkin>();
            if (skin != null) skin.SetSelected(selected);
        }

        // ── Кнопка закрытия модального окна (_base.py) ──

        public static Button CloseButton(Transform parent, int right, int top,
            System.Action onClick, UITheme t)
        {
            var go = Node("CloseButton", null);
            Place(go, parent, right - 34, top, 34, 34);
            Img(go, t.CloseBtnFill);
            Frame((RectTransform)go.transform, t.CloseBtnBorder, 1);
            var txt = Label(go.transform, 0, 0, 34, 34, "✕", t.BodySize, t.CloseBtnX, t,
                TextAnchor.MiddleCenter);
            txt.fontStyle = FontStyle.Bold;
            var btn = go.AddComponent<Button>();
            btn.onClick.AddListener(new UnityEngine.Events.UnityAction(onClick));
            btn.targetGraphic = go.GetComponent<Image>();
            btn.image = go.GetComponent<Image>();
            return btn;
        }

        // ── Бар состояния (Theme.bar) ──

        public static (GameObject root, Image fill, Text overlay) Bar(
            Transform parent, int x, int y, int w, int h, UITheme t, Color fillColor)
        {
            var go = Node("Bar", null);
            Place(go, parent, x, y, w, h);
            Img(go, t.PanelDark);
            Frame((RectTransform)go.transform, t.PanelBorderDark, 2);
            // Светлая внутренняя линия снизу — «выдавленный» жёлоб под заливкой
            var groove = Solid(go.transform, 1, h - 3, w - 2, 1, UITheme.Shade(t.PanelBorder, 0.5f), "Groove");
            groove.raycastTarget = false;

            var fillGo = Node("Fill", go.transform);
            var frt = (RectTransform)fillGo.transform;
            frt.anchorMin = Vector2.zero;
            frt.anchorMax = new Vector2(0f, 1f);
            frt.offsetMin = new Vector2(1, 1);
            frt.offsetMax = new Vector2(1, -1);
            var fill = fillGo.AddComponent<Image>();
            fill.color = fillColor;

            var overlay = Label(go.transform, 0, 0, w, h, "", t.SmallSize, t.Text, t,
                TextAnchor.MiddleCenter, "Overlay");
            return (go, fill, overlay);
        }

        // ── Слот предмета (_base.py: fill (32,28,22), border (78,66,48)) ──

        /// <summary>
        /// Слот предмета «Этельгард Pixel»: внешняя светлая рамка 1px,
        /// тёмная заливка, светлая линия сверху слева («вдавленный» объём).
        /// </summary>
        public static GameObject Slot(Transform parent, int x, int y, int size,
            UITheme t, string name = "Slot")
        {
            var go = Node(name, null);
            Place(go, parent, x, y, size, size);
            Img(go, t.SlotFill);
            Frame((RectTransform)go.transform, t.SlotBorderEmpty, 1);
            // Хайлайт: верхняя и левая светлые линии внутри слота
            var hi = Solid(go.transform, 1, 1, size - 2, 1, UITheme.Shade(t.PanelBorder, 0.6f), "Hi");
            hi.raycastTarget = false;
            var hiL = Solid(go.transform, 1, 1, 1, size - 2, UITheme.Shade(t.PanelBorder, 0.6f), "HiL");
            hiL.raycastTarget = false;
            return go;
        }

        // ── Затухание фона под модальными окнами (_base.py: (6,5,4,165)) ──

        public static Image Scrim(Transform parent, UITheme t, string name = "Scrim")
        {
            var go = Node(name, null);
            var rt = Attach(go, parent);
            rt.anchorMin = Vector2.zero;
            rt.anchorMax = Vector2.one;
            rt.offsetMin = rt.offsetMax = Vector2.zero;
            var img = Img(go, t.ModalDim);
            return img;
        }

        /// <summary>
        /// Фон-затемнение, созданный ОДИН РАЗ (модалки перестраиваются часто —
        /// каждый новый Scrim складывался слоями и прогрессивно затемнял экран).
        /// </summary>
        public static Image ScrimOnce(Transform parent, UITheme t, string name = "Scrim")
        {
            var old = parent.Find(name);
            if (old != null) return old.GetComponent<Image>();
            var img = Scrim(parent, t, name);
            img.transform.SetAsFirstSibling();
            return img;
        }
    }

    /// <summary>
    /// Скин кнопки python-final: переключение градиента, рамки, верхней линии
    /// и стрелки между обычным и выделенным состоянием.
    /// </summary>
    public class MenuButtonSkin : MonoBehaviour
    {
        private Image _grad = null!;
        private Transform _frame = null!;
        private RectTransform _hiLine = null!;
        private RectTransform _arrow = null!;
        private Text _txt = null!;
        private UITheme _t = null!;
        private bool _menuArrow;
        private System.Action<Button>? _onClick;
        private Vector2 _hiSize;

        public void Init(Image grad, Transform frame, RectTransform hiLine,
            RectTransform arrow, Text txt, UITheme t, bool menuArrow,
            System.Action<Button>? onClick)
        {
            _grad = grad; _frame = frame; _hiLine = hiLine; _arrow = arrow;
            _txt = txt; _t = t; _menuArrow = menuArrow; _onClick = onClick;
            _hiSize = hiLine != null ? hiLine.sizeDelta : Vector2.zero;
            SetSelected(false);
        }

        public void SetSelected(bool sel)
        {
            if (_grad == null) return;
            _grad.color = sel ? _t.BtnSelTop : _t.BtnNormalTop;
            bool gold = sel;
            for (int i = 0; i < _frame.childCount; i++)
            {
                var img = _frame.GetChild(i).GetComponent<Image>();
                if (img != null) img.color = gold ? _t.BtnSelBorder : _t.BtnNormalBorder;
            }
            if (_hiLine != null)
            {
                var hi = _hiLine.GetComponent<Image>();
                hi.color = sel ? _t.BtnSelHiLine : Color.clear;
                _hiLine.sizeDelta = new Vector2(
                    sel && _menuArrow ? _hiSize.x - 8 : _hiSize.x, _hiSize.y);
            }
            if (_arrow != null)
            {
                var arrowText = _arrow.GetComponent<Text>();
                if (arrowText != null) arrowText.color = _t.BtnSelBorder;
                var arrowImg = _arrow.GetComponent<Image>();
                if (arrowImg != null) arrowImg.color = _t.BtnSelBorder;
                _arrow.gameObject.SetActive(sel && _menuArrow);
            }
            if (_txt != null)
            {
                _txt.color = sel ? _t.BtnSelText : _t.BtnNormalText;
            }
        }
    }
}
