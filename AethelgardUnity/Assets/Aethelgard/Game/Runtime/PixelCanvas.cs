using System;
    using UnityEngine;

    namespace Aethelgard.Render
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
    /// Программный холст для процедурных текстур (порт MonoGame PixelCanvas).
    /// Пиксели собираются в памяти и один раз загружаются в Texture2D
    /// (RGBA32, straight alpha). Все тайлы/спрайты/иконки игры генерируются им.
    /// </summary>
    public sealed class PixelCanvas
    {
        public int Width { get; }
        public int Height { get; }
        public Color32[] Pixels { get; }

        public PixelCanvas(int width, int height)
        {
            Width = Math.Max(1, width);
            Height = Math.Max(1, height);
            Pixels = new Color32[Width * Height];
        }

        public void Clear(Color32 color)
        {
            for (int i = 0; i < Pixels.Length; i++) Pixels[i] = color;
        }

        /// <summary>Заливка прямоугольника с source-over смешиванием.</summary>
        public void FillRect(int x, int y, int w, int h, Color32 color)
        {
            if (w <= 0 || h <= 0) return;
            int x0 = Math.Max(0, x);
            int y0 = Math.Max(0, y);
            int x1 = Math.Min(Width, x + w);
            int y1 = Math.Min(Height, y + h);
            if (x0 >= x1 || y0 >= y1) return;

            for (int py = y0; py < y1; py++)
            {
                int row = py * Width;
                for (int px = x0; px < x1; px++)
                    Pixels[row + px] = Blend(color, Pixels[row + px]);
            }
        }

        public void SetPixel(int x, int y, Color32 color) =>
            FillRect(x, y, 1, 1, color);

        public void FillCircle(int cx, int cy, int radius, Color32 color)
        {
            for (int dy = -radius; dy <= radius; dy++)
            {
                int w = (int)Math.Sqrt(radius * radius - dy * dy);
                FillRect(cx - w, cy + dy, w * 2, 1, color);
            }
        }

        /// <summary>Умножение яркости (затемнение по уровню света).</summary>
        public void Multiply(float factor)
        {
            factor = Mathf.Clamp01(factor);
            for (int i = 0; i < Pixels.Length; i++)
            {
                var c = Pixels[i];
                Pixels[i] = new Color32(
                    (byte)(c.r * factor), (byte)(c.g * factor),
                    (byte)(c.b * factor), c.a);
            }
        }

        /// <summary>
        /// Холодный свет теней (textures.apply_light, 1:1):
        /// r=0.28+0.72f, g=0.32+0.68f, b=0.40+0.60f — тени уходят в
        /// сине-зелёный, не в серый.
        /// </summary>
        public void ApplyLight(float f)
        {
            f = Mathf.Clamp01(f);
            for (int i = 0; i < Pixels.Length; i++)
            {
                var c = Pixels[i];
                Pixels[i] = new Color32(
                    (byte)(c.r * (0.28f + 0.72f * f)),
                    (byte)(c.g * (0.32f + 0.68f * f)),
                    (byte)(c.b * (0.40f + 0.60f * f)), c.a);
            }
        }

        public Texture2D ToTexture()
        {
            var tex = new Texture2D(Width, Height, TextureFormat.RGBA32, false);
            tex.filterMode = FilterMode.Point;
            tex.wrapMode = TextureWrapMode.Clamp;
            // Unity-текстуры читаются снизу вверх (v=0 — нижняя строка),
            // холст рисуется сверху вниз — переворачиваем строки, иначе
            // ВСЕ процедурные текстуры (тайлы, спрайты) оказываются
            // вверх ногами.
            var flipped = new Color32[Pixels.Length];
            for (int y = 0; y < Height; y++)
            {
                int srcRow = (Height - 1 - y) * Width;
                int dstRow = y * Width;
                for (int x = 0; x < Width; x++)
                    flipped[dstRow + x] = Pixels[srcRow + x];
            }
            tex.SetPixels32(flipped);
            tex.Apply(false, false);
            return tex;
        }

        private static Color32 Blend(Color32 src, Color32 dst)
        {
            if (src.a == 255) return src;
            if (src.a == 0) return dst;
            float sa = src.a / 255f;
            float inv = 1f - sa;
            return new Color32(
                (byte)Math.Min(255, src.r * sa + dst.r * inv),
                (byte)Math.Min(255, src.g * sa + dst.g * inv),
                (byte)Math.Min(255, src.b * sa + dst.b * inv),
                (byte)Math.Min(255, src.a + dst.a * inv));
        }
    }

    /// <summary>Конвертация цветов палитры Core (Microsoft.Xna shim) в Unity.</summary>
    public static class ColorExt
    {
        public static Color32 U(this Microsoft.Xna.Framework.Color c) =>
            new(c.R, c.G, c.B, c.A);

        public static Color32 Mul(this Microsoft.Xna.Framework.Color c, float f) =>
            new((byte)Math.Clamp((int)(c.R * f), 0, 255),
                (byte)Math.Clamp((int)(c.G * f), 0, 255),
                (byte)Math.Clamp((int)(c.B * f), 0, 255), c.A);
    }
}
