using System.Collections.Generic;
using Aethelgard.Entities;

namespace Aethelgard.Data
{

    /// <summary>
    /// Мемориальное подземелье: бонусный данж с требованиями входа
    /// (трофеи/уровень) и уникальной наградой за босса.
    /// Генерация карт живёт в World/Dungeon.cs, здесь только данные.
    /// </summary>
    public class MemorialDungeon
    {
        public string Key = "";
        /// <summary>Буквенный ключ босса (совпадает с MonsterData.BossByDepth).</summary>
        public string BossKey = "";
        public int RequiredTrophies;
        public int RequiredLevel;
        public string UniqueReward = "";

        public bool IsAccessible(Player player) =>
            player != null &&
            player.Trophies >= RequiredTrophies &&
            player.Level >= RequiredLevel;
    }

    /// <summary>Таблица мемориальных подземелий.</summary>
    public static class MemorialDungeons
    {
        public static readonly Dictionary<string, MemorialDungeon> All = new()
        {
            ["dragon_cavern"] = new MemorialDungeon
            {
                Key = "dragon_cavern", BossKey = "A",
                RequiredTrophies = 3, RequiredLevel = 20, UniqueReward = "dragon_scale",
            },
            ["lich_ruins"] = new MemorialDungeon
            {
                Key = "lich_ruins", BossKey = "L",
                RequiredTrophies = 5, RequiredLevel = 10, UniqueReward = "holy_essence",
            },
            ["vampire_dens"] = new MemorialDungeon
            {
                Key = "vampire_dens", BossKey = "V",
                RequiredTrophies = 4, RequiredLevel = 15, UniqueReward = "vampire_fang",
            },
        };

        public static MemorialDungeon? Get(string? key) =>
            string.IsNullOrEmpty(key) ? null : All.GetValueOrDefault(key);

        public static bool IsAccessible(string key, Player player) =>
            All.TryGetValue(key, out var md) && md.IsAccessible(player);

        /// <summary>Мемориальный данж для буквенного ключа босса (A/L/V) или null.</summary>
        public static MemorialDungeon? ByBossKey(string? bossKey)
        {
            if (string.IsNullOrEmpty(bossKey)) return null;
            foreach (var md in All.Values)
                if (md.BossKey == bossKey) return md;
            return null;
        }
    }
}
