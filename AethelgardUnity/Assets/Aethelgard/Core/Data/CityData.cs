using System;
    using System.Collections.Generic;
    using Microsoft.Xna.Framework;
    
    namespace Aethelgard.Data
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
    /// City merchants and citizens — full parity with Python core/data/city.py.
    /// Данные перенесены из data/city.json в CityDefs.cs.
    /// </summary>
    public static partial class CityData
    {
        public static readonly Dictionary<string, NpcDef> Npcs = CityDefs.Npcs;
        public static readonly Dictionary<string, (int X, int Y)> NpcPositions = CityDefs.NpcPositions;
        public static readonly Dictionary<string, (string Key, int Price)[]> CityShopStock = CityDefs.CityShopStock;
        public static readonly Dictionary<string, string> NpcNames = CityDefs.NpcNames;
        public static readonly Dictionary<string, (string Ch, Color Color)> NpcGlyphs = CityDefs.NpcGlyphs;
        public static readonly Dictionary<string, string> NpcShops = CityDefs.NpcShops;
        public static readonly (int X, int Y) QuestBoardPos = CityDefs.QuestBoardPos;
        public static readonly (int X, int Y) ElderPos = CityDefs.ElderPos;

        // ── «Живой город» (см. CityDefs): семьи, постройки, расписания ──
        /// <summary>Маршруты горожан: дом → работа → рынок → таверна → дом.
        /// Двигает NpcSchedule.UpdateNpcSchedule (SP и MP).</summary>
        public static readonly Dictionary<string, NpcWaypoint[]> NpcSchedules =
            CityDefs.NpcSchedules;

        /// <summary>Реплики горожан по клавише T (стража, члены семей).</summary>
        public static readonly Dictionary<string, string[]> NpcDialogs =
            CityDefs.NpcDialogs;

        /// <summary>Дома и особые постройки города (кузня, таверна, ратуша…).</summary>
        public static readonly CityDefs.BuildingDef[] CityBuildings =
            CityDefs.CityBuildings;

        /// <summary>Семьи города: фамилия, дом, члены.</summary>
        public static readonly CityDefs.NpcFamilyDef[] Families = CityDefs.Families;

        /// <summary>Посты стражи у врат (патрули — в NpcSchedules).</summary>
        public static readonly (int X, int Y)[] GuardPosts = CityDefs.GuardPosts;

        public class NpcDef
        {
            public string Key = "";
            public string Name = "";
            public string Ch = "?";
            public Color Color = Color.White;
            public bool IsGuard;
            public bool IsShop;

            /// <summary>Позиция NPC на карте города (дом/пост).</summary>
            public (int X, int Y) Pos =>
                NpcPositions.TryGetValue(Key, out var pos) ? pos : (0, 0);

            /// <summary>Список товаров лавки этого NPC.</summary>
            public List<RecipeData.ShopEntry> ShopStock => MakeCityShopStock(Key);

            /// <summary>Маршрут горожанина (дом → работа → рынок → дом).</summary>
            public NpcWaypoint[]? Schedule =>
                NpcSchedules.TryGetValue(Key, out var route) ? route : null;

            /// <summary>Реплики по клавише T (для не-торговцев).</summary>
            public string[] Dialog =>
                NpcDialogs.TryGetValue(Key, out var lines) ? lines : Array.Empty<string>();
        }
    
        public static List<RecipeData.ShopEntry> MakeCityShopStock(string npcType)
        {
            var stock = new List<RecipeData.ShopEntry>();
            if (!CityShopStock.TryGetValue(npcType, out var rows)) return stock;
            foreach (var (key, price) in rows)
                stock.Add(new RecipeData.ShopEntry { Key = key, Price = price, Sold = false, Infinite = true });
            return stock;
        }
    
        public static bool IsCityShopNpc(string? npcType) =>
            npcType != null && CityShopStock.ContainsKey(npcType);

        // ── Скупщик Клык (Деревня гоблинов, NpcType "fence") ──
        // Базовые цены (без скидки): выбраны рядом с городскими лавками —
        // зелье и материалы дороже «своих» лавок (деревня опаснее), но
        // дешевле реролла торговца подземелья. mithril_ingot 55 — единственный
        // источник слитков мифрила до глубинных сундуков.
        public static readonly (string Key, int BasePrice)[] FenceStockBase =
        {
            ("potion_m", 22),
            ("hide", 18),
            ("steel_ingot", 30),
            ("mithril_ingot", 55),
            ("mana_crystal", 35),
        };

        /// <summary>Пороги репутации с деревней гоблинов: 10/25/50 убитых
        /// гоблинов дают 5/10/15% скидки (ниже первого порога — 0%). Шаг 5% —
        /// ощутимый, но не ломающий экономику.</summary>
        public const int FenceRepTier1 = 10;
        public const int FenceRepTier2 = 25;
        public const int FenceRepTier3 = 50;

        /// <summary>Скидка Скупщика Клыка по репутации (в процентах).</summary>
        public static int FenceDiscountPercent(int goblinRep) => goblinRep switch
        {
            >= FenceRepTier3 => 15,
            >= FenceRepTier2 => 10,
            >= FenceRepTier1 => 5,
            _ => 0,
        };

        /// <summary>
        /// Ассортимент скупщика: цена = база × (1 − скидка), округление вниз
        /// (цена игрока не может вырасти из-за округления).
        /// </summary>
        public static List<RecipeData.ShopEntry> GetFenceStock(int discountPercent)
        {
            double factor = 1.0 - Math.Clamp(discountPercent, 0, 100) / 100.0;
            var stock = new List<RecipeData.ShopEntry>();
            foreach (var (key, basePrice) in FenceStockBase)
            {
                stock.Add(new RecipeData.ShopEntry
                {
                    Key = key,
                    Price = Math.Max(1, (int)(basePrice * factor)),
                    Sold = false,
                    Infinite = true, // скупщик возит товар постоянно
                });
            }
            return stock;
        }
    
        public static NpcDef? NpcAt(int x, int y)
        {
            foreach (var (key, pos) in NpcPositions)
                if (pos == (x, y)) return Npcs.GetValueOrDefault(key);
            return null;
        }
    
        public static NpcDef? NpcNear(int x, int y)
        {
            foreach (var (key, pos) in NpcPositions)
                if (Math.Max(Math.Abs(pos.X - x), Math.Abs(pos.Y - y)) <= 1)
                    return Npcs.GetValueOrDefault(key);
            return null;
        }
    }
}
