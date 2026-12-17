using System;
using System.Collections.Generic;
using Microsoft.Xna.Framework;
using System.Linq;
using Aethelgard.BaseClass;
using Aethelgard.Entities;
using Aethelgard.Entities.Monsters;
using Aethelgard.Structs;
using Aethelgard.World;
using Aethelgard.Systems;
using Aethelgard.Data;
using Aethelgard.Net;

namespace Aethelgard.Systems
{

    /// <summary>Погода: ясно (0), дождь (1), туман (2).</summary>
    public enum Weather
    {
        Clear = 0,
        Rain = 1,
        Fog = 2,
    }

    /// <summary>
    /// Central configuration: constants, colors, balance.
    /// Ported from Python core/config.py.
    /// </summary>
    public static class Config
    {
        // ── День/ночь, погода, скорость игры ──
        /// <summary>Время суток 0..24 (часы; 9.0 = 09:00). Течёт в GameController.Update.</summary>
        // volatile: значение читают рендер и MP-потоки, пишет тик симуляции.
        public static volatile float TimeOfDay = 9f;
        /// <summary>Длина суток в секундах РЕАЛЬНОГО времени (1200 = 20 минут).</summary>
        public const float DayLengthSec = 1200f;
        /// <summary>Ночь: до 6:00 и с 20:00. Используется Rules/рендером/расписаниями NPC.</summary>
        public static bool IsNight() => TimeOfDay < 6f || TimeOfDay >= 20f;

        /// <summary>Текущая погода (меняется таймером GameController, шансы 60/25/15).</summary>
        public static volatile Weather Weather = Aethelgard.Systems.Weather.Clear;
        /// <summary>Множитель скорости игры (дев-команда speed; применяется к dt в SP-тике).</summary>
        public static volatile float GameSpeed = 1f;

        /// <summary>Сброс изменяемого runtime-состояния к старту нового забега.</summary>
        public static void ResetRuntime()
        {
            TimeOfDay = 9f;
            Weather = Aethelgard.Systems.Weather.Clear;
            GameSpeed = 1f;
        }
        // ── Paths ──
        /// <summary>Каталог, из которого запущен процесс (только чтение ресурсов).</summary>
        public static readonly string BaseDir = AppContext.BaseDirectory;

        /// <summary>
        /// Единый записываемый каталог данных игры. Порядок:
        /// ETHELGARD_DATA_DIR → %APPDATA%/Aethelgard. Раньше здесь был
        /// AppContext.BaseDirectory: в Unity Editor это каталог установки
        /// Unity, куда писать настройки/MP-сейвы нельзя.
        /// </summary>
        public static readonly string DataDir = ResolveDataDir();

        private static string ResolveDataDir()
        {
            string? env = Environment.GetEnvironmentVariable("ETHELGARD_DATA_DIR");
            if (!string.IsNullOrWhiteSpace(env)) return env;
            string appData = Environment.GetFolderPath(
                Environment.SpecialFolder.ApplicationData);
            if (string.IsNullOrWhiteSpace(appData))
                appData = Environment.GetFolderPath(
                    Environment.SpecialFolder.LocalApplicationData);
            return System.IO.Path.Combine(appData, "Aethelgard");
        }
    
        // ── Генерация мира ──
        /// <summary>Базовое зерно мира. Одинаковое зерно → одинаковая карта.</summary>
        public const int WorldSeed = 20261121;
    
        // ── Map dimensions ──
        public const int TileSize = 64;
        public const int HudHeight = 170;
        // Мир ×1.5 («открытый мир»): оверворлд 210×105 (был 140×70),
        // высота масштабируется вместе с шириной. Все захардкоженные
        // позиции мира масштабированы ×1.5 с округлением.
        public const int MapW = 210;
        public const int MapH = 105;
        // Исторический размер старой зоны 8 биомов (запад карты,
        // восточнее — Дикие земли гоблинов): 150×105 (был 100×70).
        public const int LegacyMapW = 150;
        public const int LegacyMapH = 105;
        // Подземелья не масштабируем (ТЗ: «подземелья НЕ трогать») —
        // отдельный размер, чтобы DungeonGen не вырос вместе с оверворлдом.
        public const int DungeonMapW = 140;
        public const int DungeonMapH = 70;
    
        // ── Resolution ──
        // Дизайн-разрешение рендер-таргета. 1920×1080 — 1:1 с типичным окном,
        // интерфейс и мир не растягиваются → картинка резкая.
        public const int ScreenW = 1920;
        public const int ScreenH = 1080;
    
        public static int ViewW => ScreenW / TileSize;            // 20
        public static int ViewH => (ScreenH - HudHeight) / TileSize; // 8
    
        public static int HudHeightActual => ScreenH - ViewH * TileSize;
        public static (int X, int Y) ViewOrigin => ((ScreenW - ViewW * TileSize) / 2, 0);
    
        // ── Game parameters ──
        public const int FovRadius = 9;
        /// <summary>Радиус сущностей в MP-снапшоте (0 — без фильтра).</summary>
        public const int SnapshotRadius = 40;
        public const bool FogOfWarEnabled = false;
        // MaxDepth — конец СЮЖЕТНОГО подземелья (1..20), потолка генерации
        // больше нет: глубже — «Глубины» (#13), бесконечный эндгейм
        // (этажи 21, 22, … без лимита, боссы-ротация каждые 5).
        public const int MaxDepth = 20;
        // ── Глубины (#13): каждые 5 этажей глубже MaxDepth — +1 трофей
        // (ключи "depth_25", "depth_30"… в Player.BossTrophies). ──
        public const int DepthsTrophyEvery = 5;
        /// <summary>Этаж относится к «Глубинам» — бесконечной части после MaxDepth.</summary>
        public static bool IsDepths(int depth) => depth > MaxDepth;
        /// <summary>Торговец подземелья встречается каждые N этажей (включая Глубины).</summary>
        public const int MerchantEveryNFloors = 3;
        /// <summary>На этом этаже стоит торговец подземелья (3, 6, 9, … — без потолка).</summary>
        public static bool IsMerchantFloor(int depth) =>
            depth > 0 && depth % MerchantEveryNFloors == 0;
        // Исторический список до появления «Глубин» (оставлен для совместимости).
        public static readonly int[] MerchantFloors = { 3, 6, 9, 12, 15, 18 };
        public static readonly string[] OverworldMonsters = { "rat", "wolf", "boar" };
        public const int InventoryCols = 10;
        public const int InventoryRows = 10;
        public const int InventoryPageSize = InventoryCols * InventoryRows;
        public const int MaxStack = 99;
        public const int ShopPageSize = 9;
        public const int CraftPageSize = 8;
        public const int MinimapScale = 3;
        public const int MinimapMargin = 8;
        public const int RevealRadius = int.MaxValue / 4; // туман войны отключён — карта открыта целиком
        public const int SaveVersion = 8;
    
        // ── Player cooldowns (seconds) ──
        public const float PlayerMoveCooldown = 0.12f;
        public const float PlayerAttackCooldown = 0.40f;
        public const float PlayerRangedCooldown = 0.55f;
        public const float MonsterBaseCooldown = 0.35f;
        public const float StatusTickInterval = 0.50f;
        public const float RegenTickInterval = 5.00f;
        public const int RegenHpPerTick = 1;
        public const int RegenManaPerTick = 1;
        public const float HarvestRespawnTime = 120.0f;
    
        // ── Combat constants ──
        public const int DmgSpread = 1;
        public const float CritMult = 1.5f;
        public const int XpLevelGuard = 200;
        public const float DodgeCap = 0.30f;
        public const float DodgeTotalCap = 0.40f;
        public const float CritBaseCap = 0.40f;
        public const float CritTotalCap = 0.50f;
        public const int ThornsDamage = 2;
        public const float DoubleStrikeChance = 0.15f;

        // ── Защита: DEF даёт процентное снижение урона (не вычитание) ──
        // 1 DEF = 3% снижения, но не более 75% (порог главного персонажа).
        // Раньше урон был max(1, ATK − DEF): при DEF ≥ ATK персонаж получал
        // ровно 1 урон и становился неуязвимым (рыцарь против финального
        // босса — 88 с до смерти при 11 с до убийства босса).
        public const double DefReductionPerPoint = 0.03;
        public const double DefReductionCap = 0.75;

        // ── Уровень монстров: этаж + средний уровень группы на карте ──
        // effective = depth * 0.6 + avgPlayerLevel * 0.4. При нормальной
        // игре (уровень ≈ этаж) масштаб не меняется; перекачанный игрок
        // получает более крепких мобов, недоукомплектованная группа — слабее.
        public const double MonsterLevelDepthWeight = 0.60;
        public const double MonsterLevelPartyWeight = 0.40;
        public const int SkillCap = 25;
        public const int CitySafeMargin = 8;
        public const double ManaCrystalChance = 0.08;
        public const int ChatMaxLength = 120;
        public const int MaxMsgSize = 65536;
        public const int LogMaxMessages = 50;
        public const int DevConsoleMaxTries = 3;
        public const int DevConsoleLockSeconds = 30;
    
        // ── XP curve: xp_next(level) = XP_BASE * level^XP_EXPONENT ──
        // XpBase 24 (было 10): суммарный XP за зачистку этажей 1..20 при
        // текущем спавне (min(15, 4+d) мобов + боссы 150/500/700/1200) ≈ 12.9k.
        // При базе 10 это давало уровень ~30 (цель баланса — 18-22);
        // при 24 → уровень ~20-21 к 20-му этажу (5→L5, 10→L11, 15→L16,
        // 20→L21). Золото и экспонент 1.35 не тронуты.
        public const int XpBase = 24;
        public const float XpExponent = 1.35f;

        // ── XP в «Глубинах» и будущих зонах (песочница) ──
        // Сюжетное подземелье кончается на MaxDepth=20: дальше HP/ATK мобов
        // продолжают расти (ScaleStats/ScaleBossStats), а базовый XP вида —
        // нет. +12% за каждый этаж глубже MaxDepth удерживает уровень ≈
        // глубине (d25→L25, d30→L30, d40→L40) и синхронизирует
        // зарезервированные вехи классов 30/45 с этажами 30/45.
        // Этажи 1..20 не меняются — текущая кривая (L5 на d5, L15 на d14,
        // L21 на d20) сохраняется.
        public const double XpDepthGrowthPerFloor = 0.12;

        // ── Доска квестов в «Глубинах» ──
        // Базовая формула награды растёт линейно от dmin и к 30–45 этажу
        // давала лишь несколько процентов уровня. +60 XP за этаж глубже
        // MaxDepth держит контракты осмысленными, не меняя квесты 1..20.
        public const int DeepQuestXpPerFloor = 60;

        // ── Дроп с монстров ──
        // Материалы падают по таблице вида, снаряжение — отдельным роллом.
        // Шанс снаряжения растёт с глубиной (до 7.5% на обычного моба):
        // 1.5% на d1, 4.2% на d10, 7.2% на d20 и 7.5% на d30+. Элита ×3,
        // чемпион ×2, босс гарантированно получает 1 предмет. Так на этаж
        // выпадает 0–2 предмета, а не «только из сундука», при этом ранние
        // этажи не заваливают игрока снаряжением.
        public const double MonsterGearBaseChance = 0.015;
        public const double MonsterGearChancePerFloor = 0.003;
        /// <summary>Прирост шанса за глубину (сверх базовых 1.5%).</summary>
        public const double MonsterGearChanceCap = 0.06;
        public const double MonsterGearEliteMultiplier = 3.0;
        public const double MonsterGearChampionMultiplier = 2.0;
        /// <summary>Максимальный суммарный шанс дропа снаряжения (страховка от drop_pct).</summary>
        public const double MonsterGearChanceMax = 0.50;
        /// <summary>В «Глубинах» материалы падают чуть чаще: +0.5% за этаж, максимум +10%.</summary>
        public const double MonsterDepthDropBonusPerFloor = 0.005;
        public const double MonsterDepthDropBonusCap = 0.10;
    
        // ── MP scaling: +20% HP / +10% ATK за каждого игрока сверх первого ──
        public const float MpHpScalePerPlayer = 0.20f;
        public const float MpAtkScalePerPlayer = 0.10f;
    
        // ── XP split in MP: 70% killer / 30% teammates ──
        public const float MpKillerXpShare = 0.70f;
    
        // ── Monster timing ──
        public const float MonsterActionInterval = 0.35f;
        public const float MonsterActionJitter = 0.20f;
        public const float BossActionInterval = 0.55f;
        public const float BossBreathInterval = 4.5f;
        public const int BossBreathRangeMin = 2;
        public const int BossBreathRangeMax = 5;
        public const float BossBreathPower = 0.6f;
    
        // ── Animation ──
        public const float AnimIdleSpeed = 4.0f;
        public const float AnimIdleAmp = 2.5f;
        public const float AnimAttackDur = 0.25f;
        public const int AnimAttackAmp = 12;
    
        // ── Projectiles ──
        public const float ProjectileSpeedArrow = 12.0f;
        public const float ProjectileSpeedFireball = 8.0f;
        public const float ProjectileSpeedFrost = 9.0f;
        public const float ProjectileSpeedLightning = 16.0f;
        public const float ProjectileSpeedHeal = 10.0f;
    
        // ── UI ──
        public const int ModalMarginX = 40;
        public const int ModalMarginY = 20;
        public const int ModalContentPad = 20;
        public const int ModalTopPad = 56;
        public const int ModalCloseSize = 34;
        public const int ModalClosePad = 10;
        public const int ToolbarBtn = 56;
        public const int ToolbarGap = 8;
        public const int ToolbarMargin = 12;
        public const int PlusSize = 26;
        public const int HammerSize = 32;
        public const int QuickbarSlots = 10;
        public const int QuickbarSlotSize = 48;
        public const int QuickbarGap = 4;
        public const int QuickbarYOffset = 8;
        public const int BigmapMargin = 80;
        public const int BigmapTitleH = 40;
    
        // ── Colors (Stoneshard palette) ──
        public static readonly Color ColBg = new(12, 12, 18);
        public static readonly Color ColWall = new(70, 60, 85);
        public static readonly Color ColWallD = new(30, 26, 38);
        public static readonly Color ColFloor = new(38, 33, 48);
        public static readonly Color ColFloorD = new(20, 18, 26);
        public static readonly Color ColText = new(225, 225, 235);
        public static readonly Color ColDim = new(110, 110, 130);
        public static readonly Color ColPlayer = new(120, 230, 130);
        public static readonly Color ColStairs = new(240, 200, 90);
        public static readonly Color ColHp = new(200, 60, 60);
        public static readonly Color ColHpBg = new(50, 20, 20);
        public static readonly Color ColXp = new(80, 160, 240);
        public static readonly Color ColGold = new(240, 210, 90);
        public static readonly Color ColDmg = new(255, 100, 100);
        public static readonly Color ColCrit = new(255, 200, 50);
        public static readonly Color ColHeal = new(120, 240, 120);
        public static readonly Color ColDodge = new(180, 180, 255);
        public static readonly Color ColWin = new(255, 220, 80);
        public static readonly Color ColMerch = new(240, 200, 100);
        public static readonly Color BigmapPadColor = new(12, 10, 8);
        public static readonly Color BigmapBorder = new(180, 160, 100);
    
        // ── Tile colors for procedural rendering ──
        public static readonly Color WallBase = new(74, 68, 59);
        public static readonly Color WallMortar = new(24, 22, 19);
        public static readonly Color FloorBase = new(60, 56, 49);
        public static readonly Color FloorGrout = new(31, 29, 25);
        public static readonly Color GrassBase = new(55, 64, 42);
        public static readonly Color GrassDark = new(39, 46, 32);
        public static readonly Color TreeBase = new(46, 58, 40);
        public static readonly Color TreeDark = new(27, 35, 24);
        public static readonly Color Trunk = new(66, 52, 38);
        public static readonly Color Stone = new(86, 82, 74);
        public static readonly Color StoneDark = new(48, 46, 41);
        public static readonly Color TorchGlow = new(255, 170, 94);
        public static readonly Color RoadColor = new(104, 90, 66);
    
        /// <summary>XP needed to advance from `level` to `level+1`.</summary>
        public static int XpToNext(int level) =>
            Math.Max(1, (int)(XpBase * Math.Pow(Math.Max(1, level), XpExponent)));
    
        /// <summary>Deterministic hash for variant selection.</summary>
        public static int HashInt(int x, int y, int seed, int modulo)
        {
            unchecked
            {
                int h = seed;
                h = h * 31 + x;
                h = h * 31 + y;
                h = h ^ (h >> 13);
                h = h * 0x45d9f3b;
                h = h ^ (h >> 16);
                return ((h % modulo) + modulo) % modulo;
            }
        }
    
        public static float Hash01(int x, int y, int seed) =>
            HashInt(x, y, seed, 100000) / 100000f;
    
        /// <summary>XP за уровень навыка ремесла: 26·lvl^1.28 (min 1),
        /// как в python core/skills.py.</summary>
        public static int CraftSkillXpToNext(int level) =>
            Math.Max(1, (int)(26 * Math.Pow(Math.Max(1, level), 1.28)));
    
        /// <summary>Цена реролла подземного магазина: 15 + depth*3.</summary>
        public static int RerollPrice(int depth) => 15 + depth * 3;
    
        /// <summary>Мана: восстановление 1 MP каждые 5 с всегда; HP — только с перком regen.</summary>
        public static bool CanRegenHp(bool hasRegenPerk) => hasRegenPerk;
    
        /// <summary>Валидация шага в MP: ровно один шаг по одной оси (net/core.py:_is_valid_step).</summary>
        public static bool IsValidStep(int dx, int dy)
        {
            if (dx == 0 && dy == 0) return false;
            if (Math.Abs(dx) > 1 || Math.Abs(dy) > 1) return false;
            return dx == 0 || dy == 0; // только по одной оси
        }
    
        /// <summary>Санитизация чата: сжатие пробелов + обрезка до 120 символов.</summary>
        public static string SanitizeChat(string text)
        {
            var parts = text.Split(' ', StringSplitOptions.RemoveEmptyEntries);
            string cleaned = string.Join(" ", parts);
            return cleaned.Length <= ChatMaxLength ? cleaned : cleaned[..ChatMaxLength];
        }

        // ── Часы/погода для HUD (Unity HudUI и десктоп DrawHud) ──

        /// <summary>Время суток строкой «HH:MM» (TimeOfDay → часы/минуты).</summary>
        public static string ClockString()
        {
            float t = TimeOfDay - MathF.Floor(TimeOfDay);
            int hh = (int)TimeOfDay % 24;
            int mm = (int)(t * 60f) % 60;
            return $"{hh:D2}:{mm:D2}";
        }

        /// <summary>Подпись погоды/времени суток для HUD: «День»/«Ночь» +
        /// « · Дождь»/« · Туман» (без эмодзи — не в атласе).</summary>
        public static string WeatherString()
        {
            string dayPart = IsNight() ? "Ночь" : "День";
            return Weather switch
            {
                Aethelgard.Systems.Weather.Rain => $"{dayPart} · Дождь",
                Aethelgard.Systems.Weather.Fog => $"{dayPart} · Туман",
                _ => dayPart,
            };
        }
    }
}
