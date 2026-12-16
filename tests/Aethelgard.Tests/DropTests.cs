using System;
using System.Collections.Generic;
using System.Linq;
using Aethelgard.Data;
using Aethelgard.Entities;
using Aethelgard.Entities.Monsters;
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
}
