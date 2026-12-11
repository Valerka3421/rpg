using Aethelgard.Render;
    using UnityEngine;
    using UnityEngine.UI;

    namespace Aethelgard.UI
    {

    using System;
    using System.Collections.Generic;
    using Aethelgard.Data;
    /// <summary>
    /// Иконки предметов для uGUI — Unity-порт Render/ItemRenderer.cs (1:1):
    /// те же 9 категорий форм (weapon/armor/helmet/potion/food/resource/
    /// book/key/unknown), пропорции и цвета на базовой сетке 32×32,
    /// масштаб под размер иконки — ближайшим соседом. Приоритет — PNG-арт
    /// художника: `Resources/ItemIcons/{itemKey}.png` (рекоменд. 64×64,
    /// прозрачный фон); процедурная отрисовка — фолбэк. Спрайты кэшируются
    /// по itemKey+размер (с проверкой destroyed — паттерн UiKit._sprites).
    /// </summary>
    public static class ItemIcons
    {
        /// <summary>Базовая сетка процедурных иконок (= Render/ItemRenderer.IconSize).</summary>
        public const int IconSize = 32;

        private static readonly Dictionary<string, Sprite?> _cache = new();

        /// <summary>
        /// Спрайт иконки предмета: PNG из Resources/ItemIcons/{baseKey} или
        /// процедурная отрисовка по категории Def. itemKey может быть полным
        /// («sword+2», стек «key#3») — суффиксы редкости/стека отсекает
        /// ItemData.ParseItemKey, иконка одна на базовый предмет. rarity
        /// (аффиксная редкость 0/1/2 — ItemData.AffixRarityOf(key)) рисует
        /// рамку цвета редкости: редкий — синяя, мастерский — оранжевая.
        /// </summary>
        public static Sprite? Get(string? itemKey, int size = IconSize, int rarity = 0)
        {
            var (baseKey, _) = ItemData.ParseItemKey(itemKey);
            if (baseKey == null || size <= 0) return null;
            string cacheKey = $"{baseKey}_{size}_{rarity}";
            // Unity-null: спрайт мог быть уничтожен в прошлом Play
            if (_cache.TryGetValue(cacheKey, out var sp) && sp != null) return sp;
            sp = LoadPng(baseKey) ?? MakeProcedural(baseKey, size, rarity);
            _cache[cacheKey] = sp;
            return sp;
        }

        /// <summary>
        /// Image-иконка предмета, размещённая как ребёнок слота (координаты
        /// UiKit.Place: x,y — левый верх). raycastTarget=false: клики/ховер
        /// ловит сам слот, а не иконка. Нет предмета или арта — disabled
        /// Image (пустой слот хотбара остаётся с цифрой).
        /// </summary>
        public static Image Attach(Transform parent, string? itemKey,
            int x, int y, int w, int h, string name = "ItemIcon", int rarity = 0)
        {
            var go = UiKit.Node(name, null);
            UiKit.Place(go, parent, x, y, w, h);
            var img = go.AddComponent<Image>();
            img.raycastTarget = false;
            var sp = Get(itemKey, Math.Max(w, h), rarity);
            if (sp == null) img.enabled = false;
            else img.sprite = sp;
            return img;
        }

        // ── Источники спрайта ──

        /// <summary>
        /// PNG художника (Resources/ItemIcons/{baseKey}); поддержан и вариант
        /// без Sprite-импорта (чистая Texture2D) — как SkillUI.LoadSkillIcon.
        /// </summary>
        private static Sprite? LoadPng(string baseKey)
        {
            var sp = Resources.Load<Sprite>($"ItemIcons/{baseKey}");
            if (sp != null) return sp;
            var tex = Resources.Load<Texture2D>($"ItemIcons/{baseKey}");
            return tex == null ? null : Sprite.Create(tex,
                new Rect(0, 0, tex.width, tex.height), Vector2.one * 0.5f, 100f);
        }

        private static Sprite MakeProcedural(string baseKey, int size, int rarity = 0)
        {
            var def = ItemData.Get(baseKey);
            var canvas = new PixelCanvas(IconSize, IconSize);
            canvas.Clear(new Color32(0, 0, 0, 0));
            // Порт switch из Render/ItemRenderer.cs:44-73 — 1:1 по категориям:
            // остальные Kind (legs/boots/mana/buff/poison/scroll/rune/material/
            // blueprint/gold) рисуются «unknown», как на десктопе.
            if (def == null)
                DrawUnknown(canvas, C(200, 200, 200));
            else
                switch (def.Kind)
                {
                    case ItemData.ItemType.Weapon: DrawWeapon(canvas, def); break;
                    case ItemData.ItemType.Armor: DrawArmor(canvas, def); break;
                    case ItemData.ItemType.Helmet: DrawHelmet(canvas, def); break;
                    case ItemData.ItemType.Heal: DrawPotion(canvas, def); break;
                    case ItemData.ItemType.Food: DrawFood(canvas, def); break;
                    case ItemData.ItemType.Resource: DrawResource(canvas, def); break;
                    case ItemData.ItemType.Book: DrawBook(canvas, def); break;
                    case ItemData.ItemType.Key: DrawKey(canvas, def); break;
                    default: DrawUnknown(canvas, def.Color.U()); break;
                }

            // Рамка аффиксной редкости (порт Render/ItemRenderer.cs) — только
            // для процедурной отрисовки; PNG-арт художника не портим.
            if (ItemData.AffixColors.TryGetValue(rarity, out var frame))
            {
                var f = frame.U();
                canvas.FillRect(0, 0, IconSize, 1, f);
                canvas.FillRect(0, IconSize - 1, IconSize, 1, f);
                canvas.FillRect(0, 0, 1, IconSize, f);
                canvas.FillRect(IconSize - 1, 0, 1, IconSize, f);
            }

            return Sprite.Create(ToTexture(canvas, size), new Rect(0, 0, size, size),
                Vector2.one * 0.5f, 100f, 0, SpriteMeshType.FullRect, Vector4.zero);
        }

        /// <summary>Базовая сетка 32×32 → текстура size×size (ближайший сосед).
        /// Строки переворачиваются: Unity-текстура читается снизу вверх,
        /// холст рисуется сверху вниз (иначе иконки вверх ногами).</summary>
        private static Texture2D ToTexture(PixelCanvas src, int size)
        {
            var tex = new Texture2D(size, size, TextureFormat.RGBA32, false);
            tex.filterMode = FilterMode.Point;
            tex.wrapMode = TextureWrapMode.Clamp;
            var px = new Color32[size * size];
            for (int y = 0; y < size; y++)
            {
                int sy = Math.Min(src.Height - 1, y * src.Height / size);
                int srcRow = (src.Height - 1 - sy) * src.Width; // флип по Y
                int row = y * size;
                for (int x = 0; x < size; x++)
                    px[row + x] = src.Pixels[
                        srcRow + Math.Min(src.Width - 1, x * src.Width / size)];
            }
            tex.SetPixels32(px);
            tex.Apply(false, false);
            return tex;
        }

        // ── Формы (порт Render/ItemRenderer.cs:80-203, координаты 1:1) ──

        private static void DrawWeapon(PixelCanvas canvas, ItemData.Def def)
        {
            var color = def.Color.U();
            canvas.FillRect(14, 24, 4, 6, C(80, 60, 40));
            canvas.FillRect(10, 22, 12, 2, C(160, 140, 80));
            int bladeLen = def.Key == "warhammer" ? 18 : def.Key == "axe" ? 16 : 20;
            canvas.FillRect(15, 22 - bladeLen, 2, bladeLen, color);
            canvas.FillRect(15, 22 - bladeLen - 2, 2, 2, color);

            if (def.Key == "axe")
                canvas.FillRect(11, 8, 10, 8, color);
            else if (def.Key == "warhammer")
                canvas.FillRect(10, 6, 12, 6, color);
        }

        private static void DrawArmor(PixelCanvas canvas, ItemData.Def def)
        {
            var color = def.Color.U();
            canvas.FillRect(10, 8, 12, 4, color);
            canvas.FillRect(11, 12, 10, 12, color);
            canvas.FillRect(12, 24, 8, 4, color);
            canvas.FillRect(12, 10, 3, 14, Lighten(color, 30));
        }

        private static void DrawHelmet(PixelCanvas canvas, ItemData.Def def)
        {
            var color = def.Color.U();
            canvas.FillRect(10, 8, 12, 2, color);
            canvas.FillRect(9, 10, 14, 6, color);
            canvas.FillRect(10, 16, 12, 2, color);
            canvas.FillRect(11, 12, 10, 2, C(20, 20, 20));
        }

        private static void DrawPotion(PixelCanvas canvas, ItemData.Def def)
        {
            var bottle = C(180, 180, 190, 180);
            canvas.FillRect(14, 4, 4, 4, bottle);
            canvas.FillRect(14, 2, 4, 2, C(120, 90, 50));
            canvas.FillRect(10, 8, 12, 16, bottle);
            canvas.FillRect(11, 14, 10, 9, def.Color.U());
            canvas.FillRect(12, 10, 2, 10, C(255, 255, 255, 80));
        }

        private static void DrawFood(PixelCanvas canvas, ItemData.Def def)
        {
            var color = def.Color.U();
            if (def.Key == "mushroom")
            {
                canvas.FillRect(10, 8, 12, 6, color);
                canvas.FillRect(8, 10, 16, 4, color);
                canvas.FillRect(14, 14, 4, 10, C(200, 190, 170));
            }
            else if (def.Key == "berry")
            {
                for (int i = 0; i < 3; i++)
                {
                    int bx = 8 + i * 8, by = 12 + i % 2 * 4;
                    canvas.FillCircle(bx + 4, by + 4, 4, color);
                }
            }
            else
            {
                canvas.FillRect(8, 12, 16, 8, color);
                canvas.FillRect(10, 10, 12, 4, color);
            }
        }

        private static void DrawResource(PixelCanvas canvas, ItemData.Def def)
        {
            var color = def.Color.U();
            if (def.Key == "wood")
            {
                canvas.FillRect(6, 12, 20, 8, color);
                canvas.FillRect(6, 12, 20, 1, C(60, 40, 20));
                canvas.FillRect(15, 14, 2, 4, C(90, 65, 35));
            }
            else
            {
                canvas.FillCircle(16, 16, 10, color);
                canvas.FillCircle(13, 13, 4, Lighten(color, 25));

                if (def.Key == "ore" || def.Key == "gold_ore")
                {
                    var spec = def.Key == "gold_ore" ? C(240, 200, 80) : C(140, 100, 60);
                    canvas.FillRect(14, 14, 2, 2, spec);
                    canvas.FillRect(18, 16, 2, 2, spec);
                }
            }
        }

        private static void DrawBook(PixelCanvas canvas, ItemData.Def def)
        {
            var color = def.Color.U();
            canvas.FillRect(8, 6, 16, 20, color);
            canvas.FillRect(8, 6, 3, 20, C(60, 50, 40));
            canvas.FillRect(11, 8, 13, 16, C(220, 210, 190));
            canvas.FillRect(15, 14, 3, 3, C(60, 40, 20));
        }

        private static void DrawKey(PixelCanvas canvas, ItemData.Def def)
        {
            var color = def.Color.U();
            canvas.FillCircle(10, 10, 5, color);
            canvas.FillRect(14, 9, 12, 2, color);
            canvas.FillRect(22, 11, 2, 3, color);
            canvas.FillRect(25, 11, 2, 2, color);
        }

        private static void DrawUnknown(PixelCanvas canvas, Color32 color)
        {
            canvas.FillCircle(16, 16, 10, color);
            canvas.FillRect(15, 10, 2, 8, C(255, 255, 255));
            canvas.FillRect(15, 20, 2, 2, C(255, 255, 255));
        }

        // ── Хелперы цветов (Color32) ──

        private static Color32 C(int r, int g, int b, int a = 255) =>
            new((byte)r, (byte)g, (byte)b, (byte)a);

        /// <summary>Светлый оттенок (порт new Color(R+30, G+30, B+30) десктопа).</summary>
        private static Color32 Lighten(Color32 c, int add) =>
            new((byte)Math.Min(255, c.r + add), (byte)Math.Min(255, c.g + add),
                (byte)Math.Min(255, c.b + add), c.a);
    }
}
