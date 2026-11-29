using System;
using Microsoft.Xna.Framework;

namespace Aethelgard.Render;

// CPU-часть PixelCanvas (десктоп, MonoGame): буфер пикселей + примитивы.
// Пара к Render/PixelCanvas.Gpu.cs (ToTexture в render target).
// Семантика 1:1 с Unity-версией (Game/Runtime/PixelCanvas.cs):
// source-over блендинг, Multiply умножает RGB и хранит альфу.
public sealed partial class PixelCanvas
{
    public int Width { get; }
    public int Height { get; }
    public Color[] Pixels { get; }

    public PixelCanvas(int width, int height)
    {
        Width = Math.Max(1, width);
        Height = Math.Max(1, height);
        Pixels = new Color[Width * Height];
    }

    public void Clear(Color color)
    {
        for (int i = 0; i < Pixels.Length; i++) Pixels[i] = color;
    }

    /// <summary>Заливка прямоугольника с source-over смешиванием.</summary>
    public void FillRect(int x, int y, int w, int h, Color color)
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

    public void SetPixel(int x, int y, Color color) =>
        FillRect(x, y, 1, 1, color);

    public void FillCircle(int cx, int cy, int radius, Color color)
    {
        for (int dy = -radius; dy <= radius; dy++)
        {
            int w = (int)Math.Sqrt(radius * radius - dy * dy);
            FillRect(cx - w, cy + dy, w * 2, 1, color);
        }
    }

    /// <summary>Оверлоад с Vector2-центром (использует ItemRenderer).</summary>
    public void FillCircle(Vector2 center, int radius, Color color) =>
        FillCircle((int)center.X, (int)center.Y, radius, color);

    /// <summary>Умножение яркости (затемнение по уровню света); альфа хранится.</summary>
    public void Multiply(float factor)
    {
        for (int i = 0; i < Pixels.Length; i++)
        {
            var c = Pixels[i];
            Pixels[i] = new Color(
                (byte)Math.Clamp((int)(c.R * factor), 0, 255),
                (byte)Math.Clamp((int)(c.G * factor), 0, 255),
                (byte)Math.Clamp((int)(c.B * factor), 0, 255), c.A);
        }
    }

    private static Color Blend(Color src, Color dst)
    {
        if (src.A == 255) return src;
        if (src.A == 0) return dst;
        float sa = src.A / 255f;
        float inv = 1f - sa;
        return new Color(
            (byte)Math.Min(255, src.R * sa + dst.R * inv),
            (byte)Math.Min(255, src.G * sa + dst.G * inv),
            (byte)Math.Min(255, src.B * sa + dst.B * inv),
            (byte)Math.Min(255, src.A + dst.A * inv));
    }
}
