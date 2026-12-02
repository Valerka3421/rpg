// ── OFFLINE SHOP SYSTEM (REFACTORING STAGE 4) ──
// NPC-слой и обмен для офлайн-режима кооператива

using System;
using System.Collections.Generic;
using Microsoft.Xna.Framework;

namespace Aethelgard.Entities
{
    /// <summary>
    /// Оффлайн-магазин NPC: игрок задаёт цены, персонаж висит как NPC.
    /// Управляется игроком, пока он офлайн в деревне.
    /// </summary>
    public class OfflineShopNPC : Npc
    {
        public Dictionary<string, int> Offers; // ключ предмета → цена
        public bool IsOnline => Player.IsOnline();
        
        // ── Инициализация (при загрузке сейва) ──
        /// <summary>
        /// Загрузить предложения из сейва или сгенерировать дефолтные.
        /// </summary>
        public void LoadOffers()
        {
            if (Offers == null || Offers.Count == 0)
                GenerateDefaultOffers();
        }
        
        // ── Дефолтные предложения при старте ──
        private void GenerateDefaultOffers()
        {
            var defaultItems = new Dictionary<string, int>
            {
                ["sword"] = Config.OfflineShopPriceMultiplier * 50,
                ["armor"] = Config.OfflineShopPriceMultiplier * 100,
                ["potion_m"] = Config.OfflineShopMinimumPrice,
            };
            Offers = defaultItems;
        }
        
        // ── Обновление (каждый тик) ──
        /// <summary>Отобрастить интерфейс магазина для игрока.</summary>
        public void ShowOfferUI(Player player)
        {
            if (!player.IsOnline) return; // Оффлайн-режим → игрок управляет
        
            foreach (var kvp in Offers.Values)
            {
                var price = GetPrice(kvp.Key);
                SpawnFloat(player.X, player.Y - 1, $"Купить за {price}", new Color(255, 230, 80));
                
                // Игрок управляет ценой: если игрок офлайн → цена остаётся
                if (!player.IsOnline)
                    OfferPrice(kvp.Key, price);
            }
        }
        
        /// <summary>Получить текущую цену за предмет.</summary>
        public float GetPrice(string key) => Offers.TryGetValue(key, out var price) ? price : 100f;
        
        /// <summary>Установить новую цену (от игрока).</summary>
        public void OfferPrice(string key, float price)
        {
            if (!Offers.ContainsKey(key)) return;
            Offers[key] = Math.Max(0, (int)(price * Config.OfflineShopPriceMultiplier));
        }
        
        // ── Инвентарь игрока (управляется оффлайн-торговлей) ──
        /// <summary>Установить инвентарь из сейва.</summary>
        public void LoadInventory(Player player, SaveData saveData)
        {
            Offers = new Dictionary<string, int>(saveData.Player.Inventory);
        }
        
        // ── Обмен (при покупке от игрока) ──
        /// <summary>Провести обмен: игрок → золото за предмет.</summary>
        public void ExchangeItem(Player player, string key, int amount)
        {
            if (!Offers.ContainsKey(key)) return;
            
            var price = GetPrice(key);
            player.Gold += (int)(price * amount);
            Offers.Remove(key); // удаляем из магазина
            
            SpawnFloat(player.X, player.Y + 1, $"Продано за {(int)player.Gold} золота", new Color(255, 200, 80));
        }
    }
    
    /// <summary>Управляющий оффлайн-магазином.</summary>
    public static class OfflineShopSystem
    {
        private static readonly Dictionary<string, OfflineShopNPC> _shops = new();
        
        /// <summary>Создать оффлайн-магазин NPC.</summary>
        public static OfflineShopNPC Create(Player player, string name = "Торговка")
        {
            var npc = new OfflineShopNPC
            {
                Key = $"npc_offline_{name}",
                Name = name,
                Offers = new Dictionary<string, int>(),
                IsOnline = false, // Игрок управляет
            };
            
            _shops[npc.Key] = npc;
            return npc;
        }
        
        /// <summary>Загрузить предложения из сейва (если есть).</summary>
        public static void LoadOffers(Player player)
        {
            foreach (var npc in _shops.Values)
                npc.LoadOffers();
        }
    }
}
