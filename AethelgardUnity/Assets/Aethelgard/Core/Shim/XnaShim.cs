// Шим совместимости: в Core-логике (перенесённой из MonoGame) повсеместно
    // используется XNA Color. Даём собственную реализацию, чтобы ядро собиралось
    // без MonoGame-зависимостей. Game-слой конвертирует в UnityEngine.Color.
    namespace Microsoft.Xna.Framework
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
    using Aethelgard.Audio;
    public struct Color
    {
        public byte R, G, B, A;

        public Color(int r, int g, int b, int a = 255)
        {
            R = (byte)r; G = (byte)g; B = (byte)b; A = (byte)a;
        }

        public Color(byte r, byte g, byte b, byte a = 255)
        {
            R = r; G = g; B = b; A = a;
        }

        public Color(float r, float g, float b, float a = 1f)
        {
            // Clamp как в MonoGame: цвет вне [0..1] не заворачивается в тёмный
            R = (byte)Math.Clamp((int)(r * 255f), 0, 255);
            G = (byte)Math.Clamp((int)(g * 255f), 0, 255);
            B = (byte)Math.Clamp((int)(b * 255f), 0, 255);
            A = (byte)Math.Clamp((int)(a * 255f), 0, 255);
        }

        public static readonly Color White = new(255, 255, 255);
        public static readonly Color Black = new(0, 0, 0);

        public static Color operator *(Color c, float f) =>
            new((int)Math.Clamp((int)(c.R * f), 0, 255),
                (int)Math.Clamp((int)(c.G * f), 0, 255),
                (int)Math.Clamp((int)(c.B * f), 0, 255), c.A);

        public override string ToString() => $"{R},{G},{B},{A}";
    }
}
