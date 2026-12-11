using System;
    using System.Collections.Generic;
    using UnityEngine;
    using XnaColor = Microsoft.Xna.Framework.Color;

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
    /// Тайлы 64×64. Сначала берётся готовый PNG из
    /// Resources/TileTextures/{kind}.png (приоритет), и только если файла
    /// нет — процедурная генерация (порт MonoGame TileRenderer), кэш по
    /// ключу kind_variant_band (уровень света).
    /// </summary>
    public class TileRenderer
    {
        private readonly Dictionary<string, Texture2D> _cache = new();
        // PNG-тайлы: Resources/TileTextures/{kind}.png. Отсутствие тоже
        // кэшируется (null), чтобы не искать файл каждый кадр.
        private readonly Dictionary<string, Texture2D?> _pngCache = new();

        public Texture2D GetTile(string kind, int variant, float light)
        {
            // Приоритет — нарисованный PNG-тайл. Если его нет, рисуем
            // процедурно, как раньше (фолбэк).
            if (TryGetPngTile(kind, out var png) && png != null)
                return png;

            int band = (int)Math.Round(Math.Clamp(light, 0.3f, 1.0f) * 20);
            string key = $"{kind}_{variant}_{band}";
            if (_cache.TryGetValue(key, out var tex)) return tex;
            tex = GenerateTile(kind, variant, band / 20f);
            _cache[key] = tex;
            return tex;
        }

        /// <summary>
        /// Загружает 64×64 PNG из Resources/TileTextures/{kind}.png.
        /// Возвращает false, если файла нет — тогда используется
        /// процедурная генерация. Настройки фильтрации ставятся в Point,
        /// чтобы пиксель-арт не размывался.
        /// </summary>
        private bool TryGetPngTile(string kind, out Texture2D? png)
        {
            if (_pngCache.TryGetValue(kind, out png))
                return png != null;

            png = Resources.Load<Texture2D>("TileTextures/" + kind);
            if (png != null)
            {
                png.filterMode = FilterMode.Point;
                png.wrapMode = TextureWrapMode.Clamp;
            }
            else
            {
                Debug.LogWarning(
                    $"[TileRenderer] PNG не найден: Resources/TileTextures/{kind}.png — " +
                    "используется процедурная генерация.");
            }

            _pngCache[kind] = png;
            return png != null;
        }

        private Texture2D GenerateTile(string kind, int variant, float light)
        {
            var canvas = new PixelCanvas(Config.TileSize, Config.TileSize);
            canvas.Clear(new Color32(0, 0, 0, 0));

            switch (kind)
            {
                case "wall": case "wall_moss": case "wall_torch":
                    DrawWall(canvas, variant, kind); break;
                case "mine_wall": DrawMineWall(canvas, variant); break;
                case "mine_ground": DrawMineGround(canvas, variant); break;
                case "floor": DrawFloor(canvas, variant); break;
                case "grass_pine": case "grass_birch": case "grass_rock":
                case "grass_autumn": case "grass_swamp": case "grass_dark":
                case "grass_meadow": case "grass_dead":
                case "grass_beach": case "grass_goblin":
                    DrawGrass(canvas, variant, kind); break;
                case "road": DrawRoad(canvas, variant); break;
                case "village_floor": DrawVillageFloor(canvas, variant); break;
                case "stairs": DrawStairs(canvas); break;
                case "exit": DrawExit(canvas); break;
                case "gate": DrawGate(canvas); break;

                // ── Поверхность оверворлда: деревья, камень, вода, пляж ──
                case "tree_pine": case "tree_birch": case "tree_autumn":
                case "tree_swamp": case "tree_meadow": case "tree_dead":
                case "tree_dark":
                    DrawTree(canvas, variant, kind["tree_".Length..]); break;
                case "rock": DrawRock(canvas, variant); break;
                case "water": DrawWater(canvas, variant); break;
                case "beach_tree": DrawPalm(canvas, variant); break;
                case "beach_sand": DrawSand(canvas, variant); break;
                case "goblin_grass": DrawGrass(canvas, variant, "grass_goblin"); break;

                // ── Деревня гоблинов ──
                case "goblin_hut": DrawGoblinHut(canvas, variant); break;
                case "goblin_totem": DrawGoblinTotem(canvas, variant); break;
                case "goblin_campfire": DrawGoblinCampfire(canvas, variant); break;
                case "goblin_plaza": DrawGoblinPlaza(canvas, variant); break;
                case "goblin_path": DrawGoblinPath(canvas, variant); break;

                // ── Руины древнего города + археозона входа ──
                case "city_ruins_wall": DrawRuinsWall(canvas, variant); break;
                case "city_ruins_statue": DrawRuinsStatue(canvas, variant); break;
                case "city_ruins_floor": DrawRuinsFloor(canvas, variant); break;
                case "ruins_pillar": DrawRuinsPillar(canvas, variant); break;
                case "dungeon_ruins": DrawDungeonRuins(canvas, variant); break;

                default: DrawFloor(canvas, variant); break;
            }

            if (light < 1f) canvas.ApplyLight(light); // холодный свет теней python
            return canvas.ToTexture();
        }

        private static void DrawWall(PixelCanvas canvas, int variant, string kind)
        {
            canvas.FillRect(0, 0, 64, 64, Config.WallMortar.U());
            var rng = new System.Random(variant * 31 + 2);
            int yOffset = 0;
            for (int row = 0; row < 4; row++)
            {
                int h = 16, offset = (row % 2) * 16;
                for (int x = -offset; x < 64; x += 32)
                {
                    var shade = Config.WallBase.Mul(0.85f + (float)rng.NextDouble() * 0.3f);
                    canvas.FillRect(x, yOffset, 30, h - 2, shade);
                    canvas.FillRect(x + 29, yOffset, 2, h, Config.WallMortar.U());
                }
                canvas.FillRect(0, yOffset + h - 1, 64, 1, Config.WallMortar.U());
                yOffset += h;
            }
            for (int i = 0; i < 20; i++)
                canvas.FillRect(rng.Next(0, 64), rng.Next(0, 64), 2, 2,
                    new Color32(0, 0, 0, 40));
            if (kind == "wall_torch")
            {
                canvas.FillRect(48, 8, 16, 16, new Color32(255, 170, 94, 80));
                canvas.FillRect(52, 4, 8, 8, new Color32(255, 200, 100, 120));
            }
        }

        /// <summary>Стена шахты: тёмная порода с деревянными подпорками —
        /// узнаваемый «шахтный» вид вместо серого кирпича (переработка шахты).</summary>
        private static void DrawMineWall(PixelCanvas canvas, int variant)
        {
            // Порода: тёмно-коричневый камень с крупным зерном
            canvas.FillRect(0, 0, 64, 64, new Color32(64, 54, 44, 255));
            var rng = new System.Random(variant * 37 + 13);
            for (int i = 0; i < 26; i++)
            {
                int w = rng.Next(6, 16), h = rng.Next(4, 10);
                byte k = (byte)(70 + rng.Next(0, 30));
                canvas.FillRect(rng.Next(0, 62 - w), rng.Next(0, 62 - h), w, h,
                    new Color32(k, (byte)(k - 8), (byte)(k - 16), 255));
            }
            for (int i = 0; i < 10; i++)                      // блики породы
                canvas.FillRect(rng.Next(0, 60), rng.Next(0, 60), 3, 2,
                    new Color32(104, 92, 76, 255));
            // Деревянные подпорки: вертикальный столб + горизонтальный брус
            var beam = new Color32(110, 78, 44, 255);
            var beamDark = new Color32(78, 54, 30, 255);
            int bx = variant % 2 == 0 ? 8 : 44;
            canvas.FillRect(bx, 0, 7, 64, beamDark);
            canvas.FillRect(bx + 1, 0, 2, 64, beam);
            canvas.FillRect(0, 6, 64, 7, beamDark);
            canvas.FillRect(0, 7, 64, 2, beam);
            canvas.FillRect(0, 52, 64, 6, beamDark);
            for (int i = 0; i < 6; i++)                       // сучки на брусе
                canvas.FillRect(rng.Next(2, 60), 8 + rng.Next(0, 3), 2, 2, beamDark);
        }

        /// <summary>Пол шахты: утоптанный грунт с досками настила и рельсами.</summary>
        private static void DrawMineGround(PixelCanvas canvas, int variant)
        {
            canvas.FillRect(0, 0, 64, 64, new Color32(72, 60, 48, 255));
            var rng = new System.Random(variant * 41 + 17);
            for (int i = 0; i < 22; i++)                      // грунт
                canvas.FillRect(rng.Next(0, 62), rng.Next(0, 62),
                    rng.Next(3, 9), rng.Next(2, 6),
                    new Color32((byte)(64 + rng.Next(0, 24)),
                        (byte)(54 + rng.Next(0, 20)), (byte)(44 + rng.Next(0, 16)), 255));
            // Доски настила — 2 горизонтальные линии
            for (int i = 0; i < 8; i++)
                canvas.FillRect(rng.Next(0, 56), rng.Next(0, 64), 9, 3,
                    new Color32(96, 72, 46, 255));
            // Рельсы: две тёмные направляющие со шпалками
            if (variant % 2 == 0)
            {
                canvas.FillRect(0, 28, 64, 2, new Color32(46, 40, 34, 255));
                canvas.FillRect(0, 36, 64, 2, new Color32(46, 40, 34, 255));
                for (int x = 4; x < 64; x += 12)
                    canvas.FillRect(x, 26, 3, 14, new Color32(84, 62, 40, 255));
            }
        }

        private static void DrawFloor(PixelCanvas canvas, int variant)        {
            canvas.FillRect(0, 0, 64, 64, Config.FloorBase.U());
            var rng = new System.Random(variant * 13 + 7);
            for (int y = 0; y < 64; y += 16)
                for (int x = 0; x < 64; x += 16)
                    canvas.FillRect(x + 1, y + 1, 14, 14, Config.FloorBase.Mul(0.9f + (float)rng.NextDouble() * 0.2f));
            for (int y = 0; y < 64; y += 16) canvas.FillRect(0, y, 64, 1, Config.FloorGrout.U());
            for (int x = 0; x < 64; x += 16) canvas.FillRect(x, 0, 1, 64, Config.FloorGrout.U());
            for (int i = 0; i < 8; i++)
                canvas.FillRect(rng.Next(0, 60), rng.Next(0, 60), 2, 1, new Color32(0, 0, 0, 50));
        }

        private static void DrawGrass(PixelCanvas canvas, int variant, string kind)
        {
            string biome = kind.StartsWith("grass_", StringComparison.Ordinal)
                ? kind["grass_".Length..] : kind;
            // Палитра биома — python-final BIOME_PALETTES (village/city)
            var pal = biome switch
            {
                "village" => WorldPalettes.Village,
                "city" => WorldPalettes.City,
                _ => WorldPalettes.Biomes.GetValueOrDefault(biome,
                    new WorldPalettes.Biome(WorldPalettes.GrassBase, WorldPalettes.GrassDark,
                        WorldPalettes.GrassDry, WorldPalettes.TreeBase,
                        WorldPalettes.TreeDark, WorldPalettes.Trunk)),
            };
            var baseC = WorldPalettes.Col(pal.Grass);
            var darkC = WorldPalettes.Col(pal.GrassDark);
            var dryC = WorldPalettes.Col(pal.GrassDry);
            canvas.FillRect(0, 0, 64, 64, baseC);
            var rng = new System.Random(variant * 17 + 11);
            var lightC = baseC; lightC.a = 255;
            for (int i = 0; i < 48; i++)
            {
                int r = rng.Next(4);
                var c = r == 0 ? lightC : r == 1 ? darkC : r == 2 ? dryC : baseC;
                canvas.FillRect(rng.Next(0, 64), rng.Next(0, 64), 1, 2, c);
            }
            if (biome == "meadow" && rng.NextDouble() < 0.15)
                canvas.FillRect(rng.Next(8, 56), rng.Next(8, 56), 2, 2,
                    new Color32(220, 180, 60, 255));
        }

        private static void DrawRoad(PixelCanvas canvas, int variant)
        {
            canvas.FillRect(0, 0, 64, 64, Config.RoadColor.U());
            var rng = new System.Random(variant * 23 + 5);
            for (int i = 0; i < 15; i++)
                canvas.FillRect(rng.Next(0, 64), rng.Next(0, 64), 2, 2,
                    new Color32(80, 70, 50, 80));
            for (int i = 0; i < 4; i++)
                canvas.FillRect(rng.Next(4, 60), rng.Next(4, 60), 3, 2, Config.Stone.U());
        }

        private static void DrawVillageFloor(PixelCanvas canvas, int variant)
        {
            canvas.FillRect(0, 0, 64, 64, new Color32(50, 45, 38, 255));
            var rng = new System.Random(variant * 29 + 3);
            for (int y = 0; y < 64; y += 21)
                for (int x = 0; x < 64; x += 21)
                {
                    float f = 0.9f + (float)rng.NextDouble() * 0.2f;
                    canvas.FillRect(x + 1, y + 1, 19, 19,
                        new Color32((byte)(100 * f), (byte)(90 * f), (byte)(70 * f), 255));
                }
        }

        private static void DrawStairs(PixelCanvas canvas)
        {
            canvas.FillRect(0, 0, 64, 64, Config.FloorBase.U());
            for (int i = 0; i < 5; i++)
            {
                int y = 10 + i * 9, w = 40 - i * 4;
                var c = i % 2 == 0 ? Config.ColStairs.U() : new Color32(180, 150, 60, 255);
                canvas.FillRect((64 - w) / 2, y, w, 7, c);
            }
        }

        private static void DrawExit(PixelCanvas canvas)
        {
            canvas.FillRect(0, 0, 64, 64, Config.FloorBase.U());
            canvas.FillRect(12, 0, 40, 64, new Color32(120, 110, 80, 100));
            canvas.FillRect(20, 0, 24, 64, new Color32(180, 160, 100, 80));
        }

        private static void DrawGate(PixelCanvas canvas)
        {
            canvas.FillRect(0, 0, 64, 64, Config.FloorBase.U());
            canvas.FillRect(0, 0, 12, 64, Config.WallBase.U());
            canvas.FillRect(52, 0, 12, 64, Config.WallBase.U());
            canvas.FillRect(0, 0, 64, 8, Config.WallBase.U());
            canvas.FillRect(12, 8, 40, 56, new Color32(10, 8, 6, 255));
        }

        // ── Поверхность оверворлда: деревья биомов, валун, вода, пляж ──
        // Палитра — WorldPalettes.Biomes (Tree/TreeDark/Trunk); вариант 0..3
        // задаёт сдвиг кроны и зерно шума (64×64, band света — общим ApplyLight).

        private static void DrawTree(PixelCanvas canvas, int variant, string biome)
        {
            var pal = WorldPalettes.Biomes.GetValueOrDefault(biome,
                new WorldPalettes.Biome(WorldPalettes.GrassBase, WorldPalettes.GrassDark,
                    WorldPalettes.GrassDry, WorldPalettes.TreeBase,
                    WorldPalettes.TreeDark, WorldPalettes.Trunk));
            canvas.FillRect(0, 0, 64, 64, WorldPalettes.Col(pal.Grass));
            var rng = new System.Random(variant * 19 + 41);
            for (int i = 0; i < 30; i++)
                canvas.FillRect(rng.Next(0, 64), rng.Next(0, 64), 1, 2,
                    rng.Next(2) == 0 ? WorldPalettes.Col(pal.GrassDark)
                                     : WorldPalettes.Col(pal.GrassDry));

            int lean = variant % 2 == 0 ? 0 : 2;   // лёгкий наклон по варианту
            var trunk = WorldPalettes.Col(pal.Trunk);
            var trunkDark = Darken(trunk, 0.72f);
            var crown = WorldPalettes.Col(pal.Tree);
            var crownDark = WorldPalettes.Col(pal.TreeDark);

            if (biome == "dead")
            {
                // Мёртвое дерево: голый ствол и голые ветви, без кроны.
                canvas.FillRect(29 + lean, 18, 6, 42, trunk);
                canvas.FillRect(33 + lean, 18, 2, 42, trunkDark);
                for (int b = 0; b < 4; b++)
                {
                    int bx = 31 + lean, by = 40 - b * 8;
                    bool left = b % 2 == 0;
                    for (int s = 0; s < 5; s++)
                        canvas.FillRect(bx + (left ? -s * 3 : s * 3), by - s * 3,
                            4, 3, trunkDark);
                }
                return;
            }

            if (biome == "pine")
            {
                // Ель: треугольная крона ярусами, ствол внизу.
                canvas.FillRect(29 + lean, 44, 6, 16, trunk);
                (int X, int Y, int W, int H)[] tiers =
                {
                    (24, 34, 16, 12), (20, 24, 24, 12),
                    (16, 14, 32, 12), (26, 4, 12, 12),
                };
                foreach (var (tx, ty2, tw, th2) in tiers)
                {
                    canvas.FillRect(tx + lean, ty2, tw, th2, crownDark);
                    canvas.FillRect(tx + 2 + lean, ty2, tw - 4, th2 - 2, crown);
                }
                return;
            }

            // Ствол (у берёзы палитра даёт светлый ствол с чёрными штрихами).
            canvas.FillRect(29 + lean, 26, 6, 34, trunk);
            canvas.FillRect(33 + lean, 26, 2, 34, trunkDark);
            if (biome == "birch")
                for (int i = 0; i < 7; i++)
                    canvas.FillRect(29 + lean + rng.Next(0, 3), 28 + i * 4,
                        3 + rng.Next(0, 2), 1, new Color32(30, 30, 30, 255));

            // Крона: круглая масса с тенью снизу (autumn — оранжевая по палитре).
            int cx = 32 + (variant - 1) * 2;
            canvas.FillCircle(cx + lean, 22, 15, crownDark);
            canvas.FillCircle(cx - 2 + lean, 20, 13, crown);
            canvas.FillCircle(cx - 5 + lean, 16, 7, Lighten(crown, 1.2f));
        }

        private static void DrawRock(PixelCanvas canvas, int variant)
        {
            var pal = WorldPalettes.Biomes["rock"];
            canvas.FillRect(0, 0, 64, 64, WorldPalettes.Col(pal.Grass));
            var rng = new System.Random(variant * 23 + 57);
            for (int i = 0; i < 24; i++)
                canvas.FillRect(rng.Next(0, 64), rng.Next(0, 64), 1, 2,
                    rng.Next(2) == 0 ? WorldPalettes.Col(pal.GrassDark)
                                     : WorldPalettes.Col(pal.GrassDry));
            int cx = 32 + (variant - 1) * 3;
            // Валун: тёмная подложка + серое тело + светлый верх, мелкие камни.
            canvas.FillCircle(cx, 38, 15, WorldPalettes.Col(WorldPalettes.StoneDark));
            canvas.FillCircle(cx - 1, 36, 12, WorldPalettes.Col(WorldPalettes.Stone));
            canvas.FillCircle(cx - 4, 32, 6, new Color32(110, 106, 98, 255));
            canvas.FillCircle(cx + 18, 46, 4, WorldPalettes.Col(WorldPalettes.Stone));
            canvas.FillCircle(cx - 19, 44, 3, WorldPalettes.Col(WorldPalettes.StoneDark));
        }

        private static void DrawWater(PixelCanvas canvas, int variant)
        {
            canvas.FillRect(0, 0, 64, 64, WorldPalettes.Col(WorldPalettes.Water));
            var rng = new System.Random(variant * 29 + 13);
            for (int i = 0; i < 6; i++)
                canvas.FillRect(rng.Next(0, 56), rng.Next(0, 56), 6, 5,
                    new Color32(36, 74, 104, 255));              // глубины
            var wave = WorldPalettes.Col(WorldPalettes.WaterWave);
            for (int w = 0; w < 3; w++)                          // 3 полосы волн
            {
                int y = 12 + w * 20;
                for (int x = -4; x < 64; x += 10)
                {
                    int off = (x / 10 + w + variant) % 2 == 0 ? 0 : 2;
                    canvas.FillRect(x + off, y, 7, 2, wave);
                }
            }
        }

        private static void DrawPalm(PixelCanvas canvas, int variant)
        {
            var pal = WorldPalettes.Biomes["beach"];
            canvas.FillRect(0, 0, 64, 64, WorldPalettes.Col(pal.Grass)); // песок
            var rng = new System.Random(variant * 31 + 17);
            for (int i = 0; i < 22; i++)
                canvas.FillRect(rng.Next(0, 64), rng.Next(0, 64), 1, 1,
                    rng.Next(2) == 0 ? WorldPalettes.Col(pal.GrassDark)
                                     : WorldPalettes.Col(pal.GrassDry));
            var trunk = WorldPalettes.Col(pal.Trunk);
            var leaf = WorldPalettes.Col(pal.Tree);
            var leafDark = WorldPalettes.Col(pal.TreeDark);
            int bx = 26;                                          // наклонный ствол
            for (int i = 0; i < 10; i++)
                canvas.FillRect(bx + i, 54 - i * 4, 5, 5,
                    i % 2 == 0 ? trunk : leafDark);
            int topX = bx + 12, topY = 14;
            // 5 листов-пальм: два влево, два вправо, один вверх + кокосы.
            canvas.FillRect(topX - 22, topY + 2, 20, 4, leaf);
            canvas.FillRect(topX - 26, topY + 6, 10, 3, leafDark);
            canvas.FillRect(topX + 4, topY + 2, 20, 4, leaf);
            canvas.FillRect(topX + 18, topY + 6, 10, 3, leafDark);
            canvas.FillRect(topX - 6, topY - 6, 4, 8, leaf);
            canvas.FillRect(topX + 6, topY - 6, 4, 8, leafDark);
            canvas.FillRect(topX - 2, topY - 10, 8, 6, leaf);
            canvas.FillCircle(topX - 3, topY + 6, 2, trunk);
            canvas.FillCircle(topX + 4, topY + 7, 2, trunk);
        }

        private static void DrawSand(PixelCanvas canvas, int variant)
        {
            var pal = WorldPalettes.Biomes["beach"];
            canvas.FillRect(0, 0, 64, 64, WorldPalettes.Col(WorldPalettes.Sand));
            var rng = new System.Random(variant * 37 + 7);
            for (int i = 0; i < 40; i++)                          // крап песка
                canvas.FillRect(rng.Next(0, 64), rng.Next(0, 64), 1, 1,
                    rng.Next(2) == 0 ? WorldPalettes.Col(pal.GrassDark)
                                     : WorldPalettes.Col(pal.GrassDry));
        }

        // ── Деревня гоблинов: хижина, тотем, костёр, площадь/тропа ──

        private static void DrawGoblinHut(PixelCanvas canvas, int variant)
        {
            var pal = WorldPalettes.Biomes["goblin"];
            canvas.FillRect(0, 0, 64, 64, WorldPalettes.Col(pal.Grass));
            var rng = new System.Random(variant * 43 + 29);
            for (int i = 0; i < 24; i++)
                canvas.FillRect(rng.Next(0, 64), rng.Next(0, 64), 1, 2,
                    WorldPalettes.Col(pal.GrassDark));
            var wall = WorldPalettes.Col(pal.Trunk);
            var wallDark = WorldPalettes.Col(pal.TreeDark);
            // Коническая хижина из веток: ярусы сужаются к острию.
            canvas.FillRect(12, 42, 40, 16, wallDark);
            canvas.FillRect(16, 30, 32, 12, wall);
            canvas.FillRect(21, 19, 22, 11, wallDark);
            canvas.FillRect(26, 10, 12, 9, wall);
            canvas.FillRect(29, 4, 6, 6, wallDark);
            for (int i = 0; i < 10; i++)                          // ветки по стенам
                canvas.FillRect(14 + rng.Next(0, 36), 12 + rng.Next(0, 40),
                    2, 3, wallDark);
            canvas.FillRect(27, 48, 10, 10, new Color32(20, 16, 12, 255)); // вход
        }

        private static void DrawGoblinTotem(PixelCanvas canvas, int variant)
        {
            var pal = WorldPalettes.Biomes["goblin"];
            canvas.FillRect(0, 0, 64, 64, WorldPalettes.Col(pal.Grass));
            var rng = new System.Random(variant * 47 + 31);
            for (int i = 0; i < 24; i++)
                canvas.FillRect(rng.Next(0, 64), rng.Next(0, 64), 1, 2,
                    WorldPalettes.Col(pal.GrassDark));
            var wood = WorldPalettes.Col(pal.Trunk);
            var woodDark = WorldPalettes.Col(pal.TreeDark);
            canvas.FillRect(24, 14, 16, 46, wood);                // столб
            canvas.FillRect(36, 14, 4, 46, woodDark);
            canvas.FillRect(20, 58, 24, 5, woodDark);             // основание
            var bone = WorldPalettes.Col(WorldPalettes.Bone);
            canvas.FillCircle(32, 12, 7, bone);                   // череп на вершине
            canvas.FillCircle(29, 11, 2, new Color32(20, 16, 12, 255));
            canvas.FillCircle(35, 11, 2, new Color32(20, 16, 12, 255));
            canvas.FillRect(28, 17, 8, 2, new Color32(90, 80, 66, 255));
            canvas.FillRect(24, 26, 16, 3, new Color32(150, 44, 32, 255)); // узоры
            canvas.FillRect(24, 36, 16, 3, new Color32(60, 44, 30, 255));
            canvas.FillRect(24, 44, 16, 3, new Color32(150, 44, 32, 255));
            for (int i = 0; i < 5; i++)                           // засечки
                canvas.FillRect(24 + rng.Next(0, 14), 30 + rng.Next(0, 26),
                    2, 2, woodDark);
        }

        private static void DrawGoblinCampfire(PixelCanvas canvas, int variant)
        {
            var pal = WorldPalettes.Biomes["goblin"];
            canvas.FillRect(0, 0, 64, 64, WorldPalettes.Col(pal.Grass));
            var rng = new System.Random(variant * 53 + 23);
            for (int i = 0; i < 20; i++)
                canvas.FillRect(rng.Next(0, 64), rng.Next(0, 64), 1, 2,
                    WorldPalettes.Col(pal.GrassDark));
            canvas.FillCircle(32, 38, 15, new Color32(42, 36, 30, 255));
            var stone = WorldPalettes.Col(WorldPalettes.Stone);
            for (int i = 0; i < 8; i++)                           // кольцо камней
            {
                double a = i * Math.PI / 4 + 0.4;
                canvas.FillCircle(32 + (int)(Math.Cos(a) * 14),
                    38 + (int)(Math.Sin(a) * 11), 3, stone);
            }
            var log = WorldPalettes.Col(pal.Trunk);
            canvas.FillRect(22, 40, 20, 4, log);                  // поленья крестом
            canvas.FillRect(28, 34, 4, 16, log);
            canvas.FillCircle(32, 32, 12, Glow(WorldPalettes.FireGlow, 70));
            canvas.FillCircle(32, 34, 7, Full(WorldPalettes.FireFlame));
            canvas.FillCircle(32, 36, 4, Full(WorldPalettes.FireCore));
        }

        private static void DrawGoblinPlaza(PixelCanvas canvas, int variant)
        {
            canvas.FillRect(0, 0, 64, 64, new Color32(84, 72, 52, 255)); // утоптанная земля
            var rng = new System.Random(variant * 83 + 73);
            for (int i = 0; i < 36; i++)
                canvas.FillRect(rng.Next(0, 62), rng.Next(0, 62),
                    2 + rng.Next(0, 3), 2,
                    rng.Next(2) == 0 ? new Color32(70, 60, 44, 255)
                                     : new Color32(96, 84, 62, 255));
            for (int i = 0; i < 5; i++)                           // втоптанные камни
                canvas.FillRect(rng.Next(2, 58), rng.Next(2, 58), 4, 3,
                    WorldPalettes.Col(WorldPalettes.Stone));
        }

        private static void DrawGoblinPath(PixelCanvas canvas, int variant)
        {
            canvas.FillRect(0, 0, 64, 64, new Color32(92, 78, 56, 255));
            var rng = new System.Random(variant * 89 + 79);
            for (int i = 0; i < 28; i++)
                canvas.FillRect(rng.Next(0, 62), rng.Next(0, 62), 2, 2,
                    rng.Next(2) == 0 ? new Color32(78, 66, 48, 255)
                                     : new Color32(104, 90, 64, 255));
            var pal = WorldPalettes.Biomes["goblin"];
            for (int i = 0; i < 8; i++)                           // трава по краям
                canvas.FillRect(rng.Next(0, 64), rng.Next(0, 64), 1, 3,
                    WorldPalettes.Col(pal.GrassDry));
        }

        // ── Руины древнего города + рунический пол археозоны ──

        private static void DrawRuinsWall(PixelCanvas canvas, int variant)
        {
            canvas.FillRect(0, 0, 64, 64, new Color32(46, 42, 38, 255)); // раствор
            var rng = new System.Random(variant * 59 + 43);
            var stone = WorldPalettes.Col(WorldPalettes.Stone);
            var stoneDark = WorldPalettes.Col(WorldPalettes.StoneDark);
            // Кладка с обрушенным верхом: верхний ряд — редкие целые кирпичи.
            for (int row = 0; row < 5; row++)
            {
                int y = 4 + row * 12;
                for (int x = -8; x < 64; x += 26)
                {
                    int off = (row % 2) * 13;
                    if (row == 0 && rng.NextDouble() < 0.6) continue; // обрушение
                    float f = 0.8f + (float)rng.NextDouble() * 0.35f;
                    canvas.FillRect(x + off, y, 24, 10,
                        new Color32((byte)(stone.r * f), (byte)(stone.g * f),
                            (byte)(stone.b * f), 255));
                    canvas.FillRect(x + off, y + 10, 24, 2,
                        new Color32(30, 27, 24, 255));
                }
            }
            for (int i = 0; i < 8; i++)                           // обломки у подножия
                canvas.FillRect(rng.Next(0, 58), rng.Next(48, 60),
                    3 + rng.Next(0, 4), 3,
                    rng.Next(2) == 0 ? stone : stoneDark);
        }

        private static void DrawRuinsStatue(PixelCanvas canvas, int variant)
        {
            DrawRuinsFloorBase(canvas, variant);
            var rng = new System.Random(variant * 61 + 51);
            var sil = WorldPalettes.Col(WorldPalettes.StoneDark);
            var silLight = new Color32(70, 68, 62, 255);
            canvas.FillRect(16, 54, 32, 8, sil);                  // постамент
            canvas.FillRect(20, 26, 24, 28, sil);                 // тело
            canvas.FillRect(16, 28, 32, 6, sil);                  // плечи
            canvas.FillCircle(32, 18, 7, sil);                    // голова
            canvas.FillRect(46, 14, 5, 30, sil);                  // меч/посох
            canvas.FillRect(20, 30, 3, 24, silLight);             // блик по боку
            if (rng.NextDouble() < 0.5)                           // скол на плече
                canvas.FillRect(18, 28, 5, 3, silLight);
        }

        private static void DrawRuinsFloor(PixelCanvas canvas, int variant)
        {
            DrawRuinsFloorBase(canvas, variant);
            var rng = new System.Random(variant * 67 + 61);
            var crack = new Color32(38, 36, 33, 255);
            for (int c = 0; c < 3; c++)                           // трещины плит
            {
                int x = rng.Next(4, 56), y = rng.Next(4, 56);
                for (int s = 0; s < 6; s++)
                {
                    canvas.FillRect(x, y, 2, 2, crack);
                    x += rng.Next(-4, 5);
                    y += rng.Next(2, 5);
                }
            }
            var moss = new Color32(64, 74, 52, 255);
            for (int i = 0; i < 5; i++)
                canvas.FillRect(rng.Next(0, 60), rng.Next(0, 60), 3, 2, moss);
        }

        /// <summary>Общий фон плитов руин (пол и под статуями/колоннами).</summary>
        private static void DrawRuinsFloorBase(PixelCanvas canvas, int variant)
        {
            canvas.FillRect(0, 0, 64, 64, new Color32(74, 70, 64, 255));
            var rng = new System.Random(variant * 71 + 59);
            for (int y = 0; y < 64; y += 16)
                for (int x = 0; x < 64; x += 16)
                {
                    float f = 0.9f + (float)rng.NextDouble() * 0.15f;
                    canvas.FillRect(x + 1, y + 1, 14, 14,
                        new Color32((byte)(74 * f), (byte)(70 * f),
                            (byte)(64 * f), 255));
                }
            for (int y = 0; y < 64; y += 16)
                canvas.FillRect(0, y, 64, 1, new Color32(44, 42, 38, 255));
            for (int x = 0; x < 64; x += 16)
                canvas.FillRect(x, 0, 1, 64, new Color32(44, 42, 38, 255));
        }

        private static void DrawRuinsPillar(PixelCanvas canvas, int variant)
        {
            DrawRuinsFloorBase(canvas, variant);
            var rng = new System.Random(variant * 73 + 67);
            var stone = WorldPalettes.Col(WorldPalettes.Stone);
            var stoneDark = WorldPalettes.Col(WorldPalettes.StoneDark);
            canvas.FillRect(16, 2, 32, 8, new Color32(108, 104, 96, 255)); // капитель
            canvas.FillRect(16, 54, 32, 8, stone);                // база
            canvas.FillRect(20, 10, 24, 44, stone);               // ствол
            canvas.FillRect(26, 10, 3, 44, stoneDark);            // каннелюры
            canvas.FillRect(34, 10, 3, 44, stoneDark);
            if (rng.NextDouble() < 0.6)                           // трещина в стволе
                for (int s = 0; s < 5; s++)
                    canvas.FillRect(40, 16 + s * 6, 2, 4, stoneDark);
        }

        private static void DrawDungeonRuins(PixelCanvas canvas, int variant)
        {
            // Тёмный каменный пол археозоны вокруг входа в подземелье.
            canvas.FillRect(0, 0, 64, 64, new Color32(52, 50, 46, 255));
            var rng = new System.Random(variant * 79 + 71);
            for (int y = 0; y < 64; y += 21)
                for (int x = 0; x < 64; x += 21)
                {
                    float f = 0.9f + (float)rng.NextDouble() * 0.18f;
                    canvas.FillRect(x + 1, y + 1, 19, 19,
                        new Color32((byte)(58 * f), (byte)(56 * f),
                            (byte)(52 * f), 255));
                }
            // Рандомный рунический штрих — светящийся знак на плите.
            var rune = new Color32(120, 168, 220, 200);
            canvas.FillRect(8 + rng.Next(0, 24) - 3, 8 + rng.Next(0, 24) - 3,
                12, 12, new Color32(120, 168, 220, 40));          // нимб руны
            int rx = 14 + rng.Next(0, 24), ry = 14 + rng.Next(0, 24);
            for (int s = 0; s < 4; s++)
            {
                int dx = rng.Next(-6, 7), dy = rng.Next(-6, 7);
                canvas.FillRect(rx + dx, ry + dy, 3, 3, rune);
                canvas.FillRect(rx + dx / 2, ry + dy / 2, 2, 2, rune);
            }
            canvas.FillRect(rx, ry, 2, 10, rune);                 // ось руны
        }

        /// <summary>Затемнить Color32 (без Xna-расширений).</summary>
        private static Color32 Darken(Color32 c, float f) =>
            new((byte)(c.r * f), (byte)(c.g * f), (byte)(c.b * f), 255);

        /// <summary>Осветлить Color32 (без Xna-расширений).</summary>
        private static Color32 Lighten(Color32 c, float f) =>
            new((byte)Math.Min(255, c.r * f), (byte)Math.Min(255, c.g * f),
                (byte)Math.Min(255, c.b * f), 255);

        private static Color32 Glow((byte, byte, byte) c, byte alpha) =>
            new(c.Item1, c.Item2, c.Item3, alpha);

        private static Color32 Full((byte, byte, byte) c) =>
            new(c.Item1, c.Item2, c.Item3, 255);

        /// <summary>Тип тайла для отрисовки (parity MonoGame TileRenderer.TileKindAt).</summary>
        public static string TileKindAt(Dungeon d, int x, int y)
        {
            // Собранные ресурсы имеют два состояния: дерево → пень,
            // рудный камень → пустая порода. Раньше клетка продолжала
            // рисовать целое дерево/стену даже после рубки.
            if (d.Harvestables.TryGetValue((x, y), out var harvest))
            {
                if (harvest.Kind == "tree" && !harvest.Has) return "tree_stump";
                if (harvest.Kind == "ore") return harvest.Has ? "ore_rock" : "ore_empty";
            }
            var tile = d.TileAt(x, y);
            if (tile == Tile.Wall) return WallKindFor(d, x, y);
            if (tile == Tile.Stairs) return "stairs";
            if (tile == Tile.Exit) return "exit";
            if (tile == Tile.Gate) return "gate";
            return GroundKindFor(d, x, y);
        }

        // ── Виды поверхности по локации (LocationKey из карты) ──

        private static string WallKindFor(Dungeon d, int x, int y)
        {
            switch (d.LocationKey)
            {
                case null:
                    return Overworld.WallKind(x, y);
                case "village":
                    // За стеной — единый сосновый массив (без пестроты биомов)
                    return Overworld.InVillage(x, y) ? "wall" : "tree_pine";
                case "goblin_village":
                    return "tree_dark";
                case "mine":
                    return "mine_wall";
                case "ruins":
                    return "city_ruins_wall";
                default:
                    return d.LocationKey switch
                    {
                        "pine" => "tree_pine",
                        "birch" => "tree_birch",
                        "rock" => "rock",
                        "autumn" => "tree_autumn",
                        "swamp" => "tree_swamp",
                        "meadow" => "tree_meadow",
                        "dead" => "tree_dead",
                        "beach" => "tree_pine",
                        "graveyard" => "tree_dead",
                        _ => "wall",
                    };
            }
        }

        /// <summary>
        /// Поверхность, на которой стоит стена/объект (дерево, скала, статуя).
        /// PNG-объекты имеют прозрачный фон, поэтому под ними нужно рисовать
        /// землю, иначе вокруг кроны виден фон камеры.
        /// </summary>
        public static string? BaseGroundKindAt(Dungeon d, int x, int y)
        {
            if (d.TileAt(x, y) != Tile.Wall) return null;
            return GroundKindFor(d, x, y);
        }

        private static string GroundKindFor(Dungeon d, int x, int y)
        {
            switch (d.LocationKey)
            {
                case null:
                    return Overworld.GroundKind(x, y);
                case "village":
                    if (Locations.RoadCells("village").Contains((x, y)) ||
                        Overworld.IsRoad(x, y)) return "road";
                    return Overworld.InVillage(x, y) ? "village_floor" : "grass_pine";
                case "goblin_village":
                    return "grass_goblin";
                case "mine":
                    return "mine_ground";
                case "ruins":
                    return "village_floor";
                case "beach":
                    return "grass_beach";
                default:
                    return Locations.RoadCells(d.LocationKey).Contains((x, y))
                        ? "road" : $"grass_{d.LocationKey}";
            }
        }
    }
}
