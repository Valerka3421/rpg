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

namespace Aethelgard.Data
{

    /// <summary>
    /// Craft skills, recipes, shop stock and XP curves — full parity with
    /// Python core/data/recipes.py. Данные перенесены из data/recipes.json
    /// в RecipeDefs.cs.
    /// </summary>
    public static partial class RecipeData
    {
        public static readonly Dictionary<string, SkillDef> Skills = RecipeDefs.Skills;
        public static readonly string[] SkillOrder = RecipeDefs.SkillOrder;
        public static readonly (string Key, string Name)[] CraftTabs = RecipeDefs.CraftTabs;
    
        public class SkillDef
        {
            public string Key = "";
            public string Name = "";
            public string Desc = "";
        }
    
        public class SkillProgress
        {
            public int Level = 1;
            public int Xp;
        }
    
        public class ShopEntry
        {
            public string Key = "";
            public int Price;
            public bool Sold;
            public bool Infinite;
        }
    
        /// <summary>XP needed to go from level → level+1 for a craft skill
        /// (python core/skills.py: max(1, 26·level^1.28)).</summary>
        public static int SkillXpToNext(int level) =>
            Math.Max(1, (int)(26 * Math.Pow(Math.Max(1, level), 1.28)));
    
        public static Dictionary<string, SkillProgress> DefaultSkills()
        {
            var result = new Dictionary<string, SkillProgress>();
            foreach (var key in SkillOrder)
                result[key] = new SkillProgress();
            return result;
        }
    
        public static int CraftSkillReward(string itemKey, int count = 1)
        {
            var item = ItemData.Get(itemKey);
            if (item == null) return 1;
            return Math.Max(1, (int)((3 + item.Tier * 2 + item.LevelReq) * Math.Max(1, count)));
        }
    
        public static List<(string Key, ItemData.Def Item)> GetCraftableItems()
        {
            var result = new List<(string, ItemData.Def)>();
            foreach (var (key, item) in ItemData.All)
                if (item.HasRecipe) result.Add((key, item));
            return result;
        }
    
        public static int XpToNext(int level) =>
            Math.Max(1, (int)(Config.XpBase * Math.Pow(Math.Max(1, level), Config.XpExponent)));
    
        public static int RerollPrice(int depth) => 15 + depth * 3;
    
        public static int BookPriceAtDepth(int basePrice, int depth) =>
            (int)(basePrice * (1 + depth * 0.1));

        /// <summary>Зерно стока торговца подземелья: глубина + номер реролла.</summary>
        public static int ShopSeed(int depth, int reroll = 0) =>
            Config.WorldSeed + depth * 104729 + reroll * 7919;

        /// <summary>Множитель цен подземной лавки от глубины: +4% за этаж
        /// (к d20 ≈ ×1.8; в Глубинах растёт дальше — золота там больше,
        /// поэтому зелья/мана/снаряжение не обесцениваются).</summary>
        public static double DepthPriceScale(int depth) =>
            1.0 + Math.Max(0, depth) * 0.04;

        /// <summary>Цена предмета с учётом глубины (округление до целого).</summary>
        public static int DepthPrice(int basePrice, int depth)
        {
            if (basePrice <= 0) return basePrice;
            return Math.Max(1, (int)Math.Round(basePrice * DepthPriceScale(depth)));
        }
    
        /// <summary>Random dungeon-merchant stock for the given depth.
        /// seed задаёт воспроизводимый ассортимент (по умолчанию — от глубины
        /// и номера реролла); reroll меняет зерно и сохраняется на этаже.</summary>
        public static List<ShopEntry> MakeShopStock(int depth, int? seed = null, int reroll = 0)
        {
            int stockSeed = seed ?? ShopSeed(depth, reroll);
            var rng = new Random(stockSeed);
            var stock = new List<ShopEntry>();
            void Add(string key, int price) =>
                stock.Add(new ShopEntry { Key = key, Price = price });

            // Снаряжение в лавке может быть с качеством (+N) и аффиксной
            // редкостью: редкий/мастерский предмет получает типовые бонусы
            // (урон/скорость атаки/крит для оружия, DEF/HP для брони и т.п.
            // — см. ItemData.AffixPoolFor). В «Глубинах» качество растёт:
            // +1 за каждые 10 этажей после MaxDepth (30+, 40+, …).
            // Все броски идут от локального rng (stockSeed), поэтому сток
            // полностью воспроизводим по ShopSeed(depth, reroll).
            int deepQuality = Math.Max(0, depth - Config.MaxDepth) / 10;
            int gearIdx = 0;
            int RollRarityLocal()
            {
                double r = rng.NextDouble();
                double c = 0;
                foreach (var (level, chance) in ItemData.RarityChances)
                {
                    c += chance;
                    if (r < c) return level;
                }
                return 0;
            }
            int RollAffixLocal()
            {
                double r = rng.NextDouble();
                if (r < 0.02) return 2;
                if (r < 0.10) return 1;
                return 0;
            }
            string GearKey(string baseKey)
            {
                int quality = Math.Min(3, RollRarityLocal() + deepQuality);
                int affix = RollAffixLocal();
                return affix > 0
                    ? ItemData.MakeAffixKey(baseKey, quality, affix, rng,
                        $"s{stockSeed}_{gearIdx++}")
                    : ItemData.MakeLootKey(baseKey, quality);
            }
            // Пол цены лавки: цена покупки всегда минимум вдвое выше цены
            // продажи — иначе «купил и сразу продал» чеканит золото
            // (silk_shoes 6→8, dragon_greaves 24→36). Плюс масштаб от
            // глубины, чтобы ассортимент не обесценивался в Глубинах.
            int GearPrice(string key, int basePrice)
            {
                int raw = basePrice + ItemData.ParseItemKey(key).Rarity * 10
                          + ItemData.AffixRarityOf(key) * 20;
                int price = DepthPrice(raw, depth);
                int sell = ItemData.SellPrice(key);
                return sell > 0 ? Math.Max(price, sell * 2 + 1) : price;
            }
    
            var perks = new (string Key, double Chance, int Price)[]
            {
                ("book_double", 0.05, 120), ("book_regen", 0.10, 80),
                ("book_vampire", 0.08, 120), ("book_thorns", 0.10, 100),
                ("book_greedy", 0.10, 90),
            };
            foreach (var (bk, chance, price) in perks)
                if (rng.NextDouble() < chance) Add(bk, BookPriceAtDepth(price, depth));
    
            foreach (var bk in new[] { "book_str", "book_agi", "book_vit", "book_luk", "book_def", "book_int" })
                if (rng.NextDouble() < 0.25) Add(bk, BookPriceAtDepth(80, depth));
    
            if (depth >= 3 && rng.NextDouble() < 0.15)
            {
                var bp = new[] { "blueprint_artisan_blade", "blueprint_philosophers_stone", "blueprint_grand_elixir" };
                Add(bp[rng.Next(bp.Length)], BookPriceAtDepth(180, depth));
            }
    
            if (rng.NextDouble() < 0.20) Add("scroll_heal", BookPriceAtDepth(60, depth));
            if (rng.NextDouble() < 0.15) Add("scroll_fireball", BookPriceAtDepth(80, depth));
            if (depth >= 5 && rng.NextDouble() < 0.10) Add("scroll_freeze", BookPriceAtDepth(100, depth));
    
            int tier = Math.Min(3, Math.Max(1, (depth + 2) / 3));
            string potionKey = tier == 1 ? "potion_s" : tier == 2 ? "potion_m" : "potion_l";
            // Пул снаряжения расширен: каждый тир торгует несколькими
            // вариантами оружия и брони, а не парой фиксированных ключей.
            string[] weaponPool = tier == 1 ? new[] { "dagger", "knife", "shortsword", "wooden_club", "wooden_shield", "hunter_knife" }
                : tier == 2 ? new[] { "sword", "axe", "spear", "rapier", "crossbow", "hand_crossbow", "iron_mace", "iron_shield", "estoc", "wakizashi", "iron_greatsword", "hunting_bow", "long_staff", "apprentice_tome", "dirk", "iron_knuckles", "shortbow" }
                : new[] { "greatsword", "warhammer", "halberd", "katana", "zweihander", "bardiche", "heavy_crossbow", "tower_shield", "longbow", "archmage_staff", "shadow_tome", "holy_mace", "duelist_rapier", "war_spear", "spiked_gauntlets", "assassin_dagger", "silver_knife", "pike", "glaive" };
            string[] armorPool = tier == 1 ? new[] { "padded", "leather" }
                : tier == 2 ? new[] { "chain", "scale", "bronze_cuirass", "studded_armor", "silk_robe", "wolf_armor" }
                : new[] { "plate", "mithril", "knight_plate", "dragon_armor", "arcane_robe", "lich_robe" };
            string[] headPool = tier == 1 ? new[] { "leather_cap", "wool_hood" }
                : tier == 2 ? new[] { "leather_cap", "iron_helm", "bronze_helm", "scale_helm", "silk_hood", "wolf_hood", "hide_cap" }
                : new[] { "iron_helm", "steel_helm", "crown", "knight_helm", "archmage_hood", "dragon_helm" };
            string[] legsPool = tier == 1 ? new[] { "cloth_pants", "leather_legs", "hide_leggings" }
                : tier == 2 ? new[] { "leather_legs", "chain_legs", "plate_greaves", "studded_leggings", "scale_legs", "bronze_greaves", "silk_legs" }
                : new[] { "plate_greaves", "plate_legs", "knight_greaves", "dragon_greaves", "archmage_legs" };
            string[] bootsPool = tier == 1 ? new[] { "leather_boots", "hide_boots", "silk_shoes" }
                : tier == 2 ? new[] { "leather_boots", "chain_boots", "bronze_boots", "scale_boots", "scout_boots", "mage_boots" }
                : new[] { "chain_boots", "plate_boots", "knight_boots", "dragon_boots", "archmage_boots" };
    
            if (rng.NextDouble() < 0.45) { string k = GearKey(headPool[rng.Next(headPool.Length)]); Add(k, GearPrice(k, 10 * tier)); }
            if (rng.NextDouble() < 0.45) { string k = GearKey(legsPool[rng.Next(legsPool.Length)]); Add(k, GearPrice(k, 8 * tier)); }
            if (rng.NextDouble() < 0.40) { string k = GearKey(bootsPool[rng.Next(bootsPool.Length)]); Add(k, GearPrice(k, 7 * tier)); }
    
            int potionPrice = DepthPrice(5 * tier, depth);
            Add(potionKey, potionPrice);
            Add(potionKey, potionPrice);
            if (tier >= 2) Add(tier >= 3 ? "mana_m" : "mana_s", DepthPrice(4 * tier, depth));
    
            string wk = weaponPool[rng.Next(weaponPool.Length)];
            string ak = armorPool[rng.Next(armorPool.Length)];
            string weaponKey = GearKey(wk);
            string armorKey = GearKey(ak);
            Add(weaponKey, GearPrice(weaponKey, 15 * tier));
            Add(armorKey, GearPrice(armorKey, 12 * tier));
            string headKey = GearKey(headPool[0]);
            string legsKey = GearKey(legsPool[rng.Next(legsPool.Length)]);
            string bootsKey = GearKey(bootsPool[rng.Next(bootsPool.Length)]);
            Add(headKey, GearPrice(headKey, 8 * tier));
            Add(legsKey, GearPrice(legsKey, 8 * tier));
            Add(bootsKey, GearPrice(bootsKey, 6 * tier));
            return stock;
        }
    }
}
