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
    /// Анимированный фон меню — точный порт render/menu_background.py:
    /// процедурный ландшафт (сид 20241114, ячейка 48px, сглаженный шум),
    /// вода/песок/трава/лесные кластеры/извилистая дорога/руины (палитра
    /// «Лунный культ» — холодный индиго),
    /// вертикальное затухание, 44 поднимающихся «лунных искры» (бирюза,
    /// цвет из темы), виньетка поверх.
    /// </summary>
    public class MenuBackdrop : MonoBehaviour
    {
        private float _t;
        private RectTransform[] _embers = null!;
        private Vector2[] _emberVel = null!;
        private UITheme _theme = null!;

        private static Texture2D? _landscape;

        public static MenuBackdrop Create(RectTransform parent, UITheme theme)
        {
            var go = new GameObject("Backdrop", typeof(RectTransform));
            var rt = (RectTransform)go.transform;
            rt.SetParent(parent, false);
            rt.anchorMin = Vector2.zero;
            rt.anchorMax = Vector2.one;
            rt.offsetMin = rt.offsetMax = Vector2.zero;
            var mb = go.AddComponent<MenuBackdrop>();
            mb._theme = theme;
            mb.Build(rt);
            return mb;
        }

        private void Build(RectTransform parent)
        {
            // ── Ландшафт (одна текстура, генерируется один раз) ──
            if (_landscape == null) _landscape = BuildLandscape();

            var land = new GameObject("Landscape", typeof(RectTransform))
                .AddComponent<Image>();
            land.transform.SetParent(parent, false);
            var lrt = (RectTransform)land.transform;
            lrt.anchorMin = Vector2.zero; lrt.anchorMax = Vector2.one;
            lrt.offsetMin = lrt.offsetMax = Vector2.zero;
            land.sprite = Sprite.Create(_landscape,
                new Rect(0, 0, _landscape.width, _landscape.height),
                Vector2.one * 0.5f, 100, 0, SpriteMeshType.FullRect);
            land.raycastTarget = false;

            // ── Вертикальное затухание (8,7,6) alpha 70→180 ──
            var fade = new GameObject("Fade", typeof(RectTransform)).AddComponent<Image>();
            fade.transform.SetParent(parent, false);
            var frt = (RectTransform)fade.transform;
            frt.anchorMin = Vector2.zero; frt.anchorMax = Vector2.one;
            frt.offsetMin = frt.offsetMax = Vector2.zero;
            var fadeSprite = Sprite.Create(VerticalFade(),
                new Rect(0, 0, 4, 64), Vector2.one * 0.5f, 100, 0,
                SpriteMeshType.FullRect);
            fade.sprite = fadeSprite;
            fade.type = Image.Type.Simple;
            fade.raycastTarget = false;

            // ── Затемнение (6,5,4,α70) ──
            var dim = new GameObject("Dim", typeof(RectTransform)).AddComponent<Image>();
            dim.transform.SetParent(parent, false);
            var drt = (RectTransform)dim.transform;
            drt.anchorMin = Vector2.zero; drt.anchorMax = Vector2.one;
            drt.offsetMin = drt.offsetMax = Vector2.zero;
            dim.color = UITheme.C(6, 5, 10, 70f / 255f);
            dim.raycastTarget = false;

            // ── Лунные искры (44 шт., бирюза из темы, поднимаются) ──
            int count = Mathf.Clamp(_theme.MenuEmbers, 0, 120);
            _embers = new RectTransform[count];
            _emberVel = new Vector2[count];
            for (int i = 0; i < count; i++)
            {
                var e = new GameObject("ember" + i, typeof(RectTransform)).AddComponent<Image>();
                e.transform.SetParent(parent, false);
                var ert = (RectTransform)e.transform;
                ert.anchorMin = ert.anchorMax = Vector2.zero;
                ert.sizeDelta = new Vector2(3, 3);
                e.color = _theme.MenuEmber;
                e.raycastTarget = false;
                ert.anchoredPosition = new Vector2(UnityEngine.Random.Range(0, 1920), UnityEngine.Random.Range(0, 1080));
                _embers[i] = ert;
                _emberVel[i] = new Vector2(UnityEngine.Random.Range(-8f, 8f), UnityEngine.Random.Range(22f, 55f));
            }

            // ── Виньетка (5,4,3) — 70-ступенчатый градиент ≈ alpha 0.45 по краям ──
            var vg = new GameObject("vignette", typeof(RectTransform)).AddComponent<Image>();
            vg.transform.SetParent(parent, false);
            var vrt = (RectTransform)vg.transform;
            vrt.anchorMin = Vector2.zero; vrt.anchorMax = Vector2.one;
            vrt.offsetMin = vrt.offsetMax = Vector2.zero;
            vg.sprite = UiKit.RadialGradient(256, 1.6f);
            vg.type = Image.Type.Simple;
            vg.color = UITheme.C(4, 4, 9, 0.38f);
            vg.raycastTarget = false;
        }

        // ── Процедурный ландшафт (menu_background.py, 1:1) ──

        private static Texture2D BuildLandscape()
        {
            int w = 320, h = 180;
            var rnd = new System.Random(20241114);
            var tex = new Texture2D(w, h, TextureFormat.RGBA32, false);
            var px = new Color32[w * h];

            // Плоский ночной фон «Лунного культа»: верх/середина/низ + зерно
            var top = UITheme.C(23, 22, 31);
            var mid = UITheme.C(28, 26, 38);
            var low = UITheme.C(19, 19, 28);
            var bot = UITheme.C(16, 16, 24);
            var reed = UITheme.C(13, 12, 19);
            var reedHi = UITheme.C(40, 37, 54);

            for (int y = 0; y < h; y++)
            {
                float sy = 1f - y / (h - 1f); // 0 сверху, 1 снизу
                Color baseC;
                if (sy < 0.55f) baseC = Color.Lerp(top, mid, sy / 0.55f);
                else if (sy < 0.8f) baseC = Color.Lerp(mid, low, (sy - 0.55f) / 0.25f);
                else baseC = Color.Lerp(low, bot, (sy - 0.8f) / 0.2f);
                for (int x = 0; x < w; x++)
                {
                    int g = rnd.Next(-2, 3);
                    px[y * w + x] = new Color32(
                        (byte)Mathf.Clamp(baseC.r * 255 + g, 0, 255),
                        (byte)Mathf.Clamp(baseC.g * 255 + g, 0, 255),
                        (byte)Mathf.Clamp(baseC.b * 255 + g, 0, 255), 255);
                }
            }

            // Тонкие «камыши» над нижней тёмной полосой (макет 01)
            for (int i = 0; i < 46; i++)
            {
                int x = 2 + i * 7 + rnd.Next(-2, 3);
                if (x < 0 || x >= w) continue;
                int baseY = 34 + rnd.Next(-6, 7); // sy ≈ 0.79
                int hh = 26 + rnd.Next(0, 34);
                for (int y = baseY; y < baseY + hh && y < h; y++)
                {
                    int t = y - baseY;
                    if (t > hh * 0.85f && rnd.Next(0, 2) == 0) continue; // рваный кончик
                    px[y * w + x] = reed;
                    if (x + 1 < w && rnd.Next(0, 3) == 0) px[y * w + x + 1] = reed;
                }
                if (baseY + hh < h) px[(baseY + hh) * w + x] = reedHi;
            }

            tex.SetPixels32(px);
            tex.Apply();
            tex.filterMode = FilterMode.Bilinear;
            return tex;
        }

        private static Texture2D? _vFade;

        private static Texture2D VerticalFade()
        {
            if (_vFade != null) return _vFade;
            var tex = new Texture2D(4, 64, TextureFormat.RGBA32, false);
            for (int y = 0; y < 64; y++)
            {
                // верх прозрачно → низ непрозрачно (alpha 70→180 из 255)
                float k = 1f - y / 63f;
                byte a = (byte)Mathf.RoundToInt(35f + (120f - 35f) * k);
                for (int x = 0; x < 4; x++)
                    tex.SetPixel(x, y, new Color32(8, 7, 12, a));
            }
            tex.Apply();
            tex.filterMode = FilterMode.Bilinear;
            _vFade = tex;
            return tex;
        }

        private static float Lerp(float a, float b, float t) => a + (b - a) * t;

        private void Update()
        {
            _t += Time.deltaTime;
            if (_embers == null) return;
            for (int i = 0; i < _embers.Length; i++)
            {
                var e = _embers[i];
                var p = e.anchoredPosition + _emberVel[i] * Time.deltaTime;
                // лёгкое синусоидальное покачивание как в python
                p.x += Mathf.Sin(_t * 2f + i) * 6f * Time.deltaTime;
                if (p.y > 1120) p.y = -20;
                if (p.x < -20) p.x = 1940;
                if (p.x > 1940) p.x = -20;
                e.anchoredPosition = p;
            }
        }
    }
}
