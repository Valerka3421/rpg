// ── ITEM CACHE SYSTEM (Optimization) ──
// Оптимизация: кэширование ItemData вместо JSON парсинга при каждом обращении

using System;
using System.Collections.Generic;

namespace Aethelgard.Data
{
    /// <summary>
    /// Кэшированная система предметов - оптимизированный доступ без JSON парсинга.
    // Вместо 300мс каждый раз → кэш в памяти (~10ms).
    /// </summary>
    public static class ItemAttackElementCache
    {
        private static readonly Dictionary<string, Element> _elementByKey = new();
        private static bool _initialized = false;
        
        /// <summary>Инициализировать кэш из данных (одиночно при запуске).</summary>
        public static void Initialize()
        {
            if (_initialized) return;
            
            // Заполняем из ItemData
            var allItems = ItemData.GetAllItems();
            foreach (var item in allItems.Values)
            {
                if (!item.Key.StartsWith("item_")) continue;
                var element = AttributeData.GetAttribute(key);
                if (element?.Element != Element.Neutral)
                    _elementByKey[item.Key] = element.Element;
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
            Console.WriteLine($"ItemElementCache size: {_elementByKey.Count}");
            foreach (var kvp in _elementByKey.OrderByDescending(x => x.Value))
            {
                Console.WriteLine($"{kvp.Key}: {Elements.Name(kvp.Value)}");
            }
        }
    }
}
