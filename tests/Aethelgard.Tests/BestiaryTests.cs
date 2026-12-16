using System;
using System.Collections.Generic;
using System.Linq;
using Aethelgard.Data;
using Aethelgard.Entities;
using Aethelgard.Systems;
using Aethelgard.World;
using Xunit;

namespace Aethelgard.Tests;

/// <summary>
/// Бестиарий: у каждого вида есть раса, размер, описание и ареал; стихийные
/// уязвимости соответствуют матрице Elements; счётчики убийств переживают
/// сохранение/загрузку.
/// </summary>
public class BestiaryTests
{
    [Fact]
    public void EveryMonster_HasCompleteBestiaryEntry()
    {
        foreach (var def in MonsterData.All.Values)
        {
            Assert.False(string.IsNullOrWhiteSpace(def.Desc),
                $"у вида '{def.Key}' нет описания для бестиария");
            Assert.True(Enum.IsDefined(def.Race),
                $"у вида '{def.Key}' некорректная раса");
            Assert.True(Enum.IsDefined(def.Size),
                $"у вида '{def.Key}' некорректный размер");
        }
    }

    [Fact]
    public void BestiaryLore_OnlyReferencesExistingSpecies()
    {
        foreach (string key in BestiaryData.KnownKeys)
            Assert.True(MonsterData.All.ContainsKey(key),
                $"запись бестиария '{key}' ссылается на несуществующий вид");
    }

    [Fact]
    public void Bestiary_CoversAllRaces()
    {
        // Бестиарий должен действительно различать виды, а не сваливать
        // всех в «Зверь»: иначе фильтры/подписи бесполезны.
        var races = MonsterData.All.Values.Select(d => d.Race).ToHashSet();
        foreach (var race in new[]
                 {
                     MonsterRace.Beast, MonsterRace.Humanoid, MonsterRace.Undead,
                     MonsterRace.Dragon, MonsterRace.Demon, MonsterRace.Construct,
                 })
            Assert.Contains(race, races);
        var sizes = MonsterData.All.Values.Select(d => d.Size).ToHashSet();
        Assert.Contains(MonsterSize.Small, sizes);
        Assert.Contains(MonsterSize.Medium, sizes);
        Assert.Contains(MonsterSize.Large, sizes);
        Assert.Contains(MonsterSize.Giant, sizes);
    }

    [Fact]
    public void EveryMonster_HasHabitat()
    {
        foreach (var def in MonsterData.All.Values)
        {
            var habitats = BestiaryData.Habitats(def);
            Assert.NotEmpty(habitats);
            Assert.All(habitats, h => Assert.False(string.IsNullOrWhiteSpace(h)));

            if (def.Boss)
            {
                Assert.Contains(habitats, h => h.Contains(def.BossDepth.ToString()));
            }
            else if (!def.OverworldOnly)
            {
                Assert.Contains(habitats, h => h.StartsWith("Подземелье"));
            }
        }
    }

    [Fact]
    public void SurfaceHabitat_MatchesBiomePools()
    {
        foreach (var (biome, pool) in Locations.BiomePools)
        {
            var loc = Locations.All.Values.First(l => l.Biome == biome);
            foreach (string key in pool)
            {
                var def = MonsterData.Get(key);
                Assert.NotNull(def);
                Assert.Contains(loc.Name, BestiaryData.Habitats(def!));
            }
        }
    }

    [Fact]
    public void SurfaceMonsters_AreIncludedInSurfaceFilter()
    {
        // Тот же критерий, что в BestiaryUI: фильтр «Поверх.» показывает
        // все виды, встречающиеся в хоть каком-то биоме поверхности.
        var surface = MonsterData.All.Values
            .Where(d => Locations.BiomePools.Values.Any(p => p.Contains(d.Key)))
            .Select(d => d.Key)
            .ToHashSet();
        foreach (string key in Locations.BiomePools.Values.SelectMany(p => p))
            Assert.Contains(key, surface);
        Assert.Contains("fox", surface);
        Assert.DoesNotContain("void_wraith", surface);
        Assert.DoesNotContain("goblin", surface);
    }

    [Fact]
    public void ElementWeaknessAndResistance_FollowMatrix()
    {
        var weakFire = BestiaryData.Weaknesses(Element.Fire);
        Assert.Contains(Element.Water, weakFire);
        Assert.DoesNotContain(Element.Fire, weakFire);

        var resistFire = BestiaryData.Resistances(Element.Fire);
        Assert.Contains(Element.Fire, resistFire);
        Assert.Contains(Element.Ice, resistFire);

        // Огонь бьёт по льду ×2 — лёд уязвим к огню.
        Assert.Contains(Element.Fire, BestiaryData.Weaknesses(Element.Ice));
        // Свет и тьма взаимно сильны.
        Assert.Contains(Element.Holy, BestiaryData.Weaknesses(Element.Shadow));
        Assert.Contains(Element.Shadow, BestiaryData.Weaknesses(Element.Holy));
        // Земля почти не пропускает молнию (×0.25) — сопротивление.
        Assert.Contains(Element.Lightning, BestiaryData.Resistances(Element.Earth));

        // Нейтральная стихия не даёт ни уязвимостей, ни сопротивлений.
        Assert.Empty(BestiaryData.Weaknesses(Element.Neutral));
        Assert.Empty(BestiaryData.Resistances(Element.Neutral));
    }

    [Fact]
    public void StatsAt_GrowsWithDepth_AndBossesScaleSofter()
    {
        var wolf = MonsterData.Get("wolf")!;
        var (hp5, _, _) = BestiaryData.StatsAt(wolf, 5);
        var (hp15, _, _) = BestiaryData.StatsAt(wolf, 15);
        Assert.True(hp15 > hp5);

        var dragon = MonsterData.Get("dragonling")!;
        var (normalHp, _, _) =
            MonsterData.ScaleStats(dragon.Hp, dragon.Atk, dragon.Df, 20);
        var (bossHp, _, _) =
            BestiaryData.StatsAt(MonsterData.Get("boss_a_20")!, 20);
        Assert.True(bossHp > 0);
        Assert.True(normalHp > 0);

        // Босс на своём этаже масштабируется мягче обычного вида с тем же HP.
        var bossDef = MonsterData.Get("boss_a_20")!;
        var normalCurve =
            MonsterData.ScaleStats(bossDef.Hp, bossDef.Atk, bossDef.Df, 20);
        var bossCurve = BestiaryData.StatsAt(bossDef, 20);
        Assert.True(bossCurve.Hp < normalCurve.Hp);
    }

    [Fact]
    public void BestiaryKills_DefaultEmptyAndNonNull()
    {
        var p = new Player("warrior");
        Assert.NotNull(p.BestiaryKills);
        Assert.Empty(p.BestiaryKills);
    }

    [Fact]
    public void BestiaryKills_SurviveSaveLoad()
    {
        var game = new GameController();
        game.NewGame("warrior");
        var data = new SaveSystem.SaveData
        {
            Player = new SaveSystem.PlayerData
            {
                BestiaryKills = new Dictionary<string, int>
                {
                    ["goblin"] = 4,
                    ["boss_a_20"] = 1,
                },
            },
            World = new SaveSystem.WorldData { Mode = "overworld" },
            Quests = new SaveSystem.QuestDataSave(),
        };

        var loaded = SaveSystem.Deserialize(SaveSystem.Serialize(data));
        Assert.NotNull(loaded);
        Assert.True(SaveSystem.ApplyLoad(game, loaded!));
        Assert.Equal(4, game.Player.BestiaryKills["goblin"]);
        Assert.Equal(1, game.Player.BestiaryKills["boss_a_20"]);
    }

    [Fact]
    public void BestiaryKills_OldSaveWithoutFieldLoadsEmpty()
    {
        var game = new GameController();
        game.NewGame("warrior");
        var data = new SaveSystem.SaveData
        {
            Player = new SaveSystem.PlayerData { BestiaryKills = null },
            World = new SaveSystem.WorldData { Mode = "overworld" },
            Quests = new SaveSystem.QuestDataSave(),
        };

        var loaded = SaveSystem.Deserialize(SaveSystem.Serialize(data));
        Assert.True(SaveSystem.ApplyLoad(game, loaded!));
        Assert.NotNull(game.Player.BestiaryKills);
        Assert.Empty(game.Player.BestiaryKills);
    }
}
