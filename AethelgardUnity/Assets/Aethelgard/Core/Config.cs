// ── CONFIG SYSTEM REFACCTORING ──
// Оптимизация: единая точка доступа к настройкам, без дублирования

using System;
using Microsoft.Xna.Framework;

namespace Aethelgard.Config
{
    /// <summary>Конфигурация игры (оптимизированная). </summary>
    public static class Config
    {
        // ── Базовые настройки ──
        public const int MaxDepth = 20;
        public const double NightAtkMul = 1.2;
        public const int DmgSpread = 3;
        public const double CritMult = 0.3333; // 3x шанс (одна треть)
        public const float CritChance = 0.08f;
        public const float DoubleStrikeChance = 0.15f;
        public const float StatusTickInterval = 2.0f;
        
        // ── XP настройки ──
        public const int XpBase = 24;
        public const int XpLevelGuard = 3;
        public const double XpMultPerLevel = 1.5;
        
        // ── Данжи настройки ──
        public const int DungeonWidth = 16;
        public const int DungeonHeight = 24;
        public const string DefaultFloorCachePrefix = "floor_cache";
        public const string DefaultLocationCachePrefix = "location_cache";
        
        // ── Квесты настройки ──
        public const double QuestRollRate = 0.10; // 10% шанс сгенерировать квест на этаже
        
        // ── Офлайн-магазин настройка (в разработке) ──
        public static readonly int OfflineShopPriceMultiplier = 1.5;
        public const int OfflineShopMinimumPrice = 10;
        
        /// <summary>Получить значение из конфига с fallback.</summary>
        public static T GetValueOrDefault<T>(this Config config, string key, T defaultValue) => 
            _values.TryGetValue(key, out var value) ? (T)value : defaultValue;
        
        private static readonly Dictionary<string, object> _values = new();
        
        static Config()
        {
            // Загрузка конфига из JSON (если есть)
            LoadConfig("config.json");
        }
        
        private static void LoadConfig(string path) => 
            System.IO.File.Exists(path) ? ReadJson(path, true) : WriteDefaults(path);
    }
}
