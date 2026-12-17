using System;
using System.Collections.Generic;
using System.Linq;
using Aethelgard.Data;
using Aethelgard.Entities;
using Aethelgard.Entities.Monsters;
using Aethelgard.Structs;
using Aethelgard.Systems;
using Aethelgard.World;
using Xunit;

namespace Aethelgard.Tests;

/// <summary>
/// Баланс и логика дропа с мобов: шанс снаряжения, гарантированный
/// материал, босс-дроп, золото элиты/чемпиона.
/// </summary>
public class DropTests
{
    // ── Шанс снаряжения ──

    [Fact]
    public void GearDropChance_GrowsWithDepthAndStaysCapped()
    {
        double prev = -1;
        for (int depth = 1; depth <= 60; depth += 1)
        {
            double chance = MonsterData.GearDropChance(depth);
            Assert.True(chance >= prev,
                $"шанс снаряжения не должен падать с глубиной (d{depth}: {chance:F3} < {prev:F3})");
            Assert.InRange(chance, 0, Config.MonsterGearChanceMax);
            prev = chance;
        }
        // Рост на ранних этажах, к d22 упирается в кап 7.5%
        Assert.True(MonsterData.GearDropChance(20) > MonsterData.GearDropChance(1),
            "шанс снаряжения должен расти с глубиной до капа");
        // Кэппинг: на d30+ прирост прекращается (7.5%)
        Assert.Equal(MonsterData.GearDropChance(30),
                     MonsterData.GearDropChance(100), 6);
    }

    [Fact]
    public void GearDropChance_EliteAndChampionAreRicher()
    {
        foreach (int depth in new[] { 1, 10, 20, 40 })
        {
            double normal = MonsterData.GearDropChance(depth);
            Assert.True(MonsterData.GearDropChance(depth, elite: true) > normal,
                $"элита d{depth} должна падать чаще обычного моба");
            Assert.True(MonsterData.GearDropChance(depth, champion: true) > normal,
                $"чемпион d{depth} должен падать чаще обычного моба");
            Assert.True(MonsterData.GearDropChance(depth, elite: true)
                        > MonsterData.GearDropChance(depth, champion: true),
                $"элита d{depth} щедрее чемпиона");
        }
        // Даже элита с drop_pct не пробивает страховочный потолок
        Assert.Equal(Config.MonsterGearChanceMax,
            MonsterData.GearDropChance(60, elite: true, dropBonus: 1.0), 6);
    }

    // ── Качество снаряжения ──

    [Fact]
    public void RollGear_ReturnsValidEquipmentKey()
    {
        for (int depth = 1; depth <= 40; depth += 7)
        {
            string? key = MonsterData.RollGear(depth);
            Assert.NotNull(key);
            var (baseKey, quality) = ItemData.ParseItemKey(key!);
            Assert.NotNull(baseKey);
            Assert.True(ItemData.All.ContainsKey(baseKey!),
                $"дроп '{key}' ссылается на неизвестный предмет");
            Assert.True(ItemData.IsEquipment(ItemData.All[baseKey!]),
                $"дроп '{key}' — не снаряжение");
            Assert.InRange(quality, 0, 3);
        }
    }

    [Fact]
    public void RollGear_BossQualityNeverBelowPlain()
    {
        // Босс получает +1 к броску качества: на большой выборке
        // среднее качество босс-дропа строго выше обычного.
        double PlainAvg() => Enumerable.Range(0, 4000)
            .Select(_ => (double)MonsterData.RollGearQuality(20)).Average();
        double BossAvg() => Enumerable.Range(0, 4000)
            .Select(_ => ItemData.ParseItemKey(MonsterData.RollGear(20, boss: true)!).Rarity)
            .Average();
        Assert.True(BossAvg() > PlainAvg() + 0.5,
            $"босс-дроп должен быть качественнее обычного (boss {BossAvg():F2} vs {PlainAvg():F2})");
    }

    // ── Ролл дропа ──

    [Fact]
    public void RollDrops_NormalMonsterNeverEmpty()
    {
        foreach (var def in MonsterData.All.Values.Where(m => !m.Boss).ToList())
        {
            for (int i = 0; i < 100; i++)
            {
                var drops = DungeonGen.RollDrops(def.Key, def.Ch[0], 10);
                Assert.True(drops.Count > 0,
                    $"убийство '{def.Key}' оставило игрока без добычи");
            }
        }
    }

    [Fact]
    public void RollDrops_BeastDropsNoEquipment()
    {
        // Звери (Gold=false) — источник материалов, не снаряжения
        foreach (string key in new[] { "rat", "wolf", "slime", "deer", "bat" })
        {
            var def = MonsterData.Get(key);
            if (def == null) continue;
            for (int i = 0; i < 100; i++)
                foreach (var item in DungeonGen.RollDrops(key, def.Ch[0], 30))
                {
                    var (baseKey, _) = ItemData.ParseItemKey(item);
                    if (ItemData.All.TryGetValue(baseKey!, out var d))
                        Assert.False(ItemData.IsEquipment(d),
                            $"зверь '{key}' уронил снаряжение '{item}'");
                }
        }
    }

    [Fact]
    public void RollDrops_BossAlwaysLeavesKeyAndGear()
    {
        foreach (string key in MonsterData.All.Keys.Where(k => MonsterData.Get(k)!.Boss))
        {
            var def = MonsterData.Get(key)!;
            for (int i = 0; i < 20; i++)
            {
                var drops = DungeonGen.RollDrops(key, def.Ch[0], def.BossDepth > 0 ? def.BossDepth : 20);
                Assert.Contains("boss_key", drops);
                Assert.Contains(drops, item =>
                {
                    var (baseKey, _) = ItemData.ParseItemKey(item);
                    return baseKey != null && ItemData.All.TryGetValue(baseKey, out var d)
                           && ItemData.IsEquipment(d);
                });
            }
        }
    }

    // ── Золото элиты/чемпиона ──

    private static double AverageGold(string key, bool elite, int samples = 4000)
    {
        double total = 0;
        for (int i = 0; i < samples; i++)
        {
            var player = new Player("warrior");
            var monster = MonsterData.CreateEntity(key, 10, elite);
            Rules.AwardKill(player, monster, 10);
            total += player.Gold;
        }
        return total / samples;
    }

    [Fact]
    public void AwardKill_ElitePaysTriples()
    {
        // ApplyElite удваивает HP/ATK и по документации утроил кошелёк.
        // Сравниваем средние по большой выборке (выбор случайный, но
        // множитель детерминирован: 3×).
        double goblin = AverageGold("goblin", elite: false);
        double elite = AverageGold("goblin", elite: true);
        Assert.True(elite > goblin * 2.5,
            $"элита должна приносить ~3× золота ({elite:F1} vs {goblin:F1})");
    }

    [Fact]
    public void AwardKill_ChampionPaysDouble()
    {
        double Average(bool champion)
        {
            long sum = 0;
            const int samples = 4000;
            for (int i = 0; i < samples; i++)
            {
                var m = MonsterData.CreateEntity("goblin", 10);
                if (champion) m.Champion = Entity.ChampionShield;
                var p = new Player("warrior");
                Rules.AwardKill(p, m, 10);
                sum += p.Gold;
            }
            return sum / (double)samples;
        }

        double normal = Average(false);
        double champ = Average(true);
        Assert.True(champ > normal * 1.7,
            $"чемпион должен приносить ~2× золота ({champ:F1} vs {normal:F1})");
        Assert.True(champ < normal * 2.4,
            $"чемпион не должен получать больше ×2 ({champ:F1} vs {normal:F1})");
    }

    // ── Монетные предметы сразу в кошелёк ──

    [Fact]
    public void GoldItems_GoStraightToWallet()
    {
        var p = new Player("warrior") { Gold = 7 };
        Assert.Equal("gold_small", p.AddLootItem("gold_small", 1));
        Assert.Equal(12, p.Gold);
        Assert.Equal(0, p.ItemCount("gold_small"));

        p.AddLootItem("gold_medium", 2);
        Assert.Equal(42, p.Gold);
        p.AddLootItem("gold_large", 1);
        Assert.Equal(82, p.Gold);

        // В инвентаре монет нет — только золото.
        Assert.DoesNotContain(p.Inventory.Keys, k => k.StartsWith("gold_"));
    }

    [Fact]
    public void LootLabel_ShowsGoldAmount()
    {
        Assert.Equal("5 золота", ItemData.LootLabel("gold_small"));
        Assert.Equal("15 золота", ItemData.LootLabel("gold_medium"));
        Assert.Equal("40 золота", ItemData.LootLabel("gold_large"));
        // Обычные предметы остаются названиями.
        Assert.Equal(ItemData.DisplayName("potion_s"), ItemData.LootLabel("potion_s"));
    }

    [Fact]
    public void OpenChest_ConvertsGoldAndKeepsOtherLoot()
    {
        var map = new Dungeon(10, 10);
        map.Tiles[2][2] = Tile.Chest;
        map.ChestLoot[(2, 2)] = new Dictionary<string, int>
        {
            ["potion_s"] = 1,
            ["gold_large"] = 2,
        };
        var p = new Player("warrior") { Gold = 0 };

        string? last = Rules.OpenChest(map, p, 2, 2);

        Assert.Equal(80, p.Gold);
        Assert.Equal(1, p.ItemCount("potion_s"));
        Assert.Equal(0, p.ItemCount("gold_large"));
        Assert.False(map.ChestLoot.ContainsKey((2, 2)));
        Assert.Equal(Tile.Floor, map.Tiles[2][2]);
        Assert.NotNull(last);
    }

    [Fact]
    public void GoldlessSpecies_DropNoCoinsOrGear()
    {
        // Звери/слизь/нежить без «сокровищ» (Def.Gold=false) не носят
        // кошелёк и снаряжение — только материалы/кристаллы.
        foreach (string key in new[] { "rat", "slime" })
        {
            Assert.False(MonsterData.Get(key)!.Gold, $"{key}: ожидается Gold=false");
            var p = new Player("warrior");
            for (int i = 0; i < 300; i++)
            {
                var monster = MonsterData.CreateEntity(key, 10);
                Rules.AwardKill(p, monster, 10);
            }

            Assert.Equal(0, p.Gold);
            Assert.DoesNotContain(p.Inventory.Keys, k =>
            {
                var def = ItemData.Get(ItemData.ParseItemKey(k).Base);
                return def != null && ItemData.IsEquipment(def);
            });
        }
    }
}
