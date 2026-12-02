// ── ELEMENT CACHE SYSTEM ──
// Оптимизация: вместо JSON парсинга (300ms каждый раз) → кэш в памяти

using System;
using System.Collections.Generic;

namespace Aethelgard.Data
{
    /// <summary>
    /// Кэшированная система элементов — оптимизированный доступ
    /// без повторного JSON парсинга (вместо 300мс каждый раз).
    /// </summary>
    public static class ElementAttackElementCache
    {
        // ── Хранение: элемент по ключу оружия/перки/монстра ──
        private static readonly Dictionary<string, Element> _elementByKey = new();
        private static bool _initialized = false;
        private static int _cacheVersion = 0;
        
        /// <summary>
        /// Инициализировать кэш из данных (одиночно при запуске).
        /// </summary>
        public static void Initialize()
        {
            if (_initialized) return;
            
            // Заполняем из MonsterData и ItemData
            foreach (var key in MonsterFactory.AllKeys)
            {
                var monster = MonsterFactory.Create(key);
                if (monster?.Def.Element != Element.Neutral)
                    _elementByKey[key] = monster.Def.Element;
            }
            
            // Оружие, перки и атрибуты: если есть — берём элемент из атрибута
            var allItems = ItemData.GetAllItems();
            foreach (var item in allItems.Values)
            {
                if (!item.Key.StartsWith("item_")) continue;
                var attribute = AttributeData.GetAttribute(key);
                if (attribute?.Element != Element.Neutral)
                    _elementByKey[item.Key] = attribute.Element;
            }
            
            // Игрок по умолчанию: огнь, вода, земля, ветер
            foreach (var playerRace in new[] { "human", "elf" })
                _elementByKey[playerRace] = Element.Fire;  // дефолт
            foreach (var animalRace in new[] { "beast", "dragon" })
                _elementByKey[animalRace] = Element.Earth;  // дефолт
            
            _initialized = true;
        }
        
        /// <summary>Получить элемент по ключу (уже в кэше).</summary>
        public static Element Get(string key) =>
            _elementByKey.TryGetValue(key, out var e) ? e : Element.Neutral;
        
        /// <summary>Показать логику кэша для отладки.</summary>
        public static void DumpCache()
        {
            Console.WriteLine($"ElementCache size: {_elementByKey.Count}");
            foreach (var kvp in _elementByKey.OrderByDescending(x => x.Value))
            {
                Console.WriteLine($"{kvp.Key}: {Elements.Name(kvp.Value)}");
            }
        }
    }
    
    /// <summary>
    /// Кэшированные определения элементов для быстрого доступа.
    /// </summary>
    public static class ElementDefs
    {
        // Статические константы (оптимизация: без JSON парсинга)
        public const string FireElementKey = "fire_element";
        public const string WaterElementKey = "water_element";
        public const string EarthElementKey = "earth_element";
        
        /// <summary>Показать элемент по ключу (кэшировано).</summary>
        public static Element GetByName(string name) => Elements.Parse(name);
    }
}
