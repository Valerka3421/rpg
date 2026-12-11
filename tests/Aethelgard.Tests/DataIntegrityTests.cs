using System;
using System.Collections.Generic;
using System.Linq;
using Aethelgard.Data;
using Aethelgard.Entities;
using Xunit;

namespace Aethelgard.Tests;

/// <summary>
/// Валидатор ссылочной целостности данных. Раньше 7 типов оружия
/// (knife/rapier/katana/spear/halberd/crossbow/fist) не имели ни одного
/// предмета, а pickpocket/tracker стартовали с «оружием-призраком» —
/// всё это проходило компиляцию и падало только в рантайме у игрока.
/// Эти тесты не дают данным разъехаться снова.
/// </summary>
public class DataIntegrityTests
{
    private static Dictionary<string, ItemData.Def> Items => ItemData.All;

    private static bool KnownKey(string key)
    {
        if (Items.ContainsKey(key)) return true;
        var (baseKey, _) = ItemData.ParseItemKey(key);
        return baseKey != null && baseKey != key && Items.ContainsKey(baseKey);
    }

    [Fact]
    public void EveryClassWeaponType_HasAtLeastOneItem()
    {
        var itemWTypes = Items.Values
            .Where(d => !string.IsNullOrEmpty(d.WType))
            .Select(d => d.WType!)
            .ToHashSet();

        foreach (var cls in ClassDefs.All.Values)
        {
            foreach (var wt in cls.Weapons)
                Assert.True(itemWTypes.Contains(wt),
                    $"класс '{cls.Key}' допускает оружие '{wt}', но предметов такого WType нет в ItemData");
        }
    }

    [Fact]
    public void EveryWeaponType_HasAtLeastThreeItems()
    {
        var counts = Items.Values
            .Where(d => d.Kind == ItemData.ItemType.Weapon && !string.IsNullOrEmpty(d.WType))
            .GroupBy(d => d.WType!)
            .ToDictionary(g => g.Key, g => g.Count());

        foreach (var cls in ClassDefs.All.Values)
            foreach (var wt in cls.Weapons)
                Assert.True(counts.GetValueOrDefault(wt) >= 3,
                    $"категория оружия '{wt}' должна иметь минимум 3 предмета (сейчас {counts.GetValueOrDefault(wt)})");
    }

    [Theory]
    [InlineData("armor")]
    [InlineData("head")]
    [InlineData("legs")]
    [InlineData("boots")]
    public void EveryArmorSlot_HasThreeItemsPerArmorClass(string slot)
    {
        var items = Items.Values.Where(d => d.Type == slot).ToList();
        foreach (var armorClass in new[] { "light", "medium", "heavy", "robe" })
        {
            int count = items.Count(d => d.ArmorType == armorClass);
            Assert.True(count >= 3,
                $"слот '{slot}', класс брони '{armorClass}': {count} предмет(ов), нужно минимум 3");
        }
    }

    [Fact]
    public void EveryClassStartWeapon_Exists()
    {
        foreach (var cls in ClassDefs.All.Values)
        {
            if (string.IsNullOrEmpty(cls.StartWeapon)) continue;
            Assert.True(Items.ContainsKey(cls.StartWeapon),
                $"класс '{cls.Key}' стартует с несуществующего оружия '{cls.StartWeapon}'");
        }
    }

    [Fact]
    public void EveryClassStartArmor_AndItems_Exist()
    {
        foreach (var cls in ClassDefs.All.Values)
        {
            if (!string.IsNullOrEmpty(cls.StartArmor))
                Assert.True(Items.ContainsKey(cls.StartArmor),
                    $"класс '{cls.Key}': стартовая броня '{cls.StartArmor}' не существует");
            foreach (var key in cls.StartItems.Keys)
                Assert.True(Items.ContainsKey(key),
                    $"класс '{cls.Key}': стартовый предмет '{key}' не существует");
        }
    }

    [Fact]
    public void EveryRecipeMaterial_Exists()
    {
        foreach (var def in Items.Values)
        {
            if (def.Recipe != null)
                foreach (var mat in def.Recipe.Keys)
                    Assert.True(Items.ContainsKey(mat),
                        $"рецепт '{def.Key}' ссылается на несуществующий материал '{mat}'");
            if (def.Recipes != null)
                foreach (var v in def.Recipes)
                    foreach (var mat in v.Materials.Keys)
                        Assert.True(Items.ContainsKey(mat),
                            $"вариант рецепта '{def.Key}' ссылается на несуществующий материал '{mat}'");
        }
    }

    [Fact]
    public void EveryBlueprintLink_IsConsistent()
    {
        foreach (var def in Items.Values)
        {
            if (!string.IsNullOrEmpty(def.BlueprintRequired))
                Assert.True(Items.ContainsKey(def.BlueprintRequired),
                    $"предмет '{def.Key}' требует несуществующий чертёж '{def.BlueprintRequired}'");
            if (!string.IsNullOrEmpty(def.Teaches))
                Assert.True(Items.ContainsKey(def.Teaches),
                    $"чертёж '{def.Key}' учит крафту несуществующего предмета '{def.Teaches}'");
        }
    }

    [Fact]
    public void EveryQuestRewardItem_Exists()
    {
        foreach (var q in QuestDefs.Quests.Values)
        {
            foreach (var key in q.RewardItems.Keys)
                Assert.True(Items.ContainsKey(key),
                    $"квест '{q.Key}' награждает несуществующим предметом '{key}'");
            if (q.Type == "craft" && !string.IsNullOrEmpty(q.Target))
                Assert.True(Items.ContainsKey(q.Target),
                    $"квест '{q.Key}' (craft) ссылается на несуществующий предмет '{q.Target}'");
            // collect-цель — предмет, kill-цель — глиф монстра, reach — глубина
            if (q.Type == "collect" && !string.IsNullOrEmpty(q.Target))
                Assert.True(Items.ContainsKey(q.Target),
                    $"квест '{q.Key}' (collect) ссылается на несуществующий предмет '{q.Target}'");
        }
    }

    [Fact]
    public void EveryKillQuestTarget_IsValidMonsterGlyph()
    {
        var glyphs = MonsterData.All.Values.Select(m => m.Ch).ToHashSet();
        foreach (var q in QuestDefs.Quests.Values)
        {
            if (q.Type != "kill" || string.IsNullOrEmpty(q.Target)) continue;
            Assert.True(glyphs.Contains(q.Target),
                $"квест '{q.Key}' (kill) использует глиф '{q.Target}', не принадлежащий ни одному монстру");
        }
    }

    [Fact]
    public void EveryQuestRewardItemTest_PotionRewardKeysExist()
    {
        // Регрессия прошлых фантомов (potion_hp_s и пр.)
        var keys = QuestDefs.Quests.Values.SelectMany(q => q.RewardItems.Keys).ToHashSet();
        foreach (var k in keys)
            Assert.True(KnownKey(k), $"награда квеста '{k}' не существует");
    }

    // ── Аффиксная редкость: бонусы зависят от типа предмета ──

    private static readonly HashSet<string> SupportedAffixStats = new()
    {
        "hp", "atk", "df", "mana", "crit", "dodge", "lifesteal",
        "attack_speed", "move_speed", "gold_pct", "xp_pct",
        "str", "vit", "agi", "luk", "int", "df_stat",
    };

    [Fact]
    public void EveryEquipment_HasUsableTypedAffixPool()
    {
        var equipment = Items.Values.Where(ItemData.IsEquipment).ToList();
        Assert.NotEmpty(equipment);
        foreach (var def in equipment)
        {
            var pool = ItemData.AffixPoolFor(def);
            Assert.NotEmpty(pool);
            foreach (var (stat, min, max) in pool)
            {
                Assert.Contains(stat, SupportedAffixStats);
                Assert.True(min > 0 && min <= max,
                    $"'{def.Key}': некорректный диапазон аффикса {stat} [{min};{max}]");
            }
        }
    }

    [Fact]
    public void WeaponAffixes_GiveOffenseOrSpeed()
    {
        foreach (var def in Items.Values.Where(d =>
                     d.Kind == ItemData.ItemType.Weapon && !string.IsNullOrEmpty(d.WType)))
        {
            var stats = ItemData.AffixPoolFor(def).Select(a => a.Stat).ToHashSet();
            Assert.True(stats.Contains("atk") || stats.Contains("df"),
                $"оружие '{def.Key}': пул аффиксов не даёт ни урона, ни защиты");
            Assert.Contains("attack_speed", stats);
        }
    }

    [Fact]
    public void BootsAffixes_GiveMovementSpeed()
    {
        var boots = Items.Values.Where(d => d.Type == "boots").ToList();
        Assert.NotEmpty(boots);
        foreach (var def in boots)
            Assert.Contains("move_speed", ItemData.AffixPoolFor(def).Select(a => a.Stat));
    }

    [Fact]
    public void MakeAffixKey_RoundTripsRarityAndAffixCount()
    {
        foreach (int rarity in new[] { 1, 2 })
        {
            string key = ItemData.MakeAffixKey("leather_boots", 1, rarity);
            Assert.Equal(rarity, ItemData.AffixRarityOf(key));
            var (baseKey, quality) = ItemData.ParseItemKey(key);
            Assert.Equal("leather_boots", baseKey);
            Assert.Equal(1, quality);

            var affixes = ItemData.ParseAffixes(key);
            Assert.Equal(rarity, affixes.Count);
            var pool = ItemData.AffixPoolFor(ItemData.Get("leather_boots"))
                .Select(a => a.Stat).ToHashSet();
            foreach (var (stat, val) in affixes)
            {
                Assert.Contains(stat, pool);
                Assert.True(val > 0, $"аффикс {stat} должен быть положительным");
            }
        }
    }

    [Fact]
    public void AffixedWeapon_AppliesAtkAndAttackSpeed()
    {
        var player = new Player("warrior");
        int baseAtk = player.Atk;
        float baseCooldown = player.AttackCooldown;

        const string key = "sword#r:atk=3,attack_speed=0.10~1";
        player.AddItem(key);
        Assert.True(player.EquipItem(key));

        Assert.True(player.Atk >= baseAtk + 3);
        Assert.True(player.AttackCooldown < baseCooldown,
            "аффикс attack_speed должен ускорять атаку");
    }

    [Fact]
    public void AffixedBoots_ApplyMoveSpeed()
    {
        var player = new Player("warrior");
        float baseCooldown = player.MoveCooldown;

        const string key = "leather_boots#r:move_speed=0.08~1";
        player.AddItem(key);
        Assert.True(player.EquipItem(key));

        Assert.True(player.Effect("move_speed") > 0);
        Assert.True(player.MoveCooldown < baseCooldown,
            "аффикс move_speed должен ускорять передвижение");
    }

    [Fact]
    public void DungeonShopStock_GearKeysAreResolvableAndPriced()
    {
        for (int depth = 1; depth <= 9; depth++)
        {
            var stock = RecipeData.MakeShopStock(depth, seed: 1000 + depth);
            Assert.NotEmpty(stock);
            foreach (var entry in stock)
            {
                var (baseKey, _) = ItemData.ParseItemKey(entry.Key);
                Assert.True(ItemData.Get(baseKey) != null,
                    $"сток глубины {depth}: ключ '{entry.Key}' не разбирается");
                Assert.True(entry.Price > 0);
            }
        }
    }
}
