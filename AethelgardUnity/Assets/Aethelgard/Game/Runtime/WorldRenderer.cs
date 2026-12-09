using System.Collections.Generic;
    using Aethelgard.Systems;
    using Aethelgard.Render;
    using Aethelgard.UI;
    using UnityEngine;
    using XnaColor = Microsoft.Xna.Framework.Color;

    namespace Aethelgard.Runtime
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
    /// <summary>
    /// Отрисовка мира: тайлы видимого окна + сущности (монстры, NPC, игрок).
    /// Мир рисуется сеткой SpriteRenderer'ов (пул), спрайты — из SpriteStore
    /// (процедурные 64×64, parity GameRenderer MonoGame-версии).
    /// Камера центрируется на игроке и работает в дизайн-координатах.
    /// </summary>
    public class WorldRenderer
    {
        private const int Tile = Config.TileSize;

        private readonly GameObject _root;
        private readonly Camera _camera;
        private readonly TileRenderer _tiles = new();
        private readonly Dictionary<(int, int), SpriteRenderer> _tilePool = new();
        private readonly Dictionary<Entity, SpriteRenderer> _entityPool = new();
        private readonly Dictionary<Entity, Transform> _championRings = new();
        private readonly Dictionary<Entity, (string Key, XnaColor Color, bool Boss, Sprite Sprite)> _spriteCache = new();
        private readonly HashSet<Entity> _aliveBuffer = new();
        private readonly List<Entity> _deadBuffer = new();
        private SpriteRenderer? _playerSr;
        private Transform? _playerT;
        private SpriteRenderer? _darkness;

        // ── Погода (дождь/туман) — оверлеи поверх мира, сортировка 7 ──
        private GameObject? _rainGroup;
        private readonly List<(SpriteRenderer Sr, float X, float Phase, float Speed)> _rain
            = new();
        private GameObject? _fogGroup;
        private readonly SpriteRenderer[] _fog = new SpriteRenderer[2];
        private static Sprite? _rainSprite;
        private static Sprite? _fogSprite;

        public WorldRenderer(Transform parent, Camera camera)
        {
            _camera = camera;
            _camera.orthographic = true;
            // Видимое окно 20×8 тайлов, как Config.ViewW/H; центр камеры на игроке
            _camera.orthographicSize = Config.ViewH * Tile / 2f;
            _root = new GameObject("World");
            _root.transform.SetParent(parent, false);
        }

        /// <summary>Мировая позиция тайла (x,y) — тайлы идут сверху-вниз.</summary>
        public static Vector3 TileWorld(int x, int y, int mapH) =>
            new(x * Tile + Tile / 2f, (mapH - 1 - y) * Tile + Tile / 2f, 0f);

        public void Draw(GameController game)
        {
            var map = game.CurrentMap;
            if (map == null || game.Player == null) return;
            // Размер текущей карты (оверворлд 210×105, деревня 150×105,
            // биомы 180×105) — окно рендера и координаты считаем по ней
            int mapH = map.H;
            int mapW = map.W;

            // Камера на игроке
            var ppos = TileWorld(game.Player.X, game.Player.Y, mapH);
            _playerT = _root.transform.Find("Player");
            if (_playerT != null)
            {
                var pt = _playerT.position;
                _camera.transform.position = new Vector3(pt.x, pt.y, -10f);
            }

            // ── Тайлы видимого окна (culling по размеру текущей карты) ──
            int x0 = Mathf.Clamp(game.Player.X - Config.ViewW / 2 - 1, 0, mapW - 1);
            int x1 = Mathf.Min(mapW, x0 + Config.ViewW + 2);
            int y0 = Mathf.Clamp(game.Player.Y - Config.ViewH / 2 - 1, 0, mapH - 1);
            int y1 = Mathf.Min(mapH, y0 + Config.ViewH + 2);

            var used = new HashSet<(int, int)>();
            for (int y = y0; y < y1; y++)
            {
                for (int x = x0; x < x1; x++)
                {
                    used.Add((x, y));
                    if (!_tilePool.TryGetValue((x, y), out var sr))
                    {
                        var go = new GameObject($"tile_{x}_{y}");
                        go.transform.SetParent(_root.transform, false);
                        go.transform.position = TileWorld(x, y, mapH);
                        sr = go.AddComponent<SpriteRenderer>();
                        _tilePool[(x, y)] = sr;
                    }
                    string kind = TileRenderer.TileKindAt(map, x, y);
                    int variant = (x * 7 + y * 13) % 4;
                    sr.sprite = SpriteFromTile(_tiles.GetTile(kind, variant, 1f));
                    sr.sortingOrder = 0;
                }
            }

            // Скрываем тайлы вне окна (пул)
            foreach (var kv in _tilePool)
                kv.Value.gameObject.SetActive(used.Contains(kv.Key));

            // ── Предметы на полу (маркер скрывается, когда предмет подняли) ──
            var itemsShown = new HashSet<(int, int)>();
            foreach (var kv in map.Items)
            {
                if (!_tilePool.TryGetValue(kv.Key, out var tsr) || tsr == null) continue;
                // Маркеры предметов рисуются поверх тайла маленьким квадратом
                var child = tsr.transform.Find("item");
                if (child == null)
                {
                    var go = new GameObject("item");
                    go.transform.SetParent(tsr.transform, false);
                    var r = go.AddComponent<SpriteRenderer>();
                    r.sortingOrder = 2;
                    r.sprite = MakeRectSprite(MapPalette.Item, 14);
                    child = go.transform;
                }
                child.gameObject.SetActive(true);
                itemsShown.Add(kv.Key);
            }
            // Подобранные предметы: гасим маркеры на тайлах без предмета
            foreach (var kv in _tilePool)
            {
                var child = kv.Value.transform.Find("item");
                if (child != null && child.gameObject.activeSelf &&
                    !itemsShown.Contains(kv.Key))
                    child.gameObject.SetActive(false);
            }

            // ── Сущности (монстры/NPC + спутники игрока) ──
            var entities = new List<Entity>(map.Monsters);
            entities.AddRange(map.Companions);
            DrawEntities(entities, game, mapH);

            // ── Игрок ──
            if (_playerSr == null)
            {
                var go = new GameObject("Player");
                go.transform.SetParent(_root.transform, false);
                _playerSr = go.AddComponent<SpriteRenderer>();
                _playerSr.sortingOrder = 5;
            }
            var cls = game.Player.ClassKey is { Length: > 0 } ck
                ? ClassData.Get(ck) : null;
            var pcolor = cls?.Color ?? new XnaColor(120, 230, 130);
            _playerSr.sprite = SpriteStore.Get(
                "player_" + (cls?.Key ?? "warrior"), pcolor);
            // Боевая анимация игрока: тот же выпад/вспышка, что у монстров.
            AnimationSystem.Update(game.Player, Time.deltaTime);
            var (plungeX, plungeY) = AnimationSystem.LungeOffset(game.Player);
            // «Золотой глиф» (трофейная лавка старейшины): спрайт золотится
            var baseTint = game.Player.GoldGlyph
                ? new Color(1f, 0.84f, 0.35f) : Color.white;
            _playerSr.color = Color.Lerp(baseTint,
                new Color(1f, 0.35f, 0.30f, 1f), AnimationSystem.HurtFlash(game.Player));
            float pSquash = AnimationSystem.HurtScale(game.Player);
            _playerSr.transform.localScale = new Vector3(pSquash, pSquash, 1f);
            _playerSr.transform.position = ppos + new Vector3(plungeX, -plungeY, 0);
            _playerSr.gameObject.SetActive(true);

            // ── Тьма (game_renderer._draw_darkness): оверлей (5,7,12) с
            //    радиальной «дырой»; НОЧЬЮ гуще (α 200 против 135) и радиус
            //    дыры с поправкой Rules.ViewRadiusMod (ночь −1, туман −2,
            //    кламп ≥2 тайла) ──
            if (_darkness == null)
            {
                var dgo = new GameObject("Darkness");
                dgo.transform.SetParent(_root.transform, false);
                _darkness = dgo.AddComponent<SpriteRenderer>();
                _darkness.sortingOrder = 6;
                _darkness.sprite = UiKit.RadialGradient(256, 1.7f);
            }
            float darkAlpha = Config.IsNight() ? 200f / 255f : 135f / 255f;
            _darkness.color = new Color(5f / 255f, 7f / 255f, 12f / 255f, darkAlpha);
            float darkDiameter = 2f * Math.Max(2,
                Config.FovRadius + 1 + Rules.ViewRadiusMod + game.Player.VisionBonus) * Tile;
            var dbounds = _darkness.sprite.bounds;
            _darkness.transform.localScale = new Vector3(
                darkDiameter / dbounds.size.x, darkDiameter / dbounds.size.y, 1f);
            _darkness.transform.position = ppos;

            // ── Погода: дождь (96 полос 2×12, два слоя 600/900 px/с) и туман
            //    (два RadialGradient-пятна, медленный дрейф) ──
            UpdateWeatherOverlay();
        }

        private void UpdateWeatherOverlay()
        {
            bool rain = Config.Weather == Weather.Rain;
            bool fog = Config.Weather == Weather.Fog;

            // Дождь: полосы падают вниз, слой ближе — быстрее (600/900 px/с)
            if (rain)
            {
                if (_rainGroup == null) BuildRain();
                _rainGroup.SetActive(true);
                var camPos = _camera.transform.position;
                float w = Config.ViewW * Tile, h = Config.ViewH * Tile;
                float t = Time.time;
                foreach (var (sr, x, phase, speed) in _rain)
                {
                    float y = camPos.y + h / 2f - ((phase + t * speed) % (h + 24f));
                    sr.transform.position = new Vector3(camPos.x - w / 2f + x, y, 0f);
                }
            }
            else if (_rainGroup != null)
                _rainGroup.SetActive(false);

            // Туман: два полупрозрачных пятна 256×256 (масштаб ×5), медленный
            // дрейф по синусам в противофазе
            if (fog)
            {
                if (_fogGroup == null) BuildFog();
                _fogGroup.SetActive(true);
                var camPos = _camera.transform.position;
                float t = Time.time;
                for (int i = 0; i < _fog.Length; i++)
                {
                    if (_fog[i] == null) continue;
                    float dx = Mathf.Sin(t * (0.03f + 0.011f * i)) * 320f
                        + (i == 0 ? -160f : 160f);
                    float dy = Mathf.Cos(t * (0.022f + 0.009f * i)) * 180f;
                    _fog[i].transform.position = new Vector3(camPos.x + dx, camPos.y + dy, 0f);
                }
            }
            else if (_fogGroup != null)
                _fogGroup.SetActive(false);
        }

        private void BuildRain()
        {
            _rainGroup = new GameObject("WeatherRain");
            _rainGroup.transform.SetParent(_root.transform, false);
            if (_rainSprite == null)
            {
                var canvas = new PixelCanvas(2, 12);
                canvas.Clear(new Color32(170, 200, 240, 180));
                _rainSprite = Sprite.Create(canvas.ToTexture(),
                    new Rect(0, 0, 2, 12), new Vector2(0.5f, 0.5f), 1f);
            }
            var rng = new System.Random();
            float w = Config.ViewW * Tile, h = Config.ViewH * Tile;
            for (int i = 0; i < 96; i++)
            {
                var go = new GameObject($"rain_{i}");
                go.transform.SetParent(_rainGroup.transform, false);
                var sr = go.AddComponent<SpriteRenderer>();
                sr.sprite = _rainSprite;
                sr.sortingOrder = 7;
                // Два слоя: первые 48 полос — 600 px/с, остальные — 900 px/с
                float speed = i < 48 ? 600f : 900f;
                _rain.Add((sr, rng.Next(0, (int)w),
                    (float)(rng.NextDouble() * (h + 24f)), speed));
            }
        }

        private void BuildFog()
        {
            _fogGroup = new GameObject("WeatherFog");
            _fogGroup.transform.SetParent(_root.transform, false);
            if (_fogSprite == null)
                _fogSprite = UiKit.RadialGradient(256, 1.7f);
            for (int i = 0; i < _fog.Length; i++)
            {
                var go = new GameObject($"fog_{i}");
                go.transform.SetParent(_fogGroup.transform, false);
                var sr = go.AddComponent<SpriteRenderer>();
                sr.sprite = _fogSprite;
                sr.sortingOrder = 7;
                sr.color = new Color(200f / 255f, 205f / 255f, 215f / 255f, 70f / 255f);
                sr.transform.localScale = new Vector3(5f, 5f, 1f); // 256 → 1280 px
                _fog[i] = sr;
            }
        }

        private void DrawEntities(List<Entity> entities, GameController game, int mapH)
        {
            _aliveBuffer.Clear();
            if (entities != null)
            {
                foreach (var e in entities)
                {
                    if (e == null || !e.Alive) continue;
                    _aliveBuffer.Add(e);
                    if (!_entityPool.TryGetValue(e, out var sr) || sr == null)
                    {
                        var go = new GameObject("ent_" + e.Name);
                        go.transform.SetParent(_root.transform, false);
                        sr = go.AddComponent<SpriteRenderer>();
                        sr.sortingOrder = 4;
                        _entityPool[e] = sr;
                    }
                    bool boss = e.Boss;
                    string key = !string.IsNullOrEmpty(e.MonsterKey)
                        ? e.MonsterKey : e.Name.ToLowerInvariant();
                    if (!_spriteCache.TryGetValue(e, out var cached) ||
                        cached.Key != key || cached.Boss != boss ||
                        !cached.Color.Equals(e.Color))
                    {
                        var sprite = SpriteStore.Get(key, e.Color, boss);
                        _spriteCache[e] = (key, e.Color, boss, sprite);
                        sr.sprite = sprite;
                    }
                    else
                    {
                        sr.sprite = cached.Sprite;
                    }
                    // Боевая анимация: тик таймеров, выпад по направлению взгляда
                    // и вспышка/сжатие при уроне (см. AnimationSystem).
                    AnimationSystem.Update(e, Time.deltaTime);
                    var (lungeX, lungeY) = AnimationSystem.LungeOffset(e);
                    // Idle-покачивание (ANIM_IDLE_AMP 2.5px, sin(t·4)) — python
                    float bob = Mathf.Sin(Time.time * 4f + (e.X + e.Y) * 0.7f) * 2.5f;
                    // В мире ось Y инвертирована относительно карты.
                    sr.transform.position = TileWorld(e.X, e.Y, mapH) +
                        new Vector3(lungeX, bob - lungeY, 0);
                    float hurt = AnimationSystem.HurtFlash(e);
                    sr.color = Color.Lerp(Color.white,
                        new Color(1f, 0.35f, 0.30f, 1f), hurt);
                    float squash = AnimationSystem.HurtScale(e);
                    sr.transform.localScale = new Vector3(squash, squash, 1f);
                    sr.gameObject.SetActive(true);
                    // Чемпион (#7): фиолетовое кольцо-обводка (parity с красной
                    // обводкой босса в desktop GameRenderer) — по флагу Champion
                    if (e.ChampionFlags == 0)
                    {
                        if (_championRings.TryGetValue(e, out var inactiveRing) &&
                            inactiveRing != null)
                            inactiveRing.gameObject.SetActive(false);
                    }
                    else
                    {
                        DrawChampionRing(e);
                    }
                }
            }
            // Убираем мёртвых/ушедших
            _deadBuffer.Clear();
            foreach (var kv in _entityPool)
                if (!_aliveBuffer.Contains(kv.Key) || !kv.Key.Alive)
                    _deadBuffer.Add(kv.Key);
            foreach (var e in _deadBuffer)
            {
                if (_entityPool.TryGetValue(e, out var sr) && sr != null)
                    UnityEngine.Object.Destroy(sr.gameObject);
                _entityPool.Remove(e);
                _championRings.Remove(e);
                _spriteCache.Remove(e);
            }
        }

        /// <summary>Фиолетовое кольцо чемпиона (Champion != 0) — дочерний
        /// SpriteRenderer под спрайтом сущности; умирает вместе с родителем.</summary>
        private void DrawChampionRing(Entity e)
        {
            if (!_entityPool.TryGetValue(e, out var sr) || sr == null) return;
            if (!_championRings.TryGetValue(e, out var ring) || ring == null)
            {
                var go = new GameObject("champion_ring");
                go.transform.SetParent(sr.transform, false);
                var r = go.AddComponent<SpriteRenderer>();
                r.sortingOrder = 3; // под сущностью (4), над тайлами/предметами
                r.sprite = ChampionRingSprite();
                ring = go.transform;
                _championRings[e] = ring;
            }
            ring.gameObject.SetActive(true);
        }

        private static Sprite? _championRing;

        /// <summary>Кольцо 96×96 (полоса ~3.5 px) — parity с
        /// DrawCircleOutline в desktop-рендере; цвет фиолетовый (160,70,220).
        /// Полоса рисуется по дистанции от центра: FillRect/Blend не умеет
        /// «стирать» (α=0 сохраняет dst), поэтому пиксели ставятся напрямую.</summary>
        private static Sprite ChampionRingSprite()
        {
            if (_championRing != null) return _championRing;
            const int size = 96;
            const float mid = (size - 1) / 2f;
            const float rOuter = 44f, rInner = 40.5f;
            var canvas = new PixelCanvas(size, size);
            canvas.Clear(new Color32(0, 0, 0, 0));
            var purple = new Color32(160, 70, 220, 255);
            for (int y = 0; y < size; y++)
                for (int x = 0; x < size; x++)
                {
                    float d = Mathf.Sqrt((x - mid) * (x - mid) + (y - mid) * (y - mid));
                    if (d <= rOuter && d >= rInner) canvas.SetPixel(x, y, purple);
                }
            _championRing = Sprite.Create(canvas.ToTexture(),
                new Rect(0, 0, size, size), new Vector2(0.5f, 0.5f), 1f);
            return _championRing;
        }

        private static readonly Dictionary<Color32, Sprite> _rectSprites = new();
        public static Sprite MakeRectSprite(Color32 c, int px)
        {
            // Спрайт на каждый цвет (раньше кэш игнорировал цвет — баг)
            if (_rectSprites.TryGetValue(c, out var sp) && sp != null) return sp;
            var canvas = new PixelCanvas(px, px);
            canvas.Clear(c);
            sp = Sprite.Create(canvas.ToTexture(),
                new Rect(0, 0, px, px), new Vector2(0.5f, 0.5f), 1f);
            _rectSprites[c] = sp;
            return sp;
        }

        private static readonly Dictionary<Texture2D, Sprite> _tileSprites = new();
        private static Sprite SpriteFromTile(Texture2D tex)
        {
            if (_tileSprites.TryGetValue(tex, out var sp) && sp != null) return sp;
            sp = Sprite.Create(tex, new Rect(0, 0, tex.width, tex.height),
                new Vector2(0.5f, 0.5f), 1f); // 1px = 1 юнит
            _tileSprites[tex] = sp;
            return sp;
        }
    }
}
