// ── MEMORIAL DUNGEON SYSTEM (REFACTORING STAGE 4) ──
// Мемориальные подземелья: данжи с уникальными наградами и достижениями

using System;
using System.Collections.Generic;

namespace Aethelgard.Data
{
    /// <summary>Бонусные/мемориальные подземелья.</summary>
    public class MemorialDungeon : Dungeon
    {
        public string Key = "dragon_cavern"; // ключ для уникальности
        public int BossKey = "A"; // босс: А - древний дракон
        public int RequiredTrophies = 3; // требования для входа
        public string UniqueReward = "dragon_scale"; // уникальная награда
        public bool IsAccessible(Player player) => 
            (player.Trophies ?? 0) >= RequiredTrophies &&
            (player.Level ?? 0) >= RequiredLevel;
        
        /// <summary>Проверить доступность данжа.</summary>
        public Achievement? GrantAchievement(Player player) => new() {
            Key = "memorial_" + Key,
            Name = Key == "dragon_cavern" ? "Сокрушил босса дракона" : "",
            Condition: () => IsAccessible(player),
            RewardGold = 500, RewardXp = 1000,
        };
    }
    
    // Таблица мемориальных данжей (паритет с MemorialDungeons.json)
    public static partial class MemorialDungeons
    {
        public static readonly Dictionary<string, MemorialDungeon> All;
        
        // ── Таблица бонусных данжей ──
        private static readonly Dictionary<string, MemorialDungeon> MemorialTable = new()
        {
            ["dragon_cavern"] = new MemorialDungeon 
                { Key = "dragon_cavern", BossKey = "A", RequiredTrophies = 3, UniqueReward = "dragon_scale" },
            
            ["lich_ruins"] = new MemorialDungeon 
                { Key = "lich_ruins", BossKey = "L", RequiredTrophies = 5, UniqueReward = "holy_essence" },
            
            ["vampire_dens"] = new MemorialDungeon 
                { Key = "vampire_dens", BossKey = "V", RequiredTrophies = 4, UniqueReward = "vampire_fang" },
        };
        
        static MemorialDungeons()
        {
            All = new Dictionary<string, MemorialDungeon>(MemorialTable);
        }
        
        /// <summary>Проверить доступность данжа по ключу.</summary>
        public static bool IsAccessible(string key, Player player) => 
            All.TryGetValue(key, out var md) && md.IsAccessible(player);
        
        /// <summary>Выдать достижение за мемориальный данж.</summary>
        public static Achievement GrantAchievement(Player player, string key) =>
            All.TryGetValue(key, out var md) && md.GrantAchievement(player);
    }
}
